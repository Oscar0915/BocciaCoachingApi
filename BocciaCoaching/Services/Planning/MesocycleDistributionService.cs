using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Planning
{
    public interface IMesocycleDistributionService
    {
        Task<ResponseContract<List<MesocycleDistributionDto>>> GetAsync(Guid coachId, CancellationToken ct = default);
        Task<ResponseContract<List<MesocycleDistributionDto>>> SaveAsync(Guid coachId, SaveMesocycleDistributionsDto dto, CancellationToken ct = default);
        Task<ResponseContract<List<MesocycleDistributionDto>>> ResetAsync(Guid coachId, string mesocycleType, CancellationToken ct = default);
        Task<ResponseContract<ApplyMesocycleDistributionResultDto>> ApplyToMacrocycleAsync(Guid coachId, Guid macrocycleId, CancellationToken ct = default);

        /// <summary>Distribuciones definidas por el entrenador, por tipo de mesociclo (clave en minúsculas).</summary>
        Task<Dictionary<string, TrainingDistributionDto>> GetCustomMapAsync(Guid coachId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Porcentajes de entrenamiento por tipo de mesociclo definidos por el entrenador.
    /// Si un tipo no está definido, las semanas usan la distribución por defecto de su tipo de
    /// microciclo (comportamiento anterior).
    /// </summary>
    public sealed class MesocycleDistributionService(
        ApplicationDbContext context,
        ILogger<MesocycleDistributionService> logger) : IMesocycleDistributionService
    {
        /// <summary>Tipos en el orden en que se muestran, con su etiqueta y valores sugeridos.</summary>
        public static readonly (string Type, string Label, TrainingDistributionDto Suggested)[] Types =
        [
            // Planificación por bloques (ATR)
            ("acumulacion", "Acumulación", D(0.25, 0.20, 0.25, 0.10, 0.10, 0.10)),
            ("transformacion", "Transformación", D(0.10, 0.20, 0.25, 0.25, 0.10, 0.10)),
            ("realizacion", "Realización", D(0.05, 0.10, 0.20, 0.30, 0.15, 0.20)),
            // Planificación clásica
            ("introductorio", "Introductorio", D(0.25, 0.20, 0.20, 0.10, 0.15, 0.10)),
            ("desarrollador", "Desarrollador", D(0.20, 0.20, 0.25, 0.15, 0.10, 0.10)),
            ("estabilizador", "Estabilizador", D(0.15, 0.15, 0.20, 0.20, 0.20, 0.10)),
            ("precompetitivo", "Precompetitivo", D(0.10, 0.10, 0.15, 0.25, 0.25, 0.15)),
            ("competitivo", "Competitivo", D(0.05, 0.05, 0.10, 0.30, 0.25, 0.25)),
            ("recuperacion", "Recuperación", D(0.05, 0.05, 0.10, 0.15, 0.60, 0.05)),
        ];

        private static TrainingDistributionDto D(double fg, double fe, double tec, double tac, double teo, double psi) => new()
        {
            FisicaGeneral = fg, FisicaEspecial = fe, Tecnica = tec, Tactica = tac, Teorica = teo, Psicologica = psi
        };

        private static bool IsKnown(string type) => Types.Any(t => t.Type == type);

        private static double Sum(TrainingDistributionDto d) =>
            d.FisicaGeneral + d.FisicaEspecial + d.Tecnica + d.Tactica + d.Teorica + d.Psicologica;

        public async Task<ResponseContract<List<MesocycleDistributionDto>>> GetAsync(Guid coachId, CancellationToken ct = default)
            => ResponseContract<List<MesocycleDistributionDto>>.Ok(await BuildListAsync(coachId, ct));

        public async Task<ResponseContract<List<MesocycleDistributionDto>>> SaveAsync(Guid coachId, SaveMesocycleDistributionsDto dto, CancellationToken ct = default)
        {
            if (dto.Items.Count == 0)
                return ResponseContract<List<MesocycleDistributionDto>>.Invalid("No hay distribuciones para guardar.");

            foreach (var item in dto.Items)
            {
                var type = item.MesocycleType.Trim().ToLowerInvariant();
                if (!IsKnown(type))
                    return ResponseContract<List<MesocycleDistributionDto>>.Invalid($"Tipo de mesociclo no válido: {item.MesocycleType}");
                var d = item.Distribution;
                if (new[] { d.FisicaGeneral, d.FisicaEspecial, d.Tecnica, d.Tactica, d.Teorica, d.Psicologica }.Any(v => v < 0 || v > 1))
                    return ResponseContract<List<MesocycleDistributionDto>>.Invalid("Cada porcentaje debe estar entre 0% y 100%.");
                if (Math.Abs(Sum(d) - 1.0) > 0.011)
                {
                    var label = PlanningNames.MesoName(type, Types.First(t => t.Type == type).Label);
                    return ResponseContract<List<MesocycleDistributionDto>>.Invalid($"Los porcentajes de {label} deben sumar 100% (suman {Math.Round(Sum(d) * 100)}%).");
                }
            }

            var existing = await context.CoachMesocycleDistributions.Where(x => x.CoachId == coachId).ToListAsync(ct);
            var now = DateTime.UtcNow;
            foreach (var item in dto.Items)
            {
                var type = item.MesocycleType.Trim().ToLowerInvariant();
                var row = existing.FirstOrDefault(x => x.MesocycleType == type);
                if (row == null)
                {
                    row = new CoachMesocycleDistribution { CoachId = coachId, MesocycleType = type };
                    context.CoachMesocycleDistributions.Add(row);
                    existing.Add(row);
                }
                var d = item.Distribution;
                row.FisicaGeneral = Math.Round(d.FisicaGeneral, 4);
                row.FisicaEspecial = Math.Round(d.FisicaEspecial, 4);
                row.Tecnica = Math.Round(d.Tecnica, 4);
                row.Tactica = Math.Round(d.Tactica, 4);
                row.Teorica = Math.Round(d.Teorica, 4);
                row.Psicologica = Math.Round(d.Psicologica, 4);
                row.UpdatedAt = now;
            }
            await context.SaveChangesAsync(ct);

            var applied = 0;
            foreach (var macroId in dto.ApplyToMacrocycleIds ?? new List<Guid>())
            {
                var result = await ApplyToMacrocycleAsync(coachId, macroId, ct);
                if (result.Success) applied++;
            }

            var message = applied > 0
                ? $"Distribución guardada y aplicada a {applied} macrociclo(s)."
                : "Distribución guardada. Se usará en los macrociclos nuevos.";
            return ResponseContract<List<MesocycleDistributionDto>>.Ok(await BuildListAsync(coachId, ct), message);
        }

        public async Task<ResponseContract<List<MesocycleDistributionDto>>> ResetAsync(Guid coachId, string mesocycleType, CancellationToken ct = default)
        {
            var type = mesocycleType.Trim().ToLowerInvariant();
            var rows = await context.CoachMesocycleDistributions
                .Where(x => x.CoachId == coachId && (type == "all" || x.MesocycleType == type))
                .ToListAsync(ct);
            context.CoachMesocycleDistributions.RemoveRange(rows);
            await context.SaveChangesAsync(ct);
            return ResponseContract<List<MesocycleDistributionDto>>.Ok(await BuildListAsync(coachId, ct), "Distribución restablecida");
        }

        public async Task<ResponseContract<ApplyMesocycleDistributionResultDto>> ApplyToMacrocycleAsync(Guid coachId, Guid macrocycleId, CancellationToken ct = default)
        {
            var macro = await context.Macrocycles
                .Include(m => m.Mesocycles)
                .Include(m => m.Microcycles)
                .AsSplitQuery()
                .FirstOrDefaultAsync(m => m.MacrocycleId == macrocycleId, ct);
            if (macro == null)
                return ResponseContract<ApplyMesocycleDistributionResultDto>.NotFound("Macrociclo no encontrado");
            if (macro.CoachId != coachId)
                return ResponseContract<ApplyMesocycleDistributionResultDto>.Forbidden("Solo el entrenador que creó el macrociclo puede aplicar su distribución.");

            var map = await GetCustomMapAsync(coachId, ct);
            if (map.Count == 0)
                return ResponseContract<ApplyMesocycleDistributionResultDto>.Invalid("Aún no has definido la distribución de ningún tipo de mesociclo.");

            var result = new ApplyMesocycleDistributionResultDto { MacrocycleId = macrocycleId };
            foreach (var micro in macro.Microcycles)
            {
                var dist = ForWeek(micro, macro.Mesocycles, map);
                if (dist == null)
                {
                    result.WeeksSkipped++;
                    continue;
                }
                micro.TrainingDistribution = JsonSerializer.Serialize(dist);
                result.WeeksUpdated++;
            }
            macro.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);
            logger.LogInformation("Distribución por mesociclo aplicada a {MacrocycleId}: {Updated} semanas", macrocycleId, result.WeeksUpdated);

            return ResponseContract<ApplyMesocycleDistributionResultDto>.Ok(result,
                $"Distribución aplicada a {result.WeeksUpdated} semana(s)" +
                (result.WeeksSkipped > 0 ? $"; {result.WeeksSkipped} sin cambios (su tipo de mesociclo no está definido)." : "."));
        }

        /// <summary>
        /// Distribución que le toca a una semana según el tipo de su mesociclo, o null si ese tipo no
        /// está definido por el entrenador.
        /// </summary>
        public static TrainingDistributionDto? ForWeek(Microcycle micro, IEnumerable<Mesocycle> mesocycles, IReadOnlyDictionary<string, TrainingDistributionDto> map)
        {
            if (map.Count == 0) return null;
            var day = micro.StartDate.Date;
            var meso = mesocycles.FirstOrDefault(m => m.Name == micro.MesocycleName)
                       ?? mesocycles.FirstOrDefault(m => day >= m.StartDate.Date && day <= m.EndDate.Date);
            if (meso == null) return null;
            return map.TryGetValue(meso.Type.Trim().ToLowerInvariant(), out var dist) ? dist : null;
        }

        public async Task<Dictionary<string, TrainingDistributionDto>> GetCustomMapAsync(Guid coachId, CancellationToken ct = default)
        {
            try
            {
                var rows = await context.CoachMesocycleDistributions.AsNoTracking()
                    .Where(x => x.CoachId == coachId)
                    .ToListAsync(ct);
                return rows.ToDictionary(r => r.MesocycleType, r => D(r.FisicaGeneral, r.FisicaEspecial, r.Tecnica, r.Tactica, r.Teorica, r.Psicologica));
            }
            catch (Exception ex) when (IsMissingTable(ex))
            {
                logger.LogWarning("La tabla CoachMesocycleDistribution no existe todavía.");
                return new Dictionary<string, TrainingDistributionDto>();
            }
        }

        private async Task<List<MesocycleDistributionDto>> BuildListAsync(Guid coachId, CancellationToken ct)
        {
            List<CoachMesocycleDistribution> rows;
            try
            {
                rows = await context.CoachMesocycleDistributions.AsNoTracking().Where(x => x.CoachId == coachId).ToListAsync(ct);
            }
            catch (Exception ex) when (IsMissingTable(ex))
            {
                rows = [];
            }

            return Types.Select(t =>
            {
                var row = rows.FirstOrDefault(r => r.MesocycleType == t.Type);
                return new MesocycleDistributionDto
                {
                    MesocycleType = t.Type,
                    Label = PlanningNames.MesoName(t.Type, t.Label),
                    IsCustom = row != null,
                    UpdatedAt = row?.UpdatedAt,
                    Distribution = row == null
                        ? t.Suggested
                        : D(row.FisicaGeneral, row.FisicaEspecial, row.Tecnica, row.Tactica, row.Teorica, row.Psicologica)
                };
            }).ToList();
        }

        private static bool IsMissingTable(Exception ex)
        {
            for (var e = ex; e is not null; e = e.InnerException)
                if (e is MySqlConnector.MySqlException { Number: 1146 })
                    return true;
            return false;
        }
    }
}
