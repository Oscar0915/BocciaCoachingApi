using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Achievements;
using BocciaCoaching.Services.Geo;
using BocciaCoaching.Services.I18n;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Competitions
{
    public sealed class SaveEntryMemberDto
    {
        /// <summary>ES: Su cuenta, si se eligió de las sugerencias.</summary>
        public Guid? UserId { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
    }

    public sealed class SaveCompetitionEntryDto
    {
        /// <summary>ES: bc1 | bc2 | bc3 | bc4 | parejas_bc3 | parejas_bc4 | equipos</summary>
        public string? Event { get; set; }

        /// <summary>ES: femenina | masculina | unica</summary>
        public string? Branch { get; set; }
        public string? Delegation { get; set; }
        public int? Position { get; set; }
        public List<SaveEntryMemberDto> Members { get; set; } = new();
    }

    public sealed class EntryMemberDto
    {
        /// <summary>ES: Solo para quien gestiona la competencia.</summary>
        public Guid? UserId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;

        /// <summary>ES: Tiene cuenta en Boccia Coaching.</summary>
        public bool Registered { get; set; }

        /// <summary>ES: Es atleta de quien gestiona la competencia (o el propio atleta que la consulta).</summary>
        public bool Mine { get; set; }
    }

    public sealed class CompetitionEntryDto
    {
        public Guid EntryId { get; set; }
        public string Event { get; set; } = string.Empty;
        public string Branch { get; set; } = "unica";
        public string Delegation { get; set; } = string.Empty;
        public int? Position { get; set; }
        public bool Mine { get; set; }
        public List<EntryMemberDto> Members { get; set; } = new();
    }

    public sealed class CompetitionBoardDto
    {
        public CompetitionDto Competition { get; set; } = new();
        public bool CanEdit { get; set; }
        public List<CompetitionEntryDto> Entries { get; set; } = new();
    }

    /// <summary>ES: Sugerencia al escribir un participante. Nunca lleva correo, documento ni teléfono.</summary>
    public sealed class ParticipantSuggestionDto
    {
        public Guid UserId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Delegation { get; set; }
        public bool Mine { get; set; }
    }

    public partial interface ICompetitionService
    {
        Task<ResponseContract<CompetitionBoardDto>> BoardAsync(Guid userId, Guid competitionId, CancellationToken ct = default);
        Task<ResponseContract<List<ParticipantSuggestionDto>>> SuggestParticipantsAsync(Guid userId, Guid competitionId, string? q, string? eventKey, CancellationToken ct = default);
        Task<ResponseContract<CompetitionBoardDto>> SaveEntryAsync(Guid userId, Guid competitionId, Guid? entryId, SaveCompetitionEntryDto dto, CancellationToken ct = default);
        Task<ResponseContract<CompetitionBoardDto>> RemoveEntryAsync(Guid userId, Guid competitionId, Guid entryId, CancellationToken ct = default);
        Task<ResponseContract<CompetitionBoardDto>> PublishEntriesAsync(Guid userId, Guid competitionId, CancellationToken ct = default);
    }

    /// <summary>ES: Participantes por categoría (de todas las delegaciones), sus puestos y el paso al palmarés.</summary>
    public sealed partial class CompetitionService
    {
        public static readonly string[] Events = { "bc1", "bc2", "bc3", "bc4", "parejas_bc3", "parejas_bc4", "equipos" };
        public static readonly string[] Branches = { "femenina", "masculina", "unica" };
        private const int MaxEntries = 600;

        private static bool IsPair(string ev) => ev.StartsWith("parejas", StringComparison.Ordinal);

        /// <summary>ES: Categoría y modalidad del palmarés según el evento.</summary>
        private static (string? Category, string Modality) AchievementKind(string ev) => ev switch
        {
            "parejas_bc3" => ("BC3", "parejas"),
            "parejas_bc4" => ("BC4", "parejas"),
            "equipos" => (null, "equipos"),
            _ => (ev.ToUpperInvariant(), "individual"),
        };

        private static string MedalFor(int? position) => position switch
        {
            1 => "oro",
            2 => "plata",
            3 => "bronce",
            _ => "participacion",
        };

        public async Task<ResponseContract<CompetitionBoardDto>> BoardAsync(Guid userId, Guid competitionId, CancellationToken ct = default)
        {
            var c = await context.Competitions.AsNoTracking().FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionBoardDto>.NotFound("No existe esa competencia.");
            var manages = await ManagesAsync(userId, c, ct);
            if (!manages)
            {
                if (!await context.CompetitionAthletes.AsNoTracking().AnyAsync(a => a.CompetitionId == competitionId && a.AthleteId == userId, ct))
                    return ResponseContract<CompetitionBoardDto>.Forbidden(NoAccess);
                if (c.Status != "done")
                    return ResponseContract<CompetitionBoardDto>.Invalid("La tabla se verá cuando se registren los resultados.");
            }
            return ResponseContract<CompetitionBoardDto>.Ok(await BoardOfAsync(userId, c, manages, ct));
        }

        public async Task<ResponseContract<List<ParticipantSuggestionDto>>> SuggestParticipantsAsync(Guid userId, Guid competitionId, string? q, string? eventKey, CancellationToken ct = default)
        {
            var c = await context.Competitions.AsNoTracking().FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<List<ParticipantSuggestionDto>>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<List<ParticipantSuggestionDto>>.Forbidden(NoAccess);

            var ev = (eventKey ?? "").Trim().ToLowerInvariant();
            var mine = await OwnAthleteIdsAsync(userId, c, ct);
            var taken = await (from m in context.CompetitionEntryMembers.AsNoTracking()
                               join e in context.CompetitionEntries.AsNoTracking() on m.CompetitionEntryId equals e.CompetitionEntryId
                               where e.CompetitionId == competitionId && e.Event == ev && m.LinkedUserId != null
                               select m.LinkedUserId!.Value).ToListAsync(ct);

            var text = (q ?? "").Trim();
            if (text.Length > 60) text = text[..60];
            var query = await SelectableAthletesAsync(userId, ct);
            if (taken.Count > 0) query = query.Where(u => !taken.Contains(u.UserId));
            if (text.Length < 2)
            {
                // Sin texto: los propios atletas que faltan en esta categoría.
                var own = mine.ToList();
                query = query.Where(u => own.Contains(u.UserId));
            }
            else
            {
                foreach (var part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(4))
                {
                    var term = part;
                    query = query.Where(u => (u.FirstName ?? "").Contains(term) || (u.LastName ?? "").Contains(term));
                }
            }
            var ownIds = mine.ToList();
            var wanted = AchievementKindOrNull(ev);
            var rows = await query
                .OrderByDescending(u => ownIds.Contains(u.UserId))
                .ThenByDescending(u => wanted != null && u.Category == wanted)
                .ThenBy(u => u.FirstName).ThenBy(u => u.LastName)
                .Take(8)
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Category, u.SubdivisionCode, u.CountryCode, u.Club })
                .ToListAsync(ct);
            return ResponseContract<List<ParticipantSuggestionDto>>.Ok(rows.Select(u => new ParticipantSuggestionDto
            {
                UserId = u.UserId,
                FirstName = (u.FirstName ?? "").Trim(),
                LastName = (u.LastName ?? "").Trim(),
                Category = u.Category,
                Delegation = GeoCatalog.Current.Subdivision(u.SubdivisionCode)?.Name
                             ?? Clip(u.Club, 150)
                             ?? GeoCatalog.Current.Country(u.CountryCode)?.Name,
                Mine = mine.Contains(u.UserId),
            }).ToList());
        }

        public async Task<ResponseContract<CompetitionBoardDto>> SaveEntryAsync(Guid userId, Guid competitionId, Guid? entryId, SaveCompetitionEntryDto dto, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionBoardDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionBoardDto>.Forbidden(NoAccess);
            if (c.Status == "cancelled") return ResponseContract<CompetitionBoardDto>.Invalid("La competencia está cancelada.");

            var ev = (dto.Event ?? "").Trim().ToLowerInvariant();
            if (!Events.Contains(ev)) return ResponseContract<CompetitionBoardDto>.Invalid("Categoría no válida.");
            var branch = ev == "equipos" || IsPair(ev) ? "unica" : (dto.Branch ?? "unica").Trim().ToLowerInvariant();
            if (!Branches.Contains(branch)) return ResponseContract<CompetitionBoardDto>.Invalid("Rama no válida (femenina, masculina o unica).");
            var delegation = Clip(dto.Delegation, 150);
            if (delegation == null) return ResponseContract<CompetitionBoardDto>.Invalid("Escribe la delegación que representa.");
            if (dto.Position is < 1 or > 999) return ResponseContract<CompetitionBoardDto>.Invalid("El puesto debe estar entre 1 y 999.");

            var members = (dto.Members ?? new())
                .Select(m => new { m.UserId, First = Clip(m.FirstName, 100), Last = Clip(m.LastName, 100) }).ToList();
            if (members.Any(m => m.First == null || m.Last == null))
                return ResponseContract<CompetitionBoardDto>.Invalid("Escribe el nombre y el apellido de cada participante.");
            var size = ev == "equipos" ? 3 : IsPair(ev) ? 2 : 1;
            if (members.Count != size)
                return ResponseContract<CompetitionBoardDto>.Invalid(size switch
                {
                    1 => "En los individuales va un solo atleta.",
                    2 => "Una pareja tiene dos atletas.",
                    _ => "Un equipo tiene tres atletas.",
                });
            var linked = members.Where(m => m.UserId != null).Select(m => m.UserId!.Value).ToList();
            if (linked.Distinct().Count() != linked.Count ||
                members.Select(m => GeoCatalog.Normalize($"{m.First} {m.Last}")).Distinct().Count() != members.Count)
                return ResponseContract<CompetitionBoardDto>.Invalid("La misma persona está dos veces.");

            CompetitionEntry? entry = null;
            var old = new List<CompetitionEntryMember>();
            if (entryId is { } id)
            {
                entry = await context.CompetitionEntries.FirstOrDefaultAsync(e => e.CompetitionEntryId == id && e.CompetitionId == competitionId, ct);
                if (entry == null) return ResponseContract<CompetitionBoardDto>.NotFound("No existe ese participante.");
                old = await context.CompetitionEntryMembers.Where(m => m.CompetitionEntryId == id).ToListAsync(ct);
            }
            else if (await context.CompetitionEntries.CountAsync(e => e.CompetitionId == competitionId, ct) >= MaxEntries)
                return ResponseContract<CompetitionBoardDto>.Invalid("Hay demasiados participantes en esta competencia.");

            // Solo se enlaza una cuenta que el buscador pudo ofrecer (o que ya estaba enlazada aquí).
            var fresh = linked.Where(x => old.All(o => o.LinkedUserId != x)).ToList();
            if (fresh.Count > 0)
            {
                var selectable = await (await SelectableAthletesAsync(userId, ct))
                    .Where(u => fresh.Contains(u.UserId)).Select(u => u.UserId).ToListAsync(ct);
                if (selectable.Count != fresh.Count)
                    return ResponseContract<CompetitionBoardDto>.Invalid("Esa persona ya no está disponible en las sugerencias. Escríbela a mano.");
            }

            var others = await context.CompetitionEntries.AsNoTracking()
                .Where(e => e.CompetitionId == competitionId && e.Event == ev && (entryId == null || e.CompetitionEntryId != entryId))
                .ToListAsync(ct);
            var otherIds = others.Select(e => e.CompetitionEntryId).ToList();
            if (linked.Count > 0)
            {
                var repeated = await context.CompetitionEntryMembers.AsNoTracking()
                    .Where(m => otherIds.Contains(m.CompetitionEntryId) && m.LinkedUserId != null && linked.Contains(m.LinkedUserId!.Value))
                    .FirstOrDefaultAsync(ct);
                if (repeated != null)
                    return ResponseContract<CompetitionBoardDto>.Invalid($"{repeated.FirstName} {repeated.LastName} ya está en esta categoría.");
            }
            // Del 4.º en adelante puede haber empates (p. ej. los eliminados en la misma ronda).
            if (dto.Position is <= 3 && others.Any(e => e.Branch == branch && e.Position == dto.Position))
                return ResponseContract<CompetitionBoardDto>.Invalid($"El puesto {dto.Position} ya está ocupado en esta categoría.");

            if (entry == null)
            {
                entry = new CompetitionEntry { CompetitionId = competitionId, CreatedAt = DateTime.UtcNow };
                context.CompetitionEntries.Add(entry);
            }
            else entry.UpdatedAt = DateTime.UtcNow;
            entry.Event = ev;
            entry.Branch = branch;
            entry.Delegation = delegation;
            entry.Position = dto.Position;

            // Quien sigue conserva su logro; el de quien sale se borra.
            var gone = old.Where(o => o.LinkedUserId == null || !linked.Contains(o.LinkedUserId.Value)).ToList();
            await DropAchievementsAsync(c, gone, ct);
            await DropMatchesAsync(gone.Select(m => m.CompetitionEntryMemberId).ToList(), ct);
            context.CompetitionEntryMembers.RemoveRange(gone);
            for (var i = 0; i < members.Count; i++)
            {
                var m = members[i];
                var row = m.UserId == null ? null : old.FirstOrDefault(o => o.LinkedUserId == m.UserId);
                if (row == null)
                {
                    row = new CompetitionEntryMember
                    {
                        CompetitionEntryId = entry.CompetitionEntryId,
                        CompetitionId = competitionId,
                        LinkedUserId = m.UserId,
                    };
                    context.CompetitionEntryMembers.Add(row);
                }
                row.FirstName = m.First!;
                row.LastName = m.Last!;
                row.SortOrder = i;
            }
            c.ResultsPending = true;
            c.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            if (members.Any(m => m.UserId == null)) await RefreshMatchesAsync(c, ct);
            return ResponseContract<CompetitionBoardDto>.Ok(await BoardOfAsync(userId, c, true, ct), "Participante guardado");
        }

        public async Task<ResponseContract<CompetitionBoardDto>> RemoveEntryAsync(Guid userId, Guid competitionId, Guid entryId, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionBoardDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionBoardDto>.Forbidden(NoAccess);
            if (c.Status == "cancelled") return ResponseContract<CompetitionBoardDto>.Invalid("La competencia está cancelada.");
            var entry = await context.CompetitionEntries.FirstOrDefaultAsync(e => e.CompetitionEntryId == entryId && e.CompetitionId == competitionId, ct);
            if (entry == null) return ResponseContract<CompetitionBoardDto>.NotFound("No existe ese participante.");
            var members = await context.CompetitionEntryMembers.Where(m => m.CompetitionEntryId == entryId).ToListAsync(ct);
            await DropAchievementsAsync(c, members, ct);
            await DropMatchesAsync(members.Select(m => m.CompetitionEntryMemberId).ToList(), ct);
            context.CompetitionEntryMembers.RemoveRange(members);
            context.CompetitionEntries.Remove(entry);
            c.ResultsPending = true;
            c.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<CompetitionBoardDto>.Ok(await BoardOfAsync(userId, c, true, ct), "Participante quitado");
        }

        public async Task<ResponseContract<CompetitionBoardDto>> PublishEntriesAsync(Guid userId, Guid competitionId, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionBoardDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionBoardDto>.Forbidden(NoAccess);
            if (c.Status == "cancelled") return ResponseContract<CompetitionBoardDto>.Invalid("La competencia está cancelada.");
            var entries = await context.CompetitionEntries.Where(e => e.CompetitionId == competitionId).ToListAsync(ct);
            if (entries.Count == 0) return ResponseContract<CompetitionBoardDto>.Invalid("Agrega al menos un participante.");

            // El palmarés solo recibe a los atletas de quien registra: los de otras delegaciones quedan en la tabla.
            var own = await OwnAthleteIdsAsync(userId, c, ct);
            var byEntry = entries.ToDictionary(e => e.CompetitionEntryId);
            var members = (await context.CompetitionEntryMembers
                    .Where(m => m.CompetitionId == competitionId && m.LinkedUserId != null).ToListAsync(ct))
                .Where(m => own.Contains(m.LinkedUserId!.Value) && byEntry.ContainsKey(m.CompetitionEntryId)).ToList();
            var rows = (await context.CompetitionAthletes.Where(a => a.CompetitionId == competitionId).ToListAsync(ct))
                .ToDictionary(a => a.AthleteId);
            var coachId = c.OrganizationId == null ? c.CreatedById : (Guid?)null;
            var byName = await ByNameAsync(c, ct);
            var languages = await LanguagesAsync(members.Select(m => m.LinkedUserId!.Value).Distinct().ToList(), ct);
            var now = DateTime.UtcNow;

            foreach (var group in members.GroupBy(m => m.LinkedUserId!.Value))
            {
                if (!rows.TryGetValue(group.Key, out var row))
                {
                    // Atleta propio que no se había convocado: compitió, así que queda en la competencia.
                    row = new CompetitionAthlete { CompetitionId = competitionId, AthleteId = group.Key, CreatedAt = now };
                    context.CompetitionAthletes.Add(row);
                    rows[group.Key] = row;
                }
                var usedIds = group.Where(m => m.AchievementId != null).Select(m => m.AchievementId!.Value).ToHashSet();
                foreach (var member in group.OrderBy(m => Array.IndexOf(Events, byEntry[m.CompetitionEntryId].Event)))
                {
                    var entry = byEntry[member.CompetitionEntryId];
                    var (category, modality) = AchievementKind(entry.Event);
                    var medal = MedalFor(entry.Position);

                    // Resultado registrado antes de existir la tabla: se reutiliza su logro en vez de duplicarlo.
                    if (member.AchievementId == null && row.AchievementId is { } legacy && usedIds.Add(legacy))
                        member.AchievementId = legacy;
                    var achievement = member.AchievementId == null
                        ? null
                        : await context.AthleteAchievements.FirstOrDefaultAsync(a => a.AthleteAchievementId == member.AchievementId, ct);
                    var changed = achievement == null || achievement.Medal != medal || achievement.Position != entry.Position ||
                                  achievement.Modality != modality || achievement.Category != category;
                    if (achievement == null)
                    {
                        achievement = new AthleteAchievement { AthleteId = group.Key, CreatedAt = now };
                        context.AthleteAchievements.Add(achievement);
                        member.AchievementId = achievement.AthleteAchievementId;
                        usedIds.Add(achievement.AthleteAchievementId);
                    }
                    achievement.Tournament = c.Name;
                    achievement.EventDate = c.StartDate;
                    achievement.Level = c.Level;
                    achievement.Location = c.Location;
                    achievement.Category = category;
                    achievement.Modality = modality;
                    achievement.Medal = medal;
                    achievement.Position = entry.Position;
                    achievement.CoachId = coachId;
                    achievement.TeamName = c.OrganizationId == null ? achievement.TeamName : byName;
                    achievement.UpdatedAt = now;

                    // Al corregir, solo se avisa a quien le cambió el resultado.
                    if (!changed) continue;
                    var lang = languages.GetValueOrDefault(group.Key, "es");
                    await notifier.NotifyAsync(group.Key, userId, NotificationKinds.General,
                        ServerTexts.ResultTitle(lang, c.Name),
                        ServerTexts.ResultBody(lang, c.Name, ServerTexts.ResultWhat(lang, medal, entry.Position)),
                        c.CompetitionId, ct, Target);
                }
                SetBest(row, group.Select(m => (byEntry[m.CompetitionEntryId].Position, m.AchievementId)));
            }
            c.Status = "done";
            c.ResultsPending = false;
            c.UpdatedAt = now;
            await context.SaveChangesAsync(ct);
            return ResponseContract<CompetitionBoardDto>.Ok(await BoardOfAsync(userId, c, true, ct), "Resultados guardados");
        }

        // ── Ayudas ────────────────────────────────────────────────────

        private static string? AchievementKindOrNull(string ev) => Events.Contains(ev) ? AchievementKind(ev).Category : null;

        /// <summary>ES: El mejor resultado del atleta es el que se muestra en la tarjeta de la competencia.</summary>
        private static void SetBest(CompetitionAthlete row, IEnumerable<(int? Position, Guid? AchievementId)> results)
        {
            var list = results.OrderBy(r => r.Position ?? int.MaxValue).ToList();
            row.Position = list.Count == 0 ? null : list[0].Position;
            row.Medal = list.Count == 0 ? null : MedalFor(list[0].Position);
            row.AchievementId = list.Count == 0 ? null : list[0].AchievementId;
        }

        /// <summary>ES: Atletas de quien gestiona: los de sus equipos o entidad, y los convocados.</summary>
        private async Task<HashSet<Guid>> OwnAthleteIdsAsync(Guid userId, Competition c, CancellationToken ct)
        {
            var ids = await ManagedAthleteIdsAsync(userId, c, ct);
            ids.UnionWith(await context.CompetitionAthletes.AsNoTracking()
                .Where(a => a.CompetitionId == c.CompetitionId).Select(a => a.AthleteId).ToListAsync(ct));
            return ids;
        }

        /// <summary>ES: Atletas con cuenta activa que el usuario puede encontrar (respeta los bloqueos en ambos sentidos).</summary>
        private async Task<IQueryable<User>> SelectableAthletesAsync(Guid userId, CancellationToken ct)
        {
            var blocks = await context.UserBlocks.AsNoTracking()
                .Where(b => b.BlockerId == userId || b.BlockedId == userId)
                .Select(b => new { b.BlockerId, b.BlockedId }).ToListAsync(ct);
            var hidden = blocks.Select(b => b.BlockerId == userId ? b.BlockedId : b.BlockerId).Distinct().ToList();
            var query = context.Users.AsNoTracking().Where(u =>
                u.DeletedAt == null && u.DisabledAt == null &&
                context.UserRoles.Any(r => r.UserId == u.UserId && r.RolId == RoleIds.Athlete));
            return hidden.Count == 0 ? query : query.Where(u => !hidden.Contains(u.UserId));
        }

        /// <summary>ES: Borra los logros de quienes salen de la tabla y recalcula su mejor resultado.</summary>
        private async Task DropAchievementsAsync(Competition c, List<CompetitionEntryMember> gone, CancellationToken ct)
        {
            var withAchievement = gone.Where(m => m.AchievementId != null && m.LinkedUserId != null).ToList();
            if (withAchievement.Count == 0) return;
            var ids = withAchievement.Select(m => m.AchievementId!.Value).ToList();
            context.AthleteAchievementCoaches.RemoveRange(
                await context.AthleteAchievementCoaches.Where(x => ids.Contains(x.AthleteAchievementId)).ToListAsync(ct));
            context.AthleteAchievements.RemoveRange(
                await context.AthleteAchievements.Where(a => ids.Contains(a.AthleteAchievementId)).ToListAsync(ct));

            var goneIds = gone.Select(m => m.CompetitionEntryMemberId).ToList();
            var users = withAchievement.Select(m => m.LinkedUserId!.Value).Distinct().ToList();
            var left = await (from m in context.CompetitionEntryMembers.AsNoTracking()
                              join e in context.CompetitionEntries.AsNoTracking() on m.CompetitionEntryId equals e.CompetitionEntryId
                              where m.CompetitionId == c.CompetitionId && m.AchievementId != null && m.LinkedUserId != null &&
                                    users.Contains(m.LinkedUserId!.Value) && !goneIds.Contains(m.CompetitionEntryMemberId)
                              select new { UserId = m.LinkedUserId!.Value, e.Position, m.AchievementId }).ToListAsync(ct);
            foreach (var row in await context.CompetitionAthletes
                         .Where(a => a.CompetitionId == c.CompetitionId && users.Contains(a.AthleteId)).ToListAsync(ct))
                SetBest(row, left.Where(x => x.UserId == row.AthleteId).Select(x => (x.Position, x.AchievementId)));
        }

        private async Task<CompetitionBoardDto> BoardOfAsync(Guid userId, Competition c, bool manages, CancellationToken ct)
        {
            var entries = await context.CompetitionEntries.AsNoTracking()
                .Where(e => e.CompetitionId == c.CompetitionId).ToListAsync(ct);
            var members = (await context.CompetitionEntryMembers.AsNoTracking()
                    .Where(m => m.CompetitionId == c.CompetitionId).ToListAsync(ct))
                .ToLookup(m => m.CompetitionEntryId);
            var own = manages ? await OwnAthleteIdsAsync(userId, c, ct) : new HashSet<Guid> { userId };
            var competition = await ToDtoAsync(c, ct);
            if (!manages)
            {
                // El atleta ve la tabla, no las notas ni los datos de gestión.
                competition.Notes = null;
                competition.Athletes = competition.Athletes.Where(a => a.AthleteId == userId).ToList();
                competition.Guests = new();
                competition.PendingMatches = 0;
            }
            return new CompetitionBoardDto
            {
                Competition = competition,
                CanEdit = manages && c.Status != "cancelled",
                Entries = entries
                    .OrderBy(e => Array.IndexOf(Events, e.Event))
                    .ThenBy(e => e.Position ?? int.MaxValue).ThenBy(e => e.CreatedAt)
                    .Select(e =>
                    {
                        var people = members[e.CompetitionEntryId].OrderBy(m => m.SortOrder).Select(m => new EntryMemberDto
                        {
                            UserId = manages ? m.LinkedUserId : null,
                            FirstName = m.FirstName,
                            LastName = m.LastName,
                            Registered = m.LinkedUserId != null,
                            Mine = m.LinkedUserId is { } u && own.Contains(u),
                        }).ToList();
                        return new CompetitionEntryDto
                        {
                            EntryId = e.CompetitionEntryId,
                            Event = e.Event,
                            Branch = e.Branch,
                            Delegation = e.Delegation,
                            Position = e.Position,
                            Mine = people.Any(p => p.Mine),
                            Members = people,
                        };
                    }).ToList(),
            };
        }
    }
}
