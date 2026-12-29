using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Profile
{
    // ── DTOs ─────────────────────────────────────────────────────────

    public sealed class VerificationFileInputDto
    {
        /// <summary>ES: doc_front | doc_back | selfie | proof.</summary>
        public string Kind { get; set; } = string.Empty;
        /// <summary>ES: Data URL (data:image/jpeg;base64,...) o base64 puro. JPEG, PNG, WebP o PDF (solo el soporte).</summary>
        public string Data { get; set; } = string.Empty;
    }

    public sealed class SubmitVerificationDto
    {
        public string FullName { get; set; } = string.Empty;
        public DateTime? BirthDate { get; set; }
        public string DocumentType { get; set; } = "CC";
        /// <summary>ES: Número del documento: solo se guardan los últimos 4 dígitos.</summary>
        public string DocumentNumber { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Club { get; set; }
        public string ProofKind { get; set; } = string.Empty;
        public Guid? EndorserCoachId { get; set; }
        public bool Consent { get; set; }
        public List<VerificationFileInputDto> Files { get; set; } = new();
    }

    public sealed class VerificationCoachDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? TeamName { get; set; }
    }

    /// <summary>ES: Estado de la verificación del usuario autenticado.</summary>
    public sealed class MyVerificationDto
    {
        /// <summary>ES: none | pending | approved | rejected | more_info.</summary>
        public string Status { get; set; } = "none";
        /// <summary>ES: atleta | entrenador (según el rol de su cuenta).</summary>
        public string Role { get; set; } = "atleta";
        public DateTime? VerifiedAt { get; set; }
        public string? Summary { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewNote { get; set; }
        public string? ProofKind { get; set; }
        public string? EndorsementStatus { get; set; }
        public string? EndorserName { get; set; }
        /// <summary>ES: Entrenadores verificados de sus equipos que pueden avalarlo.</summary>
        public List<VerificationCoachDto> EligibleCoaches { get; set; } = new();
        /// <summary>ES: Datos para llenar el formulario.</summary>
        public string? FullName { get; set; }
        public DateTime? BirthDate { get; set; }
        public string? Category { get; set; }
        public string? Club { get; set; }
    }

    public sealed class EndorsementRequestDto
    {
        public Guid VerificationId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Club { get; set; }
        public string? TeamName { get; set; }
        public DateTime? MemberSince { get; set; }
        public int Sessions { get; set; }
        public DateTime SubmittedAt { get; set; }
    }

    public sealed class EndorseDto
    {
        public bool Accept { get; set; }
    }

    public sealed class AdminVerificationQuery : PageQuery
    {
        /// <summary>ES: pending (incluye more_info) | approved | rejected.</summary>
        public string? Status { get; set; }
    }

    public sealed class AdminVerificationListItemDto
    {
        public Guid VerificationId { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string Role { get; set; } = "atleta";
        public string? Category { get; set; }
        public string ProofKind { get; set; } = string.Empty;
        public string? EndorsementStatus { get; set; }
        public string Status { get; set; } = "pending";
        public DateTime SubmittedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
    }

    public sealed class AdminVerificationFileDto
    {
        public Guid FileId { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public int SizeBytes { get; set; }
    }

    public sealed class AdminVerificationDetailDto
    {
        public Guid VerificationId { get; set; }
        public Guid UserId { get; set; }
        public string AccountName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public DateTime AccountCreatedAt { get; set; }
        public string Role { get; set; } = "atleta";
        public string Status { get; set; } = "pending";
        public string FullName { get; set; } = string.Empty;
        public DateTime? BirthDate { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public string DocumentLast4 { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Club { get; set; }
        public string ProofKind { get; set; } = string.Empty;
        public string? EndorserName { get; set; }
        public bool EndorserVerified { get; set; }
        public string? EndorsementStatus { get; set; }
        public DateTime? EndorsedAt { get; set; }
        public DateTime ConsentAt { get; set; }
        public DateTime SubmittedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewerName { get; set; }
        public string? ReviewNote { get; set; }
        public List<string> Checks { get; set; } = new();
        public int PreviousAttempts { get; set; }
        public List<AdminVerificationFileDto> Files { get; set; } = new();
    }

    public sealed class AdminVerificationFileContentDto
    {
        public string ContentType { get; set; } = string.Empty;
        /// <summary>ES: base64 (para armar un data URL en el navegador).</summary>
        public string Data { get; set; } = string.Empty;
    }

    public sealed class AdminVerificationDecisionDto
    {
        public List<string> Checks { get; set; } = new();
        public string? Note { get; set; }
    }

    // ── Servicio ─────────────────────────────────────────────────────

    public interface IProfileVerificationService
    {
        Task<ResponseContract<MyVerificationDto>> GetMineAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<MyVerificationDto>> SubmitAsync(Guid userId, SubmitVerificationDto dto, CancellationToken ct = default);
        Task<ResponseContract<MyVerificationDto>> CancelAsync(Guid userId, CancellationToken ct = default);

        Task<ResponseContract<List<EndorsementRequestDto>>> EndorsementsAsync(Guid coachId, CancellationToken ct = default);
        Task<ResponseContract<bool>> EndorseAsync(Guid coachId, Guid verificationId, bool accept, CancellationToken ct = default);

        Task<ResponseContract<PagedResult<AdminVerificationListItemDto>>> AdminSearchAsync(AdminVerificationQuery query, CancellationToken ct = default);
        Task<ResponseContract<int>> AdminPendingCountAsync(CancellationToken ct = default);
        Task<ResponseContract<AdminVerificationDetailDto>> AdminGetAsync(Guid id, CancellationToken ct = default);
        Task<ResponseContract<AdminVerificationFileContentDto>> AdminFileAsync(Guid id, Guid fileId, CancellationToken ct = default);
        Task<ResponseContract<AdminVerificationDetailDto>> AdminDecideAsync(Guid id, Guid adminId, string decision, AdminVerificationDecisionDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Verificación de perfiles. Los documentos se guardan en base de datos (no en el disco, que en el
    /// hosting se pierde al redesplegar) solo mientras dura la revisión: al aprobar, rechazar o pedir otro
    /// documento se borran y queda el resultado (fecha, rol y resumen de lo comprobado en el usuario).
    /// </summary>
    public sealed class ProfileVerificationService(ApplicationDbContext context, INotifier notifier, ImageStore? imageStore = null) : IProfileVerificationService
    {
        private const int MaxFileBytes = 6 * 1024 * 1024;

        private static readonly Dictionary<string, string> ProofLabels = new()
        {
            ["clasificacion"] = "Tarjeta de clasificación funcional",
            ["certificado_club"] = "Certificado del club o la liga",
            ["aval_entrenador"] = "Aval de su entrenador verificado",
            ["certificado_liga"] = "Certificado de la liga o federación",
            ["titulo"] = "Título o curso de entrenador",
            ["carta_club"] = "Carta del club",
        };

        private static readonly string[] AthleteProofs = ["clasificacion", "certificado_club", "aval_entrenador"];
        private static readonly string[] CoachProofs = ["certificado_liga", "titulo", "carta_club"];

        public const string TargetMine = "verification";
        public const string TargetEndorsements = "verification-endorsements";

        private static string Name(string? first, string? last) => $"{first} {last}".Trim();

        private async Task<string> RoleOfAsync(Guid userId, CancellationToken ct) =>
            await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Coach, ct)
                ? "entrenador" : "atleta";

        /// <summary>ES: Entrenadores verificados que comparten un equipo activo con el atleta.</summary>
        private async Task<List<VerificationCoachDto>> EligibleCoachesAsync(Guid athleteId, CancellationToken ct)
        {
            var teamIds = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId && tu.Status)
                .Select(tu => tu.TeamId)
                .ToListAsync(ct);
            if (teamIds.Count == 0) return new();
            var owners = await context.Teams.AsNoTracking()
                .Where(t => teamIds.Contains(t.TeamId))
                .Select(t => new { t.CoachId, t.NameTeam })
                .ToListAsync(ct);
            var staff = await context.TeamsUsers.AsNoTracking()
                .Where(tu => teamIds.Contains(tu.TeamId) && tu.Status && tu.UserId != athleteId &&
                             tu.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach))
                .Select(tu => new { CoachId = tu.UserId, NameTeam = tu.Team!.NameTeam })
                .ToListAsync(ct);
            var candidates = owners.Select(o => (o.CoachId, o.NameTeam)).Concat(staff.Select(s => (s.CoachId, s.NameTeam)))
                .GroupBy(c => c.CoachId).ToDictionary(g => g.Key, g => g.First().NameTeam);
            var ids = candidates.Keys.ToList();
            var coaches = await context.Users.AsNoTracking()
                .Where(u => ids.Contains(u.UserId) && u.VerifiedAt != null && u.DeletedAt == null)
                .Select(u => new { u.UserId, u.FirstName, u.LastName })
                .ToListAsync(ct);
            return coaches.Select(c => new VerificationCoachDto
            {
                UserId = c.UserId,
                Name = Name(c.FirstName, c.LastName),
                TeamName = candidates[c.UserId],
            }).OrderBy(c => c.Name).ToList();
        }

        public async Task<ResponseContract<MyVerificationDto>> GetMineAsync(Guid userId, CancellationToken ct = default)
        {
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, ct);
            if (user == null) return ResponseContract<MyVerificationDto>.NotFound("Usuario no encontrado.");
            var role = await RoleOfAsync(userId, ct);
            var last = await context.ProfileVerifications.AsNoTracking()
                .Where(v => v.UserId == userId && v.Status != "cancelled")
                .OrderByDescending(v => v.SubmittedAt)
                .FirstOrDefaultAsync(ct);
            var dto = new MyVerificationDto
            {
                Role = role,
                VerifiedAt = user.VerifiedAt,
                Summary = user.VerifiedSummary,
                FullName = Name(user.FirstName, user.LastName),
                BirthDate = user.BirthDate,
                Category = user.Category,
                Club = user.Club,
                EligibleCoaches = role == "atleta" ? await EligibleCoachesAsync(userId, ct) : new(),
            };
            if (user.VerifiedAt != null) dto.Status = "approved";
            if (last != null && (user.VerifiedAt == null || last.SubmittedAt > user.VerifiedAt))
            {
                dto.Status = last.Status == "approved" && user.VerifiedAt == null ? "none" : last.Status;
                dto.SubmittedAt = last.SubmittedAt;
                dto.ReviewedAt = last.ReviewedAt;
                dto.ReviewNote = last.Status is "rejected" or "more_info" ? last.ReviewNote : null;
                dto.ProofKind = last.ProofKind;
                dto.EndorsementStatus = last.EndorsementStatus;
                if (last.EndorserCoachId is { } coachId)
                {
                    var coach = await context.Users.AsNoTracking().Where(u => u.UserId == coachId)
                        .Select(u => new { u.FirstName, u.LastName }).FirstOrDefaultAsync(ct);
                    dto.EndorserName = coach == null ? null : Name(coach.FirstName, coach.LastName);
                }
            }
            return ResponseContract<MyVerificationDto>.Ok(dto);
        }

        /// <summary>ES: Borra los documentos de las solicitudes, también de S3.</summary>
        private async Task DeleteFilesAsync(List<Guid> verificationIds, CancellationToken ct)
        {
            var keys = await context.ProfileVerificationFiles
                .Where(f => verificationIds.Contains(f.ProfileVerificationId) && f.StorageKey != null)
                .Select(f => f.StorageKey).ToArrayAsync(ct);
            await context.ProfileVerificationFiles.Where(f => verificationIds.Contains(f.ProfileVerificationId)).ExecuteDeleteAsync(ct);
            if (imageStore != null) await imageStore.DeleteAsync(keys);
        }

        private static (string? ContentType, byte[]? Bytes, string? Error) Decode(string raw, bool allowPdf)
        {
            var data = (raw ?? "").Trim();
            string? declared = null;
            if (data.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var comma = data.IndexOf(',');
                if (comma < 0) return (null, null, "Archivo inválido.");
                declared = data[5..comma].Split(';')[0].ToLowerInvariant();
                data = data[(comma + 1)..];
            }
            byte[] bytes;
            try { bytes = Convert.FromBase64String(data); }
            catch { return (null, null, "Archivo inválido."); }
            if (bytes.Length == 0) return (null, null, "El archivo está vacío.");
            if (bytes.Length > MaxFileBytes) return (null, null, "Cada archivo puede pesar máximo 6 MB.");
            // Tipo real por la firma del archivo (no por lo que diga el cliente).
            string? type = null;
            if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) type = "image/jpeg";
            else if (bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) type = "image/png";
            else if (bytes.Length > 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[8] == 0x57 && bytes[9] == 0x45) type = "image/webp";
            else if (bytes.Length > 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46) type = "application/pdf";
            if (type == null) return (null, null, "Formato no admitido: usa JPG, PNG o WebP" + (allowPdf ? " (o PDF para el soporte)." : "."));
            if (type == "application/pdf" && !allowPdf) return (null, null, "El documento y la selfie deben ser fotos (JPG, PNG o WebP).");
            _ = declared;
            return (type, bytes, null);
        }

        public async Task<ResponseContract<MyVerificationDto>> SubmitAsync(Guid userId, SubmitVerificationDto dto, CancellationToken ct = default)
        {
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, ct);
            if (user == null) return ResponseContract<MyVerificationDto>.NotFound("Usuario no encontrado.");
            if (!dto.Consent)
                return ResponseContract<MyVerificationDto>.Invalid("Debes autorizar el tratamiento de tus datos para verificar tu perfil.");
            var role = await RoleOfAsync(userId, ct);

            var fullName = (dto.FullName ?? "").Trim();
            if (fullName.Length is < 5 or > 120)
                return ResponseContract<MyVerificationDto>.Invalid("Escribe tu nombre completo como aparece en el documento.");
            var digits = new string((dto.DocumentNumber ?? "").Where(char.IsLetterOrDigit).ToArray());
            if (digits.Length < 4)
                return ResponseContract<MyVerificationDto>.Invalid("Escribe el número de tu documento.");
            var docType = (dto.DocumentType ?? "").Trim().ToUpperInvariant();
            if (docType is not ("CC" or "TI" or "CE" or "PA" or "PPT"))
                return ResponseContract<MyVerificationDto>.Invalid("Tipo de documento no válido.");
            var proof = (dto.ProofKind ?? "").Trim().ToLowerInvariant();
            if (!(role == "entrenador" ? CoachProofs : AthleteProofs).Contains(proof))
                return ResponseContract<MyVerificationDto>.Invalid("Elige cómo demuestras tu rol deportivo.");
            var club = string.IsNullOrWhiteSpace(dto.Club) ? null : dto.Club.Trim();
            if (club is { Length: > 120 }) club = club[..120];
            if (role == "entrenador" && club == null)
                return ResponseContract<MyVerificationDto>.Invalid("Escribe el club o la liga donde entrenas.");

            Guid? endorser = null;
            if (proof == "aval_entrenador")
            {
                var eligible = await EligibleCoachesAsync(userId, ct);
                if (dto.EndorserCoachId is not { } c || eligible.All(e => e.UserId != c))
                    return ResponseContract<MyVerificationDto>.Invalid("Elige un entrenador verificado de tu equipo para que te avale.");
                endorser = c;
            }

            var files = new List<ProfileVerificationFile>();
            foreach (var f in dto.Files ?? new())
            {
                var kind = (f.Kind ?? "").Trim().ToLowerInvariant();
                if (kind is not ("doc_front" or "doc_back" or "selfie" or "proof")) continue;
                if (files.Any(x => x.Kind == kind)) continue;
                var (type, bytes, error) = Decode(f.Data, allowPdf: kind == "proof");
                if (error != null) return ResponseContract<MyVerificationDto>.Invalid(error);
                files.Add(new ProfileVerificationFile
                {
                    ProfileVerificationFileId = Guid.NewGuid(),
                    Kind = kind,
                    ContentType = type!,
                    SizeBytes = bytes!.Length,
                    Data = Convert.ToBase64String(bytes),
                    CreatedAt = DateTime.UtcNow,
                });
            }
            if (files.All(f => f.Kind != "doc_front"))
                return ResponseContract<MyVerificationDto>.Invalid("Falta la foto del documento (frente).");
            if (files.All(f => f.Kind != "selfie"))
                return ResponseContract<MyVerificationDto>.Invalid("Falta la selfie con el documento.");
            if (proof != "aval_entrenador" && files.All(f => f.Kind != "proof"))
                return ResponseContract<MyVerificationDto>.Invalid("Falta el soporte de tu rol deportivo.");

            if (imageStore != null)
            {
                foreach (var f in files)
                {
                    f.StorageKey = await imageStore.TryPutAsync(Convert.FromBase64String(f.Data), f.ContentType, ImageStore.Verifications, ct);
                    if (f.StorageKey != null) f.Data = string.Empty;
                }
            }

            // Una sola solicitud abierta: la nueva reemplaza la anterior (y sus archivos).
            var open = await context.ProfileVerifications
                .Where(v => v.UserId == userId && (v.Status == "pending" || v.Status == "more_info"))
                .Select(v => v.ProfileVerificationId)
                .ToListAsync(ct);
            if (open.Count > 0)
            {
                await DeleteFilesAsync(open, ct);
                await context.ProfileVerifications.Where(v => open.Contains(v.ProfileVerificationId))
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, "cancelled"), ct);
            }

            var now = DateTime.UtcNow;
            var verification = new ProfileVerification
            {
                ProfileVerificationId = Guid.NewGuid(),
                UserId = userId,
                Role = role,
                Status = "pending",
                FullName = fullName,
                BirthDate = dto.BirthDate,
                DocumentType = docType,
                DocumentLast4 = digits[^4..],
                Category = role == "atleta" ? (string.IsNullOrWhiteSpace(dto.Category) ? user.Category : dto.Category.Trim().ToUpperInvariant()) : null,
                Club = club ?? user.Club,
                ProofKind = proof,
                EndorserCoachId = endorser,
                EndorsementStatus = endorser == null ? null : "pending",
                ConsentAt = now,
                SubmittedAt = now,
            };
            if (verification.Category is { Length: > 10 }) verification.Category = verification.Category[..10];
            foreach (var f in files) f.ProfileVerificationId = verification.ProfileVerificationId;
            context.ProfileVerifications.Add(verification);
            context.ProfileVerificationFiles.AddRange(files);
            await context.SaveChangesAsync(ct);

            if (endorser is { } coachId)
                await notifier.NotifyAsync(coachId, userId, NotificationKinds.Team,
                    $"{Name(user.FirstName, user.LastName)} te pidió un aval",
                    $"Dice ser atleta{(verification.Category == null ? "" : " " + verification.Category)} de tu equipo. Confirma si lo entrenas para completar su verificación.",
                    verification.ProfileVerificationId, ct, TargetEndorsements);

            return await GetMineAsync(userId, ct);
        }

        public async Task<ResponseContract<MyVerificationDto>> CancelAsync(Guid userId, CancellationToken ct = default)
        {
            var open = await context.ProfileVerifications
                .Where(v => v.UserId == userId && (v.Status == "pending" || v.Status == "more_info"))
                .Select(v => v.ProfileVerificationId)
                .ToListAsync(ct);
            if (open.Count > 0)
            {
                await DeleteFilesAsync(open, ct);
                await context.ProfileVerifications.Where(v => open.Contains(v.ProfileVerificationId))
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, "cancelled"), ct);
            }
            return await GetMineAsync(userId, ct);
        }

        // ── Avales del entrenador ────────────────────────────────────

        public async Task<ResponseContract<List<EndorsementRequestDto>>> EndorsementsAsync(Guid coachId, CancellationToken ct = default)
        {
            var rows = await context.ProfileVerifications.AsNoTracking()
                .Where(v => v.EndorserCoachId == coachId && v.EndorsementStatus == "pending" && v.Status == "pending")
                .OrderBy(v => v.SubmittedAt)
                .ToListAsync(ct);
            var result = new List<EndorsementRequestDto>();
            foreach (var v in rows)
            {
                var athlete = await context.Users.AsNoTracking().Where(u => u.UserId == v.UserId)
                    .Select(u => new { u.FirstName, u.LastName }).FirstOrDefaultAsync(ct);
                if (athlete == null) continue;
                var membership = await context.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.UserId == v.UserId && tu.Status &&
                                 (tu.Team!.CoachId == coachId ||
                                  context.TeamsUsers.Any(c => c.TeamId == tu.TeamId && c.UserId == coachId && c.Status)))
                    .Select(tu => new { tu.Team!.NameTeam, tu.DateCreation })
                    .FirstOrDefaultAsync(ct);
                var sessions = await context.TrainingSessions.AsNoTracking()
                    .CountAsync(s => s.Microcycle!.Macrocycle!.AthleteId == v.UserId, ct);
                result.Add(new EndorsementRequestDto
                {
                    VerificationId = v.ProfileVerificationId,
                    AthleteId = v.UserId,
                    AthleteName = Name(athlete.FirstName, athlete.LastName),
                    Category = v.Category,
                    Club = v.Club,
                    TeamName = membership?.NameTeam,
                    MemberSince = membership?.DateCreation,
                    Sessions = sessions,
                    SubmittedAt = v.SubmittedAt,
                });
            }
            return ResponseContract<List<EndorsementRequestDto>>.Ok(result);
        }

        public async Task<ResponseContract<bool>> EndorseAsync(Guid coachId, Guid verificationId, bool accept, CancellationToken ct = default)
        {
            var coach = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == coachId, ct);
            if (coach?.VerifiedAt == null)
                return ResponseContract<bool>.Invalid("Solo un entrenador verificado puede avalar a sus atletas.");
            var v = await context.ProfileVerifications.AsNoTracking()
                .FirstOrDefaultAsync(x => x.ProfileVerificationId == verificationId && x.EndorserCoachId == coachId, ct);
            if (v == null) return ResponseContract<bool>.NotFound("La solicitud no existe.");
            if (v.Status != "pending" || v.EndorsementStatus != "pending")
                return ResponseContract<bool>.Invalid("Esta solicitud ya fue respondida.");
            await context.ProfileVerifications.Where(x => x.ProfileVerificationId == verificationId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.EndorsementStatus, accept ? "accepted" : "declined")
                    .SetProperty(x => x.EndorsedAt, DateTime.UtcNow), ct);
            await notifier.NotifyAsync(v.UserId, coachId, NotificationKinds.General,
                accept ? "Tu entrenador te avaló" : "Tu entrenador no confirmó tu aval",
                accept
                    ? $"{Name(coach.FirstName, coach.LastName)} confirmó que eres su atleta. Tu verificación sigue en revisión."
                    : $"{Name(coach.FirstName, coach.LastName)} no confirmó que seas su atleta. Revisa tu solicitud o usa otro soporte.",
                verificationId, ct, TargetMine);
            return ResponseContract<bool>.Ok(true, accept ? "Aval registrado" : "Respuesta registrada");
        }

        // ── Back office ──────────────────────────────────────────────

        public async Task<ResponseContract<PagedResult<AdminVerificationListItemDto>>> AdminSearchAsync(
            AdminVerificationQuery query, CancellationToken ct = default)
        {
            var q = context.ProfileVerifications.AsNoTracking().Where(v => v.Status != "cancelled");
            q = (query.Status ?? "pending") switch
            {
                "approved" => q.Where(v => v.Status == "approved"),
                "rejected" => q.Where(v => v.Status == "rejected"),
                _ => q.Where(v => v.Status == "pending" || v.Status == "more_info"),
            };
            var pending = (query.Status ?? "pending") is not ("approved" or "rejected");
            var total = await q.CountAsync(ct);
            var page = Math.Max(1, query.Page);
            var size = Math.Clamp(query.PageSize, 1, 100);
            var rows = await (pending ? q.OrderBy(v => v.SubmittedAt) : q.OrderByDescending(v => v.ReviewedAt))
                .Skip((page - 1) * size).Take(size)
                .Join(context.Users, v => v.UserId, u => u.UserId, (v, u) => new { v, u.FirstName, u.LastName, u.Email })
                .ToListAsync(ct);
            return ResponseContract<PagedResult<AdminVerificationListItemDto>>.Ok(new PagedResult<AdminVerificationListItemDto>
            {
                Page = page,
                PageSize = size,
                TotalItems = total,
                Items = rows.Select(r => new AdminVerificationListItemDto
                {
                    VerificationId = r.v.ProfileVerificationId,
                    UserId = r.v.UserId,
                    Name = Name(r.FirstName, r.LastName) is { Length: > 0 } n ? n : r.v.FullName,
                    Email = r.Email,
                    Role = r.v.Role,
                    Category = r.v.Category,
                    ProofKind = r.v.ProofKind,
                    EndorsementStatus = r.v.EndorsementStatus,
                    Status = r.v.Status,
                    SubmittedAt = DateTime.SpecifyKind(r.v.SubmittedAt, DateTimeKind.Utc),
                    ReviewedAt = r.v.ReviewedAt is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : null,
                }).ToList(),
            });
        }

        public async Task<ResponseContract<int>> AdminPendingCountAsync(CancellationToken ct = default) =>
            ResponseContract<int>.Ok(await context.ProfileVerifications.CountAsync(v => v.Status == "pending", ct));

        public async Task<ResponseContract<AdminVerificationDetailDto>> AdminGetAsync(Guid id, CancellationToken ct = default)
        {
            var v = await context.ProfileVerifications.AsNoTracking().FirstOrDefaultAsync(x => x.ProfileVerificationId == id, ct);
            if (v == null) return ResponseContract<AdminVerificationDetailDto>.NotFound("La solicitud no existe.");
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == v.UserId, ct);
            var dto = new AdminVerificationDetailDto
            {
                VerificationId = v.ProfileVerificationId,
                UserId = v.UserId,
                AccountName = user == null ? "" : Name(user.FirstName, user.LastName),
                Email = user?.Email,
                AccountCreatedAt = user?.CreatedAt ?? v.SubmittedAt,
                Role = v.Role,
                Status = v.Status,
                FullName = v.FullName,
                BirthDate = v.BirthDate,
                DocumentType = v.DocumentType,
                DocumentLast4 = v.DocumentLast4,
                Category = v.Category,
                Club = v.Club,
                ProofKind = v.ProofKind,
                EndorsementStatus = v.EndorsementStatus,
                EndorsedAt = v.EndorsedAt is { } e ? DateTime.SpecifyKind(e, DateTimeKind.Utc) : null,
                ConsentAt = DateTime.SpecifyKind(v.ConsentAt, DateTimeKind.Utc),
                SubmittedAt = DateTime.SpecifyKind(v.SubmittedAt, DateTimeKind.Utc),
                ReviewedAt = v.ReviewedAt is { } r ? DateTime.SpecifyKind(r, DateTimeKind.Utc) : null,
                ReviewNote = v.ReviewNote,
                PreviousAttempts = await context.ProfileVerifications.CountAsync(
                    x => x.UserId == v.UserId && x.ProfileVerificationId != id && x.Status != "cancelled", ct),
                Files = await context.ProfileVerificationFiles.AsNoTracking()
                    .Where(f => f.ProfileVerificationId == id)
                    .OrderBy(f => f.Kind)
                    .Select(f => new AdminVerificationFileDto
                    {
                        FileId = f.ProfileVerificationFileId, Kind = f.Kind, ContentType = f.ContentType, SizeBytes = f.SizeBytes,
                    })
                    .ToListAsync(ct),
            };
            if (!string.IsNullOrWhiteSpace(v.ChecksJson))
            {
                try { dto.Checks = JsonSerializer.Deserialize<List<string>>(v.ChecksJson) ?? new(); } catch { }
            }
            if (v.EndorserCoachId is { } coachId)
            {
                var coach = await context.Users.AsNoTracking().Where(u => u.UserId == coachId)
                    .Select(u => new { u.FirstName, u.LastName, u.VerifiedAt }).FirstOrDefaultAsync(ct);
                dto.EndorserName = coach == null ? null : Name(coach.FirstName, coach.LastName);
                dto.EndorserVerified = coach?.VerifiedAt != null;
            }
            if (v.ReviewerId is { } reviewer)
            {
                var rv = await context.Users.AsNoTracking().Where(u => u.UserId == reviewer)
                    .Select(u => new { u.FirstName, u.LastName }).FirstOrDefaultAsync(ct);
                dto.ReviewerName = rv == null ? null : Name(rv.FirstName, rv.LastName);
            }
            return ResponseContract<AdminVerificationDetailDto>.Ok(dto);
        }

        public async Task<ResponseContract<AdminVerificationFileContentDto>> AdminFileAsync(Guid id, Guid fileId, CancellationToken ct = default)
        {
            var f = await context.ProfileVerificationFiles.AsNoTracking()
                .Where(x => x.ProfileVerificationId == id && x.ProfileVerificationFileId == fileId)
                .Select(x => new { x.ContentType, x.Data, x.StorageKey })
                .FirstOrDefaultAsync(ct);
            var data = f == null ? null : await ImageStore.Base64Async(imageStore, f.StorageKey, f.Data, ct);
            return f == null || data == null
                ? ResponseContract<AdminVerificationFileContentDto>.NotFound("El archivo ya no existe (se borra al decidir).")
                : ResponseContract<AdminVerificationFileContentDto>.Ok(
                    new AdminVerificationFileContentDto { ContentType = f.ContentType, Data = data });
        }

        /// <summary>ES: "Atleta · BC3 · Liga de Antioquia · Tarjeta de clasificación funcional".</summary>
        private static string Summary(ProfileVerification v)
        {
            var parts = new List<string> { v.Role == "entrenador" ? "Entrenador" : "Atleta" };
            if (!string.IsNullOrWhiteSpace(v.Category)) parts.Add(v.Category!);
            if (!string.IsNullOrWhiteSpace(v.Club)) parts.Add(v.Club!);
            parts.Add(ProofLabels.GetValueOrDefault(v.ProofKind, v.ProofKind));
            var s = string.Join(" · ", parts);
            return s.Length > 200 ? s[..200] : s;
        }

        public async Task<ResponseContract<AdminVerificationDetailDto>> AdminDecideAsync(
            Guid id, Guid adminId, string decision, AdminVerificationDecisionDto dto, CancellationToken ct = default)
        {
            var v = await context.ProfileVerifications.AsNoTracking().FirstOrDefaultAsync(x => x.ProfileVerificationId == id, ct);
            if (v == null) return ResponseContract<AdminVerificationDetailDto>.NotFound("La solicitud no existe.");
            if (v.Status is not ("pending" or "more_info"))
                return ResponseContract<AdminVerificationDetailDto>.Invalid("Esta solicitud ya fue decidida.");
            var note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
            if (note is { Length: > 500 }) note = note[..500];
            if (decision is "rejected" or "more_info" && note == null)
                return ResponseContract<AdminVerificationDetailDto>.Invalid("Escribe el motivo: el usuario lo verá.");
            if (decision == "approved" && v.EndorsementStatus is "pending" or "declined" && v.ProofKind == "aval_entrenador")
                return ResponseContract<AdminVerificationDetailDto>.Invalid(
                    v.EndorsementStatus == "pending"
                        ? "El entrenador aún no ha respondido el aval."
                        : "El entrenador no confirmó el aval: pide otro soporte o rechaza.");
            var checks = (dto.Checks ?? new()).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Take(20).ToList();
            var now = DateTime.UtcNow;
            var checksJson = JsonSerializer.Serialize(checks);

            await context.ProfileVerifications.Where(x => x.ProfileVerificationId == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, decision)
                    .SetProperty(x => x.ReviewedAt, now)
                    .SetProperty(x => x.ReviewerId, adminId)
                    .SetProperty(x => x.ReviewNote, note)
                    .SetProperty(x => x.ChecksJson, checksJson), ct);
            // Los documentos solo se guardan mientras dura la revisión.
            await DeleteFilesAsync([id], ct);

            if (decision == "approved")
            {
                var summary = Summary(v);
                await context.Users.Where(u => u.UserId == v.UserId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(u => u.VerifiedAt, now)
                        .SetProperty(u => u.VerifiedRole, v.Role)
                        .SetProperty(u => u.VerifiedSummary, summary), ct);
                await notifier.NotifyAsync(v.UserId, adminId, NotificationKinds.General,
                    "¡Tu perfil está verificado!",
                    "Ya aparece la insignia de verificado junto a tu nombre." +
                    (v.Role == "entrenador" ? " Ahora puedes avalar a tus atletas." : ""),
                    id, ct, TargetMine);
            }
            else
            {
                await notifier.NotifyAsync(v.UserId, adminId, NotificationKinds.General,
                    decision == "rejected" ? "No pudimos verificar tu perfil" : "Necesitamos otro documento",
                    note!, id, ct, TargetMine);
            }
            return await AdminGetAsync(id, ct);
        }
    }
}
