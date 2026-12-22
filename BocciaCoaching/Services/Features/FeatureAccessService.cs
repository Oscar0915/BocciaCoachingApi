using BocciaCoaching.Models.DTO.Features;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Data;
using BocciaCoaching.Repositories.Interfaces;
using BocciaCoaching.Services.Organizations;

namespace BocciaCoaching.Services.Features
{
    public interface IFeatureAccessService
    {
        /// <summary>ES: Catálogo completo (para el back office).</summary>
        ResponseContract<List<FeatureDto>> GetCatalog();

        /// <summary>ES: Funcionalidades de los roles del usuario, habilitadas o bloqueadas según su plan.</summary>
        Task<ResponseContract<MyFeaturesDto>> GetForUserAsync(Guid userId, IEnumerable<string> roles, CancellationToken cancellationToken);

        /// <summary>ES: true si el plan del usuario incluye la funcionalidad (o si es core).</summary>
        Task<bool> IsEnabledAsync(Guid userId, string featureKey, CancellationToken cancellationToken);
    }

    /// <summary>
    /// ES: Resuelve qué funcionalidades tiene un usuario según su plan:
    /// suscripción propia pagada y vigente → su plan; si no, plan de su entidad (si es miembro);
    /// si no → su suscripción vigente o el plan por defecto (Free);
    /// si no hay planes → todo habilitado.
    /// </summary>
    public sealed class FeatureAccessService(ISubscriptionRepository subscriptions, ApplicationDbContext context) : IFeatureAccessService
    {
        public ResponseContract<List<FeatureDto>> GetCatalog()
            => ResponseContract<List<FeatureDto>>.Ok(FeatureCatalog.All.Select(ToDto).ToList(), "Catálogo de funcionalidades");

        public async Task<ResponseContract<MyFeaturesDto>> GetForUserAsync(Guid userId, IEnumerable<string> roles, CancellationToken cancellationToken)
        {
            var (plan, subscription) = await ResolveAsync(userId);
            var planFeatures = PlanFeatures.Parse(plan?.Features);
            var activePlans = (await subscriptions.GetAllSubscriptionTypesAsync())
                .Select(p => (Plan: p, Features: PlanFeatures.Parse(p.Features)))
                .ToList();

            var roleSet = new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase);
            var features = FeatureCatalog.All
                .Where(f => roleSet.Contains(f.Role))
                .Select(f =>
                {
                    var enabled = plan is null || planFeatures.IsEnabled(f.Key);
                    var dto = new UserFeatureDto
                    {
                        Key = f.Key,
                        Role = f.Role,
                        Group = f.Group,
                        Name = f.Name,
                        Description = f.Description,
                        IsCore = f.IsCore,
                        Since = f.Since,
                        Enabled = enabled,
                    };
                    if (!enabled)
                    {
                        dto.AvailableIn = activePlans
                            .Where(p => p.Plan.SubscriptionTypeId != plan!.SubscriptionTypeId && p.Features.IsEnabled(f.Key))
                            .Select(p => ToPlanDto(p.Plan))
                            .ToList();
                    }
                    return dto;
                })
                .ToList();

            return ResponseContract<MyFeaturesDto>.Ok(new MyFeaturesDto
            {
                Plan = plan is null ? null : ToPlanDto(plan),
                PlanEndDate = subscription is null ? null : (subscription.IsTrial ? subscription.TrialEndDate ?? subscription.EndDate : subscription.EndDate),
                PlanIsTrial = subscription?.IsTrial ?? false,
                PlanConfigured = planFeatures.IsConfigured,
                Features = features,
            }, "Funcionalidades del usuario");
        }

        public async Task<bool> IsEnabledAsync(Guid userId, string featureKey, CancellationToken cancellationToken)
        {
            if (!FeatureCatalog.Exists(featureKey)) return false;
            var (plan, _) = await ResolveAsync(userId);
            return plan is null || PlanFeatures.Parse(plan.Features).IsEnabled(featureKey);
        }

        /// <summary>ES: Plan que se aplica y la suscripción vigente que lo da (null si es el plan por defecto sin suscripción).</summary>
        private async Task<(SubscriptionType? Plan, Subscription? Subscription)> ResolveAsync(Guid userId)
        {
            var subscription = await subscriptions.GetActiveByUserIdAsync(userId);
            var now = DateTime.UtcNow;
            var valid = subscription?.SubscriptionType is { IsActive: true }
                        && (subscription.EndDate is null || subscription.EndDate > now)
                        && !(subscription.IsTrial && subscription.TrialEndDate is not null && subscription.TrialEndDate < now);

            // Un plan propio pagado (no el plan por defecto) siempre gana.
            if (valid && !subscription!.SubscriptionType!.IsDefault)
                return (subscription.SubscriptionType, subscription);

            // Miembro de una entidad con paquete vigente: usa el plan de la entidad.
            if (await OrganizationPlan.ForMemberAsync(context, userId) is { } grant)
                return (grant.Plan, new Subscription
                {
                    UserId = userId,
                    SubscriptionTypeId = grant.Plan.SubscriptionTypeId,
                    SubscriptionType = grant.Plan,
                    EndDate = grant.EndsAt,
                    Notes = $"Plan de {grant.OrganizationName}",
                });

            return valid
                ? (subscription!.SubscriptionType, subscription)
                : (await subscriptions.GetDefaultSubscriptionTypeAsync(), null);
        }

        private static FeatureDto ToDto(FeatureDefinition f) => new()
        {
            Key = f.Key,
            Role = f.Role,
            Group = f.Group,
            Name = f.Name,
            Description = f.Description,
            IsCore = f.IsCore,
            Since = f.Since,
        };

        private static FeaturePlanDto ToPlanDto(SubscriptionType p) => new()
        {
            SubscriptionTypeId = p.SubscriptionTypeId,
            Name = p.Name,
            MonthlyPrice = p.PriceInCents / 100m,
            AnnualPrice = p.AnnualPriceInCents.HasValue ? p.AnnualPriceInCents.Value / 100m : null,
            IsDefault = p.IsDefault,
        };
    }
}
