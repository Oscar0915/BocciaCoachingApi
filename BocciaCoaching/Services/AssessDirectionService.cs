using BocciaCoaching.Utils;
using BocciaCoaching.Models.DTO.AssessDirection;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Notification;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces.IAssessDirection;
using BocciaCoaching.Repositories.Interfaces.ITeams;
using BocciaCoaching.Services.Interfaces;

namespace BocciaCoaching.Services
{
    public class AssessDirectionService : IAssessDirectionService
    {
        private readonly IAssessDirectionRepository _assessDirectionRepository;
        private readonly ITeamValidationRepository _teamValidationRepository;
        private readonly IValidationsAssetsDirection _validationsAssetsDirection;
        private readonly INotificationService _notificationService;

        public AssessDirectionService(
            IAssessDirectionRepository assessDirectionRepository,
            ITeamValidationRepository teamValidationRepository,
            IValidationsAssetsDirection validationsAssetsDirection,
            INotificationService notificationService)
        {
            _assessDirectionRepository = assessDirectionRepository;
            _teamValidationRepository = teamValidationRepository;
            _validationsAssetsDirection = validationsAssetsDirection;
            _notificationService = notificationService;
        }

        public async Task<ResponseContract<AthletesToEvaluatedDirection>> AgregarAtletaAEvaluacion(
            RequestAddAthleteToDirectionEvaluationDto athletesToEvaluated)
        {
            return await _assessDirectionRepository.AgregarAtletaAEvaluacion(athletesToEvaluated);
        }

        public async Task<bool> AgregarDetalleDeEvaluacion(RequestAddDetailToDirectionEvaluation request)
        {
            // Mano del lanzamiento: la de la evaluación, o la que indica la app si es con ambas manos.
            var (handMode, evalHand) = await _validationsAssetsDirection.GetHandSetupAsync(request.AssessDirectionId);
            var (throwHand, handError) = EvaluationHands.ResolveThrowHand(handMode, evalHand, request.Hand);
            if (handError != null)
                return false;
            request.Hand = throwHand;

            var isUpdateDetail =
                await _validationsAssetsDirection.IsUpdateDetailAssessDirection(request);

            await _assessDirectionRepository.AgregarDetalleDeEvaluacion(request, isUpdateDetail);

            var dataDirectionStatistic = new DirectionStatistics();

            // En control de dirección son 36 lanzamientos (igual que la prueba de fuerza):
            // 12 en distancia corta (1.5-4 m), 12 en media (4.5-7 m) y 12 en larga (7.5-10 m),
            // según assets/data/test.direction.json de la app. Antes se calculaba al lanzamiento
            // 24 y con distancias exactas de 3, 6 y 9 m, que la prueba no usa.
            // Con ambas manos la prueba termina en el lanzamiento 36 de la mano izquierda (72 en total).
            if (EvaluationHands.IsLastThrow(request.ThrowOrder, StrengthStatsCalculator.TotalThrows, handMode, throwHand))
            {
                // Consultamos toda la evaluación del atleta
                var listDetailsEvaluation = await _assessDirectionRepository.GetAllDetailsEvaluation(request);

                // Porcentajes en escala 0-100.
                StrengthStatsCalculator.Fill(dataDirectionStatistic, listDetailsEvaluation
                    .Select(l => (l.TargetDistance, l.ScoreObtained)).ToList());

                // ====== Estadísticas de desviación ======
                var total = Math.Max(listDetailsEvaluation.Count, 1);
                dataDirectionStatistic.TotalDeviatedRight = listDetailsEvaluation.Count(l => l.DeviatedRight);
                dataDirectionStatistic.TotalDeviatedLeft = listDetailsEvaluation.Count(l => l.DeviatedLeft);
                dataDirectionStatistic.DeviatedRightPercentage =
                    StrengthStatsCalculator.Percent(dataDirectionStatistic.TotalDeviatedRight, total);
                dataDirectionStatistic.DeviatedLeftPercentage =
                    StrengthStatsCalculator.Percent(dataDirectionStatistic.TotalDeviatedLeft, total);

                dataDirectionStatistic.ShortDeviatedRight = listDetailsEvaluation
                    .Count(l => StrengthStatsCalculator.IsShort(l.TargetDistance) && l.DeviatedRight);
                dataDirectionStatistic.ShortDeviatedLeft = listDetailsEvaluation
                    .Count(l => StrengthStatsCalculator.IsShort(l.TargetDistance) && l.DeviatedLeft);
                dataDirectionStatistic.MediumDeviatedRight = listDetailsEvaluation
                    .Count(l => StrengthStatsCalculator.IsMedium(l.TargetDistance) && l.DeviatedRight);
                dataDirectionStatistic.MediumDeviatedLeft = listDetailsEvaluation
                    .Count(l => StrengthStatsCalculator.IsMedium(l.TargetDistance) && l.DeviatedLeft);
                dataDirectionStatistic.LongDeviatedRight = listDetailsEvaluation
                    .Count(l => StrengthStatsCalculator.IsLong(l.TargetDistance) && l.DeviatedRight);
                dataDirectionStatistic.LongDeviatedLeft = listDetailsEvaluation
                    .Count(l => StrengthStatsCalculator.IsLong(l.TargetDistance) && l.DeviatedLeft);

                dataDirectionStatistic.AthleteId = request.AthleteId;
                dataDirectionStatistic.AssessDirectionId = request.AssessDirectionId;

                // Guardamos las estadísticas
                await _assessDirectionRepository.InsertDirectionTestStats(dataDirectionStatistic);

                // Obtener el CoachId para enviar la notificación
                var coachId = await _assessDirectionRepository.GetCoachIdByAssessmentAsync(request.AssessDirectionId);

                if (coachId.HasValue)
                {
                    var notificationMessage = new RequestCreateNotificationMessageDto
                    {
                        Message = "Tu evaluación de control de dirección ha sido completada. Revisa tus estadísticas.",
                        SenderId = coachId.Value,
                        ReceiverId = request.AthleteId,
                        NotificationTypeId = WellKnownIds.NotificationTypeGeneral,
                        Status = true
                    };

                    await _notificationService.CreateMessage(notificationMessage);
                }
            }

            return true;
        }

