using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Repositories.Subscriptions
{
    /// <summary>
    /// ES: Al crear un usuario se le asigna el plan por defecto (Free: el marcado <c>IsDefault</c>)
    /// como suscripción activa sin vencimiento. Se agrega al mismo <see cref="ApplicationDbContext"/>,
    /// así se guarda en el mismo <c>SaveChanges</c> que el usuario.
    /// </summary>
    public static class DefaultPlanAssigner
    {
        public const string Note = "Plan por defecto asignado al registrarse.";

        /// <summary>ES: Agrega (sin guardar) la suscripción al plan por defecto. No hace nada si no hay plan por defecto.</summary>
        public static async Task AttachAsync(ApplicationDbContext context, User user, CancellationToken cancellationToken = default)
        {
            var planId = await context.SubscriptionTypes
                .AsNoTracking()
                .Where(st => st.IsDefault && st.IsActive)
                .Select(st => (Guid?)st.SubscriptionTypeId)
                .FirstOrDefaultAsync(cancellationToken);
            if (planId is null)
                return;

            var now = DateTime.UtcNow;
            context.Subscriptions.Add(new Subscription
            {
                User = user,
                SubscriptionTypeId = planId.Value,
                Status = "active",
                StartDate = now,
                Currency = "USD",
                Notes = Note,
                CreatedAt = now
            });
        }
    }
}
