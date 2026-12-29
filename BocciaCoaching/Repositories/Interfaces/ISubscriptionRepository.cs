using BocciaCoaching.Models.Entities;

namespace BocciaCoaching.Repositories.Interfaces
{
    /// <summary>
    /// ES: Interfaz para el repositorio de suscripciones
    /// EN: Interface for subscription repository
    /// </summary>
    public interface ISubscriptionRepository
    {
        // Subscription methods
        Task<IEnumerable<Subscription>> GetAllAsync();
        Task<Subscription?> GetByIdAsync(Guid id);
        Task<Subscription?> GetByUserIdAsync(Guid userId);
        Task<Subscription?> GetActiveByUserIdAsync(Guid userId);
        Task<IEnumerable<Subscription>> GetByUserIdAllAsync(Guid userId);
        Task<Subscription?> GetByStripeSubscriptionIdAsync(string stripeSubscriptionId);
        Task<Subscription> AddAsync(Subscription subscription);
        Task<Subscription> UpdateAsync(Subscription subscription);
        Task DeleteAsync(Guid id);
        Task<bool> HasActiveSubscriptionAsync(Guid userId);
        Task<IEnumerable<Subscription>> GetExpiringSubscriptionsAsync(DateTime date);

        // SubscriptionType methods
        Task<IEnumerable<SubscriptionType>> GetAllSubscriptionTypesAsync();
        Task<SubscriptionType?> GetSubscriptionTypeByIdAsync(Guid id);
        /// <summary>ES: Plan por defecto del rol (Coach | Athlete); si no hay uno propio, el que sirve para los dos.</summary>
        Task<SubscriptionType?> GetDefaultSubscriptionTypeAsync(string? role);

        /// <summary>ES: Rol con el que se elige el plan del usuario: Coach si lo tiene, si no Athlete; null si ninguno.</summary>
        Task<string?> GetPlanRoleAsync(Guid userId);

        /// <summary>ES: true si hay suscripciones activas, pagos en revisión o entidades con ese plan.</summary>
        Task<bool> IsPlanInUseAsync(Guid subscriptionTypeId);
        Task<SubscriptionType?> GetSubscriptionTypeByNameAsync(string name);
        Task<SubscriptionType> AddSubscriptionTypeAsync(SubscriptionType subscriptionType);
        Task<SubscriptionType> UpdateSubscriptionTypeAsync(SubscriptionType subscriptionType);
        Task DeleteSubscriptionTypeAsync(Guid id);

        // Payment methods
        Task<IEnumerable<Payment>> GetPaymentsByUserIdAsync(Guid userId);
        Task<IEnumerable<Payment>> GetPaymentsBySubscriptionIdAsync(Guid subscriptionId);
        Task<Payment?> GetPaymentByIdAsync(Guid id);
        Task<Payment?> GetPaymentByStripePaymentIntentIdAsync(string stripePaymentIntentId);
        Task<Payment> AddPaymentAsync(Payment payment);
        Task<Payment> UpdatePaymentAsync(Payment payment);
        Task<IEnumerable<Payment>> GetPaymentsByDateRangeAsync(DateTime startDate, DateTime endDate);
    }
}