        public async Task<ResponseContract<ResponseAddAssessDirectionDto>> CreateEvaluation(
            AddAssessDirectionDto addAssessDirectionDto)
        {
            try
            {
                var (handMode, hand, handError) = EvaluationHands.ValidateSetup(addAssessDirectionDto.HandMode, addAssessDirectionDto.Hand);
                if (handError != null)
                    return ResponseContract<ResponseAddAssessDirectionDto>.Fail(handError);
                addAssessDirectionDto.HandMode = handMode;
                addAssessDirectionDto.Hand = hand;

                var isValidTeam = await _teamValidationRepository.ValidateTeam(new Team
                {
                    TeamId = addAssessDirectionDto.TeamId
                });

                if (!isValidTeam)
                {
                    return ResponseContract<ResponseAddAssessDirectionDto>.Fail(
                        "El equipo no está activo"
                    );
                }

                var repoResult = await _assessDirectionRepository.CreateAssessmentIfNoneActiveAsync(addAssessDirectionDto);
                if (!repoResult.Success)
                {
                    return ResponseContract<ResponseAddAssessDirectionDto>.Fail(repoResult.Message);
                }

                return ResponseContract<ResponseAddAssessDirectionDto>.Ok(repoResult.Data, repoResult.Message);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<ResponseAddAssessDirectionDto>.Fail(
                    "Error al crear la evaluación de dirección. Intenta nuevamente."
                );
            }
        }

        public async Task<ResponseContract<ActiveDirectionEvaluationDto>> GetActiveEvaluationWithDetails(Guid teamId, Guid coachId)
        {
            try
            {
                var isValidTeam = await _teamValidationRepository.ValidateTeam(new Team { TeamId = teamId });
                if (!isValidTeam)
                {
                    return ResponseContract<ActiveDirectionEvaluationDto>.Fail("El equipo no existe o no está activo");
                }

                var activeEvaluation = await _assessDirectionRepository.GetActiveEvaluationWithDetailsAsync(teamId, coachId);

                if (activeEvaluation == null)
                {
                    return ResponseContract<ActiveDirectionEvaluationDto>.Fail(
                        "No hay evaluación de dirección activa para este equipo");
                }

                return ResponseContract<ActiveDirectionEvaluationDto>.Ok(activeEvaluation, "Evaluación de dirección activa encontrada");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<ActiveDirectionEvaluationDto>.Fail(
                    "Error al obtener la evaluación activa. Intenta nuevamente.");
            }
        }

        public async Task<object> GetEvaluationDebugInfo(Guid teamId)
        {
            try
            {
                return await _assessDirectionRepository.GetEvaluationDebugInfoAsync(teamId);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return new { Error = e.Message };
            }
        }

