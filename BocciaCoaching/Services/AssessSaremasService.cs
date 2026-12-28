using BocciaCoaching.Utils;
using BocciaCoaching.Utils;
using BocciaCoaching.Models.DTO.AssessSaremas;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Notification;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces.IAssessSaremas;
using BocciaCoaching.Repositories.Interfaces.ITeams;
using BocciaCoaching.Services.Interfaces;

namespace BocciaCoaching.Services
{
    public class AssessSaremasService : IAssessSaremasService
    {
        private readonly IAssessSaremasRepository _repository;
        private readonly IValidationsAssessSaremas _validations;
        private readonly ITeamValidationRepository _teamValidation;
        private readonly INotificationService _notificationService;
        private readonly BocciaCoaching.Services.SaremasDesign.ISaremasTemplateService _templates;

        // Mapeo estático de los 28 tiros SAREMAS+
        private static readonly (string Diagonal, string Component)[] ThrowMap = new[]
        {
            // Bloque 1 (Roja): tiros 1-7
            ("Roja", "Salida"), ("Roja", "Romper"), ("Roja", "Arrimar"),
            ("Roja", "Empujar A"), ("Roja", "Sapito Ras"), ("Roja", "Montar"), ("Roja", "Penal"),
            // Bloque 2 (Azul): tiros 8-14
            ("Azul", "Romper"), ("Azul", "Arrimar"), ("Azul", "Empujar F"),
            ("Azul", "Romper AE"), ("Azul", "Apoyar"), ("Azul", "Empujar A"), ("Azul", "Penal"),
            // Bloque 3 (Roja): tiros 15-21
            ("Roja", "Romper"), ("Roja", "Arrimar"), ("Roja", "Empujar A"),
            ("Roja", "Empujar LA"), ("Roja", "Sapito AE"), ("Roja", "Arrimar"), ("Roja", "Penal"),
            // Bloque 4 (Azul): tiros 22-28
            ("Azul", "Salida"), ("Azul", "Romper"), ("Azul", "Arrimar"),
            ("Azul", "Empujar A"), ("Azul", "Arrima R Zona"), ("Azul", "Libre Entrega"), ("Azul", "Penal")
        };

        public AssessSaremasService(
            IAssessSaremasRepository repository,
            IValidationsAssessSaremas validations,
            ITeamValidationRepository teamValidation,
            INotificationService notificationService,
            BocciaCoaching.Services.SaremasDesign.ISaremasTemplateService templates)
        {
            _repository = repository;
            _validations = validations;
            _teamValidation = teamValidation;
            _notificationService = notificationService;
            _templates = templates;
        }

