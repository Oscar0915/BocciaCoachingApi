using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Rankings
{
    // ── Respuesta pública de World Boccia (solo lo que se usa) ───────────────

    public sealed class WorldBocciaRanking
    {
        /// <summary>ES: "2026 - 31st December": el periodo, no la fecha de los datos.</summary>
        public string? Name { get; set; }
        public DateTime? Date { get; set; }
        public DateTime? Published { get; set; }
        public DateTime? Updated { get; set; }
        public List<WorldBocciaGroup> Grouped { get; set; } = new();
    }

    public sealed class WorldBocciaGroup
    {
        public string? Key { get; set; }
        public List<WorldBocciaRow> Value { get; set; } = new();
    }

    public sealed class WorldBocciaRow
    {
        public string? Name { get; set; }
        public string? Country { get; set; }
        public string? Ioc { get; set; }
        public decimal? Total { get; set; }
        /// <summary>ES: 1 a 4 = BC1 a BC4; 5 = parejas BC3; 6 = parejas BC4; 7 = equipos.</summary>
        public int Classification { get; set; }
        /// <summary>ES: 1 = masculino; 2 = femenino; 0 = parejas y equipos.</summary>
        public int Gender { get; set; }
        public int? Position { get; set; }
    }

    public sealed class RankingImportListDto
    {
        public string Event { get; set; } = string.Empty;
        public string Branch { get; set; } = "unica";
        public int Rows { get; set; }
        /// <summary>ES: created | exists (ya estaba cargada con esa fecha) | failed</summary>
        public string Result { get; set; } = "created";
        public string? Error { get; set; }
    }

    public sealed class RankingImportDto
    {
        public DateTime RankingDate { get; set; }
        public string? Name { get; set; }
        public List<RankingImportListDto> Lists { get; set; } = new();
        /// <summary>ES: Borradores del mundial con esa fecha, listos para publicar.</summary>
        public int Drafts { get; set; }
    }

    public sealed class PublishWorldRankingDto
    {
        public DateTime? RankingDate { get; set; }
        public bool Notify { get; set; }
    }

    /// <summary>ES: Lee el ranking mundial vigente que World Boccia publica en worldboccia.io/rankings.</summary>
    public interface IWorldBocciaClient
    {
        Task<WorldBocciaRanking?> CurrentAsync(CancellationToken ct = default);
    }

    public sealed class WorldBocciaClient(HttpClient http) : IWorldBocciaClient
    {
        public const string Url = "https://worldboccia-api.azurewebsites.net/api/public/rankings";
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

        public async Task<WorldBocciaRanking?> CurrentAsync(CancellationToken ct = default)
            => await http.GetFromJsonAsync<WorldBocciaRanking>(Url, Options, ct);
    }

    public interface IWorldBocciaImportService
    {
        /// <summary>ES: Trae las 11 listas como borradores. Las que ya estén cargadas con esa fecha se dejan igual.</summary>
        Task<ResponseContract<RankingImportDto>> ImportAsync(Guid actorId, CancellationToken ct = default);

        /// <summary>ES: Publica de una vez los borradores del mundial de una fecha.</summary>
        Task<ResponseContract<int>> PublishAsync(Guid actorId, PublishWorldRankingDto dto, CancellationToken ct = default);
    }

    public sealed class WorldBocciaImportService(
        ApplicationDbContext context, IWorldBocciaClient client, IAdminRankingService rankings,
        ILogger<WorldBocciaImportService> logger) : IWorldBocciaImportService
    {
        public const string Source = "World Boccia";
        public const string PageUrl = "https://worldboccia.io/rankings";
        private const string Unavailable = "World Boccia no respondió o cambió su formato. Intenta más tarde o carga la lista desde un archivo.";

        public async Task<ResponseContract<RankingImportDto>> ImportAsync(Guid actorId, CancellationToken ct = default)
        {
            WorldBocciaRanking? data;
            try
            {
                data = await client.CurrentAsync(ct);
            }
            catch (Exception e) when (e is HttpRequestException or JsonException or NotSupportedException ||
                                      (e is OperationCanceledException && !ct.IsCancellationRequested))
            {
                logger.LogWarning(e, "No se pudo leer el ranking de World Boccia");
                return ResponseContract<RankingImportDto>.Invalid(Unavailable);
            }
            // La fecha es la de su última corrección: si la cambian, se carga como una actualización nueva.
            var lists = data == null ? new() : Lists(data);
            if (lists.Count == 0 || (data!.Updated ?? data.Published ?? data.Date) is not { } updated)
                return ResponseContract<RankingImportDto>.Invalid(Unavailable);

            var result = new RankingImportDto { RankingDate = updated.ToUniversalTime().Date, Name = data.Name };
            foreach (var (ev, branch, rows) in lists)
            {
                var item = new RankingImportListDto { Event = ev, Branch = branch, Rows = rows.Count };
                var saved = await rankings.SaveAsync(actorId, null, new SaveRankingDto
                {
                    Scope = "world", Event = ev, Branch = branch, RankingDate = result.RankingDate,
                    Source = Source, SourceUrl = PageUrl, Rows = rows,
                }, ct);
                if (!saved.Success)
                {
                    item.Result = saved.Status == ResultStatus.Conflict ? "exists" : "failed";
                    if (item.Result == "failed") item.Error = saved.Message;
                    // Lo que no se guardó no debe colarse en la lista siguiente.
                    context.ChangeTracker.Clear();
                }
                result.Lists.Add(item);
            }
            result.Drafts = (await DraftsAsync(result.RankingDate, ct)).Count;
            var created = result.Lists.Count(l => l.Result == "created");
            return ResponseContract<RankingImportDto>.Ok(result, created == 0
                ? "Ya tenías la última actualización de World Boccia"
                : $"Se cargaron {created} listas en borrador");
        }

        public async Task<ResponseContract<int>> PublishAsync(Guid actorId, PublishWorldRankingDto dto, CancellationToken ct = default)
        {
            if (dto.RankingDate is not { } date) return ResponseContract<int>.Invalid("Escribe la fecha del ranking.");
            var drafts = await DraftsAsync(date.Date, ct);
            if (drafts.Count == 0) return ResponseContract<int>.Invalid("No hay borradores del mundial con esa fecha.");
            var published = 0;
            foreach (var id in drafts)
                if ((await rankings.PublishAsync(actorId, id, new PublishRankingDto { Notify = dto.Notify }, ct)).Success) published++;
            return ResponseContract<int>.Ok(published, $"Se publicaron {published} listas");
        }

        private async Task<List<Guid>> DraftsAsync(DateTime date, CancellationToken ct)
            => await context.RankingPublications.AsNoTracking()
                .Where(p => p.Scope == "world" && p.Status == "draft" && p.RankingDate == date)
                .OrderBy(p => p.Event).ThenBy(p => p.Branch).Select(p => p.RankingPublicationId).ToListAsync(ct);

        /// <summary>ES: Pasa la respuesta a nuestras listas; lo que no se reconoce se ignora.</summary>
        public static List<(string Event, string Branch, List<SaveRankingRowDto> Rows)> Lists(WorldBocciaRanking data)
            => data.Grouped.SelectMany(g => g.Value)
                .Where(r => r.Position is >= 1 and <= 9999)
                .Select(r => (Key: KeyOf(r.Classification, r.Gender), Row: r))
                .Where(x => x.Key != null)
                .GroupBy(x => x.Key!.Value)
                .OrderBy(g => g.Key.Event).ThenBy(g => g.Key.Branch)
                .Select(g => (g.Key.Event, g.Key.Branch, g.OrderBy(x => x.Row.Position).Select(x => new SaveRankingRowDto
                {
                    Position = x.Row.Position,
                    // En parejas y equipos el nombre es el país en inglés: se deja el nuestro, en español.
                    Name = RankingRules.IsIndividual(g.Key.Event) ? x.Row.Name : null,
                    Country = RankingRules.Country(x.Row.Ioc) != null ? x.Row.Ioc : x.Row.Country,
                    Points = x.Row.Total,
                }).ToList())).ToList();

        private static (string Event, string Branch)? KeyOf(int classification, int gender) => (classification, gender) switch
        {
            ( >= 1 and <= 4, 1) => ($"bc{classification}", "masculina"),
            ( >= 1 and <= 4, 2) => ($"bc{classification}", "femenina"),
            (5, _) => ("parejas_bc3", "unica"),
            (6, _) => ("parejas_bc4", "unica"),
            (7, _) => ("equipos", "unica"),
            _ => null,
        };
    }
}
