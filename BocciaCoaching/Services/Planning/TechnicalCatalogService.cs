using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Planning
{
    /// <summary>ES: Nombres vigentes: (componente, código) → nombre. Código vacío = el componente.</summary>
    public sealed class TechnicalNames(Dictionary<(string Key, string Code), string> overrides)
    {
        public static readonly TechnicalNames Empty = new(new());

        public string Component(string key) =>
            overrides.TryGetValue((key, ""), out var n) ? n : MicroTemplateCatalog.ComponentNames.GetValueOrDefault(key, key);

        public string Section(string key, string code, string fallback) =>
            overrides.TryGetValue((key, code), out var n) ? n : fallback;

        /// <summary>ES: Aplica los nombres a una plantilla (las del entrenador también).</summary>
        public MicroTemplateDto Apply(MicroTemplateDto template)
        {
            foreach (var c in template.Components)
            {
                c.Name = Component(c.Key);
                foreach (var s in c.Sections)
                    s.Name = Section(c.Key, s.Code, s.Name);
            }
            return template;
        }
    }

    public interface ITechnicalCatalogService
    {
        Task<TechnicalNames> GetNamesAsync(CancellationToken ct = default);
        Task<ResponseContract<List<TechnicalComponentDto>>> GetCatalogAsync(CancellationToken ct = default);
        Task<ResponseContract<SaveTechnicalCatalogResultDto>> SaveAsync(Guid userId, SaveTechnicalCatalogDto dto, CancellationToken ct = default);
        Task<ResponseContract<List<TechnicalComponentDto>>> ResetAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Catálogo técnico (componentes y ejercicios del microciclo) con los nombres que define el
    /// administrador en el back office. Los códigos (Ap, Rb, C2…) no cambian; solo el nombre visible.
    /// </summary>
    public sealed class TechnicalCatalogService(ApplicationDbContext context, ILogger<TechnicalCatalogService> logger) : ITechnicalCatalogService
    {
        private const int MaxName = 80;

        public async Task<TechnicalNames> GetNamesAsync(CancellationToken ct = default)
        {
            try
            {
                var rows = await context.TechnicalNameOverrides.AsNoTracking()
                    .Select(r => new { r.ComponentKey, r.Code, r.Name })
                    .ToListAsync(ct);
                return new TechnicalNames(rows
                    .GroupBy(r => (r.ComponentKey, r.Code))
                    .ToDictionary(g => g.Key, g => g.First().Name));
            }
            catch (Exception e)
            {
                // Si la tabla aún no existe, se usan los nombres originales.
                logger.LogWarning(e, "No se pudieron leer los nombres técnicos personalizados");
                return TechnicalNames.Empty;
            }
        }

        public async Task<ResponseContract<List<TechnicalComponentDto>>> GetCatalogAsync(CancellationToken ct = default)
            => ResponseContract<List<TechnicalComponentDto>>.Ok(Build(await GetNamesAsync(ct)), "Catálogo técnico");

        private static List<TechnicalComponentDto> Build(TechnicalNames names)
        {
            // Todos los ejercicios están en la plantilla base (ordinario).
            var baseline = MicroTemplateCatalog.Default("ordinario");
            return baseline.Components.Select(c =>
            {
                var defaultName = MicroTemplateCatalog.ComponentNames[c.Key];
                var name = names.Component(c.Key);
                return new TechnicalComponentDto
                {
                    Key = c.Key,
                    DefaultName = defaultName,
                    Name = name,
                    IsCustom = name != defaultName,
                    Sections = c.Sections.Select(s =>
                    {
                        var current = names.Section(c.Key, s.Code, s.Name);
                        return new TechnicalSectionDto
                        {
                            Code = s.Code,
                            DefaultName = s.Name,
                            Name = current,
                            IsCustom = current != s.Name,
                        };
                    }).ToList(),
                };
            }).ToList();
        }

        public async Task<ResponseContract<SaveTechnicalCatalogResultDto>> SaveAsync(Guid userId, SaveTechnicalCatalogDto dto, CancellationToken ct = default)
        {
            try
            {
                var before = Build(await GetNamesAsync(ct));
                var rows = await context.TechnicalNameOverrides.ToListAsync(ct);
                var changed = 0;
                var componentRenames = new List<(string Key, HashSet<string> Old, string New)>();
                var sectionRenames = new List<(string Key, string Code, string New)>();

                foreach (var item in dto.Items ?? new())
                {
                    var key = MicroTemplateCatalog.Normalize(item.ComponentKey);
                    var code = (item.Code ?? "").Trim();
                    var comp = before.FirstOrDefault(c => c.Key == key);
                    if (comp is null)
                        return ResponseContract<SaveTechnicalCatalogResultDto>.Invalid($"Componente desconocido: {item.ComponentKey}.");

                    var section = code.Length == 0 ? null : comp.Sections.FirstOrDefault(s => s.Code == code);
                    if (code.Length > 0 && section is null)
                        return ResponseContract<SaveTechnicalCatalogResultDto>.Invalid($"Ejercicio desconocido: {code} en {comp.DefaultName}.");

                    var newName = (item.Name ?? "").Trim();
                    if (newName.Length > MaxName)
                        return ResponseContract<SaveTechnicalCatalogResultDto>.Invalid($"El nombre \"{newName[..20]}…\" supera {MaxName} caracteres.");

                    var defaultName = section?.DefaultName ?? comp.DefaultName;
                    var currentName = section?.Name ?? comp.Name;
                    if (newName.Length == 0) newName = defaultName;
                    if (newName == currentName) continue;

                    var row = rows.FirstOrDefault(r => r.ComponentKey == key && r.Code == code);
                    if (newName == defaultName)
                    {
                        if (row is not null) context.TechnicalNameOverrides.Remove(row);
                    }
                    else
                    {
                        if (row is null)
                        {
                            row = new TechnicalNameOverride { ComponentKey = key, Code = code };
                            context.TechnicalNameOverrides.Add(row);
                            rows.Add(row);
                        }
                        row.Name = newName;
                        row.UpdatedById = userId;
                        row.UpdatedAt = DateTime.UtcNow;
                    }
                    changed++;

                    if (section is null)
                        componentRenames.Add((key, new HashSet<string> { comp.DefaultName, comp.Name }, newName));
                    else
                        sectionRenames.Add((key, code, newName));
                }

                await context.SaveChangesAsync(ct);

                var result = new SaveTechnicalCatalogResultDto { Changed = changed };
                if (dto.ApplyToScheduledSessions && changed > 0)
                    (result.SessionPartsRenamed, result.SessionSectionsRenamed) =
                        await RenameScheduledAsync(before, componentRenames, sectionRenames, ct);

                result.Catalog = Build(await GetNamesAsync(ct));
                var message = changed == 0
                    ? "No hubo cambios."
                    : $"Se actualizaron {changed} nombres." +
                      (dto.ApplyToScheduledSessions
                          ? $" Sesiones programadas: {result.SessionPartsRenamed} componentes y {result.SessionSectionsRenamed} ejercicios renombrados."
                          : "");
                return ResponseContract<SaveTechnicalCatalogResultDto>.Ok(result, message);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al guardar el catálogo técnico");
                return ResponseContract<SaveTechnicalCatalogResultDto>.Fail("No se pudieron guardar los nombres.");
            }
        }

        /// <summary>
        /// ES: Renombra partes y ejercicios de las sesiones aún programadas (las iniciadas o terminadas
        /// conservan el nombre con el que se hicieron). Los ejercicios se guardan como "Código · Nombre".
        /// </summary>
        private async Task<(int Parts, int Sections)> RenameScheduledAsync(
            List<TechnicalComponentDto> before,
            List<(string Key, HashSet<string> Old, string New)> componentRenames,
            List<(string Key, string Code, string New)> sectionRenames,
            CancellationToken ct)
        {
            // Nombres con los que pudo guardarse cada componente (original, anterior y nuevo).
            var partNames = before.ToDictionary(c => c.Key, c => new HashSet<string> { c.DefaultName, c.Name });
            foreach (var r in componentRenames) partNames[r.Key].Add(r.New);
            var all = partNames.Values.SelectMany(v => v).Distinct().ToList();

            var parts = await context.SessionParts
                .Include(p => p.Sections)
                .Where(p => p.TrainingSession != null && p.TrainingSession.Status == "programada" && all.Contains(p.Name))
                .ToListAsync(ct);

            int partCount = 0, sectionCount = 0;
            foreach (var part in parts)
            {
                var key = partNames.FirstOrDefault(kv => kv.Value.Contains(part.Name)).Key;
                if (key is null) continue;

                var rename = componentRenames.FirstOrDefault(r => r.Key == key);
                if (rename.New is not null && part.Name != rename.New)
                {
                    part.Name = rename.New;
                    partCount++;
                }

                foreach (var s in sectionRenames.Where(r => r.Key == key))
                {
                    var prefix = $"{s.Code} · ";
                    foreach (var section in part.Sections.Where(x => x.Name.StartsWith(prefix)))
                    {
                        var target = prefix + s.New;
                        if (section.Name == target) continue;
                        section.Name = target;
                        section.UpdatedAt = DateTime.Now;
                        sectionCount++;
                    }
                }
            }
            await context.SaveChangesAsync(ct);
            return (partCount, sectionCount);
        }

        public async Task<ResponseContract<List<TechnicalComponentDto>>> ResetAsync(CancellationToken ct = default)
        {
            var rows = await context.TechnicalNameOverrides.ToListAsync(ct);
            context.TechnicalNameOverrides.RemoveRange(rows);
            await context.SaveChangesAsync(ct);
            return ResponseContract<List<TechnicalComponentDto>>.Ok(Build(TechnicalNames.Empty), "Se restauraron los nombres originales.");
        }
    }
}
