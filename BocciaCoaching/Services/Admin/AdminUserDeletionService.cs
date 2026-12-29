using System.Security.Cryptography;
using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Auth;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Admin
{
    /// <summary>ES: Qué pasará al eliminar la cuenta (se muestra antes de confirmar).</summary>
    public sealed class AdminUserDeletionPreviewDto
    {
        public Guid UserId { get; set; }
        public string? Email { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
        /// <summary>ES: Equipos de los que es dueño (entrenador) y cuántos tienen deportistas.</summary>
        public int OwnedTeams { get; set; }
        public int OwnedTeamsWithAthletes { get; set; }
        /// <summary>ES: Equipos en los que es miembro (saldrá de ellos).</summary>
        public int TeamMemberships { get; set; }
        public bool HasPaidSubscription { get; set; }
        /// <summary>ES: Impiden eliminar la cuenta.</summary>
        public List<string> Blockers { get; set; } = new();
        /// <summary>ES: Avisos: se puede eliminar, pero conviene saberlo.</summary>
        public List<string> Warnings { get; set; } = new();
        public bool CanDelete => Blockers.Count == 0;
    }

    public sealed class AdminDeleteUserDto
    {
        /// <summary>ES: Correo actual del usuario, escrito por el admin para confirmar.</summary>
        public string ConfirmEmail { get; set; } = string.Empty;
        public string? Reason { get; set; }
        /// <summary>ES: Avisarle por correo que su cuenta fue eliminada (por defecto sí).</summary>
        public bool NotifyUser { get; set; } = true;
    }

    public interface IAdminUserDeletionService
    {
        Task<ResponseContract<AdminUserDeletionPreviewDto>> PreviewAsync(Guid actorId, Guid userId, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid actorId, Guid userId, AdminDeleteUserDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Eliminación de cuentas desde el back office (solo Admin).
    /// Borra los datos personales (nombre, correo, documento, teléfono, foto, firma, tallas, contactos),
    /// cierra sesiones, quita dispositivos de push, lo saca de sus equipos y deja la cuenta inhabilitada.
    /// Las evaluaciones, entrenamientos y estadísticas se conservan sin datos personales para no romper
    /// los históricos de los equipos. El correo queda libre para crear una cuenta nueva.
    /// Reglas: nadie elimina su propia cuenta, no se elimina al último Admin activo y no se elimina
    /// una cuenta con una suscripción de pago vigente en Stripe (hay que cancelarla primero).
    /// </summary>
    public sealed class AdminUserDeletionService(
        ApplicationDbContext context,
        IAuthRepository authRepository,
        BackOfficeNotifier notifier,
        ILogger<AdminUserDeletionService> logger,
        ImageStore? imageStore = null) : IAdminUserDeletionService
    {
        private const string NotFoundMessage = "El usuario no existe.";
        private static readonly string[] PaidStatuses = { "active", "trialing", "past_due", "unpaid", "incomplete" };

        public async Task<ResponseContract<AdminUserDeletionPreviewDto>> PreviewAsync(Guid actorId, Guid userId, CancellationToken ct = default)
        {
            var u = await context.Users.AsNoTracking()
                .Where(x => x.UserId == userId)
                .Select(x => new { x.UserId, x.FirstName, x.LastName, x.Email, x.DeletedAt, RoleIds = x.UserRoles!.Select(r => r.RolId).ToList() })
                .FirstOrDefaultAsync(ct);
            if (u is null) return ResponseContract<AdminUserDeletionPreviewDto>.NotFound(NotFoundMessage);

            var dto = new AdminUserDeletionPreviewDto
            {
                UserId = u.UserId,
                Email = u.Email,
                Name = $"{u.FirstName} {u.LastName}".Trim(),
                Roles = u.RoleIds.Select(id => AuthRoles.FromRoleId(id) ?? id.ToString()).ToList(),
                OwnedTeams = await context.Teams.AsNoTracking().CountAsync(t => t.CoachId == userId && t.Status != false, ct),
                OwnedTeamsWithAthletes = await context.Teams.AsNoTracking().CountAsync(t => t.CoachId == userId && t.Status != false &&
                    context.TeamsUsers.Any(tu => tu.TeamId == t.TeamId && tu.UserId != userId && tu.Status), ct),
                TeamMemberships = await context.TeamsUsers.AsNoTracking().CountAsync(tu => tu.UserId == userId && tu.Status, ct),
                HasPaidSubscription = await HasPaidSubscriptionAsync(userId, ct),
            };

            if (u.DeletedAt is not null) dto.Blockers.Add("La cuenta ya fue eliminada.");
            if (userId == actorId) dto.Blockers.Add("No puedes eliminar tu propia cuenta.");
            if (u.RoleIds.Contains(RoleIds.Admin) && await CountOtherActiveAdminsAsync(userId, ct) == 0)
                dto.Blockers.Add("Es el último administrador activo. Asigna otro administrador antes de eliminarla.");
            if (dto.HasPaidSubscription)
                dto.Blockers.Add("Tiene una suscripción de pago vigente en Stripe. Cancélala primero para que no se le siga cobrando.");

            if (dto.OwnedTeamsWithAthletes > 0)
                dto.Warnings.Add($"Es dueño de {dto.OwnedTeamsWithAthletes} equipo(s) con deportistas. Los equipos y sus datos se conservan, pero quedarán sin entrenador visible.");
            else if (dto.OwnedTeams > 0)
                dto.Warnings.Add($"Es dueño de {dto.OwnedTeams} equipo(s) sin deportistas.");
            if (dto.TeamMemberships > 0)
                dto.Warnings.Add($"Saldrá de {dto.TeamMemberships} equipo(s) en los que participa.");

            return ResponseContract<AdminUserDeletionPreviewDto>.Ok(dto);
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid actorId, Guid userId, AdminDeleteUserDto dto, CancellationToken ct = default)
        {
            var preview = await PreviewAsync(actorId, userId, ct);
            if (!preview.Success || preview.Data is null)
                return ResponseContract<bool>.NotFound(preview.Message ?? NotFoundMessage);
            var p = preview.Data;
            if (!p.CanDelete) return ResponseContract<bool>.Conflict(p.Blockers[0]);

            // Confirmación: el admin escribe el correo actual del usuario (o su nombre si no tiene correo).
            var expected = (p.Email ?? p.Name).Trim();
            if (!string.Equals(dto.ConfirmEmail?.Trim(), expected, StringComparison.OrdinalIgnoreCase))
                return ResponseContract<bool>.Invalid(p.Email is null
                    ? "Escribe el nombre del usuario para confirmar."
                    : "El correo de confirmación no coincide con el del usuario.");

            var oldEmail = p.Email;
            var oldName = p.Name;
            var reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim();
            var disabledReason = Truncate("Cuenta eliminada" + (reason is null ? "" : $": {reason}"), 250);
            var now = DateTime.UtcNow;
            // Correo reservado (.invalid nunca existe): libera el correo real y respeta el índice único si lo hay.
            var placeholderEmail = $"eliminado.{userId:N}@cuenta-eliminada.invalid";
            var randomHash = BCrypt.Net.BCrypt.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            var normalizedEmail = oldEmail?.Trim().ToLowerInvariant();

            var photo = await context.Users.Where(x => x.UserId == userId).Select(x => x.Image).FirstOrDefaultAsync(ct);
            var signature = await context.UserSignatures.Where(x => x.UserId == userId).Select(x => x.StorageKey).FirstOrDefaultAsync(ct);

            await using (var tx = await context.Database.BeginTransactionAsync(ct))
            {
                // 1. Datos personales.
                await context.Users.Where(x => x.UserId == userId).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.FirstName, "Usuario eliminado")
                    .SetProperty(x => x.LastName, (string?)null)
                    .SetProperty(x => x.Email, placeholderEmail)
                    .SetProperty(x => x.Password, randomHash)
                    .SetProperty(x => x.Dni, (string?)null)
                    .SetProperty(x => x.DocumentType, (string?)null)
                    .SetProperty(x => x.Address, (string?)null)
                    .SetProperty(x => x.City, (string?)null)
                    .SetProperty(x => x.MunicipalityCode, (string?)null)
                    .SetProperty(x => x.Image, (string?)null)
                    .SetProperty(x => x.BirthDate, (DateTime?)null)
                    .SetProperty(x => x.Gender, (string?)null)
                    .SetProperty(x => x.Phone, (string?)null)
                    .SetProperty(x => x.EmergencyContactName, (string?)null)
                    .SetProperty(x => x.EmergencyContactPhone, (string?)null)
                    .SetProperty(x => x.HeightCm, (double?)null)
                    .SetProperty(x => x.WeightKg, (double?)null)
                    .SetProperty(x => x.ShirtSize, (string?)null)
                    .SetProperty(x => x.JacketSize, (string?)null)
                    .SetProperty(x => x.PantsSize, (string?)null)
                    .SetProperty(x => x.ShoeSize, (string?)null)
                    .SetProperty(x => x.SizeNotes, (string?)null)
                    .SetProperty(x => x.SportAssistant, (string?)null)
                    .SetProperty(x => x.Club, (string?)null)
                    .SetProperty(x => x.Status, false)
                    .SetProperty(x => x.MustChangePassword, false)
                    .SetProperty(x => x.DisabledAt, x => x.DisabledAt ?? now)
                    .SetProperty(x => x.DisabledReason, disabledReason)
                    .SetProperty(x => x.DeletedAt, now)
                    .SetProperty(x => x.UpdatedAt, now), ct);

                // 2. Firma y dispositivos de notificaciones.
                await context.UserSignatures.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
                await context.UserPushTokens.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
                // En las tablas de competencias queda el nombre que escribió quien la registró, sin enlace a la cuenta.
                await context.CompetitionEntryMembers.Where(x => x.LinkedUserId == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.LinkedUserId, (Guid?)null), ct);
                // En los rankings queda la fila que publicó la federación, sin enlace a la cuenta.
                await context.RankingEntries.Where(x => x.LinkedUserId == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.LinkedUserId, (Guid?)null), ct);
                await context.RankingClaims.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
                await context.CompetitionMatches.Where(x => x.CandidateUserId == userId).ExecuteDeleteAsync(ct);

                // 3. Sale de sus equipos (se conserva el registro para los históricos).
                await context.TeamsUsers.Where(x => x.UserId == userId && x.Status)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, false), ct);

                // 4. Bandeja: se ocultan sus notificaciones y se cierran sus invitaciones pendientes.
                await context.NotificationMessage.Where(m => m.ReceiverId == userId && m.HiddenAt == null)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(m => m.HiddenAt, now)
                        .SetProperty(m => m.ReadAt, m => m.ReadAt ?? now), ct);
                await context.NotificationMessage.Where(m => m.ReceiverId == userId &&
                                                             m.NotificationTypeId == WellKnownIds.NotificationTypeTeamInvitation &&
                                                             m.Status != false)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, false), ct);

                // 5. Invitaciones por correo pendientes: las que recibió y las que envió.
                if (normalizedEmail is not null)
                    await context.TeamEmailInvitations.Where(i => i.Email == normalizedEmail && i.ClaimedAt == null && i.CancelledAt == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(i => i.CancelledAt, now), ct);
                await context.TeamEmailInvitations.Where(i => i.CoachId == userId && i.ClaimedAt == null && i.CancelledAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.CancelledAt, now), ct);

                // 6. Suscripciones manuales vigentes (las de Stripe ya se validaron arriba).
                await context.Subscriptions.Where(s => s.UserId == userId && s.Status == "active")
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.Status, "canceled")
                        .SetProperty(x => x.CanceledAt, now)
                        .SetProperty(x => x.EndDate, x => x.EndDate ?? now)
                        .SetProperty(x => x.UpdatedAt, now), ct);

                await tx.CommitAsync(ct);
            }

            if (imageStore != null) await imageStore.DeleteAsync(photo, signature);

            // 7. Cierra todas sus sesiones.
            await authRepository.RevokeAllForUserAsync(userId, "account-deleted", ct);

            if (dto.NotifyUser && !string.IsNullOrWhiteSpace(oldEmail))
            {
                try { await notifier.AccountDeletedAsync(oldEmail, oldName); }
                catch (Exception e) { logger.LogWarning(e, "No se pudo avisar por correo la eliminación de {UserId}", userId); }
            }

            logger.LogWarning("Admin {ActorId} eliminó la cuenta {UserId}. Motivo: {Reason}", actorId, userId, reason ?? "(sin motivo)");
            return ResponseContract<bool>.Ok(true, $"Se eliminó la cuenta de {(oldName.Length > 0 ? oldName : oldEmail)} y sus datos personales.");
        }

        private Task<bool> HasPaidSubscriptionAsync(Guid userId, CancellationToken ct) =>
            context.Subscriptions.AsNoTracking().AnyAsync(s => s.UserId == userId &&
                                                               s.StripeSubscriptionId != null && s.StripeSubscriptionId != "" &&
                                                               PaidStatuses.Contains(s.Status) &&
                                                               (s.EndDate == null || s.EndDate > DateTime.UtcNow), ct);

        private Task<int> CountOtherActiveAdminsAsync(Guid userId, CancellationToken ct) =>
            context.Users.AsNoTracking().CountAsync(x => x.UserId != userId && x.DisabledAt == null && x.DeletedAt == null &&
                                                         x.UserRoles!.Any(r => r.RolId == RoleIds.Admin), ct);

        private static string Truncate(string s, int max) => s.Length > max ? s[..max] : s;
    }
}
