using System.ComponentModel.DataAnnotations;

namespace BocciaCoaching.Models.DTO.Admin
{
    /// <summary>ES: Una suscripción del usuario (actual o del historial).</summary>
    public class AdminSubscriptionItemDto
    {
        public Guid SubscriptionId { get; set; }
        public Guid SubscriptionTypeId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public DateTime? CanceledAt { get; set; }
        public bool IsTrial { get; set; }
        public DateTime? TrialEndDate { get; set; }
        public bool IsAnnual { get; set; }

        /// <summary>ES: true si se paga con Stripe (no fue asignada a mano).</summary>
        public bool IsPaid { get; set; }

        /// <summary>ES: true si está activa pero ya venció (el usuario cae al plan por defecto).</summary>
        public bool IsExpired { get; set; }

        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: GET /api/v1/admin/users/{id}/subscription</summary>
    public class AdminUserSubscriptionDto
    {
        /// <summary>ES: Suscripción con estado "active" (puede estar vencida: ver IsExpired). Null = sin suscripción.</summary>
        public AdminSubscriptionItemDto? Current { get; set; }

        /// <summary>ES: Plan que realmente se aplica: el de la suscripción vigente o, si no hay, el plan por defecto.</summary>
        public Guid? EffectivePlanId { get; set; }
        public string? EffectivePlanName { get; set; }
        public bool UsingDefaultPlan { get; set; }

        public List<AdminSubscriptionItemDto> History { get; set; } = new();
    }

    /// <summary>ES: PUT /api/v1/admin/users/{id}/subscription — asignación manual (sin pago).</summary>
    public class AdminAssignPlanDto
    {
        [Required(ErrorMessage = "Selecciona un plan")]
        public Guid? SubscriptionTypeId { get; set; }

        /// <summary>ES: Fecha de fin (UTC). Null = sin vencimiento.</summary>
        public DateTime? EndDate { get; set; }

        /// <summary>ES: Marcar como período de prueba (vence en EndDate).</summary>
        public bool IsTrial { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        /// <summary>
        /// ES: El usuario tiene una suscripción pagada en Stripe. Con true se reemplaza aquí, pero el cobro en
        /// Stripe NO se cancela: hay que cancelarlo en Stripe.
        /// </summary>
        public bool ReplacePaid { get; set; }
    }
}
