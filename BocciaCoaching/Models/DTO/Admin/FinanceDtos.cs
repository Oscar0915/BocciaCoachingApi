using BocciaCoaching.Models.DTO.General;

namespace BocciaCoaching.Models.DTO.Admin
{
    public class FinanceRangeQuery
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
    }

    /// <summary>ES: Montos en centavos de la moneda configurada (StripeSettings:Currency).</summary>
    public class FinanceSummaryDto
    {
        public string Currency { get; set; } = "USD";
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public DateTime GeneratedAt { get; set; }

        // Ingresos del periodo
        public long GrossRevenue { get; set; }
        public long Refunds { get; set; }
        public long NetRevenue { get; set; }
        public int SuccessfulPayments { get; set; }
        public int FailedPayments { get; set; }
        public long FailedAmount { get; set; }

        /// <summary>Ingreso neto del periodo anterior de la misma duración (para comparar).</summary>
        public long PreviousNetRevenue { get; set; }
        /// <summary>Variación porcentual frente al periodo anterior (null si no hay base).</summary>
        public double? NetRevenueGrowth { get; set; }

        // Recurrente (suscripciones pagadas en Stripe)
        public long Mrr { get; set; }
        public long Arr { get; set; }
        public int PayingSubscriptions { get; set; }
        public long Arpu { get; set; }

        /// <summary>Suscripciones a planes de pago asignadas manualmente (sin cobro en Stripe).</summary>
        public int ManualPaidSubscriptions { get; set; }
        /// <summary>Lo que facturarían al mes esas suscripciones manuales si se cobraran.</summary>
        public long ManualPotentialMrr { get; set; }

        public int FreeSubscriptions { get; set; }
        public int TrialSubscriptions { get; set; }
        public int PastDueSubscriptions { get; set; }
        public int NewPaidSubscriptions { get; set; }
        public int CanceledPaidSubscriptions { get; set; }
        /// <summary>Cancelaciones del periodo / suscripciones pagas al inicio del periodo (0-100).</summary>
        public double ChurnRate { get; set; }

        public List<MonthlyRevenueDto> Monthly { get; set; } = new();
        public List<PlanRevenueDto> ByPlan { get; set; } = new();
        public Dictionary<string, int> SubscriptionsByStatus { get; set; } = new();
        public Dictionary<string, int> PaymentsByStatus { get; set; } = new();

        /// <summary>Pagos en otras monedas (no sumados en los totales).</summary>
        public int OtherCurrencyPayments { get; set; }
    }

    public class MonthlyRevenueDto
    {
        public string Month { get; set; } = string.Empty; // yyyy-MM
        public long Gross { get; set; }
        public long Refunds { get; set; }
        public long Net { get; set; }
        public int Payments { get; set; }
        public int NewSubscriptions { get; set; }
        public int Cancellations { get; set; }
    }

    public class PlanRevenueDto
    {
        public Guid PlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public long PriceMonthly { get; set; }
        public long? PriceAnnual { get; set; }
        public bool SyncedWithStripe { get; set; }
        public int ActiveSubscriptions { get; set; }
        public int PayingSubscriptions { get; set; }
        public long Mrr { get; set; }
        public long RevenueInPeriod { get; set; }
    }

    public class FinancePaymentQuery : PageQuery
    {
        /// <summary>succeeded, failed, pending, refunded, canceled.</summary>
        public string? Status { get; set; }
        public Guid? PlanId { get; set; }
        /// <summary>Busca en nombre, email, número de recibo y factura de Stripe.</summary>
        public string? Search { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
    }

    public class FinancePaymentItemDto
    {
        public Guid PaymentId { get; set; }
        public DateTime PaymentDate { get; set; }
        public Guid UserId { get; set; }
        public string? UserName { get; set; }
        public string? UserEmail { get; set; }
        public string? PlanName { get; set; }
        public bool Annual { get; set; }
        public long Amount { get; set; }
        public long? Refunded { get; set; }
        public string Currency { get; set; } = "USD";
        public string Status { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ReceiptNumber { get; set; }
        public string? StripeInvoiceId { get; set; }
        public string? StripePaymentIntentId { get; set; }
        public string? FailureReason { get; set; }
    }

    public class FinanceSubscriptionQuery : PageQuery
    {
        /// <summary>active, past_due, canceled, trial, incomplete, unpaid.</summary>
        public string? Status { get; set; }
        public Guid? PlanId { get; set; }
        /// <summary>stripe = pagadas en Stripe; manual = asignadas en el back office o por defecto.</summary>
        public string? Source { get; set; }
        public string? Search { get; set; }
        /// <summary>Solo planes de pago.</summary>
        public bool? PaidOnly { get; set; }
    }

    public class FinanceSubscriptionItemDto
    {
        public Guid SubscriptionId { get; set; }
        public Guid UserId { get; set; }
        public string? UserName { get; set; }
        public string? UserEmail { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public long PlanPriceMonthly { get; set; }
        public bool Annual { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsTrial { get; set; }
        public string Source { get; set; } = "manual";
        public long MonthlyValue { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? NextRenewalDate { get; set; }
        public DateTime? EndDate { get; set; }
        public DateTime? CanceledAt { get; set; }
        public long TotalPaid { get; set; }
        public string? StripeSubscriptionId { get; set; }
    }
}
