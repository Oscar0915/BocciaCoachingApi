using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Organizations;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Biomedical
{
    public interface IBiomedService
    {
        // Profesional
        Task<ResponseContract<List<BiomedMembershipDto>>> MyMembershipsAsync(Guid proId, CancellationToken ct = default);
        Task<ResponseContract<List<BiomedAthleteRowDto>>> AthletesAsync(Guid proId, Guid orgId, DateTime today, CancellationToken ct = default);
        Task<ResponseContract<BiomedAthleteDetailDto>> AthleteAsync(Guid proId, Guid orgId, Guid athleteId, DateTime today, CancellationToken ct = default);
        Task<ResponseContract<HealthProblemDto>> CreateProblemAsync(Guid proId, Guid orgId, Guid athleteId, SaveHealthProblemDto dto, DateTime today, CancellationToken ct = default);
        Task<ResponseContract<HealthProblemDto>> UpdateProblemAsync(Guid proId, Guid problemId, SaveHealthProblemDto dto, DateTime today, CancellationToken ct = default);
        Task<ResponseContract<HealthProblemDto>> CloseProblemAsync(Guid proId, Guid problemId, CloseHealthProblemDto dto, DateTime today, CancellationToken ct = default);
        Task<ResponseContract<ClinicalNoteDto>> CreateNoteAsync(Guid proId, Guid orgId, Guid athleteId, SaveClinicalNoteDto dto, DateTime today, CancellationToken ct = default);
        Task<ResponseContract<ClinicalNoteDto>> UpdateNoteAsync(Guid proId, Guid noteId, SaveClinicalNoteDto dto, CancellationToken ct = default);
        Task<ResponseContract<ClinicalBackgroundDto>> SaveBackgroundAsync(Guid proId, Guid orgId, Guid athleteId, ClinicalBackgroundDto dto, CancellationToken ct = default);

        // Atleta
        Task<ResponseContract<List<MyBiomedConsentDto>>> MyConsentsAsync(Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<List<MyBiomedConsentDto>>> DecideAsync(Guid athleteId, DecideBiomedConsentDto dto, CancellationToken ct = default);

        // Entrenador o administrador de la entidad
        Task<ResponseContract<List<AthleteRestrictionDto>>> AthleteRestrictionsAsync(Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<List<AthleteRestrictionDto>>> TeamRestrictionsAsync(Guid userId, bool isAdmin, Guid teamId, CancellationToken ct = default);

        // Entidad
        /// <summary>ES: Avisa a los atletas que un profesional nuevo quiere acompañar su salud.</summary>
        Task NotifyAthletesOfProfessionalAsync(OrganizationMember member, string orgName, CancellationToken ct = default);
        /// <summary>ES: Atletas que hoy atiende un profesional (según su alcance), sin mirar la autorización.</summary>
        Task<List<Guid>> AthletesInScopeAsync(OrganizationMember member, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Equipo biomédico de las entidades. El profesional (fisioterapeuta, médico, preparador físico o
    /// psicólogo) ve el bienestar y lleva la historia clínica solo de los atletas de su entidad que estén
    /// en su alcance y lo hayan autorizado. Las notas privadas solo las ve quien las escribió. El
    /// entrenador del atleta ve únicamente la disponibilidad y la indicación de cada problema activo.
    /// </summary>
    public sealed class BiomedService(ApplicationDbContext context, INotifier notifier, ImageStore? imageStore = null) : IBiomedService
    {
        public const string TargetConsent = "biomed-consent";
        public const string TargetProfessional = "biomed";
        private const string NoAccess = "No tienes acceso a la información de salud de este atleta.";

        private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
        private static DateTime? Utc(DateTime? d) => d is { } v ? Utc(v) : null;
        private static string Name(string? first, string? last) => $"{first} {last}".Trim();

        private static string? Clean(string? text, int max)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var t = text.Trim();
            return t.Length > max ? t[..max] : t;
        }

        private static string? Pick(string? value, string[] allowed)
        {
            var v = (value ?? "").Trim().ToLowerInvariant();
            return allowed.Contains(v) ? v : null;
        }

        private static List<Guid>? ParseScope(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var ids = JsonSerializer.Deserialize<List<Guid>>(json);
                return ids is { Count: > 0 } ? ids : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static JsonElement? ParseJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        // ── Alcance y acceso ─────────────────────────────────────────

        private Task<OrganizationMember?> MembershipAsync(Guid proId, Guid orgId, CancellationToken ct) =>
            context.OrganizationMembers.AsNoTracking().FirstOrDefaultAsync(m =>
                m.OrganizationId == orgId && m.UserId == proId && m.Role == "biomed" && m.Status == "active", ct);

        public async Task<List<Guid>> AthletesInScopeAsync(OrganizationMember member, CancellationToken ct = default)
        {
            var athletes = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.OrganizationId == member.OrganizationId && m.Role == "athlete" && m.Status == "active" && m.UserId != null)
                .Select(m => m.UserId!.Value).Distinct().ToListAsync(ct);
            var scope = ParseScope(member.TeamScopeJson);
            if (scope == null) return athletes;
            var inTeams = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.Status && scope.Contains(tu.TeamId) && athletes.Contains(tu.UserId))
                .Select(tu => tu.UserId).Distinct().ToListAsync(ct);
            return inTeams;
        }

        private async Task<string> ConsentAsync(Guid orgId, Guid athleteId, Guid proId, CancellationToken ct) =>
            await context.BiomedConsents.AsNoTracking()
                .Where(c => c.OrganizationId == orgId && c.AthleteId == athleteId && c.ProfessionalId == proId)
                .Select(c => c.Status).FirstOrDefaultAsync(ct) ?? "pending";

        /// <summary>ES: La membresía si el profesional puede ver y escribir la información de salud del atleta.</summary>
        private async Task<OrganizationMember?> AccessAsync(Guid proId, Guid orgId, Guid athleteId, CancellationToken ct)
        {
            var member = await MembershipAsync(proId, orgId, ct);
            if (member == null) return null;
            if (!(await AthletesInScopeAsync(member, ct)).Contains(athleteId)) return null;
            return await ConsentAsync(orgId, athleteId, proId, ct) == "granted" ? member : null;
        }

        private async Task<Dictionary<Guid, List<string>>> TeamsByAthleteAsync(Guid orgId, List<Guid> athletes, CancellationToken ct)
        {
            var rows = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.Status && athletes.Contains(tu.UserId) && tu.Team!.OrganizationId == orgId && tu.Team.Status != false)
                .Select(tu => new { tu.UserId, Name = tu.Team!.NameTeam })
                .ToListAsync(ct);
            return rows.GroupBy(r => r.UserId).ToDictionary(g => g.Key, g => g.Select(x => x.Name ?? "—").Distinct().ToList());
        }

        // ── Profesional: entidades y atletas ─────────────────────────

        public async Task<ResponseContract<List<BiomedMembershipDto>>> MyMembershipsAsync(Guid proId, CancellationToken ct = default)
        {
            var rows = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.UserId == proId && m.Role == "biomed" && m.Status == "active")
                .Join(context.Organizations.AsNoTracking(), m => m.OrganizationId, o => o.OrganizationId, (m, o) => new { m, o })
                .OrderBy(x => x.o.Name)
                .ToListAsync(ct);
            var list = new List<BiomedMembershipDto>();
            foreach (var r in rows)
            {
                var scope = ParseScope(r.m.TeamScopeJson);
                list.Add(new BiomedMembershipDto
                {
                    MemberId = r.m.OrganizationMemberId,
                    OrganizationId = r.o.OrganizationId,
                    OrganizationName = r.o.Name,
                    OrganizationLogo = await OrganizationService.LogoAsync(imageStore, r.o.Logo, ct),
                    Specialty = r.m.Specialty ?? "physio",
                    ScopeTeams = scope == null
                        ? new()
                        : await context.Teams.AsNoTracking().Where(t => scope.Contains(t.TeamId))
                            .Select(t => t.NameTeam ?? "—").ToListAsync(ct),
                });
            }
            return ResponseContract<List<BiomedMembershipDto>>.Ok(list);
        }

        public async Task<ResponseContract<List<BiomedAthleteRowDto>>> AthletesAsync(Guid proId, Guid orgId, DateTime today, CancellationToken ct = default)
        {
            var member = await MembershipAsync(proId, orgId, ct);
            if (member == null) return ResponseContract<List<BiomedAthleteRowDto>>.Forbidden("No eres parte del equipo biomédico de esta entidad.");
            var ids = await AthletesInScopeAsync(member, ct);
            var users = await context.Users.AsNoTracking().Where(u => ids.Contains(u.UserId) && u.DeletedAt == null)
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Email, u.Category })
                .ToListAsync(ct);
            var consents = await context.BiomedConsents.AsNoTracking()
                .Where(c => c.OrganizationId == orgId && c.ProfessionalId == proId && ids.Contains(c.AthleteId))
                .ToDictionaryAsync(c => c.AthleteId, c => c.Status, ct);
            var granted = consents.Where(c => c.Value == "granted").Select(c => c.Key).ToList();
            var since = today.Date.AddDays(-14);
            var latest = await context.DailyWellnessAssessments.AsNoTracking()
                .Where(w => granted.Contains(w.AthleteId) && w.AssessmentDate >= since)
                .ToListAsync(ct);
            var lastBy = latest.GroupBy(w => w.AthleteId).ToDictionary(g => g.Key, g => g.OrderByDescending(w => w.AssessmentDate).First());
            var problems = await context.HealthProblems.AsNoTracking()
                .Where(p => p.OrganizationId == orgId && p.Status == "active" && granted.Contains(p.AthleteId))
                .OrderBy(p => p.StartDate)
                .ToListAsync(ct);
            var teams = await TeamsByAthleteAsync(orgId, ids, ct);

            var list = users.Select(u =>
            {
                var consent = consents.TryGetValue(u.UserId, out var st) ? st : "pending";
                var row = new BiomedAthleteRowDto
                {
                    AthleteId = u.UserId,
                    Name = Name(u.FirstName, u.LastName) is { Length: > 0 } n ? n : u.Email ?? "—",
                    Category = u.Category,
                    Teams = teams.TryGetValue(u.UserId, out var t) ? t : new(),
                    Consent = consent,
                };
                if (consent != "granted") return row;
                if (lastBy.TryGetValue(u.UserId, out var w))
                {
                    row.LastWellnessDate = Utc(w.AssessmentDate);
                    row.AnsweredToday = w.AssessmentDate.Date == today.Date;
                    if (row.AnsweredToday)
                    {
                        row.TotalScore = w.TotalScore;
                        row.ReadinessLevel = w.ReadinessLevel;
                        row.Fatigue = w.Fatigue;
                        row.Sleep = w.Sleep;
                        row.MusclePain = w.MusclePain;
                        row.Stress = w.Stress;
                        row.Mood = w.Mood;
                        row.FollowUp = ParseJson(w.FollowUpJson);
                    }
                }
                row.ActiveProblems = problems.Where(p => p.AthleteId == u.UserId).Select(Brief).ToList();
                return row;
            }).ToList();

            // Prioridad: rojo, amarillo, con problema activo, sin responder, verde; sin autorización al final.
            static int Rank(BiomedAthleteRowDto r) => r.Consent != "granted" ? 9
                : r.ReadinessLevel == "Red" ? 0
                : r.ReadinessLevel == "Yellow" ? 1
                : r.ActiveProblems.Count > 0 ? 2
                : !r.AnsweredToday ? 3 : 4;
            list = list.OrderBy(Rank).ThenBy(r => r.TotalScore ?? 99).ThenBy(r => r.Name).ToList();
            return ResponseContract<List<BiomedAthleteRowDto>>.Ok(list);
        }

        private static BiomedProblemBriefDto Brief(HealthProblem p) => new()
        {
            HealthProblemId = p.HealthProblemId,
            Kind = p.Kind,
            Region = p.Region,
            Side = p.Side,
            Diagnosis = p.Diagnosis,
            Availability = p.Availability,
        };

        public async Task<ResponseContract<BiomedAthleteDetailDto>> AthleteAsync(Guid proId, Guid orgId, Guid athleteId, DateTime today, CancellationToken ct = default)
        {
            var member = await MembershipAsync(proId, orgId, ct);
            if (member == null || !(await AthletesInScopeAsync(member, ct)).Contains(athleteId))
                return ResponseContract<BiomedAthleteDetailDto>.Forbidden(NoAccess);
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == athleteId, ct);
            if (user == null) return ResponseContract<BiomedAthleteDetailDto>.NotFound("El atleta no existe.");
            var teams = await TeamsByAthleteAsync(orgId, [athleteId], ct);
            var dto = new BiomedAthleteDetailDto
            {
                AthleteId = athleteId,
                OrganizationId = orgId,
                Name = Name(user.FirstName, user.LastName) is { Length: > 0 } n ? n : user.Email ?? "—",
                Category = user.Category,
                Age = Age(user.BirthDate, today),
                DominantHand = user.DominantHand,
                Teams = teams.TryGetValue(athleteId, out var t) ? t : new(),
                MySpecialty = member.Specialty ?? "physio",
                Consent = await ConsentAsync(orgId, athleteId, proId, ct),
            };
            if (dto.Consent != "granted") return ResponseContract<BiomedAthleteDetailDto>.Ok(dto);

            var since = today.Date.AddDays(-13);
            dto.Wellness = (await context.DailyWellnessAssessments.AsNoTracking()
                    .Where(w => w.AthleteId == athleteId && w.AssessmentDate >= since)
                    .OrderBy(w => w.AssessmentDate)
                    .ToListAsync(ct))
                .Select(w => new BiomedWellnessDayDto
                {
                    Date = Utc(w.AssessmentDate),
                    TotalScore = w.TotalScore,
                    ReadinessLevel = w.ReadinessLevel,
                    Fatigue = w.Fatigue,
                    Sleep = w.Sleep,
                    MusclePain = w.MusclePain,
                    Stress = w.Stress,
                    Mood = w.Mood,
                    Observations = w.Observations,
                    FollowUp = ParseJson(w.FollowUpJson),
                }).ToList();

            var bg = await context.ClinicalBackgrounds.AsNoTracking()
                .FirstOrDefaultAsync(b => b.OrganizationId == orgId && b.AthleteId == athleteId, ct);
            if (bg != null)
                dto.Background = new ClinicalBackgroundDto
                {
                    Conditions = bg.Conditions,
                    Surgeries = bg.Surgeries,
                    Allergies = bg.Allergies,
                    Medications = bg.Medications,
                    Notes = bg.Notes,
                    UpdatedAt = Utc(bg.UpdatedAt),
                    UpdatedByName = await UserNameAsync(bg.UpdatedById, ct),
                };

            var problems = await context.HealthProblems.AsNoTracking()
                .Where(p => p.OrganizationId == orgId && p.AthleteId == athleteId)
                .ToListAsync(ct);
            var notes = await context.ClinicalNotes.AsNoTracking()
                .Where(n => n.OrganizationId == orgId && n.AthleteId == athleteId && (n.Visibility != "private" || n.AuthorId == proId))
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync(ct);
            var names = await NamesAsync(problems.Select(p => p.CreatedById).Concat(notes.Select(n => n.AuthorId)), ct);
            dto.Problems = problems
                .OrderBy(p => p.Status == "active" ? 0 : 1)
                .ThenByDescending(p => p.Status == "active" ? p.StartDate : p.ClosedAt ?? p.StartDate)
                .Select(p => ToDto(p, today, names, notes.Count(n => n.HealthProblemId == p.HealthProblemId)))
                .ToList();
            dto.Notes = notes.Select(n => ToDto(n, proId, names)).ToList();
            return ResponseContract<BiomedAthleteDetailDto>.Ok(dto);
        }

        private static int? Age(DateTime? birth, DateTime today)
        {
            if (birth is not { } b) return null;
            var y = today.Year - b.Year;
            if (today.Month < b.Month || (today.Month == b.Month && today.Day < b.Day)) y--;
            return y < 0 ? null : y;
        }

        private async Task<string?> UserNameAsync(Guid id, CancellationToken ct) =>
            await context.Users.AsNoTracking().Where(u => u.UserId == id)
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct);

        private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            return await context.Users.AsNoTracking().Where(u => list.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => Name(u.FirstName, u.LastName), ct);
        }

        // ── Problemas de salud ───────────────────────────────────────

        private static int DaysLost(HealthProblem p, DateTime today) =>
            p.TimeLossDays + (p.UnavailableSince is { } since ? Math.Max(0, (today.Date - since.Date).Days + 1) : 0);

        private static HealthProblemDto ToDto(HealthProblem p, DateTime today, Dictionary<Guid, string> names, int notes)
        {
            var lost = DaysLost(p, p.Status == "closed" && p.ClosedAt is { } closed ? closed : today);
            var end = p.Status == "closed" && p.ClosedAt is { } c ? c.Date : today.Date;
            return new HealthProblemDto
            {
                HealthProblemId = p.HealthProblemId,
                AthleteId = p.AthleteId,
                Kind = p.Kind,
                Region = p.Region,
                Side = p.Side,
                Tissue = p.Tissue,
                Mechanism = p.Mechanism,
                Diagnosis = p.Diagnosis,
                Onset = p.Onset,
                Context = p.Context,
                AdaptiveEquipment = p.AdaptiveEquipment,
                StartDate = Utc(p.StartDate),
                ExpectedReturn = Utc(p.ExpectedReturn),
                Availability = p.Availability,
                Restriction = p.Restriction,
                Status = p.Status,
                ClosedAt = Utc(p.ClosedAt),
                TimeLossDays = lost,
                Severity = BiomedCatalog.Severity(lost),
                Day = Math.Max(1, (end - p.StartDate.Date).Days + 1),
                Specialty = p.Specialty,
                CreatedById = p.CreatedById,
                CreatedByName = names.TryGetValue(p.CreatedById, out var n) ? n : null,
                Notes = notes,
                CreatedAt = Utc(p.CreatedAt),
            };
        }

        /// <summary>ES: Valida y aplica los campos. Devuelve el mensaje de error, si lo hay.</summary>
        private static string? Apply(HealthProblem p, SaveHealthProblemDto dto, DateTime today, bool isNew)
        {
            var kind = Pick(dto.Kind, BiomedCatalog.Kinds) ?? "injury";
            var diagnosis = Clean(dto.Diagnosis, 200);
            if (diagnosis == null || diagnosis.Length < 3) return "Escribe el diagnóstico.";
            var region = Pick(dto.Region, BiomedCatalog.Regions);
            var side = Pick(dto.Side, BiomedCatalog.Sides);
            var tissue = Pick(dto.Tissue, BiomedCatalog.Tissues);
            if (kind == "injury" && (region == null || side == null || tissue == null))
                return "En una lesión elige la región, el lado y el tejido.";
            var onset = Pick(dto.Onset, BiomedCatalog.Onsets);
            if (onset == null) return "Indica si apareció de forma súbita o gradual.";
            var contextValue = Pick(dto.Context, BiomedCatalog.Contexts);
            if (contextValue == null) return "Indica si pasó en entrenamiento, en competencia o fuera del deporte.";
            var availability = Pick(dto.Availability, BiomedCatalog.Availabilities);
            if (availability == null) return "Indica si puede entrenar.";
            var start = (dto.StartDate ?? today).Date;
            if (start > today.Date.AddDays(1)) return "La fecha de inicio no puede ser futura.";
            if (dto.ExpectedReturn is { } ret && ret.Date < start) return "El retorno previsto no puede ser antes del inicio.";

            p.Kind = kind;
            p.Region = region;
            p.Side = side;
            p.Tissue = tissue;
            p.Mechanism = Pick(dto.Mechanism, BiomedCatalog.Mechanisms);
            p.Diagnosis = diagnosis;
            p.Onset = onset;
            p.Context = contextValue;
            p.AdaptiveEquipment = dto.AdaptiveEquipment;
            p.StartDate = start;
            p.ExpectedReturn = dto.ExpectedReturn?.Date;
            p.Restriction = availability == "available" ? null : Clean(dto.Restriction, 300);
            SetAvailability(p, availability, isNew ? start : today);
            return null;
        }

        /// <summary>ES: Cambia la disponibilidad llevando la cuenta de los días de baja.</summary>
        private static void SetAvailability(HealthProblem p, string availability, DateTime day)
        {
            if (p.Availability == "unavailable" && availability != "unavailable" && p.UnavailableSince is { } since)
            {
                // Se cuentan los días sin entrenar hasta ayer: hoy ya puede (al menos con restricción).
                p.TimeLossDays += Math.Max(0, (day.Date - since.Date).Days);
                p.UnavailableSince = null;
            }
            if (availability == "unavailable" && p.UnavailableSince == null) p.UnavailableSince = day.Date;
            p.Availability = availability;
        }

        public async Task<ResponseContract<HealthProblemDto>> CreateProblemAsync(Guid proId, Guid orgId, Guid athleteId, SaveHealthProblemDto dto, DateTime today, CancellationToken ct = default)
        {
            var member = await AccessAsync(proId, orgId, athleteId, ct);
            if (member == null) return ResponseContract<HealthProblemDto>.Forbidden(NoAccess);
            var p = new HealthProblem
            {
                HealthProblemId = Guid.NewGuid(),
                OrganizationId = orgId,
                AthleteId = athleteId,
                CreatedById = proId,
                Specialty = member.Specialty ?? "physio",
                Status = "active",
                Availability = "available",
                CreatedAt = DateTime.UtcNow,
            };
            if (Apply(p, dto, today, isNew: true) is { } error) return ResponseContract<HealthProblemDto>.Invalid(error);
            context.HealthProblems.Add(p);
            await context.SaveChangesAsync(ct);
            await NotifyCoachesAsync(p, proId, ct);
            var names = await NamesAsync([proId], ct);
            return ResponseContract<HealthProblemDto>.Created(ToDto(p, today, names, 0), "Problema de salud registrado");
        }

        public async Task<ResponseContract<HealthProblemDto>> UpdateProblemAsync(Guid proId, Guid problemId, SaveHealthProblemDto dto, DateTime today, CancellationToken ct = default)
        {
            var p = await context.HealthProblems.FirstOrDefaultAsync(x => x.HealthProblemId == problemId, ct);
            if (p == null) return ResponseContract<HealthProblemDto>.NotFound("El problema de salud no existe.");
            if (await AccessAsync(proId, p.OrganizationId, p.AthleteId, ct) == null)
                return ResponseContract<HealthProblemDto>.Forbidden(NoAccess);
            if (p.Status != "active") return ResponseContract<HealthProblemDto>.Invalid("Ese problema ya tiene alta.");
            var before = (p.Availability, p.Restriction);
            if (Apply(p, dto, today, isNew: false) is { } error) return ResponseContract<HealthProblemDto>.Invalid(error);
            p.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            if (before != (p.Availability, p.Restriction)) await NotifyCoachesAsync(p, proId, ct);
            return ResponseContract<HealthProblemDto>.Ok(await DtoAsync(p, today, ct), "Cambios guardados");
        }

        public async Task<ResponseContract<HealthProblemDto>> CloseProblemAsync(Guid proId, Guid problemId, CloseHealthProblemDto dto, DateTime today, CancellationToken ct = default)
        {
            var p = await context.HealthProblems.FirstOrDefaultAsync(x => x.HealthProblemId == problemId, ct);
            if (p == null) return ResponseContract<HealthProblemDto>.NotFound("El problema de salud no existe.");
            if (await AccessAsync(proId, p.OrganizationId, p.AthleteId, ct) == null)
                return ResponseContract<HealthProblemDto>.Forbidden(NoAccess);
            if (p.Status != "active") return ResponseContract<HealthProblemDto>.Invalid("Ese problema ya tiene alta.");
            Close(p, proId, (dto.Date ?? today).Date, today);
            await context.SaveChangesAsync(ct);
            await NotifyCoachesAsync(p, proId, ct);
            return ResponseContract<HealthProblemDto>.Ok(await DtoAsync(p, today, ct), "Alta registrada");
        }

        private static void Close(HealthProblem p, Guid proId, DateTime day, DateTime today)
        {
            if (day < p.StartDate.Date) day = p.StartDate.Date;
            if (day > today.Date) day = today.Date;
            SetAvailability(p, "available", day);
            p.Restriction = null;
            p.Status = "closed";
            p.ClosedAt = day;
            p.ClosedById = proId;
            p.UpdatedAt = DateTime.UtcNow;
        }

        private async Task<HealthProblemDto> DtoAsync(HealthProblem p, DateTime today, CancellationToken ct)
        {
            var names = await NamesAsync([p.CreatedById], ct);
            var notes = await context.ClinicalNotes.CountAsync(n => n.HealthProblemId == p.HealthProblemId, ct);
            return ToDto(p, today, names, notes);
        }

        // ── Notas y antecedentes ─────────────────────────────────────

        private static ClinicalNoteDto ToDto(ClinicalNote n, Guid me, Dictionary<Guid, string> names) => new()
        {
            ClinicalNoteId = n.ClinicalNoteId,
            Type = n.Type,
            Specialty = n.Specialty,
            AuthorId = n.AuthorId,
            AuthorName = names.TryGetValue(n.AuthorId, out var name) ? name : null,
            Mine = n.AuthorId == me,
            HealthProblemId = n.HealthProblemId,
            Subjective = n.Subjective,
            Objective = n.Objective,
            Plan = n.Plan,
            NextControl = Utc(n.NextControl),
            Visibility = n.Visibility,
            CreatedAt = Utc(n.CreatedAt),
            UpdatedAt = Utc(n.UpdatedAt),
        };

        private static string? ApplyNote(ClinicalNote n, SaveClinicalNoteDto dto)
        {
            var type = Pick(dto.Type, BiomedCatalog.NoteTypes) ?? "general";
            var subjective = Clean(dto.Subjective, 4000);
            var objective = Clean(dto.Objective, 4000);
            var plan = Clean(dto.Plan, 4000);
            if (subjective == null && objective == null && plan == null) return "Escribe al menos una parte de la nota.";
            if (type is "followup" or "discharge" && dto.HealthProblemId == null)
                return "Vincula la nota a la lesión o enfermedad que sigue.";
            n.Type = type;
            n.HealthProblemId = dto.HealthProblemId;
            n.Subjective = subjective;
            n.Objective = objective;
            n.Plan = plan;
            n.NextControl = dto.NextControl?.Date;
            n.Visibility = Pick(dto.Visibility, BiomedCatalog.Visibilities) ?? "team";
            return null;
        }

        public async Task<ResponseContract<ClinicalNoteDto>> CreateNoteAsync(Guid proId, Guid orgId, Guid athleteId, SaveClinicalNoteDto dto, DateTime today, CancellationToken ct = default)
        {
            var member = await AccessAsync(proId, orgId, athleteId, ct);
            if (member == null) return ResponseContract<ClinicalNoteDto>.Forbidden(NoAccess);
            var n = new ClinicalNote
            {
                ClinicalNoteId = Guid.NewGuid(),
                OrganizationId = orgId,
                AthleteId = athleteId,
                AuthorId = proId,
                Specialty = member.Specialty ?? "physio",
                CreatedAt = DateTime.UtcNow,
            };
            if (ApplyNote(n, dto) is { } error) return ResponseContract<ClinicalNoteDto>.Invalid(error);
            HealthProblem? problem = null;
            if (n.HealthProblemId is { } pid)
            {
                problem = await context.HealthProblems.FirstOrDefaultAsync(p =>
                    p.HealthProblemId == pid && p.OrganizationId == orgId && p.AthleteId == athleteId, ct);
                if (problem == null) return ResponseContract<ClinicalNoteDto>.Invalid("Esa lesión no es de este atleta.");
            }
            context.ClinicalNotes.Add(n);
            // Una nota de alta cierra la lesión que sigue.
            var closed = n.Type == "discharge" && problem is { Status: "active" };
            if (closed) Close(problem!, proId, today, today);
            await context.SaveChangesAsync(ct);
            if (closed) await NotifyCoachesAsync(problem!, proId, ct);
            var names = await NamesAsync([proId], ct);
            return ResponseContract<ClinicalNoteDto>.Created(ToDto(n, proId, names), closed ? "Nota guardada y alta registrada" : "Nota guardada");
        }

        public async Task<ResponseContract<ClinicalNoteDto>> UpdateNoteAsync(Guid proId, Guid noteId, SaveClinicalNoteDto dto, CancellationToken ct = default)
        {
            var n = await context.ClinicalNotes.FirstOrDefaultAsync(x => x.ClinicalNoteId == noteId, ct);
            if (n == null) return ResponseContract<ClinicalNoteDto>.NotFound("La nota no existe.");
            if (n.AuthorId != proId) return ResponseContract<ClinicalNoteDto>.Forbidden("Solo quien escribió la nota puede corregirla.");
            if (await AccessAsync(proId, n.OrganizationId, n.AthleteId, ct) == null)
                return ResponseContract<ClinicalNoteDto>.Forbidden(NoAccess);
            var type = n.Type;
            if (ApplyNote(n, dto) is { } error) return ResponseContract<ClinicalNoteDto>.Invalid(error);
            if (n.HealthProblemId is { } pid && !await context.HealthProblems.AnyAsync(p =>
                    p.HealthProblemId == pid && p.OrganizationId == n.OrganizationId && p.AthleteId == n.AthleteId, ct))
                return ResponseContract<ClinicalNoteDto>.Invalid("Esa lesión no es de este atleta.");
            // El tipo de una nota de alta no cambia (ya cerró la lesión).
            if (type == "discharge") n.Type = type;
            n.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            var names = await NamesAsync([proId], ct);
            return ResponseContract<ClinicalNoteDto>.Ok(ToDto(n, proId, names), "Nota corregida");
        }

        public async Task<ResponseContract<ClinicalBackgroundDto>> SaveBackgroundAsync(Guid proId, Guid orgId, Guid athleteId, ClinicalBackgroundDto dto, CancellationToken ct = default)
        {
            if (await AccessAsync(proId, orgId, athleteId, ct) == null)
                return ResponseContract<ClinicalBackgroundDto>.Forbidden(NoAccess);
            var bg = await context.ClinicalBackgrounds.FirstOrDefaultAsync(b => b.OrganizationId == orgId && b.AthleteId == athleteId, ct);
            if (bg == null)
            {
                bg = new ClinicalBackground { ClinicalBackgroundId = Guid.NewGuid(), OrganizationId = orgId, AthleteId = athleteId };
                context.ClinicalBackgrounds.Add(bg);
            }
            bg.Conditions = Clean(dto.Conditions, 2000);
            bg.Surgeries = Clean(dto.Surgeries, 2000);
            bg.Allergies = Clean(dto.Allergies, 1000);
            bg.Medications = Clean(dto.Medications, 2000);
            bg.Notes = Clean(dto.Notes, 2000);
            bg.UpdatedById = proId;
            bg.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<ClinicalBackgroundDto>.Ok(new ClinicalBackgroundDto
            {
                Conditions = bg.Conditions,
                Surgeries = bg.Surgeries,
                Allergies = bg.Allergies,
                Medications = bg.Medications,
                Notes = bg.Notes,
                UpdatedAt = Utc(bg.UpdatedAt),
                UpdatedByName = await UserNameAsync(proId, ct),
            }, "Antecedentes guardados");
        }

        // ── Atleta: autorizaciones ───────────────────────────────────

        public async Task<ResponseContract<List<MyBiomedConsentDto>>> MyConsentsAsync(Guid athleteId, CancellationToken ct = default)
        {
            var orgs = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.UserId == athleteId && m.Role == "athlete" && m.Status == "active")
                .Select(m => m.OrganizationId).Distinct().ToListAsync(ct);
            var pros = await context.OrganizationMembers.AsNoTracking()
                .Where(m => orgs.Contains(m.OrganizationId) && m.Role == "biomed" && m.Status == "active" && m.UserId != null)
                .ToListAsync(ct);
            var consents = await context.BiomedConsents.AsNoTracking().Where(c => c.AthleteId == athleteId).ToListAsync(ct);
            var orgNames = await context.Organizations.AsNoTracking().Where(o => orgs.Contains(o.OrganizationId))
                .ToDictionaryAsync(o => o.OrganizationId, o => o.Name, ct);
            var names = await NamesAsync(pros.Select(p => p.UserId!.Value), ct);
            var list = new List<MyBiomedConsentDto>();
            foreach (var p in pros)
            {
                if (!(await AthletesInScopeAsync(p, ct)).Contains(athleteId)) continue;
                var c = consents.FirstOrDefault(x => x.OrganizationId == p.OrganizationId && x.ProfessionalId == p.UserId);
                list.Add(new MyBiomedConsentDto
                {
                    OrganizationId = p.OrganizationId,
                    OrganizationName = orgNames.TryGetValue(p.OrganizationId, out var on) ? on : "—",
                    ProfessionalId = p.UserId!.Value,
                    ProfessionalName = names.TryGetValue(p.UserId!.Value, out var pn) && pn.Length > 0 ? pn : p.Email ?? "—",
                    Specialty = p.Specialty ?? "physio",
                    Status = c?.Status ?? "pending",
                    DecidedAt = c == null ? null : Utc(c.DecidedAt),
                });
            }
            return ResponseContract<List<MyBiomedConsentDto>>.Ok(list
                .OrderBy(x => x.Status == "pending" ? 0 : 1).ThenBy(x => x.OrganizationName).ThenBy(x => x.ProfessionalName).ToList());
        }

        public async Task<ResponseContract<List<MyBiomedConsentDto>>> DecideAsync(Guid athleteId, DecideBiomedConsentDto dto, CancellationToken ct = default)
        {
            var mine = await MyConsentsAsync(athleteId, ct);
            var item = mine.Data?.FirstOrDefault(x => x.OrganizationId == dto.OrganizationId && x.ProfessionalId == dto.ProfessionalId);
            if (item == null) return ResponseContract<List<MyBiomedConsentDto>>.NotFound("Ese profesional ya no hace parte del equipo biomédico de tu entidad.");
            var row = await context.BiomedConsents.FirstOrDefaultAsync(c =>
                c.OrganizationId == dto.OrganizationId && c.AthleteId == athleteId && c.ProfessionalId == dto.ProfessionalId, ct);
            var now = DateTime.UtcNow;
            var status = dto.Grant ? "granted" : row?.Status == "granted" ? "revoked" : "declined";
            if (row == null)
            {
                row = new BiomedConsent
                {
                    BiomedConsentId = Guid.NewGuid(),
                    OrganizationId = dto.OrganizationId,
                    AthleteId = athleteId,
                    ProfessionalId = dto.ProfessionalId,
                    CreatedAt = now,
                };
                context.BiomedConsents.Add(row);
            }
            var wasGranted = row.Status == "granted" && row.DecidedAt != default;
            row.Status = status;
            row.DecidedAt = now;
            await context.SaveChangesAsync(ct);

            var me = await UserNameAsync(athleteId, ct) ?? "Un atleta";
            if (dto.Grant && !wasGranted)
                await notifier.NotifyAsync(dto.ProfessionalId, athleteId, NotificationKinds.Team,
                    $"{me} te autorizó",
                    "Ya puedes ver su bienestar y llevar su historia clínica.", athleteId, ct, TargetProfessional);
            else if (!dto.Grant && wasGranted)
                await notifier.NotifyAsync(dto.ProfessionalId, athleteId, NotificationKinds.Team,
                    $"{me} quitó tu acceso",
                    "Ya no puedes ver su bienestar ni su historia clínica. Lo que escribiste se conserva.", athleteId, ct, TargetProfessional);
            return await MyConsentsAsync(athleteId, ct);
        }

        public async Task NotifyAthletesOfProfessionalAsync(OrganizationMember member, string orgName, CancellationToken ct = default)
        {
            if (member.UserId is not { } proId) return;
            var name = await UserNameAsync(proId, ct) ?? "Un profesional";
            foreach (var athlete in await AthletesInScopeAsync(member, ct))
                await notifier.NotifyAsync(athlete, proId, NotificationKinds.Team,
                    $"{name} quiere acompañar tu salud",
                    $"Es {BiomedCatalog.SpecialtyLabel(member.Specialty)} de {orgName}. Si lo autorizas, verá tu bienestar y llevará tu historia clínica.",
                    member.OrganizationId, ct, TargetConsent);
        }

        // ── Entrenador: restricciones ────────────────────────────────

        private async Task<bool> CoachesOrAdministersAsync(Guid userId, Guid athleteId, CancellationToken ct) =>
            await context.TeamsUsers.AsNoTracking()
                .Where(m => m.UserId == athleteId && m.Status)
                .AnyAsync(m => context.Teams.Any(t => t.TeamId == m.TeamId && t.CoachId == userId) ||
                               context.TeamsUsers.Any(c => c.TeamId == m.TeamId && c.UserId == userId && c.Status &&
                                                           c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach)), ct)
            || await context.OrganizationMembers.AsNoTracking().AnyAsync(a =>
                a.UserId == userId && a.Role == "admin" && a.Status == "active" &&
                context.OrganizationMembers.Any(m => m.OrganizationId == a.OrganizationId && m.UserId == athleteId &&
                                                     m.Role == "athlete" && m.Status == "active"), ct);

        private async Task<List<AthleteRestrictionDto>> RestrictionsAsync(List<Guid> athletes, CancellationToken ct)
        {
            var rows = await context.HealthProblems.AsNoTracking()
                .Where(p => athletes.Contains(p.AthleteId) && p.Status == "active" && p.Availability != "available")
                .OrderBy(p => p.StartDate)
                .ToListAsync(ct);
            var names = await NamesAsync(rows.Select(r => r.AthleteId), ct);
            return rows.Select(p => new AthleteRestrictionDto
            {
                AthleteId = p.AthleteId,
                AthleteName = names.TryGetValue(p.AthleteId, out var n) ? n : null,
                Kind = p.Kind,
                Region = p.Region,
                Side = p.Side,
                Availability = p.Availability,
                Restriction = p.Restriction,
                StartDate = Utc(p.StartDate),
                ExpectedReturn = Utc(p.ExpectedReturn),
                Specialty = p.Specialty,
            }).ToList();
        }

        public async Task<ResponseContract<List<AthleteRestrictionDto>>> AthleteRestrictionsAsync(Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default)
        {
            if (!isAdmin && userId != athleteId && !await CoachesOrAdministersAsync(userId, athleteId, ct))
                return ResponseContract<List<AthleteRestrictionDto>>.Forbidden("No entrenas a este atleta.");
            return ResponseContract<List<AthleteRestrictionDto>>.Ok(await RestrictionsAsync([athleteId], ct));
        }

        public async Task<ResponseContract<List<AthleteRestrictionDto>>> TeamRestrictionsAsync(Guid userId, bool isAdmin, Guid teamId, CancellationToken ct = default)
        {
            var team = await context.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.TeamId == teamId, ct);
            if (team == null) return ResponseContract<List<AthleteRestrictionDto>>.NotFound("El equipo no existe.");
            var isCoach = team.CoachId == userId || await context.TeamsUsers.AsNoTracking().AnyAsync(c =>
                c.TeamId == teamId && c.UserId == userId && c.Status && c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach), ct);
            var isOrgAdmin = team.OrganizationId is { } org && await context.OrganizationMembers.AsNoTracking().AnyAsync(m =>
                m.OrganizationId == org && m.UserId == userId && m.Role == "admin" && m.Status == "active", ct);
            if (!isAdmin && !isCoach && !isOrgAdmin)
                return ResponseContract<List<AthleteRestrictionDto>>.Forbidden("No entrenas este equipo.");
            var athletes = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.TeamId == teamId && tu.Status && tu.UserId != team.CoachId)
                .Select(tu => tu.UserId).ToListAsync(ct);
            return ResponseContract<List<AthleteRestrictionDto>>.Ok(await RestrictionsAsync(athletes, ct));
        }

        /// <summary>ES: Avisa a los entrenadores del atleta cuando cambia lo que pueden hacer en el entrenamiento.</summary>
        private async Task NotifyCoachesAsync(HealthProblem p, Guid proId, CancellationToken ct)
        {
            var teamIds = await context.TeamsUsers.AsNoTracking().Where(tu => tu.UserId == p.AthleteId && tu.Status)
                .Select(tu => tu.TeamId).ToListAsync(ct);
            var coaches = await context.Teams.AsNoTracking().Where(t => teamIds.Contains(t.TeamId) && t.Status != false)
                .Select(t => t.CoachId).Distinct().ToListAsync(ct);
            if (coaches.Count == 0) return;
            var athlete = await UserNameAsync(p.AthleteId, ct) ?? "Tu atleta";
            var (title, message) = p.Status == "closed"
                ? ($"{athlete} recibió el alta", "Puede volver a entrenar sin restricciones.")
                : p.Availability switch
                {
                    "unavailable" => ($"{athlete} no puede entrenar", p.Restriction ?? "El equipo biomédico indicó reposo."),
                    "restricted" => ($"{athlete} entrena con restricción", p.Restriction ?? "Revisa la indicación del equipo biomédico."),
                    _ => ($"{athlete} puede entrenar", "El equipo biomédico levantó la restricción."),
                };
            foreach (var coach in coaches.Where(c => c != p.AthleteId))
                await notifier.NotifyAsync(coach, proId, NotificationKinds.Team, title, message, p.AthleteId, ct, "athlete-health");
        }
    }
}
