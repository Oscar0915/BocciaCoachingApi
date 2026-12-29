using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Features
{
    public sealed class PlanSplitDto
    {
        public Guid CoachPlanId { get; set; }
        public Guid AthletePlanId { get; set; }
        /// <summary>ES: Solo si alguna entidad usaba el plan.</summary>
        public Guid? OrganizationPlanId { get; set; }
        /// <summary>ES: Atletas que pasaron al plan de atletas.</summary>
        public int AthletesMoved { get; set; }
        public int OrganizationsMoved { get; set; }
    }

    /// <summary>
    /// ES: Separa por rol un plan que hoy sirve para entrenadores y atletas. El plan queda para entrenadores y se
    /// crea una copia para atletas (y otra para entidades si alguna lo tiene). Nadie pierde funciones ni días.
    /// </summary>
    public sealed class PlanSplitter(ApplicationDbContext context)
    {
        private const int MaxName = 50;

        public async Task<ResponseContract<PlanSplitDto>> SplitAsync(Guid planId, CancellationToken ct = default)
        {
            var plan = await context.SubscriptionTypes.FirstOrDefaultAsync(t => t.SubscriptionTypeId == planId && t.IsActive, ct);
            if (plan is null) return ResponseContract<PlanSplitDto>.NotFound("El plan no existe.");
            if (plan.Audience is not null) return ResponseContract<PlanSplitDto>.Conflict("Este plan ya es de un solo rol.");

            // Quien es entrenador y atleta se queda con el de entrenador.
            var athletes = context.UserRoles
                .Where(r => r.RolId == RoleIds.Athlete)
                .Select(r => r.UserId)
                .Where(id => !context.UserRoles.Any(c => c.UserId == id && c.RolId == RoleIds.Coach));
            var subscriptions = await context.Subscriptions
                .Where(s => s.SubscriptionTypeId == planId && s.Status == "active" && athletes.Contains(s.UserId))
                .ToListAsync(ct);
            if (subscriptions.Any(s => !string.IsNullOrEmpty(s.StripeSubscriptionId)))
                return ResponseContract<PlanSplitDto>.Conflict("Hay atletas que pagan este plan con Stripe: cancela esas suscripciones antes de separarlo.");
            var payments = await context.ManualPayments
                .Where(p => p.SubscriptionTypeId == planId && p.Status == "pending" && athletes.Contains(p.UserId))
                .ToListAsync(ct);
            var organizations = await context.Organizations.Where(o => o.SubscriptionTypeId == planId).ToListAsync(ct);

            var now = DateTime.UtcNow;
            var forAthletes = Copy(plan, PlanAudience.Athlete, "Atleta", now);
            context.SubscriptionTypes.Add(forAthletes);
            foreach (var s in subscriptions) { s.SubscriptionTypeId = forAthletes.SubscriptionTypeId; s.UpdatedAt = now; }
            foreach (var p in payments) p.SubscriptionTypeId = forAthletes.SubscriptionTypeId;

            SubscriptionType? forOrganizations = null;
            if (organizations.Count > 0)
            {
                forOrganizations = Copy(plan, PlanAudience.Organization, "Entidad", now);
                forOrganizations.IsDefault = false;
                context.SubscriptionTypes.Add(forOrganizations);
                foreach (var o in organizations) o.SubscriptionTypeId = forOrganizations.SubscriptionTypeId;
            }

            plan.Features = PlanFeatures.ForAudience(plan.Features, PlanAudience.Coach);
            plan.Name = WithSuffix(plan.Name, "Entrenador");
            plan.Audience = PlanAudience.Coach;
            plan.UpdatedAt = now;

            // Un solo SaveChanges: o se separa todo o nada.
            await context.SaveChangesAsync(ct);
            return ResponseContract<PlanSplitDto>.Ok(new PlanSplitDto
            {
                CoachPlanId = plan.SubscriptionTypeId,
                AthletePlanId = forAthletes.SubscriptionTypeId,
                OrganizationPlanId = forOrganizations?.SubscriptionTypeId,
                AthletesMoved = subscriptions.Count,
                OrganizationsMoved = organizations.Count,
            }, "Plan separado por rol");
        }

        private static string WithSuffix(string name, string suffix)
        {
            var max = MaxName - suffix.Length - 1;
            return $"{(name.Length > max ? name[..max].TrimEnd() : name)} {suffix}";
        }

        private static SubscriptionType Copy(SubscriptionType p, string audience, string suffix, DateTime now) => new()
        {
            SubscriptionTypeId = Guid.NewGuid(),
            Name = WithSuffix(p.Name, suffix),
            Description = p.Description,
            Audience = audience,
            PriceInCents = p.PriceInCents,
            AnnualPriceInCents = p.AnnualPriceInCents,
            PriceCopInCents = p.PriceCopInCents,
            AnnualPriceCopInCents = p.AnnualPriceCopInCents,
            Features = PlanFeatures.ForAudience(p.Features, audience),
            TeamLimit = p.TeamLimit,
            AthleteLimit = p.AthleteLimit,
            MonthlyEvaluationLimit = p.MonthlyEvaluationLimit,
            HasAdvancedStatistics = p.HasAdvancedStatistics,
            HasPremiumChat = p.HasPremiumChat,
            IsActive = true,
            IsDefault = p.IsDefault,
            CreatedAt = now,
        };
    }
}