        public async Task<ResponseContract<ResponseAddSaremasDto>> CreateEvaluation(AddSaremasEvaluationDto dto)
        {
            try
            {
                var (handMode, hand, handError) = EvaluationHands.ValidateSetup(dto.HandMode, dto.Hand, allowPerThrow: true);
                if (handError != null)
                    return ResponseContract<ResponseAddSaremasDto>.Fail(handError);
                dto.HandMode = handMode;
                dto.Hand = hand;

                var isValidTeam = await _teamValidation.ValidateTeam(new Team { TeamId = dto.TeamId });
                if (!isValidTeam)
                    return ResponseContract<ResponseAddSaremasDto>.Fail("El equipo no está activo");

                // Diseño de la prueba: el enviado, el de la plantilla o el estándar de 28.
                var (plan, templateName, planError) = await _templates.ResolveForEvaluationAsync(dto.CoachId, dto.TemplateId, dto.Plan);
                if (planError != null)
                    return ResponseContract<ResponseAddSaremasDto>.Fail(planError);
                dto.ResolvedPlanJson = BocciaCoaching.Services.SaremasDesign.SaremasPlans.Serialize(plan!);
                dto.ResolvedTemplateName = templateName;

                return await _repository.CreateEvaluationIfNoneActiveAsync(dto);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<ResponseAddSaremasDto>.Fail("Error al crear la evaluación SAREMAS+. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<SaremasAthleteEvaluation>> AddAthleteToEvaluation(RequestAddAthleteToSaremasDto dto)
        {
            return await _repository.AddAthleteToEvaluationAsync(dto);
        }

        public async Task<ResponseContract<bool>> AddThrowDetail(RequestAddSaremasDetailDto dto)
        {
            try
            {
                // Validar rango de puntaje
                var score = dto.ScoreValue ?? dto.ScoreObtained;
                if (!(score >= 0 && score <= 5))
                    return ResponseContract<bool>.Fail("El puntaje debe estar entre 0 y 5");
                // El entero se conserva para las apps instaladas, que no leen decimales.
                dto.ScoreObtained = (int)Math.Round(score, MidpointRounding.AwayFromZero);

                // Validar número de tiro según el diseño de la prueba
                var planCount = await _validations.GetPlanCountAsync(dto.SaremasEvalId);
                if (dto.ThrowNumber < 1 || dto.ThrowNumber > planCount)
                    return ResponseContract<bool>.Fail($"El número de tiro debe estar entre 1 y {planCount}");

                // Validar observaciones obligatorias si puntaje <= 2
                if (score <= 2 && string.IsNullOrWhiteSpace(dto.Observations))
                    return ResponseContract<bool>.Fail("Las observaciones son obligatorias cuando el puntaje es ≤ 2");

                // Mano del lanzamiento: la de la evaluación, o la que indica la app si es con ambas manos.
                var (handMode, evalHand) = await _validations.GetHandSetupAsync(dto.SaremasEvalId);
                var (throwHand, handError) = EvaluationHands.ResolveThrowHand(handMode, evalHand, dto.Hand);
                if (handError != null)
                    return ResponseContract<bool>.Fail(handError);
                dto.Hand = throwHand;

                // Verificar si es update o insert
                var isUpdate = await _validations.IsThrowDuplicateAsync(dto);

                var result = await _repository.AddThrowDetailAsync(dto, isUpdate);
                if (!result)
                    return ResponseContract<bool>.Fail("Error al registrar el lanzamiento");

                // Si se completó la prueba (el doble con ambas manos), calcular estadísticas
                if (EvaluationHands.IsLastThrow(dto.ThrowNumber, planCount, handMode, throwHand))
                {
                    var allThrows = await _repository.GetAllThrowsForAthleteAsync(dto.SaremasEvalId, dto.AthleteId);
                    if (allThrows.Count >= planCount * EvaluationHands.PerZone(handMode))
                    {
                        var totalScore = (int)Math.Round(allThrows.Sum(t => t.Score), MidpointRounding.AwayFromZero);
                        var averageScore = allThrows.Average(t => t.Score);

                        await _repository.UpdateEvaluationScoresAsync(dto.SaremasEvalId, totalScore, Math.Round(averageScore, 2));

                        // Notificación al atleta
                        var coachId = await _repository.GetCoachIdByEvaluationAsync(dto.SaremasEvalId);
                        if (coachId.HasValue)
                        {
                            var notification = new RequestCreateNotificationMessageDto
                            {
                                Message = "Tu evaluación SAREMAS+ ha sido completada. Revisa tus estadísticas.",
                                SenderId = coachId.Value,
                                ReceiverId = dto.AthleteId,
                                NotificationTypeId = WellKnownIds.NotificationTypeGeneral,
                                Status = true
                            };
                            await _notificationService.CreateMessage(notification);
                        }
                    }
                }

                return ResponseContract<bool>.Ok(true, isUpdate ? "Lanzamiento actualizado" : "Lanzamiento registrado");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<bool>.Fail("Error al registrar el lanzamiento. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<ActiveSaremasEvaluationDto>> GetActiveEvaluation(Guid teamId, Guid coachId)
        {
            try
            {
                var isValidTeam = await _teamValidation.ValidateTeam(new Team { TeamId = teamId });
                if (!isValidTeam)
                    return ResponseContract<ActiveSaremasEvaluationDto>.Fail("El equipo no existe o no está activo");

                var active = await _repository.GetActiveEvaluationAsync(teamId, coachId);
                if (active == null)
                    return ResponseContract<ActiveSaremasEvaluationDto>.Fail("No hay evaluación SAREMAS+ activa para este equipo");

                return ResponseContract<ActiveSaremasEvaluationDto>.Ok(active, "Evaluación activa encontrada");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<ActiveSaremasEvaluationDto>.Fail("Error al obtener la evaluación activa. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<bool>> UpdateState(UpdateSaremasStateDto dto)
        {
            try
            {
                var validStates = new[] { "Active", "Completed", "Cancelled" };
                if (!validStates.Contains(dto.State))
                    return ResponseContract<bool>.Fail("Estado inválido. Los estados válidos son: Active, Completed, Cancelled");

                return await _repository.UpdateStateAsync(dto);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<bool>.Fail("Error al actualizar el estado. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<bool>> CancelEvaluation(CancelSaremasDto dto)
        {
            return await _repository.CancelAsync(dto.SaremasEvalId, dto.CoachId, dto.Reason);
        }

        public async Task<ResponseContract<List<SaremasEvaluationSummaryDto>>> GetTeamEvaluations(Guid teamId)
        {
            try
            {
                var isValidTeam = await _teamValidation.ValidateTeam(new Team { TeamId = teamId });
                if (!isValidTeam)
                    return ResponseContract<List<SaremasEvaluationSummaryDto>>.Fail("El equipo no existe o no está activo");

                var evaluations = await _repository.GetTeamEvaluationsAsync(teamId);
                return ResponseContract<List<SaremasEvaluationSummaryDto>>.Ok(
                    evaluations,
                    evaluations.Count > 0 ? $"Se encontraron {evaluations.Count} evaluaciones" : "No se encontraron evaluaciones");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<SaremasEvaluationSummaryDto>>.Fail("Error al obtener evaluaciones. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<SaremasEvaluationDetailsDto>> GetEvaluationDetails(Guid saremasEvalId)
        {
            try
            {
                var details = await _repository.GetEvaluationDetailsAsync(saremasEvalId);
                if (details == null)
                    return ResponseContract<SaremasEvaluationDetailsDto>.Fail("Evaluación no encontrada");

                return ResponseContract<SaremasEvaluationDetailsDto>.Ok(details, "Detalles obtenidos correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<SaremasEvaluationDetailsDto>.Fail("Error al obtener detalles. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<SaremasStatisticsDto>> GetEvaluationStatistics(Guid saremasEvalId)
        {
            try
            {
                var stats = await _repository.GetEvaluationStatisticsAsync(saremasEvalId);
                if (stats == null)
                    return ResponseContract<SaremasStatisticsDto>.Fail("No se encontraron estadísticas para esta evaluación");

                return ResponseContract<SaremasStatisticsDto>.Ok(stats, "Estadísticas obtenidas correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<SaremasStatisticsDto>.Fail("Error al obtener estadísticas. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<SaremasAthleteHistoryDto>> GetAthleteHistory(Guid athleteId)
        {
            try
            {
                var history = await _repository.GetAthleteHistoryAsync(athleteId);
                if (history == null)
                    return ResponseContract<SaremasAthleteHistoryDto>.Fail("Atleta no encontrado");

                return ResponseContract<SaremasAthleteHistoryDto>.Ok(history, "Historial obtenido correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<SaremasAthleteHistoryDto>.Fail("Error al obtener el historial. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<CoachHasSaremasEvaluationsDto>> CoachHasEvaluations(Guid coachId)
        {
            try
            {
                var result = await _repository.CoachHasEvaluationsAsync(coachId);
                return ResponseContract<CoachHasSaremasEvaluationsDto>.Ok(result,
                    result.HasEvaluations
                        ? $"El entrenador tiene {result.TotalEvaluations} evaluación(es) SAREMAS+ registrada(s)"
                        : "El entrenador no ha generado ninguna evaluación SAREMAS+");
            }
            catch (Exception e)
            {
                Console.WriteLine($"Error en CoachHasEvaluations (Saremas): {e.Message}");
                return ResponseContract<CoachHasSaremasEvaluationsDto>.Fail("Error al consultar las evaluaciones. Intenta nuevamente.");
            }
        }
    }
}

