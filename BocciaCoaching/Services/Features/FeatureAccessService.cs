using BocciaCoaching.Models.DTO.Features;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Repositories.Interfaces;
using BocciaCoaching.Services.Organizations;
using BocciaCoaching.Services.Payments;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Features
{
    public interface IFeatureAccessService
    {
        /// <summary>ES: Catálogo completo con su disponibilidad (para el back office y la app).</summary>
        Task<ResponseContract<List<FeatureDto>>> GetCatalogAsync(CancellationToken cancellationToken);

        /// <summary>
        /// ES: Enciende o apaga una funcionalidad para toda la app (solo administradores). Apagada no se
        /// ofrece en los planes y no aparece en la app; las fijas no se pueden apagar.
        /// </summary>
        Task<ResponseContract<List<FeatureDto>>> SetAvailabilityAsync(Guid adminId, string key, bool available, CancellationToken cancellationToken);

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
    public sealed class FeatureAccessService(ISubscriptionRepository subscriptions, ApplicationDbContext context, IExchangeRates? exchangeRates = null) : IFeatureAccessService
    {
        public async Task<ResponseContract<List<FeatureDto>>> GetCatalogAsync(CancellationToken cancellationToken)
        {
            var off = await FeatureAvailabilityCache.OffAsync(context, cancellationToken);
            return ResponseContract<List<FeatureDto>>.Ok(
                FeatureCatalog.All.Select(f => ToDto(f, off)).ToList(), "Catálogo de funcionalidades");
        }

        public async Task<ResponseContract<List<FeatureDto>>> SetAvailabilityAsync(Guid adminId, string key, bool available, CancellationToken cancellationToken)
        {
            var feature = FeatureCatalog.Find(key);
            if (feature is null) return ResponseContract<List<FeatureDto>>.NotFound("No existe esa funcionalidad.");
            if (feature.IsCore && !available)
                return ResponseContract<List<FeatureDto>>.Invalid($"\"{feature.Name}\" es fija: no se puede apagar.");

            var row = await context.FeatureAvailabilities.FirstOrDefaultAsync(x => x.FeatureKey == feature.Key, cancellationToken);
            if (row is null)
            {
                row = new FeatureAvailability { FeatureKey = feature.Key };
                context.FeatureAvailabilities.Add(row);
            }
            row.Available = available;
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdatedById = adminId;
            await context.SaveChangesAsync(cancellationToken);
            FeatureAvailabilityCache.Invalidate();
            var catalog = await GetCatalogAsync(cancellationToken);
            return ResponseContract<List<FeatureDto>>.Ok(catalog.Data!,
                available ? $"\"{feature.Name}\" está disponible" : $"\"{feature.Name}\" quedó apagada en la app");
        }

        public async Task<ResponseContract<MyFeaturesDto>> GetForUserAsync(Guid userId, IEnumerable<string> roles, CancellationToken cancellationToken)
        {
            var roleSet = new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase);
            // Cada rol se resuelve con su propio plan; el principal (entrenador, si lo es) es el que se muestra.
            var main = roleSet.Contains(AuthRoles.Coach) ? AuthRoles.Coach : AuthRoles.Athlete;
            var resolved = await ResolveAsync(userId, new[] { AuthRoles.Coach, AuthRoles.Athlete }.Where(roleSet.Contains).Append(main));
            var (plan, subscription) = resolved[main];
            var planFeatures = PlanFeatures.Parse(plan?.Features);
            var featuresByRole = resolved.ToDictionary(r => r.Key, r => PlanFeatures.Parse(r.Value.Plan?.Features), StringComparer.OrdinalIgnoreCase);
            var activePlans = (await subscriptions.GetAllSubscriptionTypesAsync())
                .Select(p => (Plan: p, Features: PlanFeatures.Parse(p.Features)))
                .ToList();

            var off = await FeatureAvailabilityCache.OffAsync(context, cancellationToken);
            var features = FeatureCatalog.All
                .Where(f => roleSet.Contains(f.Role))
                .Select(f =>
                {
                    // Apagada desde el back office: no está para nadie (ni con candado).
                    var hidden = !f.IsCore && off.Contains(f.Key);
                    var rolePlan = resolved[f.Role].Plan;
                    var enabled = !hidden && (rolePlan is null || featuresByRole[f.Role].IsEnabled(f.Key));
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
                        Hidden = hidden,
                    };
                    if (!enabled && !hidden)
                    {
                        dto.AvailableIn = activePlans
                            .Where(p => p.Plan.SubscriptionTypeId != rolePlan!.SubscriptionTypeId
                                        && !p.Plan.IsDefault
                                        && PlanAudience.IsSoldTo(p.Plan.Audience, f.Role)
                                        && p.Features.IsEnabled(f.Key))
                            .Select(p => ToPlanDto(p.Plan))
                            .ToList();
                    }
                    return dto;
                })
                .ToList();

            // La referencia solo hace falta si hay algo bloqueado que se pueda comprar.
            LocalCurrencyDto? local = null;
            if (exchangeRates is not null && features.Any(f => f.AvailableIn.Count > 0))
            {
                var country = await context.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.CountryCode).FirstOrDefaultAsync(cancellationToken);
                local = LocalCurrencyDto.For(country, await exchangeRates.GetAsync(cancellationToken));
            }

            return ResponseContract<MyFeaturesDto>.Ok(new MyFeaturesDto
            {
                LocalCurrency = local,
                Plan = plan is null ? null : ToPlanDto(plan),
                PlanEndDate = subscription is null ? null : (subscription.IsTrial ? subscription.TrialEndDate ?? subscription.EndDate : subscription.EndDate),
                PlanIsTrial = subscription?.IsTrial ?? false,
                PlanConfigured = planFeatures.IsConfigured,
                Features = features,
            }, "Funcionalidades del usuario");
        }

        public async Task<bool> IsEnabledAsync(Guid userId, string featureKey, CancellationToken cancellationToken)
        {
            var feature = FeatureCatalog.Find(featureKey);
            if (feature is null) return false;
            if (!feature.IsCore && (await FeatureAvailabilityCache.OffAsync(context, cancellationToken)).Contains(feature.Key))
                return false;
            var (plan, _) = (await ResolveAsync(userId, [feature.Role]))[feature.Role];
            return plan is null || PlanFeatures.Parse(plan.Features).IsEnabled(featureKey);
        }

        /// <summary>
        /// ES: Por cada rol, el plan que se aplica y la suscripción vigente que lo da (null si es el plan por
        /// defecto sin suscripción). Un plan de entrenador no cuenta para el rol de atleta, ni al revés.
        /// </summary>
        private async Task<Dictionary<string, (SubscriptionType? Plan, Subscription? Subscription)>> ResolveAsync(Guid userId, IEnumerable<string> roles)
        {
            var subscription = await subscriptions.GetActiveByUserIdAsync(userId);
            var now = DateTime.UtcNow;
            var valid = subscription?.SubscriptionType is { IsActive: true }
                        && (subscription.EndDate is null || subscription.EndDate > now)
                        && !(subscription.IsTrial && subscription.TrialEndDate is not null && subscription.TrialEndDate < now);

            var grant = await OrganizationPlan.ForMemberAsync(context, userId);

            var result = new Dictionary<string, (SubscriptionType?, Subscription?)>(StringComparer.OrdinalIgnoreCase);
            foreach (var role in roles.Distinct(StringComparer.OrdinalIgnoreCase))
                result[role] = await ForRoleAsync(role);
            return result;

            async Task<(SubscriptionType?, Subscription?)> ForRoleAsync(string role)
            {
                var own = valid && PlanAudience.Includes(subscription!.SubscriptionType!.Audience, role);

                // Un plan propio pagado (no el plan por defecto) siempre gana.
                if (own && !subscription!.SubscriptionType!.IsDefault)
                    return (subscription.SubscriptionType, subscription);

                // Miembro de una entidad con paquete vigente: usa el plan de la entidad.
                if (grant is not null && PlanAudience.Includes(grant.Plan.Audience, role))
                    return (grant.Plan, new Subscription
                    {
                        UserId = userId,
                        SubscriptionTypeId = grant.Plan.SubscriptionTypeId,
                        SubscriptionType = grant.Plan,
                        EndDate = grant.EndsAt,
                        Notes = $"Plan de {grant.OrganizationName}",
                    });

                return own
                    ? (subscription!.SubscriptionType, subscription)
                    : (await subscriptions.GetDefaultSubscriptionTypeAsync(role), null);
            }
        }

        private static FeatureDto ToDto(FeatureDefinition f, IReadOnlySet<string> off) => new()
        {
            Available = f.IsCore || !off.Contains(f.Key),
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
            Audience = p.Audience,
            IsDefault = p.IsDefault,
        };
    }

    /// <summary>
    /// ES: Funcionalidades apagadas, en memoria por unos segundos (se consulta en cada petición con
    /// <see cref="BocciaCoaching.Infrastructure.Auth.RequireFeatureAttribute"/>). Al cambiar una se vacía.
    /// </summary>
    internal static class FeatureAvailabilityCache
    {
        private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);
        private static volatile Snapshot? _current;

        private sealed record Snapshot(HashSet<string> Off, DateTime At);

        public static void Invalidate() => _current = null;

        public static async Task<IReadOnlySet<string>> OffAsync(ApplicationDbContext context, CancellationToken ct)
        {
            var snap = _current;
            if (snap is not null && DateTime.UtcNow - snap.At < Ttl) return snap.Off;
            HashSet<string> off;
            try
            {
                off = new HashSet<string>(
                    await context.FeatureAvailabilities.AsNoTracking().Where(x => !x.Available).Select(x => x.FeatureKey).ToListAsync(ct),
                    StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Sin la tabla (aún no creada) o sin base: nada apagado.
                off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
            _current = new Snapshot(off, DateTime.UtcNow);
            return off;
        }
    }
}
