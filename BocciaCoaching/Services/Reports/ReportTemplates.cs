using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Plantilla del informe PDF del atleta: qué componentes lleva la hoja y en qué orden.
    /// Se diseñan en el back office; una puede ser la estándar (la usan la app y las entidades
    /// cuando no se pide otra). Sin plantillas, hay una estándar integrada en el código.
    /// </summary>
    [Table("ReportTemplate")]
    public class ReportTemplate
    {
        [Key]
        public Guid ReportTemplateId { get; set; } = Guid.NewGuid();

        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? Description { get; set; }

        public bool IsDefault { get; set; }

        /// <summary>ES: Componentes en orden, JSON: [{type, title?, text?, limit?}].</summary>
        [Column(TypeName = "text")]
        public string ComponentsJson { get; set; } = "[]";

        public Guid? UpdatedById { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}

namespace BocciaCoaching.Services.Reports
{
    using BocciaCoaching.Models.Entities;

    /// <summary>ES: Un bloque de la hoja del informe.</summary>
    public sealed class ReportComponentDto
    {
        /// <summary>ES: Uno de los tipos de <see cref="ReportCatalog"/>.</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>ES: Título propio (opcional; si no, el del catálogo).</summary>
        public string? Title { get; set; }

        /// <summary>ES: Solo para "notes": el texto fijo que lleva el informe.</summary>
        public string? Text { get; set; }

        /// <summary>ES: Solo para "evolution" y "achievements": máximo de filas.</summary>
        public int? Limit { get; set; }
    }

    public sealed class ReportCatalogItemDto
    {
        public string Type { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public sealed class ReportTemplateDto
    {
        public Guid? ReportTemplateId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsDefault { get; set; }
        public bool IsBuiltIn { get; set; }
        public List<ReportComponentDto> Components { get; set; } = new();
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Los componentes que se pueden arrastrar a la hoja.</summary>
    public static class ReportCatalog
    {
        public static readonly ReportCatalogItemDto[] Items =
        {
            new() { Type = "cover", Name = "Encabezado", Description = "Título del informe, nombre del atleta y periodo." },
            new() { Type = "athlete", Name = "Datos del atleta", Description = "Categoría, equipos, entrenador y correo." },
            new() { Type = "kpis", Name = "Indicadores", Description = "Evaluaciones, promedio general, sesiones y bienestar del periodo." },
            new() { Type = "evolution", Name = "Evaluaciones del periodo", Description = "Tabla con fecha, prueba, equipo, lanzamientos y porcentaje." },
            new() { Type = "strength", Name = "Resumen de fuerza", Description = "Cuántas, promedio y mejor resultado de fuerza." },
            new() { Type = "direction", Name = "Resumen de dirección", Description = "Cuántas, promedio y mejor resultado de dirección." },
            new() { Type = "saremas", Name = "Resumen SAREMAS", Description = "Cuántas, promedio y mejor resultado SAREMAS." },
            new() { Type = "wellness", Name = "Bienestar", Description = "Promedios de sueño, estrés, fatiga, dolor y ánimo del periodo." },
            new() { Type = "training", Name = "Entrenamientos", Description = "Sesiones del periodo por estado (completadas, programadas, canceladas)." },
            new() { Type = "achievements", Name = "Logros", Description = "Torneos del periodo con su resultado." },
            new() { Type = "notes", Name = "Texto fijo", Description = "Un párrafo que siempre va en el informe (metodología, contacto…)." },
            new() { Type = "signature", Name = "Firmas", Description = "Espacios para la firma del entrenador y de quien recibe." },
        };

        public static bool IsValid(string type) => Items.Any(i => i.Type == type);

        public static string NameOf(string type) => Items.FirstOrDefault(i => i.Type == type)?.Name ?? type;

        /// <summary>ES: La plantilla estándar integrada (cuando el back office no ha definido una).</summary>
        public static ReportTemplateDto BuiltIn() => new()
        {
            Name = "Informe estándar",
            Description = "La plantilla integrada: encabezado, datos, indicadores, evaluaciones, bienestar, entrenamientos y firmas.",
            IsBuiltIn = true,
            IsDefault = true,
            Components = new()
            {
                new() { Type = "cover" },
                new() { Type = "athlete" },
                new() { Type = "kpis" },
                new() { Type = "evolution" },
                new() { Type = "wellness" },
                new() { Type = "training" },
                new() { Type = "signature" },
            },
        };
    }

    public interface IReportTemplateService
    {
        Task<ResponseContract<List<ReportTemplateDto>>> ListAsync(CancellationToken ct = default);
        Task<ResponseContract<ReportTemplateDto>> SaveAsync(Guid actorId, Guid? id, ReportTemplateDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid id, CancellationToken ct = default);

        /// <summary>ES: La plantilla a usar: la pedida, o la estándar (la marcada por defecto o la integrada).</summary>
        Task<ReportTemplateDto> EffectiveAsync(Guid? templateId, CancellationToken ct = default);
    }

    public sealed class ReportTemplateService(ApplicationDbContext context) : IReportTemplateService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public async Task<ResponseContract<List<ReportTemplateDto>>> ListAsync(CancellationToken ct = default)
        {
            var rows = await context.ReportTemplates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);
            var list = rows.Select(ToDto).ToList();
            // La integrada aparece de primera; es la estándar solo si ninguna guardada lo es.
            var builtIn = ReportCatalog.BuiltIn();
            builtIn.IsDefault = !list.Any(t => t.IsDefault);
            list.Insert(0, builtIn);
            return ResponseContract<List<ReportTemplateDto>>.Ok(list);
        }

        public async Task<ResponseContract<ReportTemplateDto>> SaveAsync(Guid actorId, Guid? id, ReportTemplateDto dto, CancellationToken ct = default)
        {
            var name = (dto.Name ?? string.Empty).Trim();
            if (name.Length is < 3 or > 120)
                return ResponseContract<ReportTemplateDto>.Invalid("El nombre debe tener entre 3 y 120 caracteres.");
            var components = dto.Components ?? new List<ReportComponentDto>();
            if (components.Count == 0)
                return ResponseContract<ReportTemplateDto>.Invalid("Arrastra al menos un componente a la hoja.");
            if (components.Count > 20)
                return ResponseContract<ReportTemplateDto>.Invalid("Máximo 20 componentes por informe.");
            foreach (var c in components)
            {
                if (!ReportCatalog.IsValid(c.Type))
                    return ResponseContract<ReportTemplateDto>.Invalid($"Componente no válido: {c.Type}.");
                c.Title = Clean(c.Title, 120);
                c.Text = Clean(c.Text, 2000);
                if (c.Limit is < 1 or > 100) c.Limit = null;
            }

            ReportTemplate? row;
            if (id is { } existing)
            {
                row = await context.ReportTemplates.FirstOrDefaultAsync(t => t.ReportTemplateId == existing, ct);
                if (row == null) return ResponseContract<ReportTemplateDto>.NotFound("La plantilla no existe.");
                row.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                row = new ReportTemplate();
                context.ReportTemplates.Add(row);
            }
            row.Name = name;
            row.Description = Clean(dto.Description, 300);
            row.ComponentsJson = JsonSerializer.Serialize(components, Json);
            row.UpdatedById = actorId;
            if (dto.IsDefault)
            {
                // Solo una plantilla estándar: se desmarcan las demás.
                foreach (var other in await context.ReportTemplates.Where(t => t.IsDefault && t.ReportTemplateId != row.ReportTemplateId).ToListAsync(ct))
                    other.IsDefault = false;
            }
            row.IsDefault = dto.IsDefault;
            await context.SaveChangesAsync(ct);
            return ResponseContract<ReportTemplateDto>.Ok(ToDto(row), id == null ? "Plantilla creada" : "Plantilla actualizada");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid id, CancellationToken ct = default)
        {
            var row = await context.ReportTemplates.FirstOrDefaultAsync(t => t.ReportTemplateId == id, ct);
            if (row == null) return ResponseContract<bool>.NotFound("La plantilla no existe.");
            context.ReportTemplates.Remove(row);
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Plantilla eliminada");
        }

        public async Task<ReportTemplateDto> EffectiveAsync(Guid? templateId, CancellationToken ct = default)
        {
            ReportTemplate? row = null;
            if (templateId is { } id && id != Guid.Empty)
                row = await context.ReportTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.ReportTemplateId == id, ct);
            row ??= await context.ReportTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.IsDefault, ct);
            return row == null ? ReportCatalog.BuiltIn() : ToDto(row);
        }

        private static ReportTemplateDto ToDto(ReportTemplate t) => new()
        {
            ReportTemplateId = t.ReportTemplateId,
            Name = t.Name,
            Description = t.Description,
            IsDefault = t.IsDefault,
            IsBuiltIn = false,
            Components = Parse(t.ComponentsJson),
            UpdatedAt = DateTime.SpecifyKind(t.UpdatedAt ?? t.CreatedAt, DateTimeKind.Utc),
        };

        private static List<ReportComponentDto> Parse(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<List<ReportComponentDto>>(json, Json) ?? new();
            }
            catch (JsonException)
            {
                return new();
            }
        }

        private static string? Clean(string? text, int max)
        {
            var t = text?.Trim();
            if (string.IsNullOrEmpty(t)) return null;
            return t.Length > max ? t[..max] : t;
        }
    }
}
