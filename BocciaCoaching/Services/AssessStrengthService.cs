using BocciaCoaching.Utils;
﻿﻿﻿using BocciaCoaching.Models.DTO.AssessStrength;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Notification;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces.IAssesstStrength;
using BocciaCoaching.Repositories.Interfaces.ITeams;
using BocciaCoaching.Services.Interfaces;

namespace BocciaCoaching.Services
{
    public class AssessStrengthService: IAssessStrengthService
    {
        private readonly IAssessStrengthRepository _assessStrengthRepository;
        private readonly ITeamValidationRepository   _teamValidationRepository;
        private readonly IValidationsAssetsStrength _validationsAssetsStrength;
        private readonly INotificationService _notificationService;


        // Constructor
        public AssessStrengthService(IAssessStrengthRepository assessStrengthRepository, ITeamValidationRepository teamValidationRepository,
            IValidationsAssetsStrength validationsAssetsStrength, INotificationService notificationService)
        {
            _assessStrengthRepository = assessStrengthRepository;
            _teamValidationRepository = teamValidationRepository;
            _validationsAssetsStrength = validationsAssetsStrength;
            _notificationService = notificationService;
        }
        public async Task<ResponseContract<AthletesToEvaluated>> AgregarAtletaAEvaluacion(RequestAddAthleteToEvaluationDto athletesToEvaluated)
        {
            return await _assessStrengthRepository.AgregarAtletaAEvaluacion(athletesToEvaluated);
        }

        public async Task<bool> AgregarDetalleDeEvaluacion(RequestAddDetailToEvaluationForAthlete requestAddDetailToEvaluationForAthlete)
        {
            // Mano del lanzamiento: la de la evaluación, o la que indica la app si es con ambas manos.
            var (handMode, evalHand) = await _validationsAssetsStrength.GetHandSetupAsync(requestAddDetailToEvaluationForAthlete.AssessStrengthId);
            var (throwHand, handError) = EvaluationHands.ResolveThrowHand(handMode, evalHand, requestAddDetailToEvaluationForAthlete.Hand);
            if (handError != null)
                return false;
            requestAddDetailToEvaluationForAthlete.Hand = throwHand;

            var isUdateDetail =
                await _validationsAssetsStrength.IsUpdateDetailAssessStrength(requestAddDetailToEvaluationForAthlete);
           
            var saved = await _assessStrengthRepository.AgregarDetalleDeEvaluacion(requestAddDetailToEvaluationForAthlete, isUdateDetail);

            if (!saved)
                return false;

            var dataStrenthStatistic = new StrengthStatistics();
            // Con ambas manos la prueba termina en el lanzamiento 36 de la mano izquierda (72 en total).
            if (EvaluationHands.IsLastThrow(requestAddDetailToEvaluationForAthlete.ThrowOrder, 36, handMode, throwHand))
            {
                //Consultamos toda la evaluación
                var listDetailsEvaluation= await _assessStrengthRepository.GetAllDetailsEvaluation(requestAddDetailToEvaluationForAthlete);
                
                // Todos los porcentajes se guardan en escala 0-100 (antes se guardaban
                // como fracción 0-1 y el front tenía que multiplicar por 100).
                StrengthStatsCalculator.Fill(dataStrenthStatistic, listDetailsEvaluation
                    .Select(l => (l.TargetDistance, l.ScoreObtained)).ToList());

                dataStrenthStatistic.AthleteId = requestAddDetailToEvaluationForAthlete.AthleteId;
                dataStrenthStatistic.AssessStrengthId = requestAddDetailToEvaluationForAthlete.AssessStrengthId;
                
                //Guardamos las estadisticas
                await _assessStrengthRepository.InsertStrengthTestStats(dataStrenthStatistic);

                // Obtener el CoachId para enviar la notificación
                var coachId = await _assessStrengthRepository.GetCoachIdByAssessmentAsync(requestAddDetailToEvaluationForAthlete.AssessStrengthId);
                
                if (coachId.HasValue)
                {
                    // Crear notificación para el atleta
                    var notificationMessage = new RequestCreateNotificationMessageDto
                    {
                        Message = "Tu evaluación de fuerza ha sido completada. Revisa tus estadísticas.",
                        SenderId = coachId.Value,
                        ReceiverId = requestAddDetailToEvaluationForAthlete.AthleteId,
                        NotificationTypeId = WellKnownIds.NotificationTypeGeneral, // Tipo de notificación para evaluación completada
                        Status = true
                    };

                    await _notificationService.CreateMessage(notificationMessage);
                }
            }

            return true;
        }

