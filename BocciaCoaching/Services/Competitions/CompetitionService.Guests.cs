using System.Text.RegularExpressions;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Geo;
using BocciaCoaching.Services.I18n;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Competitions
{
    public sealed class CompetitionGuestDto
    {
        public Guid GuestId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Email { get; set; }
    }

    public sealed class SaveCompetitionGuestDto
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Category { get; set; }
        public string? Email { get; set; }
    }

    /// <summary>ES: Una persona sin cuenta de la competencia y la cuenta que podría ser suya.</summary>
    public sealed class CompetitionMatchDto
    {
        public Guid MatchId { get; set; }

        /// <summary>ES: guest (convocado) | member (participante de la tabla).</summary>
        public string SourceKind { get; set; } = "guest";
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string? Category { get; set; }

        /// <summary>ES: Para un participante de la tabla: su evento, delegación y puesto.</summary>
        public string? Event { get; set; }
        public string? Delegation { get; set; }
        public int? Position { get; set; }

        public Guid CandidateId { get; set; }
        public string CandidateFirstName { get; set; } = string.Empty;
        public string CandidateLastName { get; set; } = string.Empty;
        public string? CandidateCategory { get; set; }
        public string? CandidateTeam { get; set; }
        public DateTime CandidateSince { get; set; }
        public bool SameCategory { get; set; }
    }

    public partial interface ICompetitionService
    {
        Task<ResponseContract<CompetitionDto>> AddGuestAsync(Guid userId, Guid competitionId, SaveCompetitionGuestDto dto, CancellationToken ct = default);
        Task<ResponseContract<CompetitionDto>> RemoveGuestAsync(Guid userId, Guid competitionId, Guid guestId, CancellationToken ct = default);
        Task<ResponseContract<List<CompetitionMatchDto>>> MatchesAsync(Guid userId, Guid competitionId, CancellationToken ct = default);
        Task<ResponseContract<List<CompetitionMatchDto>>> DecideMatchAsync(Guid userId, Guid competitionId, Guid matchId, bool same, CancellationToken ct = default);

        /// <summary>
        /// ES: Al crearse una cuenta de atleta: se une sola a las convocatorias hechas con su correo y,
        /// por el nombre, se avisa a quien gestiona las competencias donde podría estar.
        /// </summary>
        Task OnAccountCreatedAsync(string? email, CancellationToken ct = default);
    }

    /// <summary>ES: Atletas sin cuenta en una competencia y su unión con la cuenta cuando la crean.</summary>
    public sealed partial class CompetitionService
    {
        private const int MaxGuests = 100;
        private static readonly Regex EmailShape = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

        /// <summary>ES: Palabras que no cuentan al comparar nombres.</summary>
        private static readonly HashSet<string> Particles = new() { "de", "del", "la", "las", "los", "y", "da", "do", "dos", "das", "e", "van", "von" };

        public static string[] NameTokens(string? text) =>
            GeoCatalog.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(t => !Particles.Contains(t)).ToArray();

        /// <summary>
        /// ES: El nombre escrito coincide con la cuenta si todas sus palabras están en ella (sin tildes ni
        /// mayúsculas), con al menos un nombre y un apellido: «Juan Pérez» ↔ «Juan Carlos Pérez Gómez».
        /// </summary>
        public static bool NameMatches(string? first, string? last, string? accountFirst, string? accountLast)
        {
            var typedFirst = NameTokens(first);
            var typedLast = NameTokens(last);
            if (typedFirst.Length == 0 || typedLast.Length == 0) return false;
            var accFirst = NameTokens(accountFirst).ToHashSet();
            var accLast = NameTokens(accountLast).ToHashSet();
            if (accFirst.Count == 0 || accLast.Count == 0) return false;
            var all = accFirst.Concat(accLast).ToHashSet();
            return typedFirst.Concat(typedLast).All(all.Contains) &&
                   typedFirst.Any(accFirst.Contains) && typedLast.Any(accLast.Contains);
        }

        private static string? EventCategory(string? ev) => ev switch
        {
            "bc1" or "bc2" or "bc3" or "bc4" => ev.ToUpperInvariant(),
            "parejas_bc3" => "BC3",
            "parejas_bc4" => "BC4",
            _ => null,
        };

        // ── Convocar sin cuenta ──────────────────────────────────────

        public async Task<ResponseContract<CompetitionDto>> AddGuestAsync(Guid userId, Guid competitionId, SaveCompetitionGuestDto dto, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionDto>.Forbidden(NoAccess);
            if (c.Status != "scheduled") return ResponseContract<CompetitionDto>.Invalid("Solo se convoca a competencias programadas.");

            var first = Clip(dto.FirstName, 100);
            var last = Clip(dto.LastName, 100);
            if (first == null || last == null || NameTokens(first).Length == 0 || NameTokens(last).Length == 0)
                return ResponseContract<CompetitionDto>.Invalid("Escribe el nombre y el apellido.");
            var category = Clip(dto.Category, 10)?.ToUpperInvariant();
            if (category != null && !Classes.Contains(category))
                return ResponseContract<CompetitionDto>.Invalid("Categoría no válida (BC1, BC2, BC3 o BC4).");
            var email = Clip(dto.Email, 256)?.ToLowerInvariant();
            if (email != null && !EmailShape.IsMatch(email))
                return ResponseContract<CompetitionDto>.Invalid("El correo no es válido.");
            if (email != null && await context.Users.AsNoTracking().AnyAsync(u => u.Email == email && u.DeletedAt == null, ct))
                return ResponseContract<CompetitionDto>.Invalid("Ese correo ya tiene cuenta. Invítalo a tu equipo y convócalo desde «Mis atletas».");

            var existing = await context.CompetitionGuests.AsNoTracking()
                .Where(g => g.CompetitionId == competitionId && g.LinkedUserId == null).ToListAsync(ct);
            if (existing.Count >= MaxGuests)
                return ResponseContract<CompetitionDto>.Invalid("Hay demasiados atletas sin cuenta en esta competencia.");
            var key = GeoCatalog.Normalize($"{first} {last}");
            if (existing.Any(g => GeoCatalog.Normalize($"{g.FirstName} {g.LastName}") == key))
                return ResponseContract<CompetitionDto>.Invalid($"{first} {last} ya está en la convocatoria.");
            if (email != null && existing.Any(g => g.Email == email))
                return ResponseContract<CompetitionDto>.Invalid("Ese correo ya está en la convocatoria.");

            context.CompetitionGuests.Add(new CompetitionGuest
            {
                CompetitionId = competitionId,
                FirstName = first,
                LastName = last,
                Category = category,
                Email = email,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow,
            });
            c.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            await RefreshMatchesAsync(c, ct);
            return ResponseContract<CompetitionDto>.Ok(await ToDtoAsync(c, ct), "Atleta sin cuenta agregado");
        }

        public async Task<ResponseContract<CompetitionDto>> RemoveGuestAsync(Guid userId, Guid competitionId, Guid guestId, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionDto>.Forbidden(NoAccess);
            var guest = await context.CompetitionGuests.FirstOrDefaultAsync(
                g => g.CompetitionGuestId == guestId && g.CompetitionId == competitionId && g.LinkedUserId == null, ct);
            if (guest == null) return ResponseContract<CompetitionDto>.NotFound("Ese atleta ya no está en la convocatoria.");
            await DropMatchesAsync(new List<Guid> { guestId }, ct);
            context.CompetitionGuests.Remove(guest);
            await context.SaveChangesAsync(ct);
            return ResponseContract<CompetitionDto>.Ok(await ToDtoAsync(c, ct), "Quitado de la convocatoria");
        }

        // ── Posibles cuentas ─────────────────────────────────────────

        public async Task<ResponseContract<List<CompetitionMatchDto>>> MatchesAsync(Guid userId, Guid competitionId, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<List<CompetitionMatchDto>>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<List<CompetitionMatchDto>>.Forbidden(NoAccess);
            await RefreshMatchesAsync(c, ct);
            return ResponseContract<List<CompetitionMatchDto>>.Ok(await MatchListAsync(userId, c, ct));
        }

        public async Task<ResponseContract<List<CompetitionMatchDto>>> DecideMatchAsync(Guid userId, Guid competitionId, Guid matchId, bool same, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<List<CompetitionMatchDto>>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<List<CompetitionMatchDto>>.Forbidden(NoAccess);
            var match = await context.CompetitionMatches.FirstOrDefaultAsync(
                m => m.CompetitionMatchId == matchId && m.CompetitionId == competitionId && m.Status == "pending", ct);
            if (match == null) return ResponseContract<List<CompetitionMatchDto>>.NotFound("Esa sugerencia ya no está.");

            var now = DateTime.UtcNow;
            match.DecidedById = userId;
            match.DecidedAt = now;
            if (!same)
            {
                match.Status = "dismissed";
                await context.SaveChangesAsync(ct);
                return ResponseContract<List<CompetitionMatchDto>>.Ok(await MatchListAsync(userId, c, ct), "Sugerencia descartada");
            }

            if (!await (await SelectableAthletesAsync(userId, ct)).AnyAsync(u => u.UserId == match.CandidateUserId, ct))
                return ResponseContract<List<CompetitionMatchDto>>.Invalid("Esa cuenta ya no está disponible.");

            var publish = false;
            if (match.SourceKind == "guest")
            {
                var guest = await context.CompetitionGuests.FirstOrDefaultAsync(
                    g => g.CompetitionGuestId == match.SourceId && g.LinkedUserId == null, ct);
                if (guest == null) return ResponseContract<List<CompetitionMatchDto>>.NotFound("Ese atleta ya no está en la convocatoria.");
                await LinkGuestAsync(c, guest, match.CandidateUserId, userId, ct, keepMatchId: match.CompetitionMatchId);
            }
            else
            {
                var member = await context.CompetitionEntryMembers.FirstOrDefaultAsync(
                    m => m.CompetitionEntryMemberId == match.SourceId && m.LinkedUserId == null, ct);
                if (member == null) return ResponseContract<List<CompetitionMatchDto>>.NotFound("Ese participante ya no está en la tabla.");
                var ev = await context.CompetitionEntries.AsNoTracking()
                    .Where(e => e.CompetitionEntryId == member.CompetitionEntryId).Select(e => e.Event).FirstAsync(ct);
                var taken = await (from m in context.CompetitionEntryMembers.AsNoTracking()
                                   join e in context.CompetitionEntries.AsNoTracking() on m.CompetitionEntryId equals e.CompetitionEntryId
                                   where m.CompetitionId == competitionId && e.Event == ev && m.LinkedUserId == match.CandidateUserId
                                   select m).AnyAsync(ct);
                if (taken) return ResponseContract<List<CompetitionMatchDto>>.Invalid("Esa cuenta ya está en esta categoría.");
                member.LinkedUserId = match.CandidateUserId;
                // Con los resultados ya guardados, el puesto pasa a su palmarés (si es atleta de quien gestiona).
                publish = c.Status == "done" && !c.ResultsPending;
            }
            match.Status = "linked";
            context.CompetitionMatches.RemoveRange(await context.CompetitionMatches
                .Where(m => m.SourceId == match.SourceId && m.CompetitionMatchId != match.CompetitionMatchId && m.Status == "pending")
                .ToListAsync(ct));
            await context.SaveChangesAsync(ct);
            if (publish) await PublishEntriesAsync(userId, competitionId, ct);
            return ResponseContract<List<CompetitionMatchDto>>.Ok(await MatchListAsync(userId, c, ct), "Vinculado");
        }

        // ── Al crear la cuenta ───────────────────────────────────────

        public async Task OnAccountCreatedAsync(string? email, CancellationToken ct = default)
        {
            var address = email?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(address)) return;
            var user = await context.Users.AsNoTracking()
                .Where(u => u.Email == address && u.DeletedAt == null)
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Category, u.Language })
                .FirstOrDefaultAsync(ct);
            if (user == null) return;
            if (!await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == user.UserId && r.RolId == RoleIds.Athlete, ct))
                return;
            var name = $"{user.FirstName} {user.LastName}".Trim();
            var now = DateTime.UtcNow;

            // 1. Con su correo: queda convocado, sin pasos.
            var byEmail = await context.CompetitionGuests
                .Where(g => g.Email == address && g.LinkedUserId == null).ToListAsync(ct);
            foreach (var guest in byEmail)
            {
                var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == guest.CompetitionId, ct);
                if (c == null || c.Status == "cancelled") continue;
                await LinkGuestAsync(c, guest, user.UserId, guest.CreatedById, ct);
                var lang = (await LanguagesAsync(new List<Guid> { guest.CreatedById }, ct)).GetValueOrDefault(guest.CreatedById, "es");
                await notifier.NotifyAsync(guest.CreatedById, user.UserId, NotificationKinds.General,
                    ServerTexts.GuestLinkedTitle(lang, name), ServerTexts.GuestLinkedBody(lang, name, c.Name),
                    c.CompetitionId, ct, Target);
                await context.SaveChangesAsync(ct);
            }

            // 2. Por el nombre: se sugiere a quien gestiona cada competencia donde podría estar.
            var surnames = NameTokens(user.LastName).Where(t => t.Length >= 3).ToList();
            if (surnames.Count == 0) return;
            var token = surnames[0];
            var guests = await context.CompetitionGuests.AsNoTracking()
                .Where(g => g.LinkedUserId == null && g.LastName.ToLower().Contains(token))
                .Select(g => new { Id = g.CompetitionGuestId, g.CompetitionId, g.FirstName, g.LastName, g.Category })
                .Take(500).ToListAsync(ct);
            var members = await (from m in context.CompetitionEntryMembers.AsNoTracking()
                                 join e in context.CompetitionEntries.AsNoTracking() on m.CompetitionEntryId equals e.CompetitionEntryId
                                 where m.LinkedUserId == null && m.LastName.ToLower().Contains(token)
                                 select new { Id = m.CompetitionEntryMemberId, m.CompetitionId, m.FirstName, m.LastName, e.Event })
                .Take(500).ToListAsync(ct);
            var found = guests.Where(g => NameMatches(g.FirstName, g.LastName, user.FirstName, user.LastName))
                .Select(g => (Kind: "guest", g.Id, g.CompetitionId, g.FirstName, g.LastName, Cat: g.Category))
                .Concat(members.Where(m => NameMatches(m.FirstName, m.LastName, user.FirstName, user.LastName))
                    .Select(m => (Kind: "member", m.Id, m.CompetitionId, m.FirstName, m.LastName, Cat: EventCategory(m.Event))))
                .ToList();
            if (found.Count == 0) return;
            var ids = found.Select(f => f.Id).ToList();
            var known = (await context.CompetitionMatches.AsNoTracking()
                    .Where(m => ids.Contains(m.SourceId) && m.CandidateUserId == user.UserId)
                    .Select(m => m.SourceId).ToListAsync(ct)).ToHashSet();
            foreach (var group in found.Where(f => !known.Contains(f.Id)).GroupBy(f => f.CompetitionId))
            {
                var c = await context.Competitions.AsNoTracking().FirstOrDefaultAsync(x => x.CompetitionId == group.Key, ct);
                if (c == null || c.Status == "cancelled") continue;
                // Quien bloqueó (o fue bloqueado por) el atleta no recibe la sugerencia.
                if (await context.UserBlocks.AsNoTracking().AnyAsync(b =>
                        (b.BlockerId == c.CreatedById && b.BlockedId == user.UserId) ||
                        (b.BlockerId == user.UserId && b.BlockedId == c.CreatedById), ct))
                    continue;
                foreach (var f in group)
                    context.CompetitionMatches.Add(new CompetitionMatch
                    {
                        CompetitionId = c.CompetitionId,
                        SourceKind = f.Kind,
                        SourceId = f.Id,
                        CandidateUserId = user.UserId,
                        SameCategory = f.Cat != null && string.Equals(f.Cat, user.Category, StringComparison.OrdinalIgnoreCase),
                        CreatedAt = now,
                    });
                var first = group.First();
                var lang = (await LanguagesAsync(new List<Guid> { c.CreatedById }, ct)).GetValueOrDefault(c.CreatedById, "es");
                await notifier.NotifyAsync(c.CreatedById, user.UserId, NotificationKinds.General,
                    ServerTexts.PossibleAccountTitle(lang, $"{first.FirstName} {first.LastName}"),
                    ServerTexts.PossibleAccountBody(lang, c.Name), c.CompetitionId, ct, Target);
            }
            await context.SaveChangesAsync(ct);
        }

        // ── Ayudas ────────────────────────────────────────────────────

        /// <summary>ES: Une al convocado sin cuenta con su cuenta: desde ahí es un convocado más.</summary>
        private async Task LinkGuestAsync(Competition c, CompetitionGuest guest, Guid athleteId, Guid byId, CancellationToken ct, Guid? keepMatchId = null)
        {
            guest.LinkedUserId = athleteId;
            guest.LinkedAt = DateTime.UtcNow;
            context.CompetitionMatches.RemoveRange(await context.CompetitionMatches
                .Where(m => m.SourceId == guest.CompetitionGuestId && m.Status == "pending" && m.CompetitionMatchId != keepMatchId)
                .ToListAsync(ct));
            if (await context.CompetitionAthletes.AnyAsync(a => a.CompetitionId == c.CompetitionId && a.AthleteId == athleteId, ct))
                return;
            context.CompetitionAthletes.Add(new CompetitionAthlete
            {
                CompetitionId = c.CompetitionId,
                AthleteId = athleteId,
                CreatedAt = DateTime.UtcNow,
            });
            if (c.Status != "scheduled") return;
            var lang = (await LanguagesAsync(new List<Guid> { athleteId }, ct)).GetValueOrDefault(athleteId, "es");
            await notifier.NotifyAsync(athleteId, byId, NotificationKinds.General,
                ServerTexts.ConvocationTitle(lang, c.Name),
                ServerTexts.ConvocationBody(lang, await ByNameAsync(c, ct), c.Name, c.StartDate, c.Location),
                c.CompetitionId, ct, Target);
        }

        private async Task DropMatchesAsync(List<Guid> sourceIds, CancellationToken ct)
        {
            if (sourceIds.Count == 0) return;
            // Se cargan y se quitan (y no con un borrado directo) para que entren en el mismo guardado.
            context.CompetitionMatches.RemoveRange(
                await context.CompetitionMatches.Where(m => sourceIds.Contains(m.SourceId)).ToListAsync(ct));
        }

        /// <summary>
        /// ES: Busca, para cada persona sin cuenta de la competencia, cuentas de atleta con el mismo nombre
        /// y guarda las nuevas como sugerencias pendientes (una descartada no vuelve).
        /// </summary>
        private async Task RefreshMatchesAsync(Competition c, CancellationToken ct)
        {
            if (c.Status == "cancelled") return;
            var guests = await context.CompetitionGuests.AsNoTracking()
                .Where(g => g.CompetitionId == c.CompetitionId && g.LinkedUserId == null)
                .Select(g => new { Id = g.CompetitionGuestId, g.FirstName, g.LastName, g.Category }).ToListAsync(ct);
            var members = await (from m in context.CompetitionEntryMembers.AsNoTracking()
                                 join e in context.CompetitionEntries.AsNoTracking() on m.CompetitionEntryId equals e.CompetitionEntryId
                                 where m.CompetitionId == c.CompetitionId && m.LinkedUserId == null
                                 select new { Id = m.CompetitionEntryMemberId, m.FirstName, m.LastName, e.Event }).ToListAsync(ct);
            var sources = guests.Select(g => (Kind: "guest", g.Id, g.FirstName, g.LastName, Cat: g.Category, Event: (string?)null))
                .Concat(members.Select(m => (Kind: "member", m.Id, m.FirstName, m.LastName, Cat: EventCategory(m.Event), Event: (string?)m.Event)))
                .ToList();
            if (sources.Count == 0) return;

            // Atletas activos, con lo justo para comparar nombres.
            var athletes = await context.Users.AsNoTracking()
                .Where(u => u.DeletedAt == null && u.DisabledAt == null &&
                            context.UserRoles.Any(r => r.UserId == u.UserId && r.RolId == RoleIds.Athlete))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Category }).ToListAsync(ct);
            var convoked = (await context.CompetitionAthletes.AsNoTracking()
                .Where(a => a.CompetitionId == c.CompetitionId).Select(a => a.AthleteId).ToListAsync(ct)).ToHashSet();
            var linkedByEvent = (await (from m in context.CompetitionEntryMembers.AsNoTracking()
                                        join e in context.CompetitionEntries.AsNoTracking() on m.CompetitionEntryId equals e.CompetitionEntryId
                                        where m.CompetitionId == c.CompetitionId && m.LinkedUserId != null
                                        select new { e.Event, User = m.LinkedUserId!.Value }).ToListAsync(ct))
                .Select(x => (x.Event, x.User)).ToHashSet();
            var ids = sources.Select(s => s.Id).ToList();
            var known = (await context.CompetitionMatches.AsNoTracking()
                    .Where(m => ids.Contains(m.SourceId)).Select(m => new { m.SourceId, m.CandidateUserId }).ToListAsync(ct))
                .Select(m => (m.SourceId, m.CandidateUserId)).ToHashSet();

            var now = DateTime.UtcNow;
            var added = 0;
            foreach (var s in sources)
            {
                // Más de 3 cuentas con el mismo nombre no ayudan a decidir: se sugieren las primeras.
                var candidates = athletes.Where(a => NameMatches(s.FirstName, s.LastName, a.FirstName, a.LastName)).Take(3);
                foreach (var a in candidates)
                {
                    if (known.Contains((s.Id, a.UserId))) continue;
                    if (s.Kind == "guest" ? convoked.Contains(a.UserId) : linkedByEvent.Contains((s.Event!, a.UserId))) continue;
                    context.CompetitionMatches.Add(new CompetitionMatch
                    {
                        CompetitionId = c.CompetitionId,
                        SourceKind = s.Kind,
                        SourceId = s.Id,
                        CandidateUserId = a.UserId,
                        SameCategory = s.Cat != null && string.Equals(s.Cat, a.Category, StringComparison.OrdinalIgnoreCase),
                        CreatedAt = now,
                    });
                    added++;
                }
            }
            if (added > 0) await context.SaveChangesAsync(ct);
        }

        private async Task<List<CompetitionMatchDto>> MatchListAsync(Guid userId, Competition c, CancellationToken ct)
        {
            var pending = await context.CompetitionMatches.AsNoTracking()
                .Where(m => m.CompetitionId == c.CompetitionId && m.Status == "pending")
                .OrderByDescending(m => m.SameCategory).ThenBy(m => m.CreatedAt).ToListAsync(ct);
            if (pending.Count == 0) return new();
            var candidateIds = pending.Select(m => m.CandidateUserId).Distinct().ToList();
            var visible = (await (await SelectableAthletesAsync(userId, ct))
                .Where(u => candidateIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Category, u.CreatedAt }).ToListAsync(ct))
                .ToDictionary(u => u.UserId);
            var teams = (await context.TeamsUsers.AsNoTracking()
                    .Where(t => candidateIds.Contains(t.UserId) && t.Status && t.Team!.Status != false)
                    .Select(t => new { t.UserId, t.Team!.NameTeam }).ToListAsync(ct))
                .GroupBy(t => t.UserId).ToDictionary(g => g.Key, g => g.First().NameTeam);
            var sourceIds = pending.Select(m => m.SourceId).ToList();
            var guests = await context.CompetitionGuests.AsNoTracking()
                .Where(g => sourceIds.Contains(g.CompetitionGuestId) && g.LinkedUserId == null).ToDictionaryAsync(g => g.CompetitionGuestId, ct);
            var members = (await (from m in context.CompetitionEntryMembers.AsNoTracking()
                                  join e in context.CompetitionEntries.AsNoTracking() on m.CompetitionEntryId equals e.CompetitionEntryId
                                  where sourceIds.Contains(m.CompetitionEntryMemberId) && m.LinkedUserId == null
                                  select new { m.CompetitionEntryMemberId, m.FirstName, m.LastName, e.Event, e.Delegation, e.Position })
                    .ToListAsync(ct))
                .ToDictionary(m => m.CompetitionEntryMemberId);

            var list = new List<CompetitionMatchDto>();
            foreach (var m in pending)
            {
                if (!visible.TryGetValue(m.CandidateUserId, out var u)) continue;
                var dto = new CompetitionMatchDto
                {
                    MatchId = m.CompetitionMatchId,
                    SourceKind = m.SourceKind,
                    CandidateId = u.UserId,
                    CandidateFirstName = u.FirstName ?? "",
                    CandidateLastName = u.LastName ?? "",
                    CandidateCategory = u.Category,
                    CandidateTeam = teams.GetValueOrDefault(u.UserId),
                    CandidateSince = DateTime.SpecifyKind(u.CreatedAt, DateTimeKind.Utc),
                    SameCategory = m.SameCategory,
                };
                if (m.SourceKind == "guest" && guests.TryGetValue(m.SourceId, out var g))
                {
                    dto.FirstName = g.FirstName;
                    dto.LastName = g.LastName;
                    dto.Category = g.Category;
                }
                else if (m.SourceKind == "member" && members.TryGetValue(m.SourceId, out var mm))
                {
                    dto.FirstName = mm.FirstName;
                    dto.LastName = mm.LastName;
                    dto.Category = EventCategory(mm.Event);
                    dto.Event = mm.Event;
                    dto.Delegation = mm.Delegation;
                    dto.Position = mm.Position;
                }
                else continue;
                list.Add(dto);
            }
            return list;
        }
    }
}