        public async Task<ResponseContract<bool>> UpdateEvaluationState(UpdateAssessDirectionDto updateDto)
        {
            try
            {
                if (updateDto.State != "A" && updateDto.State != "T" && updateDto.State != "C")
                {
                    return ResponseContract<bool>.Fail(
                        "Estado inválido. Los estados válidos son: A (Activa), T (Terminada), C (Cancelada)");
                }

                return await _assessDirectionRepository.UpdateState(updateDto);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<bool>.Fail("Error al actualizar el estado. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<List<DirectionEvaluationSummaryDto>>> GetTeamEvaluations(Guid teamId)
        {
            try
            {
                var isValidTeam = await _teamValidationRepository.ValidateTeam(new Team { TeamId = teamId });
                if (!isValidTeam)
                {
                    return ResponseContract<List<DirectionEvaluationSummaryDto>>.Fail(
                        "El equipo no existe o no está activo");
                }

                var evaluations = await _assessDirectionRepository.GetTeamEvaluationsAsync(teamId);

                if (evaluations.Count == 0)
                {
                    return ResponseContract<List<DirectionEvaluationSummaryDto>>.Ok(
                        new List<DirectionEvaluationSummaryDto>(),
                        "No se encontraron evaluaciones de dirección para este equipo"
                    );
                }

                return ResponseContract<List<DirectionEvaluationSummaryDto>>.Ok(
                    evaluations,
                    $"Se encontraron {evaluations.Count} evaluaciones de dirección"
                );
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<DirectionEvaluationSummaryDto>>.Fail(
                    "Error al obtener las evaluaciones. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<List<DirectionAthleteStatisticsDto>>> GetEvaluationStatistics(
            Guid assessDirectionId)
        {
            try
            {
                var statistics = await _assessDirectionRepository.GetEvaluationStatisticsAsync(assessDirectionId);

                if (statistics.Count == 0)
                {
                    return ResponseContract<List<DirectionAthleteStatisticsDto>>.Fail(
                        "No se encontraron estadísticas para esta evaluación de dirección. La evaluación debe estar terminada para tener estadísticas."
                    );
                }

                return ResponseContract<List<DirectionAthleteStatisticsDto>>.Ok(
                    statistics,
                    $"Se encontraron estadísticas de {statistics.Count} atletas"
                );
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<DirectionAthleteStatisticsDto>>.Fail(
                    "Error al obtener las estadísticas. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<DirectionEvaluationDetailsDto>> GetEvaluationDetails(
            Guid assessDirectionId)
        {
            try
            {
                var details = await _assessDirectionRepository.GetEvaluationDetailsAsync(assessDirectionId);

                if (details == null)
                {
                    return ResponseContract<DirectionEvaluationDetailsDto>.Fail(
                        "No se encontró la evaluación de dirección especificada");
                }

                return ResponseContract<DirectionEvaluationDetailsDto>.Ok(details,
                    "Detalles de evaluación de dirección obtenidos correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<DirectionEvaluationDetailsDto>.Fail(
                    "Error al obtener los detalles. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<bool>> CancelEvaluation(CancelAssessDirectionDto cancelDto)
        {
            try
            {
                var evaluationDetails =
                    await _assessDirectionRepository.GetEvaluationDetailsAsync(cancelDto.AssessDirectionId);
                if (evaluationDetails == null)
                    return ResponseContract<bool>.Fail("No se encontró la evaluación de dirección especificada");

                if (evaluationDetails.State != "A")
                    return ResponseContract<bool>.Fail(
                        "Sólo se puede cancelar una evaluación que esté en estado Activa (A)");

                if (evaluationDetails.CoachId != cancelDto.CoachId)
                    return ResponseContract<bool>.Fail(
                        "No autorizado: sólo el entrenador que creó la evaluación puede cancelarla");

                var athleteIds = evaluationDetails.Athletes.Select(a => a.AthleteId).Distinct().ToList();

                var repoResult = await _assessDirectionRepository.CancelAssessmentAsync(
                    cancelDto.AssessDirectionId, cancelDto.CoachId, cancelDto.Reason);
                if (!repoResult.Success)
                    return ResponseContract<bool>.Fail(repoResult.Message);

                // Enviar notificaciones a los atletas
                foreach (var athleteId in athleteIds)
                {
                    var notificationMessage = new RequestCreateNotificationMessageDto
                    {
                        Message =
                            $"La evaluación de control de dirección (ID: {cancelDto.AssessDirectionId}) ha sido cancelada. Motivo: {cancelDto.Reason ?? "No especificado"}",
                        SenderId = cancelDto.CoachId,
                        ReceiverId = athleteId,
                        NotificationTypeId = WellKnownIds.NotificationTypeGeneral,
                        Status = true,
                        ReferenceId = cancelDto.AssessDirectionId
                    };

                    try
                    {
                        await _notificationService.CreateMessage(notificationMessage);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error enviando notificación a atleta {athleteId}: {ex.Message}");
                    }
                }

                return ResponseContract<bool>.Ok(true, "Evaluación de dirección cancelada correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine($"Error en CancelEvaluation: {e.Message}");
                return ResponseContract<bool>.Fail("Error al cancelar la evaluacin. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<CoachHasDirectionEvaluationsDto>> CoachHasEvaluations(Guid coachId)
        {
            try
            {
                var result = await _assessDirectionRepository.CoachHasEvaluationsAsync(coachId);
                return ResponseContract<CoachHasDirectionEvaluationsDto>.Ok(result,
                    result.HasEvaluations
                        ? $"El entrenador tiene {result.TotalEvaluations} evaluación(es) de dirección registrada(s)"
                        : "El entrenador no ha generado ninguna evaluación de dirección");
            }
            catch (Exception e)
            {
                Console.WriteLine($"Error en CoachHasEvaluations (Direction): {e.Message}");
                return ResponseContract<CoachHasDirectionEvaluationsDto>.Fail("Error al consultar las evaluaciones. Intenta nuevamente.");
            }
        }
    }
}

