using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Geo;
using BocciaCoaching.Services.I18n;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Rankings
{
    /// <summary>ES: Back office — carga, revisión y publicación de los rankings.</summary>
    public interface IAdminRankingService
    {
        Task<ResponseContract<List<RankingPublicationDto>>> ListAsync(RankingListQuery query, CancellationToken ct = default);
        Task<ResponseContract<List<RankingCountryDto>>> CountriesAsync(CancellationToken ct = default);
        Task<ResponseContract<AdminRankingDetailDto>> GetAsync(Guid id, CancellationToken ct = default);
        Task<ResponseContract<AdminRankingDetailDto>> SaveAsync(Guid actorId, Guid? id, SaveRankingDto dto, CancellationToken ct = default);
        Task<ResponseContract<AdminRankingDetailDto>> PublishAsync(Guid actorId, Guid id, PublishRankingDto dto, CancellationToken ct = default);
        Task<ResponseContract<AdminRankingDetailDto>> UnpublishAsync(Guid id, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid id, CancellationToken ct = default);
        Task<ResponseContract<AdminRankingDetailDto>> SaveEntryAsync(Guid id, Guid? entryId, SaveRankingRowDto dto, CancellationToken ct = default);
        Task<ResponseContract<AdminRankingDetailDto>> RemoveEntryAsync(Guid id, Guid entryId, CancellationToken ct = default);
        Task<ResponseContract<AdminRankingDetailDto>> LinkAsync(Guid id, Guid entryId, LinkRankingEntryDto dto, CancellationToken ct = default);
        Task<ResponseContract<List<RankingClaimDto>>> ClaimsAsync(CancellationToken ct = default);
        Task<ResponseContract<bool>> ResolveClaimAsync(Guid claimId, ResolveRankingClaimDto dto, CancellationToken ct = default);
    }

    public sealed class AdminRankingService(ApplicationDbContext context, INotifier notifier) : IAdminRankingService
    {
        public const string Target = "ranking";
        private const int MaxRows = 2000;
        private const string Missing = "No existe esa publicación.";

        // ── Consulta ─────────────────────────────────────────────────────────

        public async Task<ResponseContract<List<RankingPublicationDto>>> ListAsync(RankingListQuery query, CancellationToken ct = default)
        {
            var rows = context.RankingPublications.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(query.Scope))
            {
                var scope = query.Scope.Trim().ToLowerInvariant();
                rows = rows.Where(p => p.Scope == scope);
            }
            if (!string.IsNullOrWhiteSpace(query.Country))
            {
                var code = query.Country.Trim().ToUpperInvariant();
                rows = rows.Where(p => p.CountryCode == code);
            }
            if (!string.IsNullOrWhiteSpace(query.Event))
            {
                var ev = query.Event.Trim().ToLowerInvariant();
                rows = rows.Where(p => p.Event == ev);
                if (RankingRules.IsIndividual(ev) && !string.IsNullOrWhiteSpace(query.Branch))
                {
                    var branch = query.Branch.Trim().ToLowerInvariant();
                    rows = rows.Where(p => p.Branch == branch);
                }
            }
            var list = await rows.OrderByDescending(p => p.RankingDate).Take(300).ToListAsync(ct);
            var ids = list.Select(p => p.RankingPublicationId).ToList();
            var counts = (await context.RankingEntries.AsNoTracking().Where(e => ids.Contains(e.RankingPublicationId))
                    .GroupBy(e => e.RankingPublicationId)
                    .Select(g => new { g.Key, Total = g.Count(), Linked = g.Count(e => e.LinkedUserId != null) }).ToListAsync(ct))
                .ToDictionary(c => c.Key);
            var current = CurrentIds(list);
            return ResponseContract<List<RankingPublicationDto>>.Ok(list.Select(p =>
            {
                var dto = Fill(new RankingPublicationDto(), p, current.Contains(p.RankingPublicationId));
                if (counts.TryGetValue(p.RankingPublicationId, out var c)) (dto.EntryCount, dto.LinkedCount) = (c.Total, c.Linked);
                return dto;
            }).ToList());
        }

        public async Task<ResponseContract<List<RankingCountryDto>>> CountriesAsync(CancellationToken ct = default)
        {
            var publications = await context.RankingPublications.AsNoTracking().ToListAsync(ct);
            var current = CurrentIds(publications);
            var counts = await context.RankingEntries.AsNoTracking()
                .Where(e => current.Contains(e.RankingPublicationId))
                .GroupBy(e => new { e.RankingPublicationId, e.CountryCode })
                .Select(g => new { g.Key.RankingPublicationId, g.Key.CountryCode, Total = g.Count() }).ToListAsync(ct);
            var inApp = (await context.Users.AsNoTracking()
                    .Where(u => u.CountryCode != null && u.DeletedAt == null &&
                                context.UserRoles.Any(r => r.UserId == u.UserId && r.RolId == RoleIds.Athlete))
                    .GroupBy(u => u.CountryCode!).Select(g => new { g.Key, Total = g.Count() }).ToListAsync(ct))
                .ToDictionary(x => x.Key, x => x.Total);

            var byId = publications.ToDictionary(p => p.RankingPublicationId);
            var worldRows = counts.Where(c => c.CountryCode != null && byId[c.RankingPublicationId].Scope == "world" &&
                                              RankingRules.IsIndividual(byId[c.RankingPublicationId].Event)).ToList();
            var own = publications.Where(p => p.Scope == "country").ToLookup(p => p.CountryCode);
            var codes = own.Select(g => g.Key).Concat(worldRows.Select(c => c.CountryCode!)).Concat(inApp.Keys).Distinct();
            var result = new List<RankingCountryDto>();
            foreach (var code in codes)
            {
                var country = GeoCatalog.Current.Country(code);
                if (country == null) continue;
                var mine = own[code].Where(p => current.Contains(p.RankingPublicationId)).ToList();
                var fromWorld = worldRows.Where(c => c.CountryCode == code).ToList();
                var ids = mine.Select(p => p.RankingPublicationId).ToHashSet();
                var isOwn = mine.Count > 0;
                result.Add(new RankingCountryDto
                {
                    Code = country.Code,
                    Name = country.Name,
                    Origin = isOwn ? "own" : fromWorld.Count > 0 ? "world" : "none",
                    EventsTotal = RankingRules.TotalLists,
                    EventsWithData = isOwn ? mine.Count : fromWorld.Count,
                    LastDate = isOwn ? mine.Max(p => p.RankingDate)
                        : fromWorld.Count > 0 ? fromWorld.Max(c => byId[c.RankingPublicationId].RankingDate) : null,
                    AthletesInList = isOwn ? counts.Where(c => ids.Contains(c.RankingPublicationId)).Sum(c => c.Total) : fromWorld.Sum(c => c.Total),
                    AthletesInApp = inApp.GetValueOrDefault(code),
                    Drafts = own[code].Count(p => p.Status == "draft"),
                });
            }
            var order = new[] { "own", "world", "none" };
            return ResponseContract<List<RankingCountryDto>>.Ok(result
                .OrderBy(r => Array.IndexOf(order, r.Origin)).ThenByDescending(r => r.AthletesInApp).ThenBy(r => r.Name).ToList());
        }

        public async Task<ResponseContract<AdminRankingDetailDto>> GetAsync(Guid id, CancellationToken ct = default)
        {
            var p = await context.RankingPublications.AsNoTracking().FirstOrDefaultAsync(x => x.RankingPublicationId == id, ct);
            return p == null ? ResponseContract<AdminRankingDetailDto>.NotFound(Missing)
                : ResponseContract<AdminRankingDetailDto>.Ok(await DetailAsync(p, ct));
        }

        // ── Carga ────────────────────────────────────────────────────────────

        public async Task<ResponseContract<AdminRankingDetailDto>> SaveAsync(Guid actorId, Guid? id, SaveRankingDto dto, CancellationToken ct = default)
        {
            RankingPublication? p = null;
            if (id is { } existing)
            {
                p = await context.RankingPublications.FirstOrDefaultAsync(x => x.RankingPublicationId == existing, ct);
                if (p == null) return ResponseContract<AdminRankingDetailDto>.NotFound(Missing);
                if (p.Status != "draft" && dto.Rows != null)
                    return Bad("Para reemplazar toda la lista, primero devuélvela a borrador.");
            }

            // La prueba y el país se eligen al crear: cambiarlos después mezclaría los históricos.
            var scope = p?.Scope ?? (dto.Scope ?? "").Trim().ToLowerInvariant();
            if (scope is not ("world" or "country")) return Bad("Elige si el ranking es mundial o de un país.");
            var country = scope == "country" ? GeoCatalog.Current.Country(p?.CountryCode ?? dto.Country) : null;
            if (scope == "country" && country == null) return Bad("Elige el país del ranking.");
            var ev = p?.Event ?? (dto.Event ?? "").Trim().ToLowerInvariant();
            if (!RankingRules.IsEvent(ev)) return Bad("Categoría no válida.");
            var branch = p?.Branch ?? (RankingRules.IsIndividual(ev) ? (dto.Branch ?? "").Trim().ToLowerInvariant() : "unica");
            if (RankingRules.IsIndividual(ev) && branch is not ("femenina" or "masculina")) return Bad("Elige la rama femenina o masculina.");

            if (dto.RankingDate is not { } date) return Bad("Escribe la fecha del ranking.");
            date = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified);
            if (date.Year < 2000 || date > DateTime.UtcNow.Date.AddDays(1)) return Bad("La fecha del ranking no puede ser futura.");
            var source = Clip(dto.Source, 150);
            if (source == null) return Bad("Escribe la fuente del ranking.");
            var url = Clip(dto.SourceUrl, 500);
            if (url != null && !(Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "https" or "http"))
                return Bad("El enlace de la fuente debe empezar por https://");
            var code = country?.Code ?? "";
            if (await context.RankingPublications.AsNoTracking().AnyAsync(x =>
                    x.Scope == scope && x.CountryCode == code && x.Event == ev && x.Branch == branch &&
                    x.RankingDate == date && (id == null || x.RankingPublicationId != id), ct))
                return ResponseContract<AdminRankingDetailDto>.Conflict("Ya hay una publicación de esta prueba con esa fecha.");

            var entries = new List<RankingEntry>();
            if (dto.Rows != null)
            {
                if (dto.Rows.Count > MaxRows) return Bad($"La lista no puede pasar de {MaxRows} filas.");
                for (var i = 0; i < dto.Rows.Count; i++)
                {
                    var entry = new RankingEntry { SortOrder = i };
                    if (Apply(entry, dto.Rows[i], scope, code, ev) is { } error) return Bad($"Fila {i + 1}: {error}");
                    entries.Add(entry);
                }
            }
            if (p == null && entries.Count == 0) return Bad("Agrega al menos una fila.");

            var now = DateTime.UtcNow;
            if (p == null)
            {
                p = new RankingPublication { Scope = scope, CountryCode = code, Event = ev, Branch = branch, CreatedById = actorId, CreatedAt = now };
                context.RankingPublications.Add(p);
            }
            else p.UpdatedAt = now;
            p.RankingDate = date;
            p.Source = source;
            p.SourceUrl = url;
            if (dto.Rows != null)
            {
                var old = await context.RankingEntries.Where(e => e.RankingPublicationId == p.RankingPublicationId).ToListAsync(ct);
                // Lo ya confirmado se conserva: primero de esta misma lista y, si no, de las demás fechas.
                var known = old.Concat(await SiblingEntriesAsync(p, ct)).Where(e => e.LinkedUserId != null || e.LinkDismissed).ToList();
                var taken = new HashSet<Guid>();
                foreach (var entry in entries)
                {
                    entry.RankingPublicationId = p.RankingPublicationId;
                    var match = known.FirstOrDefault(k => RankingRules.Key(k) == RankingRules.Key(entry));
                    if (match?.LinkedUserId is { } user) { if (taken.Add(user)) entry.LinkedUserId = user; }
                    else if (match != null) entry.LinkDismissed = true;
                }
                context.RankingEntries.RemoveRange(old);
                context.RankingEntries.AddRange(entries);
            }
            await context.SaveChangesAsync(ct);
            return ResponseContract<AdminRankingDetailDto>.Ok(await DetailAsync(p, ct), "Ranking guardado");
        }

        public async Task<ResponseContract<AdminRankingDetailDto>> PublishAsync(Guid actorId, Guid id, PublishRankingDto dto, CancellationToken ct = default)
        {
            var p = await context.RankingPublications.FirstOrDefaultAsync(x => x.RankingPublicationId == id, ct);
            if (p == null) return ResponseContract<AdminRankingDetailDto>.NotFound(Missing);
            if (p.Status == "published") return Bad("Este ranking ya está publicado.");
            if (!await context.RankingEntries.AsNoTracking().AnyAsync(e => e.RankingPublicationId == id, ct)) return Bad("Agrega al menos una fila.");
            p.Status = "published";
            p.PublishedAt = p.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);

            var detail = await DetailAsync(p, ct);
            // Al cargar un ranking viejo (para el historial) no se avisa: el puesto vigente no cambió.
            if (dto.Notify && detail.Current) await NotifyAsync(actorId, detail, ct);
            return ResponseContract<AdminRankingDetailDto>.Ok(detail, "Ranking publicado");
        }

        public async Task<ResponseContract<AdminRankingDetailDto>> UnpublishAsync(Guid id, CancellationToken ct = default)
        {
            var p = await context.RankingPublications.FirstOrDefaultAsync(x => x.RankingPublicationId == id, ct);
            if (p == null) return ResponseContract<AdminRankingDetailDto>.NotFound(Missing);
            p.Status = "draft";
            p.PublishedAt = null;
            p.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<AdminRankingDetailDto>.Ok(await DetailAsync(p, ct), "El ranking volvió a borrador");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid id, CancellationToken ct = default)
        {
            var p = await context.RankingPublications.FirstOrDefaultAsync(x => x.RankingPublicationId == id, ct);
            if (p == null) return ResponseContract<bool>.NotFound(Missing);
            if (p.Status == "published") return ResponseContract<bool>.Invalid("Devuelve el ranking a borrador antes de eliminarlo.");
            context.RankingClaims.RemoveRange(await context.RankingClaims.Where(c => c.RankingPublicationId == id).ToListAsync(ct));
            context.RankingEntries.RemoveRange(await context.RankingEntries.Where(e => e.RankingPublicationId == id).ToListAsync(ct));
            context.RankingPublications.Remove(p);
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Borrador eliminado");
        }

        public async Task<ResponseContract<AdminRankingDetailDto>> SaveEntryAsync(Guid id, Guid? entryId, SaveRankingRowDto dto, CancellationToken ct = default)
        {
            var p = await context.RankingPublications.FirstOrDefaultAsync(x => x.RankingPublicationId == id, ct);
            if (p == null) return ResponseContract<AdminRankingDetailDto>.NotFound(Missing);
            RankingEntry? entry;
            if (entryId is { } existing)
            {
                entry = await context.RankingEntries.FirstOrDefaultAsync(e => e.RankingEntryId == existing && e.RankingPublicationId == id, ct);
                if (entry == null) return ResponseContract<AdminRankingDetailDto>.NotFound("No existe esa fila.");
            }
            else
            {
                var count = await context.RankingEntries.CountAsync(e => e.RankingPublicationId == id, ct);
                if (count >= MaxRows) return Bad($"La lista no puede pasar de {MaxRows} filas.");
                entry = new RankingEntry { RankingPublicationId = id, SortOrder = count };
            }
            if (Apply(entry, dto, p.Scope, p.CountryCode, p.Event) is { } error)
            {
                context.ChangeTracker.Clear();
                return Bad(error);
            }
            if (entryId == null) context.RankingEntries.Add(entry);
            p.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<AdminRankingDetailDto>.Ok(await DetailAsync(p, ct), "Fila guardada");
        }

        public async Task<ResponseContract<AdminRankingDetailDto>> RemoveEntryAsync(Guid id, Guid entryId, CancellationToken ct = default)
        {
            var p = await context.RankingPublications.FirstOrDefaultAsync(x => x.RankingPublicationId == id, ct);
            var entry = await context.RankingEntries.FirstOrDefaultAsync(e => e.RankingEntryId == entryId && e.RankingPublicationId == id, ct);
            if (p == null || entry == null) return ResponseContract<AdminRankingDetailDto>.NotFound("No existe esa fila.");
            context.RankingClaims.RemoveRange(await context.RankingClaims.Where(c => c.RankingEntryId == entryId).ToListAsync(ct));
            context.RankingEntries.Remove(entry);
            p.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<AdminRankingDetailDto>.Ok(await DetailAsync(p, ct), "Fila eliminada");
        }

        // ── Vincular con la cuenta del atleta ────────────────────────────────

        public async Task<ResponseContract<AdminRankingDetailDto>> LinkAsync(Guid id, Guid entryId, LinkRankingEntryDto dto, CancellationToken ct = default)
        {
            var p = await context.RankingPublications.FirstOrDefaultAsync(x => x.RankingPublicationId == id, ct);
            var entry = await context.RankingEntries.FirstOrDefaultAsync(e => e.RankingEntryId == entryId && e.RankingPublicationId == id, ct);
            if (p == null || entry == null) return ResponseContract<AdminRankingDetailDto>.NotFound("No existe esa fila.");
            if (dto.UserId is { } userId)
            {
                if (await SetLinkAsync(p, entry, userId, ct) is { } error) return Bad(error);
            }
            else
            {
                entry.LinkedUserId = null;
                entry.LinkDismissed = true;
            }
            await context.SaveChangesAsync(ct);
            return ResponseContract<AdminRankingDetailDto>.Ok(await DetailAsync(p, ct),
                dto.UserId == null ? "Vínculo quitado" : "Atleta vinculado");
        }

        public async Task<ResponseContract<List<RankingClaimDto>>> ClaimsAsync(CancellationToken ct = default)
        {
            var rows = await (from c in context.RankingClaims.AsNoTracking()
                              join e in context.RankingEntries.AsNoTracking() on c.RankingEntryId equals e.RankingEntryId
                              join p in context.RankingPublications.AsNoTracking() on c.RankingPublicationId equals p.RankingPublicationId
                              where c.Status == "pending"
                              orderby c.CreatedAt
                              select new { Claim = c, Entry = e, Publication = p }).Take(200).ToListAsync(ct);
            var accounts = await AccountsAsync(rows.Select(r => r.Claim.UserId).Distinct().ToList(), ct);
            return ResponseContract<List<RankingClaimDto>>.Ok(rows.Where(r => accounts.ContainsKey(r.Claim.UserId)).Select(r => new RankingClaimDto
            {
                ClaimId = r.Claim.RankingClaimId,
                EntryId = r.Entry.RankingEntryId,
                PublicationId = r.Publication.RankingPublicationId,
                Scope = r.Publication.Scope,
                CountryName = GeoCatalog.Current.Country(r.Publication.CountryCode)?.Name,
                Event = r.Publication.Event,
                Branch = r.Publication.Branch,
                RankingDate = r.Publication.RankingDate,
                Position = r.Entry.Position,
                EntryName = r.Entry.Name,
                EntryCountryName = GeoCatalog.Current.Country(r.Entry.CountryCode)?.Name ?? r.Entry.CountryText,
                Account = accounts[r.Claim.UserId],
                CreatedAt = DateTime.SpecifyKind(r.Claim.CreatedAt, DateTimeKind.Utc),
            }).ToList());
        }

        public async Task<ResponseContract<bool>> ResolveClaimAsync(Guid claimId, ResolveRankingClaimDto dto, CancellationToken ct = default)
        {
            var claim = await context.RankingClaims.FirstOrDefaultAsync(c => c.RankingClaimId == claimId && c.Status == "pending", ct);
            if (claim == null) return ResponseContract<bool>.NotFound("Ese aviso ya se resolvió.");
            if (dto.Accept)
            {
                var entry = await context.RankingEntries.FirstOrDefaultAsync(e => e.RankingEntryId == claim.RankingEntryId, ct);
                var p = await context.RankingPublications.FirstOrDefaultAsync(x => x.RankingPublicationId == claim.RankingPublicationId, ct);
                if (entry == null || p == null) return ResponseContract<bool>.NotFound("No existe esa fila.");
                if (await SetLinkAsync(p, entry, claim.UserId, ct) is { } error) return ResponseContract<bool>.Invalid(error);
            }
            claim.Status = dto.Accept ? "accepted" : "rejected";
            claim.ResolvedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, dto.Accept ? "Atleta vinculado" : "Aviso descartado");
        }

        /// <summary>
        /// ES: Vincula la fila y la misma persona en las demás fechas de esa lista (para que se vea su cambio
        /// de puesto y no haya que confirmarla otra vez). Devuelve el error, o null si quedó.
        /// </summary>
        private async Task<string?> SetLinkAsync(RankingPublication p, RankingEntry entry, Guid userId, CancellationToken ct)
        {
            if (!RankingRules.IsIndividual(p.Event)) return "En parejas y equipos aparece el país, no se vincula una cuenta.";
            var valid = await context.Users.AsNoTracking().AnyAsync(u => u.UserId == userId && u.DeletedAt == null &&
                context.UserRoles.Any(r => r.UserId == u.UserId && r.RolId == RoleIds.Athlete), ct);
            if (!valid) return "Elige una cuenta de atleta activa.";
            if (await context.RankingEntries.AsNoTracking().AnyAsync(e =>
                    e.RankingPublicationId == p.RankingPublicationId && e.LinkedUserId == userId && e.RankingEntryId != entry.RankingEntryId, ct))
                return "Esa cuenta ya está vinculada con otra fila de esta lista.";
            entry.LinkedUserId = userId;
            entry.LinkDismissed = false;

            var key = RankingRules.Key(entry);
            var siblings = await SiblingEntriesAsync(p, ct);
            var already = siblings.Where(s => s.LinkedUserId == userId).Select(s => s.RankingPublicationId).ToHashSet();
            foreach (var s in siblings.Where(s => s.LinkedUserId == null && RankingRules.Key(s) == key))
                if (already.Add(s.RankingPublicationId)) { s.LinkedUserId = userId; s.LinkDismissed = false; }

            // Los avisos de esa fila, y los del mismo atleta en esta lista, quedan resueltos.
            var claims = await context.RankingClaims.Where(c => c.Status == "pending" &&
                (c.RankingEntryId == entry.RankingEntryId ||
                 (c.UserId == userId && c.RankingPublicationId == p.RankingPublicationId))).ToListAsync(ct);
            foreach (var c in claims)
            {
                c.Status = c.UserId == userId ? "accepted" : "rejected";
                c.ResolvedAt = DateTime.UtcNow;
            }
            return null;
        }

        /// <summary>ES: Filas de las otras fechas de la misma lista, de la más reciente a la más antigua.</summary>
        private async Task<List<RankingEntry>> SiblingEntriesAsync(RankingPublication p, CancellationToken ct)
        {
            var ids = await context.RankingPublications.AsNoTracking()
                .Where(x => x.Scope == p.Scope && x.CountryCode == p.CountryCode && x.Event == p.Event && x.Branch == p.Branch &&
                            x.RankingPublicationId != p.RankingPublicationId)
                .OrderByDescending(x => x.RankingDate).Take(12).Select(x => x.RankingPublicationId).ToListAsync(ct);
            var entries = await context.RankingEntries.Where(e => ids.Contains(e.RankingPublicationId)).ToListAsync(ct);
            return entries.OrderBy(e => ids.IndexOf(e.RankingPublicationId)).ToList();
        }

        // ── Apoyo ────────────────────────────────────────────────────────────

        private static ResponseContract<AdminRankingDetailDto> Bad(string message) => ResponseContract<AdminRankingDetailDto>.Invalid(message);

        private static string? Clip(string? text, int max)
        {
            var t = text?.Trim();
            return string.IsNullOrEmpty(t) ? null : t.Length > max ? t[..max] : t;
        }

        /// <summary>ES: Pasa los datos a la fila; devuelve el error, o null si está bien.</summary>
        private static string? Apply(RankingEntry entry, SaveRankingRowDto row, string scope, string listCountry, string ev)
        {
            if (row.Position is not (>= 1 and <= 9999)) return "el puesto debe ser un número entre 1 y 9999.";
            if (row.Points is < 0 or > 9_999_999) return "los puntos no son válidos.";
            var country = scope == "country" ? GeoCatalog.Current.Country(listCountry) : RankingRules.Country(row.Country);
            var text = country == null ? Clip(row.Country, 80) : null;
            var name = Clip(row.Name, 200);
            // En parejas y equipos muchas listas traen solo el país.
            if (name == null && !RankingRules.IsIndividual(ev)) name = country?.Name ?? text;
            if (name == null) return "falta el nombre.";
            entry.Position = row.Position.Value;
            entry.Name = name;
            entry.CountryCode = country?.Code;
            entry.CountryText = text;
            entry.Region = Clip(row.Region, 120);
            entry.Points = row.Points is { } pts ? Math.Round(pts, 2) : null;
            return null;
        }

        private static HashSet<Guid> CurrentIds(IEnumerable<RankingPublication> publications)
            => publications.Where(p => p.Status == "published")
                .GroupBy(p => new { p.Scope, p.CountryCode, p.Event, p.Branch })
                .Select(g => g.OrderByDescending(p => p.RankingDate).First().RankingPublicationId).ToHashSet();

        private static T Fill<T>(T dto, RankingPublication p, bool current) where T : RankingPublicationDto
        {
            dto.PublicationId = p.RankingPublicationId;
            dto.Scope = p.Scope;
            dto.CountryCode = p.CountryCode.Length == 0 ? null : p.CountryCode;
            dto.CountryName = GeoCatalog.Current.Country(p.CountryCode)?.Name;
            dto.Event = p.Event;
            dto.Branch = p.Branch;
            dto.RankingDate = p.RankingDate;
            dto.Source = p.Source;
            dto.SourceUrl = p.SourceUrl;
            dto.Status = p.Status;
            dto.Current = current;
            dto.PublishedAt = p.PublishedAt is { } at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null;
            return dto;
        }

        private async Task<AdminRankingDetailDto> DetailAsync(RankingPublication p, CancellationToken ct)
        {
            var newer = await context.RankingPublications.AsNoTracking().AnyAsync(x =>
                x.Scope == p.Scope && x.CountryCode == p.CountryCode && x.Event == p.Event && x.Branch == p.Branch &&
                x.Status == "published" && x.RankingDate > p.RankingDate, ct);
            var previousId = await context.RankingPublications.AsNoTracking()
                .Where(x => x.Scope == p.Scope && x.CountryCode == p.CountryCode && x.Event == p.Event && x.Branch == p.Branch &&
                            x.Status == "published" && x.RankingDate < p.RankingDate)
                .OrderByDescending(x => x.RankingDate).Select(x => (Guid?)x.RankingPublicationId).FirstOrDefaultAsync(ct);
            var entries = await context.RankingEntries.AsNoTracking().Where(e => e.RankingPublicationId == p.RankingPublicationId).ToListAsync(ct);
            var previous = previousId is { } prev
                ? await context.RankingEntries.AsNoTracking().Where(e => e.RankingPublicationId == prev).ToListAsync(ct) : null;
            var ranked = RankingRules.Rank(entries, previous);
            var linked = entries.Where(e => e.LinkedUserId != null).Select(e => e.LinkedUserId!.Value).Distinct().ToList();
            var accounts = await AccountsAsync(linked, ct);
            var candidates = await CandidatesAsync(p, entries, linked, ct);

            var dto = Fill(new AdminRankingDetailDto(), p, p.Status == "published" && !newer);
            dto.EntryCount = entries.Count;
            dto.LinkedCount = linked.Count;
            dto.Entries = ranked.Select(r => new AdminRankingEntryDto
            {
                EntryId = r.Entry.RankingEntryId,
                Position = r.Position,
                Name = r.Entry.Name,
                CountryCode = r.Entry.CountryCode,
                CountryName = GeoCatalog.Current.Country(r.Entry.CountryCode)?.Name,
                CountryText = r.Entry.CountryText,
                Region = r.Entry.Region,
                Points = r.Entry.Points,
                Movement = r.Movement,
                IsNew = r.IsNew,
                Linked = r.Entry.LinkedUserId is { } user ? accounts.GetValueOrDefault(user) : null,
                Suggestions = r.Entry.LinkedUserId != null || r.Entry.LinkDismissed ? new()
                    : candidates.Where(c => c.Country == r.Entry.CountryCode && RankingRules.SamePerson(r.Entry.Name, c.Account.Name))
                        .Select(c => c.Account).Take(4).ToList(),
            }).ToList();
            return dto;
        }

        /// <summary>ES: Atletas de los países de la lista que aún no están vinculados en ella y podrían competir en esa rama.</summary>
        private async Task<List<(string? Country, RankingAccountDto Account)>> CandidatesAsync(RankingPublication p, List<RankingEntry> entries, List<Guid> linked, CancellationToken ct)
        {
            if (!RankingRules.IsIndividual(p.Event)) return new();
            var countries = entries.Where(e => e.LinkedUserId == null && !e.LinkDismissed && e.CountryCode != null)
                .Select(e => e.CountryCode!).Distinct().ToList();
            if (countries.Count == 0) return new();
            var users = await context.Users.AsNoTracking()
                .Where(u => u.CountryCode != null && countries.Contains(u.CountryCode) && u.DeletedAt == null &&
                            !linked.Contains(u.UserId) &&
                            context.UserRoles.Any(r => r.UserId == u.UserId && r.RolId == RoleIds.Athlete))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Email, u.Category, u.Gender, u.CountryCode, u.SubdivisionCode })
                .ToListAsync(ct);
            return users.Where(u => RankingRules.BranchOf(u.Gender) is not { } b || b == p.Branch)
                .OrderByDescending(u => RankingRules.EventOf(u.Category) == p.Event)
                .Select(u => (u.CountryCode, Account(u.UserId, u.FirstName, u.LastName, u.Email, u.Category, u.CountryCode, u.SubdivisionCode))).ToList();
        }

        private async Task<Dictionary<Guid, RankingAccountDto>> AccountsAsync(List<Guid> ids, CancellationToken ct)
        {
            if (ids.Count == 0) return new();
            return (await context.Users.AsNoTracking().Where(u => ids.Contains(u.UserId))
                    .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Email, u.Category, u.CountryCode, u.SubdivisionCode }).ToListAsync(ct))
                .ToDictionary(u => u.UserId, u => Account(u.UserId, u.FirstName, u.LastName, u.Email, u.Category, u.CountryCode, u.SubdivisionCode));
        }

        private static RankingAccountDto Account(Guid id, string? first, string? last, string? email, string? category, string? country, string? subdivision)
        {
            var name = $"{first} {last}".Trim();
            return new RankingAccountDto
            {
                UserId = id,
                Name = name.Length > 0 ? name : email ?? "—",
                Email = email,
                Category = category,
                Place = string.Join(", ", new[] { GeoCatalog.Current.Subdivision(subdivision)?.Name, GeoCatalog.Current.Country(country)?.Name }
                    .Where(s => !string.IsNullOrEmpty(s))),
            };
        }

        private async Task NotifyAsync(Guid actorId, AdminRankingDetailDto detail, CancellationToken ct)
        {
            var rows = detail.Entries.Where(e => e.Linked != null).ToList();
            if (rows.Count == 0) return;
            var ids = rows.Select(r => r.Linked!.UserId).ToList();
            var languages = (await context.Users.AsNoTracking().Where(u => ids.Contains(u.UserId))
                .Select(u => new { u.UserId, u.Language }).ToListAsync(ct)).ToDictionary(u => u.UserId, u => ServerTexts.Normalize(u.Language));
            foreach (var row in rows)
            {
                var lang = languages.GetValueOrDefault(row.Linked!.UserId, "es");
                await notifier.NotifyAsync(row.Linked.UserId, actorId, NotificationKinds.General,
                    ServerTexts.RankingTitle(lang, detail.Scope == "world"),
                    ServerTexts.RankingBody(lang, row.Position, detail.EntryCount, row.Movement, detail.Event.ToUpperInvariant(), detail.Branch == "femenina"),
                    detail.PublicationId, ct, Target);
            }
        }
    }
}
