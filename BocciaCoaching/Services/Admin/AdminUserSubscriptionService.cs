using BocciaCoaching.Models.DTO.Admin;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Admin;
using BocciaCoaching.Repositories.Interfaces;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Features;

namespace BocciaCoaching.Services.Admin
{
    public interface IAdminUserSubscriptionService
    {
        Task<ResponseContract<AdminUserSubscriptionDto>> GetAsync(Guid userId, CancellationToken cancellationToken = default);
        Task<ResponseContract<AdminUserSubscriptionDto>> AssignAsync(Guid actorId, Guid userId, AdminAssignPlanDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<AdminUserSubscriptionDto>> RemoveAsync(Guid actorId, Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// ES: Asignación manual de planes desde el back office (sin pasar por Stripe): cortesías,
    /// convenios, pagos por transferencia, pruebas. Solo Admin.
    /// </summary>
    public sealed class AdminUserSubscriptionService(
        ISubscriptionRepository subscriptions,
        IAdminUserRepository users,
        BackOfficeNotifier notifier) : IAdminUserSubscriptionService
    {
        private const string ActiveStatus = "active";
        private const string CanceledStatus = "canceled";
        private const string UserNotFound = "El usuario no existe.";

        public async Task<ResponseContract<AdminUserSubscriptionDto>> GetAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            if (await users.GetTrackedAsync(userId, cancellationToken) is null)
                return ResponseContract<AdminUserSubscriptionDto>.NotFound(UserNotFound);
            return ResponseContract<AdminUserSubscriptionDto>.Ok(await BuildAsync(userId));
        }

        public async Task<ResponseContract<AdminUserSubscriptionDto>> AssignAsync(Guid actorId, Guid userId, AdminAssignPlanDto dto, CancellationToken cancellationToken = default)
        {
            var user = await users.GetTrackedAsync(userId, cancellationToken);
            if (user is null)
                return ResponseContract<AdminUserSubscriptionDto>.NotFound(UserNotFound);

            var plan = await subscriptions.GetSubscriptionTypeByIdAsync(dto.SubscriptionTypeId!.Value);
            if (plan is null || !plan.IsActive)
                return ResponseContract<AdminUserSubscriptionDto>.Invalid("El plan no existe o está inactivo.");
            if (PlanAudience.AssignError(plan, await users.GetRoleIdsAsync(userId, cancellationToken)) is { } audienceError)
                return ResponseContract<AdminUserSubscriptionDto>.Invalid(audienceError);

            var now = DateTime.UtcNow;
            if (dto.EndDate is { } end && end <= now)
                return ResponseContract<AdminUserSubscriptionDto>.Invalid("La fecha de fin debe ser futura.");
            if (dto.IsTrial && dto.EndDate is null)
                return ResponseContract<AdminUserSubscriptionDto>.Invalid("Un período de prueba necesita fecha de fin.");

            var current = await subscriptions.GetActiveByUserIdAsync(userId);
            if (current is not null)
            {
                if (!string.IsNullOrEmpty(current.StripeSubscriptionId) && !dto.ReplacePaid)
                    return ResponseContract<AdminUserSubscriptionDto>.Conflict(
                        $"El usuario tiene una suscripción pagada ({current.SubscriptionType?.Name}). " +
                        "Confirma el reemplazo: el cobro en Stripe no se cancela automáticamente.");

                current.Status = CanceledStatus;
                current.CanceledAt = now;
                current.EndDate = current.EndDate is { } e && e < now ? e : now;
                current.Notes = AppendNote(current.Notes, $"Reemplazada por el plan {plan.Name} desde el back office ({actorId}).");
                await subscriptions.UpdateAsync(current);
            }

            await subscriptions.AddAsync(new Subscription
            {
                UserId = userId,
                SubscriptionTypeId = plan.SubscriptionTypeId,
                Status = ActiveStatus,
                StartDate = now,
                EndDate = dto.EndDate,
                NextRenewalDate = null,
                IsTrial = dto.IsTrial,
                TrialEndDate = dto.IsTrial ? dto.EndDate : null,
                IsAnnual = false,
                PricePaidInCents = null,
                Currency = "USD",
                Notes = AppendNote(dto.Notes?.Trim(), $"Asignada manualmente desde el back office ({actorId})."),
                CreatedAt = now
            });

            await notifier.PlanAssignedAsync(user.Email, user.FirstName, plan.Name, dto.EndDate);
            return ResponseContract<AdminUserSubscriptionDto>.Ok(await BuildAsync(userId), $"Plan {plan.Name} asignado");
        }

        public async Task<ResponseContract<AdminUserSubscriptionDto>> RemoveAsync(Guid actorId, Guid userId, CancellationToken cancellationToken = default)
        {
            var user = await users.GetTrackedAsync(userId, cancellationToken);
            if (user is null)
                return ResponseContract<AdminUserSubscriptionDto>.NotFound(UserNotFound);

            var current = await subscriptions.GetActiveByUserIdAsync(userId);
            if (current is null)
                return ResponseContract<AdminUserSubscriptionDto>.Conflict("El usuario no tiene un plan asignado: ya usa el plan por defecto.");
            if (!string.IsNullOrEmpty(current.StripeSubscriptionId))
                return ResponseContract<AdminUserSubscriptionDto>.Conflict(
                    "Es una suscripción pagada con Stripe: cancélala desde Stripe para no seguir cobrando.");

            var defaultPlan = await subscriptions.GetDefaultSubscriptionTypeAsync(await subscriptions.GetPlanRoleAsync(userId));
            if (defaultPlan is not null && current.SubscriptionTypeId == defaultPlan.SubscriptionTypeId)
                return ResponseContract<AdminUserSubscriptionDto>.Conflict($"El usuario ya tiene el plan por defecto ({defaultPlan.Name}).");

            var now = DateTime.UtcNow;
            current.Status = CanceledStatus;
            current.CanceledAt = now;
            current.EndDate = now;
            current.Notes = AppendNote(current.Notes, $"Retirada desde el back office ({actorId}).");
            await subscriptions.UpdateAsync(current);

            // Todo usuario queda con una suscripción activa: vuelve al plan por defecto (Free).
            if (defaultPlan is not null)
            {
                await subscriptions.AddAsync(new Subscription
                {
                    UserId = userId,
                    SubscriptionTypeId = defaultPlan.SubscriptionTypeId,
                    Status = ActiveStatus,
                    StartDate = now,
                    Currency = "USD",
                    Notes = $"Plan por defecto tras retirar {current.SubscriptionType?.Name} desde el back office ({actorId}).",
                    CreatedAt = now
                });
            }

            await notifier.PlanRemovedAsync(user.Email, user.FirstName, defaultPlan?.Name);
            return ResponseContract<AdminUserSubscriptionDto>.Ok(await BuildAsync(userId), "Plan retirado");
        }

        // ---------------- helpers ----------------

        private async Task<AdminUserSubscriptionDto> BuildAsync(Guid userId)
        {
            var now = DateTime.UtcNow;
            var all = (await subscriptions.GetByUserIdAllAsync(userId)).ToList();
            var history = all.Select(s => ToItem(s, now)).ToList();
            var current = history.FirstOrDefault(s => s.Status == ActiveStatus);

            var defaultPlan = await subscriptions.GetDefaultSubscriptionTypeAsync(await subscriptions.GetPlanRoleAsync(userId));
            var dto = new AdminUserSubscriptionDto { Current = current, History = history };
            if (current is { IsExpired: false })
            {
                dto.EffectivePlanId = current.SubscriptionTypeId;
                dto.EffectivePlanName = current.PlanName;
                dto.UsingDefaultPlan = defaultPlan is not null && current.SubscriptionTypeId == defaultPlan.SubscriptionTypeId;
            }
            else
            {
                dto.EffectivePlanId = defaultPlan?.SubscriptionTypeId;
                dto.EffectivePlanName = defaultPlan?.Name;
                dto.UsingDefaultPlan = true;
            }
            return dto;
        }

        private static AdminSubscriptionItemDto ToItem(Subscription s, DateTime now) => new()
        {
            SubscriptionId = s.SubscriptionId,
            SubscriptionTypeId = s.SubscriptionTypeId,
            PlanName = s.SubscriptionType?.Name ?? "—",
            Status = s.Status,
            StartDate = s.StartDate,
            EndDate = s.EndDate,
            CanceledAt = s.CanceledAt,
            IsTrial = s.IsTrial,
            TrialEndDate = s.TrialEndDate,
            IsAnnual = s.IsAnnual,
            IsPaid = !string.IsNullOrEmpty(s.StripeSubscriptionId),
            IsExpired = s.Status == ActiveStatus &&
                        ((s.EndDate is { } end && end <= now) ||
                         (s.IsTrial && s.TrialEndDate is { } trial && trial <= now)),
            Notes = s.Notes,
            CreatedAt = s.CreatedAt
        };

        private static string AppendNote(string? existing, string note)
        {
            var text = string.IsNullOrWhiteSpace(existing) ? note : $"{existing}\n{note}";
            // Notes no tiene límite estricto en la entidad; se recorta por seguridad.
            return text.Length > 2000 ? text[^2000..] : text;
        }
    }
}
