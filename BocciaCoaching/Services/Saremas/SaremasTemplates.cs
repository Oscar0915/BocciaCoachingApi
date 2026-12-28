using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.AssessSaremas;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Prueba SAREMAS+ diseñada por el entrenador: qué componentes técnicos evalúa, en qué
    /// orden y en qué diagonal, y (opcional) su propia descripción de cada nivel 0-5.
    /// </summary>
    [Table("SaremasTemplate")]
    public class SaremasTemplate
    {
        [Key]
        public Guid SaremasTemplateId { get; set; } = Guid.NewGuid();

        public Guid CoachId { get; set; }

        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Description { get; set; }

        /// <summary>ES: <see cref="SaremasPlanDto"/> serializado (lanzamientos + rúbricas).</summary>
        [Column(TypeName = "text")]
        public string PlanJson { get; set; } = "{}";

        public bool IsArchived { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}

namespace BocciaCoaching.Models.DTO.AssessSaremas
{
    /// <summary>ES: Un lanzamiento de la prueba.</summary>
    public class SaremasPlanItemDto
    {
        /// <summary>ES: Orden del lanzamiento (1..n).</summary>
        public int Number { get; set; }

        /// <summary>ES: Componente técnico (Salida, Romper, Arrimar…).</summary>
        public string Component { get; set; } = string.Empty;

        /// <summary>ES: Roja | Azul</summary>
        public string Diagonal { get; set; } = "Roja";
    }

    /// <summary>ES: Diseño de la prueba: lanzamientos y descripciones propias de los niveles.</summary>
    public class SaremasPlanDto
    {
        public List<SaremasPlanItemDto> Items { get; set; } = new();

        /// <summary>
        /// ES: Descripción propia de cada nivel por componente: 6 textos (nivel 0 a 5).
        /// Un texto vacío usa la descripción estándar de la app.
        /// </summary>
        public Dictionary<string, List<string>> Rubrics { get; set; } = new();
    }

    public class SaremasTemplateDto
    {
        /// <summary>ES: null en la prueba estándar (28 lanzamientos), que no se puede editar.</summary>
        public Guid? TemplateId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public SaremasPlanDto Plan { get; set; } = new();
        public bool IsBuiltIn { get; set; }
        public int ThrowCount => Plan.Items.Count;
        public DateTime? UpdatedAt { get; set; }
    }
}

namespace BocciaCoaching.Services.SaremasDesign
{
    /// <summary>ES: Diseño de pruebas SAREMAS+: prueba estándar, lectura y validación.</summary>
    public static class SaremasPlans
    {
        /// <summary>ES: Alcanza para los 14 componentes con 10 lanzamientos cada uno.</summary>
        public const int MaxItems = 150;
        public const int Levels = 6;
        public const string StandardName = "SAREMAS+ estándar";

        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        /// <summary>ES: La prueba de siempre: 28 lanzamientos en 4 bloques de 7 (Roja, Azul, Roja, Azul).</summary>
        private static readonly string[] Standard =
        {
            "Salida", "Romper", "Arrimar", "Empujar A", "Sapito Ras", "Montar", "Penal",
            "Romper", "Arrimar", "Empujar F", "Romper AE", "Apoyar", "Empujar A", "Penal",
            "Romper", "Arrimar", "Empujar A", "Empujar LA", "Sapito AE", "Arrimar", "Penal",
            "Salida", "Romper", "Arrimar", "Empujar A", "Arrima R Zona", "Libre Entrega", "Penal",
        };

        public static SaremasPlanDto Default() => new()
        {
            Items = Standard.Select((c, i) => new SaremasPlanItemDto
            {
                Number = i + 1,
                Component = c,
                Diagonal = (i / 7) % 2 == 0 ? "Roja" : "Azul",
            }).ToList(),
        };

        public static string Serialize(SaremasPlanDto plan) => JsonSerializer.Serialize(plan, Json);

        public static SaremasPlanDto? Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var p = JsonSerializer.Deserialize<SaremasPlanDto>(json, Json);
                return p is { Items.Count: > 0 } ? p : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>ES: Lanzamientos de la prueba de una evaluación (28 si es una evaluación anterior).</summary>
        public static int Count(string? planJson) => Parse(planJson)?.Items.Count ?? Standard.Length;

        /// <summary>ES: Valida y limpia el diseño de una prueba.</summary>
        public static (SaremasPlanDto? Plan, string? Error) Normalize(SaremasPlanDto? plan)
        {
            if (plan?.Items == null || plan.Items.Count == 0)
                return (null, "Agrega al menos un lanzamiento a la prueba.");
            if (plan.Items.Count > MaxItems)
                return (null, $"La prueba puede tener máximo {MaxItems} lanzamientos.");

            var items = new List<SaremasPlanItemDto>();
            foreach (var it in plan.Items.OrderBy(i => i.Number))
            {
                var component = (it.Component ?? string.Empty).Trim();
                if (component.Length == 0) return (null, "Cada lanzamiento necesita un componente técnico.");
                if (component.Length > 40) return (null, $"El componente '{component[..40]}…' es muy largo.");
                var diagonal = (it.Diagonal ?? string.Empty).Trim().ToLowerInvariant() switch
                {
                    "azul" or "blue" => "Azul",
                    _ => "Roja",
                };
                items.Add(new SaremasPlanItemDto { Number = items.Count + 1, Component = component, Diagonal = diagonal });
            }

            var used = items.Select(i => i.Component).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var rubrics = new Dictionary<string, List<string>>();
            foreach (var (key, texts) in plan.Rubrics ?? new())
            {
                if (!used.Contains(key) || texts == null) continue;
                if (texts.Count != Levels) return (null, $"La descripción de '{key}' debe tener los 6 niveles (0 a 5).");
                var clean = texts.Select(t => (t ?? string.Empty).Trim()).ToList();
                if (clean.Any(t => t.Length > 300)) return (null, $"Una descripción de '{key}' supera los 300 caracteres.");
                if (clean.All(t => t.Length == 0)) continue;
                rubrics[key] = clean;
            }

            return (new SaremasPlanDto { Items = items, Rubrics = rubrics }, null);
        }

        public static SaremasTemplateDto StandardTemplate() => new()
        {
            TemplateId = null,
            Name = StandardName,
            Description = "28 lanzamientos en 4 bloques de 7: Roja, Azul, Roja, Azul.",
            Plan = Default(),
            IsBuiltIn = true,
        };
    }

    public interface ISaremasTemplateService
    {
        Task<ResponseContract<List<SaremasTemplateDto>>> ListAsync(Guid coachId, CancellationToken ct = default);
        Task<ResponseContract<SaremasTemplateDto>> GetAsync(Guid coachId, Guid id, CancellationToken ct = default);
        Task<ResponseContract<SaremasTemplateDto>> SaveAsync(Guid coachId, Guid? id, SaremasTemplateDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid coachId, Guid id, CancellationToken ct = default);

        /// <summary>ES: Diseño que usará una evaluación nueva: el enviado, el de la plantilla o el estándar.</summary>
        Task<(SaremasPlanDto? Plan, string? TemplateName, string? Error)> ResolveForEvaluationAsync(
            Guid coachId, Guid? templateId, SaremasPlanDto? plan, CancellationToken ct = default);
    }

    public sealed class SaremasTemplateService(ApplicationDbContext context) : ISaremasTemplateService
    {
        public async Task<ResponseContract<List<SaremasTemplateDto>>> ListAsync(Guid coachId, CancellationToken ct = default)
        {
            // Las oficiales (CoachId vacío, creadas en el back office) las ven todos los entrenadores,
            // como la estándar: pueden usarlas pero no editarlas.
            var rows = await context.SaremasTemplates.AsNoTracking()
                .Where(t => (t.CoachId == coachId || t.CoachId == Guid.Empty) && !t.IsArchived)
                .OrderBy(t => t.CoachId == Guid.Empty ? 0 : 1).ThenBy(t => t.Name)
                .ToListAsync(ct);
            var list = new List<SaremasTemplateDto> { SaremasPlans.StandardTemplate() };
            list.AddRange(rows.Select(t =>
            {
                var dto = ToDto(t);
                dto.IsBuiltIn = t.CoachId == Guid.Empty && coachId != Guid.Empty;
                return dto;
            }));
            return ResponseContract<List<SaremasTemplateDto>>.Ok(list);
        }

        public async Task<ResponseContract<SaremasTemplateDto>> GetAsync(Guid coachId, Guid id, CancellationToken ct = default)
        {
            var t = await context.SaremasTemplates.AsNoTracking()
                .FirstOrDefaultAsync(x => x.SaremasTemplateId == id && (x.CoachId == coachId || x.CoachId == Guid.Empty) && !x.IsArchived, ct);
            return t == null
                ? ResponseContract<SaremasTemplateDto>.NotFound("No encontramos esa prueba.")
                : ResponseContract<SaremasTemplateDto>.Ok(ToDto(t));
        }

        public async Task<ResponseContract<SaremasTemplateDto>> SaveAsync(
            Guid coachId, Guid? id, SaremasTemplateDto dto, CancellationToken ct = default)
        {
            var name = (dto.Name ?? string.Empty).Trim();
            if (name.Length == 0) return ResponseContract<SaremasTemplateDto>.Invalid("Ponle un nombre a la prueba.");
            if (name.Length > 120) return ResponseContract<SaremasTemplateDto>.Invalid("El nombre puede tener máximo 120 caracteres.");
            var (plan, error) = SaremasPlans.Normalize(dto.Plan);
            if (error != null) return ResponseContract<SaremasTemplateDto>.Invalid(error);

            SaremasTemplate? t;
            if (id is { } existing)
            {
                t = await context.SaremasTemplates
                    .FirstOrDefaultAsync(x => x.SaremasTemplateId == existing && x.CoachId == coachId && !x.IsArchived, ct);
                if (t == null) return ResponseContract<SaremasTemplateDto>.NotFound("No encontramos esa prueba.");
                t.UpdatedAt = DateTime.Now;
            }
            else
            {
                t = new SaremasTemplate { CoachId = coachId, CreatedAt = DateTime.Now };
                context.SaremasTemplates.Add(t);
            }

            var description = dto.Description?.Trim();
            t.Name = name;
            t.Description = string.IsNullOrEmpty(description) ? null : description.Length > 500 ? description[..500] : description;
            t.PlanJson = SaremasPlans.Serialize(plan!);
            await context.SaveChangesAsync(ct);
            return ResponseContract<SaremasTemplateDto>.Ok(ToDto(t), id == null ? "Prueba creada" : "Prueba actualizada");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid coachId, Guid id, CancellationToken ct = default)
        {
            var t = await context.SaremasTemplates
                .FirstOrDefaultAsync(x => x.SaremasTemplateId == id && x.CoachId == coachId && !x.IsArchived, ct);
            if (t == null) return ResponseContract<bool>.NotFound("No encontramos esa prueba.");
            // Se archiva: las evaluaciones guardan su propia copia del diseño.
            t.IsArchived = true;
            t.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Prueba eliminada");
        }

        public async Task<(SaremasPlanDto? Plan, string? TemplateName, string? Error)> ResolveForEvaluationAsync(
            Guid coachId, Guid? templateId, SaremasPlanDto? plan, CancellationToken ct = default)
        {
            string? name = null;
            if (templateId is { } tid && tid != Guid.Empty)
            {
                var t = await context.SaremasTemplates.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.SaremasTemplateId == tid && (x.CoachId == coachId || x.CoachId == Guid.Empty), ct);
                if (t == null) return (null, null, "No encontramos la prueba seleccionada.");
                name = t.Name;
                plan ??= SaremasPlans.Parse(t.PlanJson);
            }

            if (plan == null) return (SaremasPlans.Default(), SaremasPlans.StandardName, null);
            var (clean, error) = SaremasPlans.Normalize(plan);
            return (clean, name ?? "Prueba personalizada", error);
        }

        private static SaremasTemplateDto ToDto(SaremasTemplate t) => new()
        {
            TemplateId = t.SaremasTemplateId,
            Name = t.Name,
            Description = t.Description,
            Plan = SaremasPlans.Parse(t.PlanJson) ?? new SaremasPlanDto(),
            IsBuiltIn = false,
            UpdatedAt = t.UpdatedAt ?? t.CreatedAt,
        };
    }
}
