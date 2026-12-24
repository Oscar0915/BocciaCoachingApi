using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Geo;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Rankings
{
    /// <summary>
    /// ES: Ranking que ven los usuarios en la app. Nunca devuelve correos ni qué cuentas están vinculadas:
    /// solo marca la fila propia y las de los atletas de quien consulta.
    /// </summary>
    public interface IRankingService
    {
        Task<ResponseContract<MyRankingDto>> MineAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<RankingBoardDto>> BoardAsync(Guid userId, bool isAthlete, string? scope, string? ev, string? branch, CancellationToken ct = default);
        Task<ResponseContract<List<AthleteRankingDto>>> MyAthletesAsync(Guid coachId, string? scope, CancellationToken ct = default);
        Task<ResponseContract<bool>> ClaimAsync(Guid userId, Guid entryId, CancellationToken ct = default);
    }

    public sealed class RankingService(ApplicationDbContext context) : IRankingService
    {
        private sealed record Listing(RankingPublication Publication, bool FromWorld, List<RankedEntry> Rows);

        /// <summary>ES: Listas ya leídas en esta petición (el servicio vive lo que dura la petición).</summary>
        private readonly Dictionary<string, Listing?> _cache = new();

        public async Task<ResponseContract<MyRankingDto>> MineAsync(Guid userId, CancellationToken ct = default)
        {
            var me = await context.Users.AsNoTracking().Where(u => u.UserId == userId)
                .Select(u => new { u.CountryCode, u.Category, u.Gender }).FirstOrDefaultAsync(ct);
            if (me == null) return ResponseContract<MyRankingDto>.NotFound("No existe ese usuario.");
            var country = GeoCatalog.Current.Country(me.CountryCode);
            var dto = new MyRankingDto
            {
                CountryCode = country?.Code,
                CountryName = country?.Name,
                Category = me.Category,
                Event = RankingRules.EventOf(me.Category),
                Branch = RankingRules.BranchOf(me.Gender),
                HasRankings = await context.RankingPublications.AsNoTracking().AnyAsync(p => p.Status == "published", ct),
            };
            if (country == null) dto.Missing.Add("country");
            if (dto.Event == null) dto.Missing.Add("category");
            if (dto.Branch == null) dto.Missing.Add("gender");
            if (dto.Event != null && dto.Branch != null)
            {
                dto.World = Spot(await ListingAsync("world", "", dto.Event, dto.Branch, ct), userId);
                if (country != null)
                    dto.Country = Spot(await ListingAsync("country", country.Code, dto.Event, dto.Branch, ct), userId);
            }
            return ResponseContract<MyRankingDto>.Ok(dto);
        }

        public async Task<ResponseContract<RankingBoardDto>> BoardAsync(Guid userId, bool isAthlete, string? scope, string? ev, string? branch, CancellationToken ct = default)
        {
            var s = (scope ?? "world").Trim().ToLowerInvariant();
            if (s is not ("world" or "country")) return ResponseContract<RankingBoardDto>.Invalid("Ranking no válido.");
            var e = (ev ?? "").Trim().ToLowerInvariant();
            if (!RankingRules.IsEvent(e)) return ResponseContract<RankingBoardDto>.Invalid("Categoría no válida.");
            var individual = RankingRules.IsIndividual(e);
            var b = individual ? (branch ?? "").Trim().ToLowerInvariant() : "unica";
            if (individual && b is not ("femenina" or "masculina")) return ResponseContract<RankingBoardDto>.Invalid("Elige la rama femenina o masculina.");

            var code = await context.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.CountryCode).FirstOrDefaultAsync(ct);
            var country = GeoCatalog.Current.Country(code);
            if (s == "country" && country == null)
                return ResponseContract<RankingBoardDto>.Invalid("Completa el país en tu perfil para ver tu ranking nacional.");

            var dto = new RankingBoardDto
            {
                Scope = s,
                CountryCode = s == "country" ? country!.Code : null,
                CountryName = s == "country" ? country!.Name : null,
                Event = e,
                Branch = b,
            };
            var list = await ListingAsync(s, s == "country" ? country!.Code : "", e, b, ct);
            if (list == null) return ResponseContract<RankingBoardDto>.Ok(dto);

            var athletes = (await CoachAthletesAsync(userId, ct)).Keys.ToHashSet();
            dto.RankingDate = list.Publication.RankingDate;
            dto.Source = list.Publication.Source;
            dto.SourceUrl = list.Publication.SourceUrl;
            dto.FromWorld = list.FromWorld;
            dto.Entries = list.Rows.Select(r => new RankingRowDto
            {
                EntryId = r.Entry.RankingEntryId,
                Position = r.Position,
                Name = r.Entry.Name,
                CountryCode = r.Entry.CountryCode,
                CountryName = GeoCatalog.Current.Country(r.Entry.CountryCode)?.Name ?? r.Entry.CountryText,
                Region = r.Entry.Region,
                Points = r.Entry.Points,
                Movement = r.Movement,
                IsNew = r.IsNew,
                Mine = individual
                    ? r.Entry.LinkedUserId == userId
                    : s == "world" && country != null && r.Entry.CountryCode == country.Code,
                MyAthlete = r.Entry.LinkedUserId is { } linked && athletes.Contains(linked),
            }).ToList();
            if (isAthlete && individual && !dto.Entries.Any(x => x.Mine))
            {
                dto.ClaimPending = await context.RankingClaims.AsNoTracking().AnyAsync(c =>
                    c.UserId == userId && c.RankingPublicationId == list.Publication.RankingPublicationId && c.Status == "pending", ct);
                dto.CanClaim = !dto.ClaimPending;
            }
            return ResponseContract<RankingBoardDto>.Ok(dto);
        }

        public async Task<ResponseContract<List<AthleteRankingDto>>> MyAthletesAsync(Guid coachId, string? scope, CancellationToken ct = default)
        {
            var world = (scope ?? "world").Trim().ToLowerInvariant() != "country";
            var athletes = await CoachAthletesAsync(coachId, ct);
            var result = new List<AthleteRankingDto>();
            if (athletes.Count == 0) return ResponseContract<List<AthleteRankingDto>>.Ok(result);
            var ids = athletes.Keys.ToList();
            // Pruebas en las que alguno de ellos aparece vinculado.
            var lists = await (from x in context.RankingEntries.AsNoTracking()
                               join p in context.RankingPublications.AsNoTracking() on x.RankingPublicationId equals p.RankingPublicationId
                               where p.Status == "published" && x.LinkedUserId != null && ids.Contains(x.LinkedUserId.Value)
                               select new { p.Event, p.Branch, UserId = x.LinkedUserId!.Value }).Distinct().ToListAsync(ct);
            foreach (var l in lists)
            {
                var (name, countryCode) = athletes[l.UserId];
                if (!world && countryCode == null) continue;
                var spot = Spot(await ListingAsync(world ? "world" : "country", world ? "" : countryCode!, l.Event, l.Branch, ct), l.UserId);
                if (spot == null) continue;
                result.Add(new AthleteRankingDto
                {
                    AthleteId = l.UserId,
                    Name = name,
                    Event = l.Event,
                    Branch = l.Branch,
                    CountryName = GeoCatalog.Current.Country(countryCode)?.Name,
                    Spot = spot,
                });
            }
            return ResponseContract<List<AthleteRankingDto>>.Ok(result.OrderBy(r => r.Spot.Position).ThenBy(r => r.Name).ToList());
        }

        public async Task<ResponseContract<bool>> ClaimAsync(Guid userId, Guid entryId, CancellationToken ct = default)
        {
            var entry = await context.RankingEntries.AsNoTracking().FirstOrDefaultAsync(e => e.RankingEntryId == entryId, ct);
            var publication = entry == null ? null : await context.RankingPublications.AsNoTracking()
                .FirstOrDefaultAsync(p => p.RankingPublicationId == entry.RankingPublicationId && p.Status == "published", ct);
            if (entry == null || publication == null) return ResponseContract<bool>.NotFound("Esa fila ya no está en el ranking.");
            if (!RankingRules.IsIndividual(publication.Event)) return ResponseContract<bool>.Invalid("En parejas y equipos aparece el país.");
            if (entry.LinkedUserId != null) return ResponseContract<bool>.Conflict("Ese puesto ya está vinculado con una cuenta.");
            if (!await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Athlete, ct))
                return ResponseContract<bool>.Forbidden("Solo los atletas pueden vincularse con el ranking.");
            if (await context.RankingEntries.AsNoTracking().AnyAsync(e => e.RankingPublicationId == publication.RankingPublicationId && e.LinkedUserId == userId, ct))
                return ResponseContract<bool>.Conflict("Ya apareces en este ranking.");

            // Un aviso pendiente por lista: si se equivocó de fila, el nuevo reemplaza al anterior.
            var pending = await context.RankingClaims.FirstOrDefaultAsync(c =>
                c.UserId == userId && c.RankingPublicationId == publication.RankingPublicationId && c.Status == "pending", ct);
            if (pending == null)
            {
                pending = new RankingClaim { UserId = userId, RankingPublicationId = publication.RankingPublicationId };
                context.RankingClaims.Add(pending);
            }
            pending.RankingEntryId = entryId;
            pending.CreatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Recibimos tu aviso. Lo confirmaremos pronto.");
        }

        // ── Lectura ──────────────────────────────────────────────────────────

        private static RankingSpotDto? Spot(Listing? list, Guid userId)
        {
            var row = list?.Rows.FirstOrDefault(r => r.Entry.LinkedUserId == userId);
            return row == null ? null : new RankingSpotDto
            {
                Position = row.Position,
                Total = list!.Rows.Count,
                Points = row.Entry.Points,
                Movement = row.Movement,
                IsNew = row.IsNew,
                RankingDate = list.Publication.RankingDate,
                FromWorld = list.FromWorld,
            };
        }

        /// <summary>
        /// ES: La lista vigente. Un país sin lista propia usa la mundial, solo con sus atletas y numerada
        /// de nuevo (en parejas y equipos no aplica: ahí el mundial trae un puesto por país).
        /// </summary>
        private async Task<Listing?> ListingAsync(string scope, string country, string ev, string branch, CancellationToken ct)
        {
            var key = $"{scope}|{country}|{ev}|{branch}";
            if (_cache.TryGetValue(key, out var cached)) return cached;
            var listing = await ReadAsync(scope, country, ev, branch, null, ct);
            if (listing == null && scope == "country" && RankingRules.IsIndividual(ev))
            {
                listing = await ReadAsync("world", "", ev, branch, country, ct);
                if (listing is { Rows.Count: 0 }) listing = null;
            }
            return _cache[key] = listing;
        }

        private async Task<Listing?> ReadAsync(string scope, string country, string ev, string branch, string? onlyCountry, CancellationToken ct)
        {
            var last = await context.RankingPublications.AsNoTracking()
                .Where(p => p.Scope == scope && p.CountryCode == country && p.Event == ev && p.Branch == branch && p.Status == "published")
                .OrderByDescending(p => p.RankingDate).Take(2).ToListAsync(ct);
            if (last.Count == 0) return null;
            var ids = last.Select(p => p.RankingPublicationId).ToList();
            var entries = await context.RankingEntries.AsNoTracking().Where(e => ids.Contains(e.RankingPublicationId)).ToListAsync(ct);
            var current = entries.Where(e => e.RankingPublicationId == ids[0]);
            var previous = last.Count < 2 ? null : entries.Where(e => e.RankingPublicationId == ids[1]).ToList();
            return new Listing(last[0], onlyCountry != null, RankingRules.Rank(current, previous, onlyCountry));
        }

        /// <summary>ES: Atletas activos de los equipos que dirige o en los que está como entrenador.</summary>
        private async Task<Dictionary<Guid, (string Name, string? Country)>> CoachAthletesAsync(Guid coachId, CancellationToken ct)
        {
            if (!await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == coachId && r.RolId == RoleIds.Coach, ct))
                return new();
            var teams = await context.Teams.AsNoTracking()
                .Where(t => t.Status != false &&
                            (t.CoachId == coachId || context.TeamsUsers.Any(m => m.TeamId == t.TeamId && m.UserId == coachId && m.Status)))
                .Select(t => t.TeamId).ToListAsync(ct);
            var members = await context.TeamsUsers.AsNoTracking()
                .Where(m => teams.Contains(m.TeamId) && m.Status && m.UserId != coachId)
                .Select(m => m.UserId).Distinct().ToListAsync(ct);
            return (await context.Users.AsNoTracking()
                    .Where(u => members.Contains(u.UserId) && u.DeletedAt == null &&
                                context.UserRoles.Any(r => r.UserId == u.UserId && r.RolId == RoleIds.Athlete))
                    .Select(u => new { u.UserId, u.FirstName, u.LastName, u.CountryCode }).ToListAsync(ct))
                .ToDictionary(u => u.UserId, u => ($"{u.FirstName} {u.LastName}".Trim(), u.CountryCode));
        }
    }
}
