using System.Text.Json;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces.IMacrocycle;
using BocciaCoaching.Repositories.Interfaces.IMicrocycleType;
using BocciaCoaching.Repositories.Interfaces.ITeams;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Planning;

namespace BocciaCoaching.Services
{
    public class MacrocycleService : IMacrocycleService
    {
        private readonly IMacrocycleRepository _repository;
        private readonly ITeamValidationRepository _teamValidation;
        private readonly IMicrocycleTypeRepository _microcycleTypeRepository;
        private readonly IMesocycleDistributionService _mesoDistributions;

        public MacrocycleService(
            IMacrocycleRepository repository,
            ITeamValidationRepository teamValidation,
            IMicrocycleTypeRepository microcycleTypeRepository,
            IMesocycleDistributionService mesoDistributions)
        {
            _repository = repository;
            _teamValidation = teamValidation;
            _microcycleTypeRepository = microcycleTypeRepository;
            _mesoDistributions = mesoDistributions;
        }

        /// <summary>
        /// Aplica a las semanas la distribución que el entrenador definió para el tipo de su
        /// mesociclo. Las semanas cuyo tipo de mesociclo no está definido no cambian.
        /// </summary>
        private static void ApplyMesocycleDistributions(IEnumerable<Microcycle> microcycles, List<Mesocycle> mesocycles,
            IReadOnlyDictionary<string, TrainingDistributionDto> map)
        {
            if (map.Count == 0) return;
            foreach (var micro in microcycles)
            {
                var dist = MesocycleDistributionService.ForWeek(micro, mesocycles, map);
                if (dist != null) micro.TrainingDistribution = JsonSerializer.Serialize(dist);
            }
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> CreateMacrocycle(CreateMacrocycleDto dto)
        {
            try
            {
                var isValidTeam = await _teamValidation.ValidateTeam(new Team { TeamId = dto.TeamId });
                if (!isValidTeam)
                    return ResponseContract<MacrocycleResponseDto>.Fail("El equipo no está activo");

                if (dto.AthleteId == Guid.Empty)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Selecciona el atleta del macrociclo");

                // Un solo macro activo por atleta: si ya tiene uno, se archiva (si lo edita quien crea)
                // o se trabaja sobre él con solicitudes de cambio (si lo edita otro entrenador).
                var active = await _repository.GetActiveForAthleteAsync(dto.AthleteId);
                if (active is { } a)
                {
                    var who = string.IsNullOrWhiteSpace(dto.AthleteName) ? "El atleta" : dto.AthleteName.Trim();
                    return ResponseContract<MacrocycleResponseDto>.Fail(a.CoachId == dto.CoachId
                        ? $"{who} ya tiene un macro activo («{a.Name}»). Archívalo para crear el de la nueva temporada."
                        : $"{who} ya tiene un macro activo («{a.Name}») que edita {a.CoachName}. Puedes verlo, comentarlo y enviarle solicitudes de cambio.");
                }
                if (string.IsNullOrWhiteSpace(dto.Name))
                    return ResponseContract<MacrocycleResponseDto>.Fail("El nombre del macrociclo es requerido");

                // Validar fechas
                if (dto.EndDate.Date <= dto.StartDate.Date)
                    return ResponseContract<MacrocycleResponseDto>.Fail("La fecha de fin debe ser posterior a la de inicio");

                // Normalizar startDate al lunes más reciente
                var normalizedStart = NormalizeToMonday(dto.StartDate);

                var eventsError = ValidateEvents(dto.Events.Select(e => (e.Name, e.Type, e.StartDate, e.EndDate)), normalizedStart, dto.EndDate);
                if (eventsError != null)
                    return ResponseContract<MacrocycleResponseDto>.Fail(eventsError);

                // Validar no solapamiento (con la fecha real de inicio, ya llevada al lunes)
                var noOverlap = await _repository.ValidateNoOverlapAsync(dto.AthleteId, normalizedStart, dto.EndDate);
                if (!noOverlap)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Ya existe un macrociclo que se solapa con las fechas indicadas para este atleta");

                var macrocycle = new Macrocycle
                {
                    MacrocycleId = Guid.NewGuid(),
                    AthleteId = dto.AthleteId,
                    AthleteName = dto.AthleteName.Trim(),
                    Name = dto.Name.Trim(),
                    StartDate = normalizedStart,
                    EndDate = dto.EndDate,
                    Notes = dto.Notes,
                    CoachId = dto.CoachId,
                    TeamId = dto.TeamId,
                    CreatedAt = DateTime.Now
                };

                // Crear eventos
                foreach (var evtDto in dto.Events)
                {
                    macrocycle.Events.Add(new MacrocycleEvent
                    {
                        MacrocycleEventId = Guid.NewGuid(),
                        MacrocycleId = macrocycle.MacrocycleId,
                        Name = evtDto.Name.Trim(),
                        Type = evtDto.Type,
                        Level = evtDto.Level,
                        StartDate = evtDto.StartDate,
                        EndDate = evtDto.EndDate,
                        Location = string.IsNullOrWhiteSpace(evtDto.Location) ? BocciaCoaching.Services.Geo.GeoCatalog.DisplayOf(evtDto.PlaceCode) : evtDto.Location,
                        PlaceCode = BocciaCoaching.Services.Geo.GeoCatalog.CleanCode(evtDto.PlaceCode),
                        Notes = evtDto.Notes,
                        TeamEventId = evtDto.TeamEventId
                    });
                }

                // Determinar si se usan datos manuales o auto-calculados
                List<Microcycle> microcycles;
                List<MacrocyclePeriod> periods = new();
                List<Mesocycle> mesocycles;

                // Pre-cargar el catálogo de tipos de microciclo para relacionarlos
                var typeMap = await LoadTypesMapAsync();
                var model = NormalizeModel(dto.PlanningModel);

                bool hasManualMicrocycles = dto.Microcycles != null && dto.Microcycles.Any();

                if (hasManualMicrocycles)
                {
                    // Usar microciclos proporcionados por el cliente
                    microcycles = dto.Microcycles!.Select(mi =>
                    {
                        // Si el entrenador eligió un tipo del catálogo, ese tipo manda.
                        var type = string.IsNullOrWhiteSpace(mi.Type) ? "ordinario" : mi.Type.Trim();
                        if (mi.MicrocycleTypeId is { } chosenTypeId)
                        {
                            var match = typeMap.FirstOrDefault(t => t.Value.TypeId == chosenTypeId);
                            if (match.Key != null) type = match.Key;
                        }

                        var micro = new Microcycle
                        {
                            MacrocycleId = macrocycle.MacrocycleId,
                            Number = mi.Number,
                            WeekNumber = mi.WeekNumber,
                            StartDate = mi.StartDate,
                            EndDate = mi.EndDate,
                            Type = type,
                            LoadPercentage = mi.LoadPercentage > 0 ? mi.LoadPercentage : GetDefaultLoadPercentage(type),
                            PeriodName = mi.PeriodName,
                            MesocycleName = mi.MesocycleName,
                            HasPeakPerformance = mi.HasPeakPerformance,
                            TrainingDistribution = mi.TrainingDistribution != null
                                ? JsonSerializer.Serialize(mi.TrainingDistribution)
                                : JsonSerializer.Serialize(GetDefaultDistribution(type))
                        };

                        // Relacionar con el tipo del catálogo y poblar días
                        PopulateMicrocycleTypeAndDays(micro, typeMap);
                        return micro;
                    }).ToList();
                }
                else
                {
                    // Auto-calcular microciclos
                    microcycles = BuildMicrocycles(macrocycle.MacrocycleId, normalizedStart, dto.EndDate, macrocycle.Events.ToList(), typeMap, model: model);
                }

                // Etapas y mesociclos siempre los calcula el servidor (una sola regla para
                // crear y recalcular); de los microciclos enviados por la app se respetan el
                // tipo, el tipo de catálogo y la distribución elegidos por el entrenador.
                (periods, mesocycles) = BuildStructure(macrocycle.MacrocycleId, normalizedStart, dto.EndDate,
                    macrocycle.Events.ToList(), microcycles, model);
                AssignPeriodAndMesocycle(microcycles, periods, mesocycles);

                // Porcentajes por tipo de mesociclo definidos por el entrenador.
                ApplyMesocycleDistributions(microcycles, mesocycles, await _mesoDistributions.GetCustomMapAsync(dto.CoachId));

                // Persistir: primero el macrociclo (padre) y luego las entidades hijas
                var created = await _repository.CreateAsync(macrocycle);
                await _repository.AddPeriodsAsync(periods);
                await _repository.AddMesocyclesAsync(mesocycles);
                await _repository.AddMicrocyclesAsync(microcycles);

                // Recargar completo
                var full = await _repository.GetByIdReadOnlyAsync(created.MacrocycleId);
                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(full!), "Macrociclo creado correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al crear el macrociclo. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<List<MacrocycleSummaryDto>>> GetByAthlete(Guid athleteId)
        {
            try
            {
                var result = await _repository.GetByAthleteAsync(athleteId);
                return ResponseContract<List<MacrocycleSummaryDto>>.Ok(result, $"Se encontraron {result.Count} macrociclos");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<MacrocycleSummaryDto>>.Fail("Ocurrió un error. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<List<MacrocycleSummaryDto>>> GetByTeam(Guid teamId)
        {
            try
            {
                var result = await _repository.GetByTeamAsync(teamId);
                return ResponseContract<List<MacrocycleSummaryDto>>.Ok(result, $"Se encontraron {result.Count} macrociclos");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<MacrocycleSummaryDto>>.Fail("Ocurrió un error. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> GetById(Guid macrocycleId)
        {
            try
            {
                var macrocycle = await _repository.GetByIdReadOnlyAsync(macrocycleId);
                if (macrocycle == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Macrociclo no encontrado");

                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(macrocycle), "Macrociclo encontrado");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Ocurrió un error. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> UpdateMacrocycle(UpdateMacrocycleDto dto)
        {
            try
            {
                var existing = await _repository.GetByIdAsync(dto.MacrocycleId);
                if (existing == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Macrociclo no encontrado");

                if (string.IsNullOrWhiteSpace(dto.Name))
                    return ResponseContract<MacrocycleResponseDto>.Fail("El nombre del macrociclo es requerido");

                if (dto.EndDate.Date <= dto.StartDate.Date)
                    return ResponseContract<MacrocycleResponseDto>.Fail("La fecha de fin debe ser posterior a la de inicio");

                var normalizedStart = NormalizeToMonday(dto.StartDate);

                var noOverlap = await _repository.ValidateNoOverlapAsync(dto.AthleteId, normalizedStart, dto.EndDate, dto.MacrocycleId);
                if (!noOverlap)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Ya existe un macrociclo que se solapa con las fechas indicadas");

                // No se pueden quitar semanas que ya tienen sesiones de entrenamiento.
                var weeksError = await ValidateRemovedWeeksAsync(existing, normalizedStart, dto.EndDate);
                if (weeksError != null)
                    return ResponseContract<MacrocycleResponseDto>.Fail(weeksError);

                var oldEvents = SnapshotEvents(existing);

                existing.AthleteId = dto.AthleteId;
                existing.AthleteName = dto.AthleteName.Trim();
                existing.Name = dto.Name.Trim();
                existing.StartDate = normalizedStart;
                existing.EndDate = dto.EndDate;
                existing.Notes = dto.Notes;
                existing.CoachId = dto.CoachId;
                existing.TeamId = dto.TeamId;
                existing.UpdatedAt = DateTime.Now;

                await _repository.UpdateAsync(existing);

                // Recalcular estructura (conserva sesiones y ajustes de cada semana)
                await RecalculateStructure(existing.MacrocycleId, oldEvents);

                var full = await _repository.GetByIdReadOnlyAsync(existing.MacrocycleId);
                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(full!), "Macrociclo actualizado correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al actualizar. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<bool>> DeleteMacrocycle(Guid macrocycleId)
        {
            try
            {
                var result = await _repository.DeleteAsync(macrocycleId);
                if (!result)
                    return ResponseContract<bool>.Fail("Macrociclo no encontrado");

                return ResponseContract<bool>.Ok(true, "Macrociclo eliminado correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<bool>.Fail("Error al eliminar. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> AddEvent(AddMacrocycleEventDto dto)
        {
            try
            {
                var macrocycle = await _repository.GetByIdAsync(dto.MacrocycleId);
                if (macrocycle == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Macrociclo no encontrado");

                var eventError = ValidateEvents(new[] { (dto.Name, dto.Type, dto.StartDate, dto.EndDate) }, macrocycle.StartDate, macrocycle.EndDate);
                if (eventError != null)
                    return ResponseContract<MacrocycleResponseDto>.Fail(eventError);

                var oldEvents = SnapshotEvents(macrocycle);

                var evt = new MacrocycleEvent
                {
                    MacrocycleEventId = Guid.NewGuid(),
                    MacrocycleId = dto.MacrocycleId,
                    Name = dto.Name.Trim(),
                    Type = dto.Type,
                    Level = dto.Level,
                    StartDate = dto.StartDate,
                    EndDate = dto.EndDate,
                    Location = string.IsNullOrWhiteSpace(dto.Location) ? BocciaCoaching.Services.Geo.GeoCatalog.DisplayOf(dto.PlaceCode) : dto.Location,
                    PlaceCode = BocciaCoaching.Services.Geo.GeoCatalog.CleanCode(dto.PlaceCode),
                    Notes = dto.Notes
                };

                await _repository.AddEventAsync(evt);
                await RecalculateStructure(dto.MacrocycleId, oldEvents);

                var full = await _repository.GetByIdReadOnlyAsync(dto.MacrocycleId);
                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(full!), "Evento agregado y estructura recalculada");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al agregar evento. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> UpdateEvent(UpdateMacrocycleEventDto dto)
        {
            try
            {
                var evt = await _repository.GetEventByIdAsync(dto.MacrocycleEventId);
                if (evt == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Evento no encontrado");

                var owner = await _repository.GetByIdAsync(evt.MacrocycleId);
                if (owner == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Macrociclo no encontrado");

                var eventError = ValidateEvents(new[] { (dto.Name, dto.Type, dto.StartDate, dto.EndDate) }, owner.StartDate, owner.EndDate);
                if (eventError != null)
                    return ResponseContract<MacrocycleResponseDto>.Fail(eventError);

                var oldEvents = SnapshotEvents(owner);

                evt.Name = dto.Name.Trim();
                evt.Type = dto.Type;
                evt.Level = dto.Level;
                evt.StartDate = dto.StartDate;
                evt.EndDate = dto.EndDate;
                evt.Location = string.IsNullOrWhiteSpace(dto.Location) ? BocciaCoaching.Services.Geo.GeoCatalog.DisplayOf(dto.PlaceCode) : dto.Location;
                evt.PlaceCode = BocciaCoaching.Services.Geo.GeoCatalog.CleanCode(dto.PlaceCode);
                evt.Notes = dto.Notes;

                await _repository.UpdateEventAsync(evt);
                await RecalculateStructure(evt.MacrocycleId, oldEvents);

                var full = await _repository.GetByIdReadOnlyAsync(evt.MacrocycleId);
                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(full!), "Evento actualizado y estructura recalculada");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al actualizar evento. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> DeleteEvent(Guid eventId)
        {
            try
            {
                var evt = await _repository.GetEventByIdAsync(eventId);
                if (evt == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Evento no encontrado");

                var macrocycleId = evt.MacrocycleId;
                var owner = await _repository.GetByIdAsync(macrocycleId);
                var oldEvents = owner == null ? null : SnapshotEvents(owner);

                await _repository.DeleteEventAsync(eventId);
                await RecalculateStructure(macrocycleId, oldEvents);

                var full = await _repository.GetByIdReadOnlyAsync(macrocycleId);
                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(full!), "Evento eliminado y estructura recalculada");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al eliminar evento. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<bool>> UpdateMicrocycle(UpdateMicrocycleDto dto)
        {
            try
            {
                var micro = await _repository.GetMicrocycleByIdAsync(dto.MicrocycleId);
                if (micro == null)
                    return ResponseContract<bool>.Fail("Microciclo no encontrado");

                if (dto.Type != null) micro.Type = dto.Type;
                if (dto.HasPeakPerformance.HasValue) micro.HasPeakPerformance = dto.HasPeakPerformance.Value;
                if (dto.TrainingDistribution != null)
                {
                    // Validar suma ≈ 1.0
                    var sum = dto.TrainingDistribution.FisicaGeneral + dto.TrainingDistribution.FisicaEspecial +
                              dto.TrainingDistribution.Tecnica + dto.TrainingDistribution.Tactica +
                              dto.TrainingDistribution.Teorica + dto.TrainingDistribution.Psicologica;
                    if (Math.Abs(sum - 1.0) > 0.01)
                        return ResponseContract<bool>.Fail("La suma de la distribución de entrenamiento debe ser 1.0 (±0.01)");

                    micro.TrainingDistribution = JsonSerializer.Serialize(dto.TrainingDistribution);
                }

                // Actualizar la relación con el tipo del catálogo
                if (dto.MicrocycleTypeId != null)
                {
                    micro.MicrocycleTypeId = dto.MicrocycleTypeId;
                }

                await _repository.UpdateMicrocycleAsync(micro);

                // Si se envían días personalizados, guardarlos
                if (dto.Days != null)
                {
                    var newDays = dto.Days.Select(d => new MicrocycleDay
                    {
                        MicrocycleDayId = Guid.NewGuid(),
                        MicrocycleId = micro.MicrocycleId,
                        DayOfWeek = d.DayOfWeek,
                        ThrowPercentage = d.ThrowPercentage,
                        IsCustom = true,
                        CreatedAt = DateTime.Now
                    }).ToList();

                    await _repository.SaveMicycleDaysAsync(micro.MicrocycleId, newDays);
                }

                return ResponseContract<bool>.Ok(true, "Microciclo actualizado correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<bool>.Fail("Error al actualizar microciclo. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<bool>> UpdateMicycleDays(UpdateMicycleDaysDto dto)
        {
            try
            {
                var micro = await _repository.GetMicrocycleByIdAsync(dto.MicrocycleId);
                if (micro == null)
                    return ResponseContract<bool>.Fail("Microciclo no encontrado");

                var newDays = dto.Days.Select(d => new MicrocycleDay
                {
                    MicrocycleDayId = Guid.NewGuid(),
                    MicrocycleId = micro.MicrocycleId,
                    DayOfWeek = d.DayOfWeek,
                    ThrowPercentage = d.ThrowPercentage,
                    IsCustom = true,
                    CreatedAt = DateTime.Now
                }).ToList();

                await _repository.SaveMicycleDaysAsync(micro.MicrocycleId, newDays);
                return ResponseContract<bool>.Ok(true, "Días del microciclo actualizados correctamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<bool>.Fail("Error al actualizar días del microciclo. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<List<MacrocycleSummaryDto>>> GetCoachMacrocycles(Guid coachId)
        {
            try
            {
                var result = await _repository.GetCoachMacrocyclesAsync(coachId);
                return ResponseContract<List<MacrocycleSummaryDto>>.Ok(result, $"Se encontraron {result.Count} macrociclos");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<MacrocycleSummaryDto>>.Fail("Ocurrió un error. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> DuplicateMacrocycle(Guid macrocycleId, DuplicateMacrocycleDto dto)
        {
            try
            {
                var source = await _repository.GetByIdAsync(macrocycleId);
                if (source == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Macrociclo origen no encontrado");

                var daysDiff = dto.NewStartDate.HasValue
                    ? (dto.NewStartDate.Value - source.StartDate).Days
                    : 0;

                var newStart = NormalizeToMonday(dto.NewStartDate ?? source.StartDate);
                var newEnd = source.EndDate.AddDays(daysDiff);

                var activeTarget = await _repository.GetActiveForAthleteAsync(dto.NewAthleteId);
                if (activeTarget is { } at)
                    return ResponseContract<MacrocycleResponseDto>.Fail(
                        $"{(string.IsNullOrWhiteSpace(dto.NewAthleteName) ? "El atleta" : dto.NewAthleteName.Trim())} ya tiene un macro activo («{at.Name}», lo edita {at.CoachName}). Solo puede tener uno activo.");

                var noOverlap = await _repository.ValidateNoOverlapAsync(dto.NewAthleteId, newStart, newEnd);
                if (!noOverlap)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Ya existe un macrociclo que se solapa con las fechas para este atleta");

                var createDto = new CreateMacrocycleDto
                {
                    AthleteId = dto.NewAthleteId,
                    AthleteName = dto.NewAthleteName,
                    Name = $"{source.Name} (copia)",
                    StartDate = newStart,
                    EndDate = newEnd,
                    Notes = source.Notes,
                    CoachId = source.CoachId,
                    TeamId = source.TeamId,
                    PlanningModel = ModelOf(source),
                    Events = source.Events.Select(e => new CreateMacrocycleEventDto
                    {
                        Name = e.Name,
                        Type = e.Type,
                        Level = e.Level,
                        StartDate = e.StartDate.AddDays(daysDiff),
                        EndDate = e.EndDate.AddDays(daysDiff),
                        Location = e.Location,
                        PlaceCode = e.PlaceCode,
                        Notes = e.Notes
                    }).ToList()
                };

                return await CreateMacrocycle(createDto);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al duplicar. Intenta nuevamente.");
            }
        }

        // ===================== CALCULATION LOGIC =====================

        /// <summary>
        /// Recalcula períodos, mesociclos y microciclos tras cambiar fechas o eventos.
        /// <para>
        /// Los microciclos que siguen dentro del rango se ACTUALIZAN en lugar de borrarse, para no
        /// perder las sesiones de entrenamiento (se eliminarían en cascada), los días personalizados
        /// ni los ajustes manuales del entrenador. El tipo, la carga, la distribución y los días solo
        /// se recalculan si el entrenador no cambió el tipo a mano (se compara con el tipo que
        /// resultaba de los eventos anteriores, <paramref name="previousEvents"/>).
        /// </para>
        /// </summary>
        private async Task RecalculateStructure(Guid macrocycleId, List<MacrocycleEvent>? previousEvents = null, string? forceModel = null)
        {
            var macrocycle = await _repository.GetByIdAsync(macrocycleId);
            if (macrocycle == null) return;

            var previousModel = ModelOf(macrocycle);
            var model = forceModel ?? previousModel;
            var typeMap = await LoadTypesMapAsync();
            var events = macrocycle.Events.ToList();
            var fresh = BuildMicrocycles(macrocycleId, macrocycle.StartDate, macrocycle.EndDate, events, typeMap, model: model);

            // Tipo automático que tenía cada semana antes del cambio (para detectar cambios a mano).
            var previousTypes = previousEvents == null
                ? null
                : AutoTypes(macrocycle.StartDate, macrocycle.EndDate, previousEvents, previousModel);

            var existingByWeek = macrocycle.Microcycles
                .GroupBy(m => m.StartDate.Date)
                .ToDictionary(g => g.Key, g => g.OrderBy(m => m.Number).ToList());

            var result = new List<Microcycle>();
            var added = new List<Microcycle>();
            var retyped = new List<Microcycle>();
            var matched = new HashSet<Guid>();

            foreach (var f in fresh)
            {
                if (!existingByWeek.TryGetValue(f.StartDate.Date, out var candidates) || candidates.Count == 0)
                {
                    added.Add(f);
                    result.Add(f);
                    continue;
                }

                var e = candidates[0];
                candidates.RemoveAt(0);
                matched.Add(e.MicrocycleId);

                string? previousType = null;
                previousTypes?.TryGetValue(e.StartDate.Date, out previousType);
                var typeIsManual = previousType != null && !string.Equals(e.Type, previousType, StringComparison.OrdinalIgnoreCase);
                var previousPeak = previousEvents?.Any(ev => ev.Type == "competencia" && ev.StartDate <= e.EndDate && ev.EndDate >= e.StartDate);
                var peakIsManual = previousPeak.HasValue && e.HasPeakPerformance != previousPeak.Value;

                e.Number = f.Number;
                e.WeekNumber = f.WeekNumber;
                e.EndDate = f.EndDate;
                if (!peakIsManual) e.HasPeakPerformance = f.HasPeakPerformance;

                if (!typeIsManual && !string.Equals(e.Type, f.Type, StringComparison.OrdinalIgnoreCase))
                {
                    e.Type = f.Type;
                    e.MicrocycleTypeId = f.MicrocycleTypeId;
                    e.LoadPercentage = f.LoadPercentage;
                    e.TrainingDistribution = f.TrainingDistribution;
                    retyped.Add(e);

                    // Días: se reemplazan por los del nuevo tipo salvo que el entrenador los haya personalizado.
                    if (!e.Days.Any(d => d.IsCustom))
                    {
                        e.Days.Clear();
                        foreach (var day in f.Days)
                        {
                            day.MicrocycleId = e.MicrocycleId;
                            e.Days.Add(day);
                        }
                    }
                }

                result.Add(e);
            }

            var removed = macrocycle.Microcycles.Where(m => !matched.Contains(m.MicrocycleId)).ToList();

            var (periods, mesocycles) = BuildStructure(macrocycleId, macrocycle.StartDate, macrocycle.EndDate, events, result, model);

            // Conservar lo que el entrenador editó a mano en etapas y mesociclos con las mismas fechas
            // (solo si no cambió el modelo de planificación).
            if (model == previousModel)
            foreach (var p in periods)
            {
                var old = macrocycle.Periods.FirstOrDefault(o => o.StartDate.Date == p.StartDate.Date && o.EndDate.Date == p.EndDate.Date);
                if (old == null) continue;
                p.Name = old.Name;
                p.Type = old.Type;
                p.StageCode = old.StageCode;
            }
            if (model == previousModel)
            foreach (var m in mesocycles)
            {
                var old = macrocycle.Mesocycles.FirstOrDefault(o => o.StartDate.Date == m.StartDate.Date && o.EndDate.Date == m.EndDate.Date);
                if (old == null) continue;
                m.Name = old.Name;
                m.Type = old.Type;
                m.Objective = old.Objective;
            }

            AssignPeriodAndMesocycle(result, periods, mesocycles);

            // Semanas nuevas o cuyo tipo cambió solas: toman la distribución de su tipo de mesociclo.
            ApplyMesocycleDistributions(added.Concat(retyped), mesocycles,
                await _mesoDistributions.GetCustomMapAsync(macrocycle.CoachId));

            await _repository.DeletePeriodsAsync(macrocycleId);
            await _repository.DeleteMesocyclesAsync(macrocycleId);
            await _repository.RemoveMicrocyclesAsync(removed);
            await _repository.AddPeriodsAsync(periods);
            await _repository.AddMesocyclesAsync(mesocycles);
            await _repository.AddMicrocyclesAsync(added);
            await _repository.SaveChangesAsync();
        }

        /// <summary>
        /// ES: Sincroniza los eventos que vienen del macrociclo general del equipo: agrega los nuevos,
        /// actualiza los que cambiaron y quita los que ya no aplican al atleta. Los eventos propios del
        /// atleta (sin TeamEventId) no se tocan. Recalcula la estructura una sola vez.
        /// </summary>
        public async Task<ResponseContract<(int Added, int Updated, int Removed, List<string> Skipped)>> SyncTeamEventsAsync(
            Guid macrocycleId, IReadOnlyList<MacrocycleEvent> teamEvents)
        {
            try
            {
                var macrocycle = await _repository.GetByIdAsync(macrocycleId);
                if (macrocycle == null)
                    return ResponseContract<(int, int, int, List<string>)>.NotFound("Macrociclo no encontrado");

                var oldEvents = SnapshotEvents(macrocycle);
                var skipped = new List<string>();
                int added = 0, updated = 0, removed = 0;

                var wanted = new Dictionary<Guid, MacrocycleEvent>();
                foreach (var e in teamEvents)
                {
                    if (e.TeamEventId is not { } teamId) continue;
                    var error = ValidateEvents(new[] { (e.Name, e.Type, e.StartDate, e.EndDate) }, macrocycle.StartDate, macrocycle.EndDate);
                    if (error != null) { skipped.Add(error); continue; }
                    wanted[teamId] = e;
                }

                var linked = macrocycle.Events.Where(e => e.TeamEventId != null).ToList();
                foreach (var existing in linked)
                {
                    if (!wanted.TryGetValue(existing.TeamEventId!.Value, out var src))
                    {
                        await _repository.DeleteEventAsync(existing.MacrocycleEventId);
                        removed++;
                        continue;
                    }
                    wanted.Remove(existing.TeamEventId.Value);
                    if (existing.Name == src.Name.Trim() && existing.Type == src.Type && existing.Level == src.Level
                        && existing.StartDate == src.StartDate && existing.EndDate == src.EndDate
                        && existing.Location == src.Location && existing.PlaceCode == src.PlaceCode && existing.Notes == src.Notes)
                        continue;
                    existing.Name = src.Name.Trim();
                    existing.Type = src.Type;
                    existing.Level = src.Level;
                    existing.StartDate = src.StartDate;
                    existing.EndDate = src.EndDate;
                    existing.Location = src.Location;
                    existing.PlaceCode = src.PlaceCode;
                    existing.Notes = src.Notes;
                    await _repository.UpdateEventAsync(existing);
                    updated++;
                }

                foreach (var src in wanted.Values)
                {
                    await _repository.AddEventAsync(new MacrocycleEvent
                    {
                        MacrocycleEventId = Guid.NewGuid(),
                        MacrocycleId = macrocycleId,
                        Name = src.Name.Trim(),
                        Type = src.Type,
                        Level = src.Level,
                        StartDate = src.StartDate,
                        EndDate = src.EndDate,
                        Location = src.Location,
                        PlaceCode = src.PlaceCode,
                        Notes = src.Notes,
                        TeamEventId = src.TeamEventId,
                    });
                    added++;
                }

                if (added + updated + removed > 0)
                    await RecalculateStructure(macrocycleId, oldEvents);

                return ResponseContract<(int, int, int, List<string>)>.Ok((added, updated, removed, skipped), "Eventos sincronizados");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<(int, int, int, List<string>)>.Fail("Error al sincronizar los eventos. Intenta nuevamente.");
            }
        }

        /// <summary>Copia de los eventos actuales (para saber qué tipo tenía cada semana antes del cambio).</summary>
        private static List<MacrocycleEvent> SnapshotEvents(Macrocycle macrocycle) =>
            macrocycle.Events.Select(e => new MacrocycleEvent
            {
                MacrocycleEventId = e.MacrocycleEventId,
                MacrocycleId = e.MacrocycleId,
                Name = e.Name,
                Type = e.Type,
                Level = e.Level,
                StartDate = e.StartDate,
                EndDate = e.EndDate
            }).ToList();

        /// <summary>
        /// Si el nuevo rango deja por fuera semanas que ya tienen sesiones de entrenamiento,
        /// devuelve el mensaje de error (esas sesiones se borrarían).
        /// </summary>
        private async Task<string?> ValidateRemovedWeeksAsync(Macrocycle macrocycle, DateTime newStart, DateTime newEnd)
        {
            var withSessions = await _repository.GetMicrocycleIdsWithSessionsAsync(macrocycle.MacrocycleId);
            if (withSessions.Count == 0) return null;

            var outside = macrocycle.Microcycles
                .Where(m => withSessions.Contains(m.MicrocycleId) && (m.StartDate.Date < newStart.Date || m.StartDate.Date >= newEnd.Date))
                .OrderBy(m => m.Number)
                .ToList();
            if (outside.Count == 0) return null;

            var weeks = string.Join(", ", outside.Select(m => $"{m.Number} ({m.StartDate:dd/MM})"));
            return $"Las nuevas fechas dejan por fuera semanas con sesiones de entrenamiento: {weeks}. " +
                   "Elimina o mueve esas sesiones antes de acortar el macrociclo.";
        }

        private static readonly HashSet<string> EventTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "competencia", "concentracion", "evaluacion", "descanso", "campus", "controlTecnico", "intercambio", "otro"
        };

        /// <summary>Valida nombre, tipo y fechas de los eventos frente al rango del macrociclo.</summary>
        private static string? ValidateEvents(IEnumerable<(string Name, string Type, DateTime Start, DateTime End)> events, DateTime macroStart, DateTime macroEnd)
        {
            foreach (var (name, type, start, end) in events)
            {
                var label = string.IsNullOrWhiteSpace(name) ? "El evento" : $"El evento \"{name.Trim()}\"";
                if (string.IsNullOrWhiteSpace(name))
                    return "Todos los eventos deben tener un nombre";
                if (!EventTypes.Contains(type ?? string.Empty))
                    return $"{label} tiene un tipo no válido";
                if (end.Date < start.Date)
                    return $"{label} termina antes de empezar";
                if (end.Date < macroStart.Date || start.Date > macroEnd.Date)
                    return $"{label} está fuera de las fechas del macrociclo ({macroStart:dd/MM/yyyy} – {macroEnd:dd/MM/yyyy})";
            }
            return null;
        }

        /// <summary>Asigna a cada microciclo el nombre del período y del mesociclo que lo contienen.</summary>
        private static void AssignPeriodAndMesocycle(List<Microcycle> microcycles, List<MacrocyclePeriod> periods, List<Mesocycle> mesocycles)
        {
            foreach (var micro in microcycles)
            {
                var day = micro.StartDate.Date;
                micro.PeriodName = periods.FirstOrDefault(p => day >= p.StartDate.Date && day <= p.EndDate.Date)?.Name
                                   ?? periods.LastOrDefault(p => p.StartDate.Date <= micro.EndDate.Date)?.Name;
                micro.MesocycleName = mesocycles.FirstOrDefault(m => day >= m.StartDate.Date && day <= m.EndDate.Date)?.Name;
            }
        }

        private static DateTime NormalizeToMonday(DateTime date)
        {
            var daysToMonday = ((int)date.DayOfWeek - 1 + 7) % 7;
            return date.AddDays(-daysToMonday).Date;
        }

        private static List<Microcycle> BuildMicrocycles(
            Guid macrocycleId,
            DateTime start,
            DateTime end,
            List<MacrocycleEvent> events,
            Dictionary<string, (Guid TypeId, List<MicrocycleTypeDayDefault> Days)>? typeMap = null,
            Dictionary<string, TrainingDistributionDto>? coachDistributions = null,
            string model = BlockPeriodization.ClassicModel)
        {
            var microcycles = new List<Microcycle>();
            var normalizedStart = NormalizeToMonday(start);
            var autoTypes = AutoTypes(normalizedStart, end, events, model);
            var current = normalizedStart;
            int number = 1;

            while (current < end)
            {
                var weekEnd = current.AddDays(6); // Sunday
                if (weekEnd > end) weekEnd = end;

                var type = autoTypes.TryGetValue(current.Date, out var auto) ? auto : DetermineMicrocycleType(current, weekEnd, events);
                var hasPeak = events.Any(e => e.Type == "competencia" && e.StartDate <= weekEnd && e.EndDate >= current);
                var distribution = GetDistributionForCoach(type, coachDistributions);
                var loadPercentage = GetDefaultLoadPercentage(type);

                var calendar = System.Globalization.CultureInfo.InvariantCulture.Calendar;
                var weekNumber = calendar.GetWeekOfYear(current, System.Globalization.CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);

                var micro = new Microcycle
                {
                    MacrocycleId = macrocycleId,
                    Number = number,
                    WeekNumber = weekNumber,
                    StartDate = current,
                    EndDate = weekEnd,
                    Type = type,
                    HasPeakPerformance = hasPeak,
                    LoadPercentage = loadPercentage,
                    TrainingDistribution = JsonSerializer.Serialize(distribution)
                };

                // Relacionar con el tipo del catálogo y poblar días
                PopulateMicrocycleTypeAndDays(micro, typeMap);

                microcycles.Add(micro);

                current = current.AddDays(7);
                number++;
            }

            return microcycles;
        }

        // ===================== MODELO DE PLANIFICACIÓN =====================

        private static string NormalizeModel(string? model) =>
            string.Equals(model?.Trim(), BlockPeriodization.ClassicModel, StringComparison.OrdinalIgnoreCase)
                ? BlockPeriodization.ClassicModel
                : BlockPeriodization.Model;

        /// <summary>Un macrociclo es "por bloques" si sus mesociclos son de acumulación/transformación/realización.</summary>
        private static string ModelOf(Macrocycle macrocycle) =>
            macrocycle.Mesocycles.Any(m => BlockPeriodization.BlockTypes.Contains(m.Type))
                ? BlockPeriodization.Model
                : BlockPeriodization.ClassicModel;

        private static List<BlockPeriodization.Week> Weeks(DateTime start, DateTime end)
        {
            var weeks = new List<BlockPeriodization.Week>();
            for (var current = NormalizeToMonday(start); current < end; current = current.AddDays(7))
            {
                var weekEnd = current.AddDays(6);
                weeks.Add(new BlockPeriodization.Week(current, weekEnd > end ? end : weekEnd));
            }
            return weeks;
        }

        private static IEnumerable<(string Name, string Type, DateTime Start, DateTime End)> EventTuples(IEnumerable<MacrocycleEvent> events) =>
            events.Select(e => (e.Name, e.Type, e.StartDate, e.EndDate));

        /// <summary>Tipo automático de cada semana (clave: lunes de la semana) según el modelo.</summary>
        private static Dictionary<DateTime, string> AutoTypes(DateTime start, DateTime end, List<MacrocycleEvent> events, string model)
        {
            var weeks = Weeks(start, end);
            var result = new Dictionary<DateTime, string>();
            if (model != BlockPeriodization.Model)
            {
                foreach (var w in weeks) result[w.Start.Date] = DetermineMicrocycleType(w.Start, w.End, events);
                return result;
            }
            var plan = BlockPeriodization.Build(weeks, EventTuples(events));
            for (var i = 0; i < weeks.Count; i++)
                result[weeks[i].Start.Date] = EventOverrideType(weeks[i].Start, weeks[i].End, events) ?? plan.Weeks[i].MicroType;
            return result;
        }

        /// <summary>Tipo que impone un evento en la semana (competencia, evaluación, descanso...), o null.</summary>
        private static string? EventOverrideType(DateTime weekStart, DateTime weekEnd, List<MacrocycleEvent> events)
        {
            var weekEvents = events.Where(e => e.StartDate.Date <= weekEnd.Date && e.EndDate.Date >= weekStart.Date).ToList();
            if (weekEvents.Any(e => e.Type == "competencia")) return "competitivo";
            if (weekEvents.Any(e => e.Type == "evaluacion")) return "evaluacion";
            if (weekEvents.Any(e => e.Type == "descanso")) return "recuperacion";
            if (weekEvents.Any(e => e.Type == "campus")) return "choque";
            if (weekEvents.Any(e => e.Type == "concentracion")) return "activacion";
            return null;
        }

        /// <summary>Etapas y mesociclos según el modelo de planificación.</summary>
        private static (List<MacrocyclePeriod> Periods, List<Mesocycle> Mesocycles) BuildStructure(
            Guid macrocycleId, DateTime start, DateTime end, List<MacrocycleEvent> events, List<Microcycle> microcycles, string model)
        {
            if (model != BlockPeriodization.Model)
            {
                var classicPeriods = BuildPeriods(macrocycleId, start, end, events, microcycles);
                return (classicPeriods, BuildMesocycles(macrocycleId, microcycles, classicPeriods));
            }

            var ordered = microcycles.OrderBy(m => m.StartDate).ToList();
            var periods = new List<MacrocyclePeriod>();
            var mesocycles = new List<Mesocycle>();
            if (ordered.Count == 0) return (periods, mesocycles);

            var plan = BlockPeriodization.Build(
                ordered.Select(m => new BlockPeriodization.Week(m.StartDate, m.EndDate)).ToList(), EventTuples(events));

            var stageIndex = 0;
            foreach (var stage in plan.Stages)
            {
                var first = ordered[stage.FirstWeek];
                var last = ordered[stage.LastWeek];
                string name, type, code;
                if (stage.IsRecovery)
                {
                    name = stage.Name;
                    type = "transicion";
                    code = "TR";
                }
                else
                {
                    stageIndex++;
                    name = stage.Name == "Etapa de control"
                        ? $"Etapa {stageIndex} · Control"
                        : $"Etapa {stageIndex} · {stage.Name}";
                    type = "etapa";
                    code = $"B{stageIndex}";
                }
                periods.Add(new MacrocyclePeriod
                {
                    MacrocycleId = macrocycleId,
                    Name = name,
                    Type = type,
                    StageCode = code,
                    StartDate = first.StartDate,
                    EndDate = last.EndDate,
                    Weeks = stage.LastWeek - stage.FirstWeek + 1
                });
            }

            // Mesociclos de 4 semanas; el tipo es el bloque que predomina en esas semanas.
            foreach (var (number, first, last, weekIdx) in FourWeekBlocks(ordered.Count))
            {
                var type = Predominant(weekIdx.Select(w => plan.Weeks[w].Block));
                mesocycles.Add(new Mesocycle
                {
                    MacrocycleId = macrocycleId,
                    Number = number,
                    Name = $"Meso {number} – {BlockPeriodization.BlockLabel(type)}",
                    Type = type,
                    StartDate = ordered[first].StartDate,
                    EndDate = ordered[last].EndDate,
                    Weeks = last - first + 1,
                    Objective = BlockPeriodization.Objective(type)
                });
            }
            return (periods, mesocycles);
        }

        /// <summary>Semanas por mesociclo: siempre bloques de 4 (el último puede ser menor).</summary>
        public const int WeeksPerMesocycle = 4;

        /// <summary>
        /// ES: Parte las semanas del macrociclo en mesociclos consecutivos de 4 semanas.
        /// Devuelve (número, primera semana, última semana, índices de semanas).
        /// </summary>
        private static IEnumerable<(int Number, int First, int Last, List<int> Weeks)> FourWeekBlocks(int weekCount)
        {
            var number = 1;
            for (var i = 0; i < weekCount; i += WeeksPerMesocycle)
            {
                var last = Math.Min(i + WeeksPerMesocycle, weekCount) - 1;
                yield return (number++, i, last, Enumerable.Range(i, last - i + 1).ToList());
            }
        }

        /// <summary>ES: El valor que más se repite (si empatan, el primero que aparece).</summary>
        private static string Predominant(IEnumerable<string> values)
        {
            var list = values.ToList();
            return list
                .GroupBy(v => v)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => list.IndexOf(g.Key))
                .First().Key;
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> ChangePlanningModel(ChangePlanningModelDto dto)
        {
            try
            {
                var macrocycle = await _repository.GetByIdAsync(dto.MacrocycleId);
                if (macrocycle == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Macrociclo no encontrado");

                var model = NormalizeModel(dto.PlanningModel);
                var oldEvents = SnapshotEvents(macrocycle);
                await RecalculateStructure(dto.MacrocycleId, oldEvents, model);

                var full = await _repository.GetByIdReadOnlyAsync(dto.MacrocycleId);
                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(full!),
                    model == BlockPeriodization.Model
                        ? "Macrociclo replanificado por bloques (acumulación, transformación y realización)"
                        : "Macrociclo replanificado con el modelo clásico");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al cambiar el modelo. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<List<MacrocycleOverviewDto>>> GetTeamOverview(Guid teamId)
        {
            try
            {
                return ResponseContract<List<MacrocycleOverviewDto>>.Ok(await _repository.GetTeamOverviewAsync(teamId));
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<MacrocycleOverviewDto>>.Fail("Ocurrió un error. Intenta nuevamente.");
            }
        }

        private static string DetermineMicrocycleType(DateTime weekStart, DateTime weekEnd, List<MacrocycleEvent> events)
        {
            var weekEvents = events.Where(e => e.StartDate <= weekEnd && e.EndDate >= weekStart).ToList();

            if (weekEvents.Any(e => e.Type == "competencia")) return "competitivo";
            if (weekEvents.Any(e => e.Type == "evaluacion")) return "evaluacion";
            if (weekEvents.Any(e => e.Type == "descanso")) return "recuperacion";
            if (weekEvents.Any(e => e.Type == "campus")) return "choque";
            if (weekEvents.Any(e => e.Type == "concentracion")) return "activacion";

            // Check if it's 1-2 weeks before a competition
            var nextCompetition = events
                .Where(e => e.Type == "competencia" && e.StartDate > weekEnd)
                .OrderBy(e => e.StartDate)
                .FirstOrDefault();

            if (nextCompetition != null)
            {
                var daysToComp = (nextCompetition.StartDate - weekStart).Days;
                if (daysToComp <= 14 && daysToComp > 7) return "activacion";
                if (daysToComp <= 7) return "activacion";
            }

            return "ordinario";
        }

        private static List<MacrocyclePeriod> BuildPeriods(Guid macrocycleId, DateTime start, DateTime end, List<MacrocycleEvent> events, List<Microcycle> microcycles)
        {
            var periods = new List<MacrocyclePeriod>();
            var competitions = events.Where(e => e.Type == "competencia").OrderBy(e => e.StartDate).ToList();

            if (!competitions.Any())
            {
                // No competitions: everything is preparatory general
                var weeks = (int)Math.Ceiling((end - start).TotalDays / 7.0);
                periods.Add(new MacrocyclePeriod
                {
                    MacrocycleId = macrocycleId,
                    Name = "Preparatorio General",
                    Type = "preparatorioGeneral",
                    StartDate = start,
                    EndDate = end,
                    Weeks = weeks
                });
                return periods;
            }

            var firstComp = competitions.First();
            var lastComp = competitions.Last();
            var twoWeeksBefore = firstComp.StartDate.AddDays(-14);

            // Preparatorio General: start → 2 weeks before first competition
            if (twoWeeksBefore > start)
            {
                var weeks = (int)Math.Ceiling((twoWeeksBefore - start).TotalDays / 7.0);
                periods.Add(new MacrocyclePeriod
                {
                    MacrocycleId = macrocycleId,
                    Name = "Preparatorio General",
                    Type = "preparatorioGeneral",
                    StartDate = start,
                    EndDate = twoWeeksBefore.AddDays(-1),
                    Weeks = Math.Max(1, weeks)
                });
            }

            // Preparatorio Especial: 2 weeks before first competition
            if (twoWeeksBefore > start)
            {
                periods.Add(new MacrocyclePeriod
                {
                    MacrocycleId = macrocycleId,
                    Name = "Preparatorio Especial",
                    Type = "precompetitivo",
                    StartDate = twoWeeksBefore,
                    EndDate = firstComp.StartDate.AddDays(-1),
                    Weeks = 2
                });
            }

            // Competitivo: first competition start → last competition end
            var compWeeks = (int)Math.Ceiling((lastComp.EndDate - firstComp.StartDate).TotalDays / 7.0);
            periods.Add(new MacrocyclePeriod
            {
                MacrocycleId = macrocycleId,
                Name = "Competitivo",
                Type = "competitivo",
                StartDate = firstComp.StartDate,
                EndDate = lastComp.EndDate,
                Weeks = Math.Max(1, compWeeks)
            });

            // Transición: after last competition → end
            if (lastComp.EndDate < end)
            {
                var transStart = lastComp.EndDate.AddDays(1);
                var weeks = (int)Math.Ceiling((end - transStart).TotalDays / 7.0);
                periods.Add(new MacrocyclePeriod
                {
                    MacrocycleId = macrocycleId,
                    Name = "Transición",
                    Type = "transicion",
                    StartDate = transStart,
                    EndDate = end,
                    Weeks = Math.Max(1, weeks)
                });
            }

            return periods;
        }

        private static List<Mesocycle> BuildMesocycles(Guid macrocycleId, List<Microcycle> microcycles, List<MacrocyclePeriod> periods)
        {
            var mesocycles = new List<Mesocycle>();
            if (!microcycles.Any()) return mesocycles;

            var ordered = microcycles.OrderBy(m => m.StartDate).ToList();

            // Etapa de cada semana (la que contiene su lunes).
            var periodOfWeek = ordered
                .Select(m => periods.FirstOrDefault(p => m.StartDate.Date >= p.StartDate.Date && m.StartDate.Date <= p.EndDate.Date)?.Type
                             ?? periods.LastOrDefault()?.Type ?? "preparatorioGeneral")
                .ToList();

            // Mesociclos de 4 semanas; el tipo sale de la etapa que predomina en esas semanas.
            var seenPeriods = new HashSet<string>();
            foreach (var (number, first, last, weekIdx) in FourWeekBlocks(ordered.Count))
            {
                var periodType = Predominant(weekIdx.Select(w => periodOfWeek[w]));
                var mesoType = GetMesocycleType(periodType, number, seenPeriods.Add(periodType));
                mesocycles.Add(new Mesocycle
                {
                    MacrocycleId = macrocycleId,
                    Number = number,
                    Name = $"Meso {number} – {BocciaCoaching.Services.Planning.PlanningNames.MesoName(mesoType, CapitalizeFirst(mesoType))}",
                    Type = mesoType,
                    StartDate = ordered[first].StartDate,
                    EndDate = ordered[last].EndDate,
                    Weeks = last - first + 1,
                    Objective = GetMesocycleObjective(mesoType)
                });
            }

            return mesocycles;
        }

        private static string GetMesocycleType(string periodType, int mesoNumber, bool isFirst)
        {
            return periodType switch
            {
                "preparatorioGeneral" => isFirst ? "introductorio" : "desarrollador",
                "preparatorioEspecial" or "precompetitivo" => "precompetitivo",
                "competitivo" => "competitivo",
                "transicion" => "recuperacion",
                _ => "desarrollador"
            };
        }

        private static string? GetMesocycleObjective(string mesoType)
        {
            return mesoType switch
            {
                "introductorio" => "Adaptación y acondicionamiento base",
                "desarrollador" => "Desarrollo de capacidades físicas y técnicas",
                "precompetitivo" => "Preparación específica para competencia",
                "competitivo" => "Rendimiento máximo en competencia",
                "recuperacion" => "Recuperación y regeneración",
                "estabilizador" => "Estabilización y consolidación de logros",
                _ => BlockPeriodization.Objective(mesoType)
            };
        }

        private static TrainingDistributionDto GetDefaultDistribution(string microcycleType)
        {
            return microcycleType switch
            {
                // Mismos valores que la app (formato "Macro 2026" de referencia).
                "ordinario" => new TrainingDistributionDto { FisicaGeneral = 0.15, FisicaEspecial = 0.15, Tecnica = 0.20, Tactica = 0.20, Teorica = 0.20, Psicologica = 0.10 },
                "choque" => new TrainingDistributionDto { FisicaGeneral = 0.25, FisicaEspecial = 0.20, Tecnica = 0.25, Tactica = 0.10, Teorica = 0.10, Psicologica = 0.10 },
                "activacion" => new TrainingDistributionDto { FisicaGeneral = 0.10, FisicaEspecial = 0.10, Tecnica = 0.15, Tactica = 0.25, Teorica = 0.25, Psicologica = 0.15 },
                "estabilizacion" => new TrainingDistributionDto { FisicaGeneral = 0.15, FisicaEspecial = 0.15, Tecnica = 0.25, Tactica = 0.20, Teorica = 0.15, Psicologica = 0.10 },
                "intensidad" => new TrainingDistributionDto { FisicaGeneral = 0.10, FisicaEspecial = 0.20, Tecnica = 0.20, Tactica = 0.25, Teorica = 0.10, Psicologica = 0.15 },
                "competitivo" => new TrainingDistributionDto { FisicaGeneral = 0.05, FisicaEspecial = 0.05, Tecnica = 0.10, Tactica = 0.30, Teorica = 0.25, Psicologica = 0.25 },
                "recuperacion" => new TrainingDistributionDto { FisicaGeneral = 0.05, FisicaEspecial = 0.05, Tecnica = 0.10, Tactica = 0.15, Teorica = 0.60, Psicologica = 0.05 },
                "transitorio" => new TrainingDistributionDto { FisicaGeneral = 0.25, FisicaEspecial = 0.15, Tecnica = 0.30, Tactica = 0.15, Teorica = 0.10, Psicologica = 0.05 },
                "descarga" => new TrainingDistributionDto { FisicaGeneral = 0.25, FisicaEspecial = 0.10, Tecnica = 0.15, Tactica = 0.10, Teorica = 0.20, Psicologica = 0.20 },
                "evaluacion" => new TrainingDistributionDto { FisicaGeneral = 0.10, FisicaEspecial = 0.10, Tecnica = 0.25, Tactica = 0.25, Teorica = 0.15, Psicologica = 0.15 },
                _ => new TrainingDistributionDto { FisicaGeneral = 0.15, FisicaEspecial = 0.15, Tecnica = 0.20, Tactica = 0.20, Teorica = 0.20, Psicologica = 0.10 }
            };
        }

        private static string CapitalizeFirst(string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s[1..];

        /// <summary>
        /// Calcula la carga semanal por defecto (0.0 a 1.0) según el tipo de microciclo:
        /// ordinario=50%, choque=80%, estabilizacion=55%, intensidad=75%, activacion=65%, competitivo=100%, recuperacion=30%
        /// </summary>
        private static double GetDefaultLoadPercentage(string microcycleType)
        {
            return microcycleType switch
            {
                "ordinario"    => 0.50,
                "choque"       => 0.80,
                "activacion"   => 0.65,
                "estabilizacion" => 0.55,
                "intensidad"   => 0.75,
                "competitivo"  => 1.0,
                "recuperacion" => 0.30,
                "descarga"     => 0.40,
                _              => 0.50
            };
        }

        /// <summary>
        /// Obtiene la distribución de entrenamiento para el coach. Si el coach tiene una
        /// distribución personalizada para ese tipo de microciclo (via CoachMicrocycleTypeDistribution),
        /// la usa. Si no, usa los valores por defecto del sistema.
        /// </summary>
        private static TrainingDistributionDto GetDistributionForCoach(
            string microcycleType,
            Dictionary<string, TrainingDistributionDto>? coachDistributions)
        {
            if (coachDistributions != null)
            {
                var key = microcycleType.Trim().ToLowerInvariant();
                if (coachDistributions.TryGetValue(key, out var coachDist))
                    return coachDist;
            }
            return GetDefaultDistribution(microcycleType);
        }

        // ===================== HELPERS DE TIPOS DE MICROCICLO =====================

        /// <summary>
        /// Carga las distribuciones personalizadas del coach y las indexa por nombre de tipo
        /// de microciclo (en minúsculas) para búsqueda rápida.
        /// </summary>
        private async Task<Dictionary<string, TrainingDistributionDto>> LoadCoachDistributionsAsync(Guid coachId)
        {
            var distributions = await _microcycleTypeRepository.GetAllCoachDistributionsAsync(coachId);
            var result = new Dictionary<string, TrainingDistributionDto>();

            foreach (var dist in distributions)
            {
                if (dist.MicrocycleType == null) continue;
                var key = dist.MicrocycleType.Name.Trim().ToLowerInvariant();
                result[key] = new TrainingDistributionDto
                {
                    FisicaGeneral = dist.FisicaGeneral,
                    FisicaEspecial = dist.FisicaEspecial,
                    Tecnica = dist.Tecnica,
                    Tactica = dist.Tactica,
                    Teorica = dist.Teorica,
                    Psicologica = dist.Psicologica
                };
            }

            return result;
        }

        /// <summary>
        /// Carga el catálogo de tipos de microciclo y construye un diccionario
        /// indexado por nombre (en minúsculas) para búsqueda rápida.
        /// </summary>
        private async Task<Dictionary<string, (Guid TypeId, List<MicrocycleTypeDayDefault> Days)>> LoadTypesMapAsync()
        {
            var types = await _microcycleTypeRepository.GetAllAsync();
            var map = new Dictionary<string, (Guid TypeId, List<MicrocycleTypeDayDefault> Days)>();
            // Clave sin tildes: el catálogo dice "Activación" y los microciclos "activacion".
            foreach (var t in types)
                map.TryAdd(NormalizeKey(t.Name),
                    // Solo los días por defecto globales (CoachId == null) para poblar nuevos microciclos
                    (t.MicrocycleTypeId, t.DayConfigs.Where(d => d.CoachId == null).ToList()));
            return map;
        }

        /// <summary>
        /// Asigna <c>MicrocycleTypeId</c> y puebla <c>Days</c> de un microciclo
        /// a partir del catálogo de tipos.
        /// </summary>
        private static void PopulateMicrocycleTypeAndDays(
            Microcycle micro,
            Dictionary<string, (Guid TypeId, List<MicrocycleTypeDayDefault> Days)>? typeMap)
        {
            if (typeMap == null) return;

            var key = NormalizeKey(micro.Type);
            if (!typeMap.TryGetValue(key, out var typeInfo)) return;

            micro.MicrocycleTypeId = typeInfo.TypeId;

            foreach (var defaultDay in typeInfo.Days)
            {
                micro.Days.Add(new MicrocycleDay
                {
                    MicrocycleDayId = Guid.NewGuid(),
                    DayOfWeek = defaultDay.DayOfWeek,
                    ThrowPercentage = defaultDay.ThrowPercentage,
                    IsCustom = false,
                    CreatedAt = DateTime.Now
                });
            }
        }

        /// <summary>Minúsculas, sin tildes ni espacios ("Activación" → "activacion").</summary>
        private static string NormalizeKey(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var decomposed = value.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(decomposed.Length);
            foreach (var ch in decomposed)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (char.IsWhiteSpace(ch)) continue;
                sb.Append(ch);
            }
            return sb.ToString().Normalize(System.Text.NormalizationForm.FormC);
        }

        // ===================== EDICIÓN DE ETAPAS Y MESOCICLOS =====================

        private static readonly HashSet<string> PeriodTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "preparatorioGeneral", "preparatorioEspecial", "precompetitivo", "competitivo", "transicion", "etapa"
        };

        private static readonly HashSet<string> MesocycleTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "introductorio", "desarrollador", "estabilizador", "competitivo", "recuperacion", "precompetitivo",
            "acumulacion", "transformacion", "realizacion"
        };

        public async Task<ResponseContract<MacrocycleResponseDto>> UpdatePeriod(UpdateMacrocyclePeriodDto dto)
        {
            try
            {
                var period = await _repository.GetPeriodByIdAsync(dto.MacrocyclePeriodId);
                if (period == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Etapa no encontrada");
                if (dto.Type != null && !PeriodTypes.Contains(dto.Type))
                    return ResponseContract<MacrocycleResponseDto>.Fail("Tipo de etapa no válido");

                var macrocycle = await _repository.GetByIdAsync(period.MacrocycleId);
                if (macrocycle == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Macrociclo no encontrado");

                var oldName = period.Name;
                if (dto.Type != null) period.Type = dto.Type;
                if (!string.IsNullOrWhiteSpace(dto.Name)) period.Name = dto.Name.Trim();

                // Los microciclos guardan el nombre de su etapa: se actualiza también.
                if (period.Name != oldName)
                    foreach (var micro in macrocycle.Microcycles.Where(m => m.PeriodName == oldName
                                 && m.StartDate.Date >= period.StartDate.Date && m.StartDate.Date <= period.EndDate.Date))
                        micro.PeriodName = period.Name;

                macrocycle.UpdatedAt = DateTime.Now;
                await _repository.SaveChangesAsync();

                var full = await _repository.GetByIdReadOnlyAsync(period.MacrocycleId);
                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(full!), "Etapa actualizada");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al actualizar la etapa. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<MacrocycleResponseDto>> UpdateMesocycle(UpdateMesocycleDto dto)
        {
            try
            {
                var meso = await _repository.GetMesocycleByIdAsync(dto.MesocycleId);
                if (meso == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Mesociclo no encontrado");
                if (dto.Type != null && !MesocycleTypes.Contains(dto.Type))
                    return ResponseContract<MacrocycleResponseDto>.Fail("Tipo de mesociclo no válido");

                var macrocycle = await _repository.GetByIdAsync(meso.MacrocycleId);
                if (macrocycle == null)
                    return ResponseContract<MacrocycleResponseDto>.Fail("Macrociclo no encontrado");

                var oldName = meso.Name;
                if (dto.Type != null) meso.Type = dto.Type;
                if (!string.IsNullOrWhiteSpace(dto.Name)) meso.Name = dto.Name.Trim();
                if (dto.Objective != null) meso.Objective = string.IsNullOrWhiteSpace(dto.Objective) ? null : dto.Objective.Trim();

                if (meso.Name != oldName)
                    foreach (var micro in macrocycle.Microcycles.Where(m => m.MesocycleName == oldName
                                 && m.StartDate.Date >= meso.StartDate.Date && m.StartDate.Date <= meso.EndDate.Date))
                        micro.MesocycleName = meso.Name;

                macrocycle.UpdatedAt = DateTime.Now;
                await _repository.SaveChangesAsync();

                var full = await _repository.GetByIdReadOnlyAsync(meso.MacrocycleId);
                return ResponseContract<MacrocycleResponseDto>.Ok(MapToResponse(full!), "Mesociclo actualizado");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<MacrocycleResponseDto>.Fail("Error al actualizar el mesociclo. Intenta nuevamente.");
            }
        }

        // ===================== MAPPING =====================

        private static MacrocycleResponseDto MapToResponse(Macrocycle m)
        {
            return new MacrocycleResponseDto
            {
                MacrocycleId = m.MacrocycleId,
                AthleteId = m.AthleteId,
                AthleteName = m.AthleteName,
                Name = m.Name,
                StartDate = m.StartDate,
                EndDate = m.EndDate,
                Notes = m.Notes,
                CoachId = m.CoachId,
                TeamId = m.TeamId,
                CreatedAt = m.CreatedAt,
                UpdatedAt = m.UpdatedAt,
                ArchivedAt = m.ArchivedAt,
                EditorName = m.Coach != null ? $"{m.Coach.FirstName} {m.Coach.LastName}".Trim() : null,
                Events = m.Events.Select(e => new MacrocycleEventResponseDto
                {
                    MacrocycleEventId = e.MacrocycleEventId,
                    Name = e.Name,
                    Type = e.Type,
                    Level = e.Level,
                    StartDate = e.StartDate,
                    EndDate = e.EndDate,
                    Location = e.Location,
                    PlaceCode = e.PlaceCode,
                    Notes = e.Notes,
                    TeamEventId = e.TeamEventId
                }).ToList(),
                Periods = m.Periods.OrderBy(p => p.StartDate).Select(p => new MacrocyclePeriodResponseDto
                {
                    MacrocyclePeriodId = p.MacrocyclePeriodId,
                    Name = p.Name,
                    Type = p.Type,
                    StageCode = p.StageCode,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    Weeks = p.Weeks
                }).ToList(),
                Mesocycles = m.Mesocycles.OrderBy(ms => ms.Number).Select(ms => new MesocycleResponseDto
                {
                    MesocycleId = ms.MesocycleId,
                    Number = ms.Number,
                    Name = ms.Name,
                    Type = ms.Type,
                    StartDate = ms.StartDate,
                    EndDate = ms.EndDate,
                    Weeks = ms.Weeks,
                    Objective = ms.Objective
                }).ToList(),
                Microcycles = m.Microcycles.OrderBy(mi => mi.Number).Select(mi => new MicrocycleResponseDto
                {
                    MicrocycleId = mi.MicrocycleId,
                    Number = mi.Number,
                    WeekNumber = mi.WeekNumber,
                    StartDate = mi.StartDate,
                    EndDate = mi.EndDate,
                    Type = mi.Type,
                    PeriodName = mi.PeriodName,
                    MesocycleName = mi.MesocycleName,
                    HasPeakPerformance = mi.HasPeakPerformance,
                    LoadPercentage = mi.LoadPercentage,
                    MicrocycleTypeId = mi.MicrocycleTypeId,
                    MicrocycleTypeName = mi.MicrocycleType?.Name,
                    MicrocycleTypeShortCode = mi.MicrocycleType?.ShortCode,
                    TrainingDistribution = string.IsNullOrEmpty(mi.TrainingDistribution)
                        ? null
                        : JsonSerializer.Deserialize<TrainingDistributionDto>(mi.TrainingDistribution),
                    Days = mi.Days
                        .OrderBy(d => d.DayOfWeek)
                        .Select(d => new MicrocycleDayResponseDto
                        {
                            MicrocycleDayId = d.MicrocycleDayId,
                            DayOfWeek = d.DayOfWeek,
                            ThrowPercentage = d.ThrowPercentage,
                            IsCustom = d.IsCustom
                        }).ToList()
                }).ToList()
            };
        }
    }
}