        /// <summary>
        /// ES: Carga al histórico una evaluación de fuerza hecha a mano (planilla de Excel).
        /// Queda terminada, con sus estadísticas, y no toca la evaluación activa del equipo.
        /// No notifica al atleta: son pruebas antiguas.
        /// </summary>
        public async Task<ResponseContract<ImportStrengthResultDto>> ImportEvaluation(ImportStrengthEvaluationDto dto, Guid coachId)
        {
            try
            {
                var error = StrengthImport.Validate(dto, DateTime.Now);
                if (error != null)
                    return ResponseContract<ImportStrengthResultDto>.Fail(error);

                if (!await _assessStrengthRepository.IsAthleteInTeamAsync(dto.TeamId, dto.AthleteId))
                    return ResponseContract<ImportStrengthResultDto>.Fail("El atleta no pertenece a este equipo.");

                // Mediodía: la fecha no cambia de día por la zona horaria.
                var date = dto.EvaluationDate.Date.AddHours(12);
                var sameDay = await _assessStrengthRepository.GetScoresOnDateAsync(dto.AthleteId, date);
                if (sameDay.Any(existing => StrengthImport.SameScores(existing, dto.Throws)))
                    return ResponseContract<ImportStrengthResultDto>.Fail(
                        $"Esta evaluación ya está cargada para el {date:dd/MM/yyyy}.");

                var now = DateTime.Now;
                var hand = EvaluationHands.NormalizeHand(dto.Hand);
                var assessment = new AssessStrength
                {
                    AssessStrengthId = Guid.NewGuid(),
                    EvaluationDate = date,
                    Description = string.IsNullOrWhiteSpace(dto.Description)
                        ? StrengthImport.DefaultDescription(dto.FileName)
                        : dto.Description.Trim(),
                    State = "T",
                    TeamId = dto.TeamId,
                    CoachId = coachId,
                    HandMode = hand == null ? null : EvaluationHands.Single,
                    Hand = hand,
                    Source = StrengthImport.Source,
                    CreatedAt = now,
                };

                var details = dto.Throws.OrderBy(t => t.ThrowOrder).Select(t => new EvaluationDetailStrength
                {
                    EvaluationDetailStrengthId = Guid.NewGuid(),
                    AssessStrengthId = assessment.AssessStrengthId,
                    AthleteId = dto.AthleteId,
                    ThrowOrder = t.ThrowOrder,
                    BoxNumber = t.BoxNumber,
                    TargetDistance = t.TargetDistance,
                    ScoreObtained = t.ScoreObtained,
                    Deviation = t.Deviation,
                    Hand = hand,
                    Status = true,
                    IsStrength = true,
                    // Sin posición de la bola: la planilla no la registra.
                    CoordinateX = 0,
                    CoordinateY = 0,
                    CreatedAt = now,
                }).ToList();

                var stats = new StrengthStatistics
                {
                    StrengthStatisticsId = Guid.NewGuid(),
                    AthleteId = dto.AthleteId,
                    AssessStrengthId = assessment.AssessStrengthId,
                };
                StrengthStatsCalculator.Fill(stats, details.Select(d => (d.TargetDistance, d.ScoreObtained)).ToList());

                await _assessStrengthRepository.ImportEvaluationAsync(assessment, dto.AthleteId, details, stats);

                return ResponseContract<ImportStrengthResultDto>.Ok(new ImportStrengthResultDto
                {
                    AssessStrengthId = assessment.AssessStrengthId,
                    EvaluationDate = date,
                    EffectiveThrow = stats.EffectiveThrow,
                    EffectivenessPercentage = stats.EffectivenessPercentage,
                    AccuracyPercentage = stats.AccuracyPercentage,
                }, "Evaluación importada");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<ImportStrengthResultDto>.Fail("No se pudo importar la evaluación. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Crear una nueva evaluación 
        /// </summary>
        /// <param name="addAssessStrengthDto"></param>
        /// <returns></returns>
        public async Task<ResponseContract<ResponseAddAssessStrengthDto>> CreateEvaluation(AddAssessStrengthDto addAssessStrengthDto)
        {
            try
            {
                var (handMode, hand, handError) = EvaluationHands.ValidateSetup(addAssessStrengthDto.HandMode, addAssessStrengthDto.Hand);
                if (handError != null)
                    return ResponseContract<ResponseAddAssessStrengthDto>.Fail(handError);
                addAssessStrengthDto.HandMode = handMode;
                addAssessStrengthDto.Hand = hand;

                var isValidTeam = await _teamValidationRepository.ValidateTeam(new Team
                {
                    TeamId = addAssessStrengthDto.TeamId
                });

                if (!isValidTeam)
                {
                    return ResponseContract<ResponseAddAssessStrengthDto>.Fail(
                        "El equipo no está activo"
                    );
                }
 
                // Llama al repositorio para crear la evaluación de forma atómica (verifica por TeamId)
                var repoResult = await _assessStrengthRepository.CreateAssessmentIfNoneActiveAsync(addAssessStrengthDto);
                if (!repoResult.Success)
                {
                    return ResponseContract<ResponseAddAssessStrengthDto>.Fail(repoResult.Message);
                }

                return ResponseContract<ResponseAddAssessStrengthDto>.Ok(repoResult.Data, repoResult.Message);
                }
                catch (Exception e)
                {
                    Console.WriteLine(e);
 
                   return ResponseContract<ResponseAddAssessStrengthDto>.Fail(
                      "Error al crear la evaluación. Intenta nuevamente."
                  );
                }
            }

        /// <summary>
        /// Obtiene la evaluación de fuerza activa para un equipo con todos sus detalles
        /// </summary>
        /// <param name="teamId">ID del equipo</param>
        /// <param name="coachId">ID del entrenador</param>
        /// <returns>Información completa de la evaluación activa o null si no hay ninguna</returns>
        public async Task<ResponseContract<ActiveEvaluationDto>> GetActiveEvaluationWithDetails(Guid teamId, Guid coachId)
        {
            try
            {
                // Validar que el equipo existe
                var isValidTeam = await _teamValidationRepository.ValidateTeam(new Team { TeamId = teamId });
                if (!isValidTeam)
                {
                    return ResponseContract<ActiveEvaluationDto>.Fail("El equipo no existe o no está activo");
                }

                // Obtener la evaluación activa del repositorio
                var activeEvaluation = await _assessStrengthRepository.GetActiveEvaluationWithDetailsAsync(teamId, coachId);
                
                if (activeEvaluation == null)
                {
                    return ResponseContract<ActiveEvaluationDto>.Fail("No hay evaluación de fuerza activa para este equipo");
                }

                return ResponseContract<ActiveEvaluationDto>.Ok(activeEvaluation, "Evaluación activa encontrada");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<ActiveEvaluationDto>.Fail("Error al obtener la evaluación activa. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Obtiene información de debugging sobre las evaluaciones de un equipo
        /// </summary>
        /// <param name="teamId">ID del equipo</param>
        /// <returns>Información de debugging</returns>
        public async Task<object> GetEvaluationDebugInfo(Guid teamId)
        {
            try
            {
                return await _assessStrengthRepository.GetEvaluationDebugInfoAsync(teamId);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return new { Error = e.Message };
            }
        }

        /// <summary>
        /// Actualiza el estado de una evaluación
        /// </summary>
        /// <param name="updateDto">Datos para actualizar el estado</param>
        /// <returns>Resultado de la operación</returns>
        public async Task<ResponseContract<bool>> UpdateEvaluationState(UpdateAssessStregthDto updateDto)
        {
            try
            {
                // Validar que el estado sea válido (A=Activa, T=Terminada, C=Cancelada)
                if (updateDto.State != "A" && updateDto.State != "T" && updateDto.State != "C")
                {
                    return ResponseContract<bool>.Fail("Estado inválido. Los estados válidos son: A (Activa), T (Terminada), C (Cancelada)");
                }

                return await _assessStrengthRepository.UpdateState(updateDto);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<bool>.Fail("Error al actualizar el estado. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Obtiene todas las evaluaciones de un equipo
        /// </summary>
        /// <param name="teamId">ID del equipo</param>
        /// <returns>Lista de evaluaciones del equipo</returns>
        public async Task<ResponseContract<List<EvaluationSummaryDto>>> GetTeamEvaluations(Guid teamId)
        {
            try
            {
                // Validar que el equipo existe
                var isValidTeam = await _teamValidationRepository.ValidateTeam(new Team { TeamId = teamId });
                if (!isValidTeam)
                {
                    return ResponseContract<List<EvaluationSummaryDto>>.Fail("El equipo no existe o no está activo");
                }

                var evaluations = await _assessStrengthRepository.GetTeamEvaluationsAsync(teamId);
                
                if (evaluations.Count == 0)
                {
                    return ResponseContract<List<EvaluationSummaryDto>>.Ok(
                        new List<EvaluationSummaryDto>(), 
                        "No se encontraron evaluaciones para este equipo"
                    );
                }

                return ResponseContract<List<EvaluationSummaryDto>>.Ok(
                    evaluations, 
                    $"Se encontraron {evaluations.Count} evaluaciones"
                );
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<EvaluationSummaryDto>>.Fail("Error al obtener las evaluaciones. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Obtiene las estadísticas de una evaluación específica
        /// </summary>
        /// <param name="assessStrengthId">ID de la evaluación</param>
        /// <returns>Estadísticas de la evaluación</returns>
        public async Task<ResponseContract<List<AthleteStatisticsDto>>> GetEvaluationStatistics(Guid assessStrengthId)
        {
            try
            {
                var statistics = await _assessStrengthRepository.GetEvaluationStatisticsAsync(assessStrengthId);
                
                if (statistics.Count == 0)
                {
                    return ResponseContract<List<AthleteStatisticsDto>>.Fail(
                        "No se encontraron estadísticas para esta evaluación. La evaluación debe estar terminada para tener estadísticas."
                    );
                }

                return ResponseContract<List<AthleteStatisticsDto>>.Ok(
                    statistics, 
                    $"Se encontraron estadísticas de {statistics.Count} atletas"
                );
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<AthleteStatisticsDto>>.Fail("Error al obtener las estadísticas. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Obtiene los detalles completos de una evaluación específica
        /// </summary>
        /// <param name="assessStrengthId">ID de la evaluación</param>
        /// <returns>Detalles completos de la evaluación</returns>
        public async Task<ResponseContract<EvaluationDetailsDto>> GetEvaluationDetails(Guid assessStrengthId)
        {
            try
            {
                var details = await _assessStrengthRepository.GetEvaluationDetailsAsync(assessStrengthId);
                
                if (details == null)
                {
                    return ResponseContract<EvaluationDetailsDto>.Fail("No se encontró la evaluación especificada");
                }

                return ResponseContract<EvaluationDetailsDto>.Ok(details, "Detalles de evaluación obtenidos correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<EvaluationDetailsDto>.Fail("Error al obtener los detalles. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<bool>> CancelEvaluation(CancelAssessStrengthDto cancelDto)
        {
            try
            {
                var evaluationDetails = await _assessStrengthRepository.GetEvaluationDetailsAsync(cancelDto.AssessStrengthId);
                if (evaluationDetails == null)
                    return ResponseContract<bool>.Fail("No se encontró la evaluación especificada");

                if (evaluationDetails.State != "A")
                    return ResponseContract<bool>.Fail("Sólo se puede cancelar una evaluación que esté en estado Activa (A)");

                if (evaluationDetails.CoachId != cancelDto.CoachId)
                    return ResponseContract<bool>.Fail("No autorizado: sólo el entrenador que creó la evaluación puede cancelarla");

                // Obtener lista de atletas para notificar
                var athleteIds = evaluationDetails.Athletes.Select(a => a.AthleteId).Distinct().ToList();

                var repoResult = await _assessStrengthRepository.CancelAssessmentAsync(cancelDto.AssessStrengthId, cancelDto.CoachId, cancelDto.Reason);
                if (!repoResult.Success)
                    return ResponseContract<bool>.Fail(repoResult.Message);

                // Enviar notificaciones a los atletas
                foreach (var athleteId in athleteIds)
                {
                    var notificationMessage = new RequestCreateNotificationMessageDto
                    {
                        Message = $"La evaluación de fuerza (ID: {cancelDto.AssessStrengthId}) ha sido cancelada. Motivo: {cancelDto.Reason ?? "No especificado"}",
                        SenderId = cancelDto.CoachId,
                        ReceiverId = athleteId,
                        NotificationTypeId = WellKnownIds.NotificationTypeGeneral,
                        Status = true,
                        ReferenceId = cancelDto.AssessStrengthId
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

                return ResponseContract<bool>.Ok(true, "Evaluación cancelada correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine($"Error en CancelEvaluation: {e.Message}");
                return ResponseContract<bool>.Fail("Error al cancelar la evaluación. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<CoachHasEvaluationsDto>> CoachHasEvaluations(Guid coachId)
        {
            try
            {
                var result = await _assessStrengthRepository.CoachHasEvaluationsAsync(coachId);
                return ResponseContract<CoachHasEvaluationsDto>.Ok(result,
                    result.HasEvaluations
                        ? $"El entrenador tiene {result.TotalEvaluations} evaluación(es) registrada(s)"
                        : "El entrenador no ha generado ninguna evaluación");
            }
            catch (Exception e)
            {
                Console.WriteLine($"Error en CoachHasEvaluations: {e.Message}");
                return ResponseContract<CoachHasEvaluationsDto>.Fail("Error al consultar las evaluaciones. Intenta nuevamente.");
            }
        }
    }
}
