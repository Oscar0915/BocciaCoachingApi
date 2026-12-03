using System.Text.RegularExpressions;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Planning
{
    public interface IPlanningNamesService
    {
        Task<ResponseContract<PlanningNamesDto>> GetAsync(CancellationToken ct = default);
        Task<ResponseContract<SavePlanningNamesResultDto>> SaveAsync(Guid userId, SavePlanningNamesDto dto, CancellationToken ct = default);
        Task<ResponseContract<PlanningNamesDto>> ResetAsync(string? kind, string? key, CancellationToken ct = default);

        /// <summary>ES: Carga en memoria los nombres guardados (al arrancar la API).</summary>
        Task RefreshCacheAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Nombres de los microciclos base (ordinario, choque…) y de los mesociclos (acumulación,
    /// desarrollador…) definidos por el administrador en el back office.
    /// </summary>
    public sealed class PlanningNamesService(ApplicationDbContext context, ILogger<PlanningNamesService> logger) : IPlanningNamesService
    {
        private static readonly HashSet<string> BlockTypes = new() { "acumulacion", "transformacion", "realizacion" };

        public async Task<ResponseContract<PlanningNamesDto>> GetAsync(CancellationToken ct = default)
        {
            try
            {
                await RefreshCacheAsync(ct);
                return ResponseContract<PlanningNamesDto>.Ok(Build());
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al consultar los nombres de planificación");
                return ResponseContract<PlanningNamesDto>.Ok(Build(), "Nombres originales");
            }
        }

        public async Task<ResponseContract<SavePlanningNamesResultDto>> SaveAsync(
            Guid userId, SavePlanningNamesDto dto, CancellationToken ct = default)
        {
            foreach (var item in dto.Items)
            {
                var kind = (item.Kind ?? "").Trim().ToLowerInvariant();
                if (kind != PlanningNames.Micro && kind != PlanningNames.Meso)
                    return ResponseContract<SavePlanningNamesResultDto>.Invalid("El tipo debe ser 'micro' o 'meso'.");
                if (PlanningNames.Find(kind, item.Key) is null)
                    return ResponseContract<SavePlanningNamesResultDto>.Invalid($"'{item.Key}' no es un tipo base.");
                if ((item.Name ?? "").Trim().Length > 60)
                    return ResponseContract<SavePlanningNamesResultDto>.Invalid("Los nombres no pueden superar 60 caracteres.");
                if ((item.Description ?? "").Trim().Length > 300)
                    return ResponseContract<SavePlanningNamesResultDto>.Invalid("Las descripciones no pueden superar 300 caracteres.");
            }
            // Nombres repetidos dentro del mismo grupo confunden al entrenador.
            await RefreshCacheAsync(ct);
            foreach (var kind in new[] { PlanningNames.Micro, PlanningNames.Meso })
            {
                var defs = kind == PlanningNames.Micro ? PlanningNames.MicroTypes : PlanningNames.MesoTypes;
                var final = defs.ToDictionary(d => d.Key, d => NameOf(kind, d.Key));
                foreach (var item in dto.Items.Where(i => i.Kind.Trim().ToLowerInvariant() == kind))
                {
                    var def = PlanningNames.Find(kind, item.Key)!;
                    final[def.Key] = string.IsNullOrWhiteSpace(item.Name) ? def.Name : item.Name.Trim();
                }
                var dup = final.GroupBy(kv => kv.Value.Trim().ToLowerInvariant()).FirstOrDefault(g => g.Count() > 1);
                if (dup != null)
                    return ResponseContract<SavePlanningNamesResultDto>.Invalid(
                        $"Hay dos {(kind == PlanningNames.Micro ? "microciclos" : "mesociclos")} con el nombre \"{dup.First().Value}\".");
            }

            var rows = await context.PlanningTypeNames.ToListAsync(ct);
            var result = new SavePlanningNamesResultDto();
            var renamedMesos = new List<(string Key, string OldName, string NewName)>();

            foreach (var item in dto.Items)
            {
                var kind = item.Kind.Trim().ToLowerInvariant();
                var def = PlanningNames.Find(kind, item.Key)!;
                var name = string.IsNullOrWhiteSpace(item.Name) ? def.Name : item.Name.Trim();
                var description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim();
                if (description == def.Description) description = null;
                var oldName = NameOf(kind, def.Key);
                var row = rows.FirstOrDefault(r => r.Kind == kind && r.TypeKey == def.Key);

                if (name == def.Name && description == null)
                {
                    if (row != null) { context.PlanningTypeNames.Remove(row); result.Changed++; }
                }
                else
                {
                    if (row == null)
                    {
                        row = new PlanningTypeName { Kind = kind, TypeKey = def.Key };
                        context.PlanningTypeNames.Add(row);
                    }
                    if (row.Name != name || row.Description != description) result.Changed++;
                    row.Name = name;
                    row.Description = description;
                    row.UpdatedById = userId;
                    row.UpdatedAt = DateTime.UtcNow;
                }
                if (kind == PlanningNames.Meso && oldName != name) renamedMesos.Add((def.Key, oldName, name));
            }
            await context.SaveChangesAsync(ct);
            await RefreshCacheAsync(ct);

            if (dto.ApplyToExisting)
                foreach (var (key, oldName, newName) in renamedMesos)
                    result.MesocyclesRenamed += await RenameMesocyclesAsync(key, oldName, newName, ct);

            result.Names = Build();
            return ResponseContract<SavePlanningNamesResultDto>.Ok(result,
                result.MesocyclesRenamed > 0
                    ? $"Nombres guardados. Se renombraron {result.MesocyclesRenamed} mesociclos existentes."
                    : "Nombres guardados.");
        }

        public async Task<ResponseContract<PlanningNamesDto>> ResetAsync(string? kind, string? key, CancellationToken ct = default)
        {
            var q = context.PlanningTypeNames.AsQueryable();
            if (!string.IsNullOrWhiteSpace(kind)) q = q.Where(r => r.Kind == kind.Trim().ToLowerInvariant());
            if (!string.IsNullOrWhiteSpace(key))
            {
                var k = PlanningNames.Normalize(key);
                q = q.Where(r => r.TypeKey == k);
            }
            var rows = await q.ToListAsync(ct);
            // Los mesociclos existentes vuelven a su nombre original.
            var mesos = rows.Where(r => r.Kind == PlanningNames.Meso).Select(r => (r.TypeKey, r.Name)).ToList();
            context.PlanningTypeNames.RemoveRange(rows);
            await context.SaveChangesAsync(ct);
            await RefreshCacheAsync(ct);
            foreach (var (typeKey, oldName) in mesos)
                await RenameMesocyclesAsync(typeKey, oldName, PlanningNames.MesoName(typeKey), ct);
            return ResponseContract<PlanningNamesDto>.Ok(Build(), "Se restauraron los nombres originales.");
        }

        public async Task RefreshCacheAsync(CancellationToken ct = default)
        {
            var rows = await context.PlanningTypeNames.AsNoTracking()
                .Select(r => new PlanningNames.PlanningTypeNameRow(r.Kind, r.TypeKey, r.Name, r.Description))
                .ToListAsync(ct);
            PlanningNames.Load(rows);
        }

        /// <summary>
        /// ES: "Meso 3 – Acumulación" → "Meso 3 – Nuevo nombre" en los mesociclos de ese tipo, y el
        /// nombre del mesociclo guardado en cada semana. Los nombres que el entrenador cambió a mano
        /// (que no siguen el patrón) no se tocan.
        /// </summary>
        private async Task<int> RenameMesocyclesAsync(string typeKey, string oldName, string newName, CancellationToken ct)
        {
            if (oldName == newName) return 0;
            var pattern = new Regex($@"^(Meso\s+\d+)\s+[–-]\s+{Regex.Escape(oldName)}$", RegexOptions.IgnoreCase);
            var mesos = await context.Mesocycles.Where(m => m.Type == typeKey && m.Name.EndsWith(oldName)).ToListAsync(ct);
            var count = 0;
            foreach (var meso in mesos)
            {
                var match = pattern.Match(meso.Name.Trim());
                if (!match.Success) continue;
                var previous = meso.Name;
                meso.Name = $"{match.Groups[1].Value} – {newName}";
                await context.Microcycles
                    .Where(mi => mi.MacrocycleId == meso.MacrocycleId && mi.MesocycleName == previous)
                    .ExecuteUpdateAsync(s => s.SetProperty(mi => mi.MesocycleName, meso.Name), ct);
                count++;
            }
            await context.SaveChangesAsync(ct);
            return count;
        }

        private static string NameOf(string kind, string key) =>
            kind == PlanningNames.Micro ? PlanningNames.MicroName(key) : PlanningNames.MesoName(key);

        private static PlanningNamesDto Build()
        {
            PlanningTypeNameDto Map(string kind, PlanningNames.TypeDef d)
            {
                var custom = PlanningNames.CustomOf(kind, d.Key);
                return new PlanningTypeNameDto
                {
                    Key = d.Key,
                    Name = custom?.Name ?? d.Name,
                    DefaultName = d.Name,
                    Description = custom?.Description ?? d.Description,
                    DefaultDescription = d.Description,
                    IsCustom = custom != null,
                    Model = kind == PlanningNames.Meso ? (BlockTypes.Contains(d.Key) ? "bloques" : "clasica") : null,
                };
            }
            return new PlanningNamesDto
            {
                Microcycles = PlanningNames.MicroTypes.Select(d => Map(PlanningNames.Micro, d)).ToList(),
                Mesocycles = PlanningNames.MesoTypes.Select(d => Map(PlanningNames.Meso, d)).ToList(),
            };
        }
    }
}
