using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Pago reportado por el usuario desde la app (transferencia, Nequi, PayPal...) con su comprobante.
    /// Un administrador lo valida en el back office: al aprobarlo se registra el <see cref="Payment"/> y se
    /// activa o extiende el plan por el periodo pagado.
    /// </summary>
    [Table("ManualPayment")]
    public class ManualPayment
    {
        [Key]
        public Guid ManualPaymentId { get; set; }

        public Guid UserId { get; set; }

        public Guid SubscriptionTypeId { get; set; }

        /// <summary>ES: monthly | annual.</summary>
        [MaxLength(10)]
        public string Period { get; set; } = "monthly";

        /// <summary>ES: Clave del medio de pago (<see cref="PaymentMethodSetting.Key"/>).</summary>
        [MaxLength(20)]
        public string Method { get; set; } = string.Empty;

        /// <summary>ES: Valor que el usuario dice haber pagado, en centavos de <see cref="Currency"/>.</summary>
        public long AmountInCents { get; set; }

        [MaxLength(3)]
        public string Currency { get; set; } = "COP";

        /// <summary>ES: Unidades de <see cref="Currency"/> por 1 USD al reportar el pago. Null si se pagó en dólares o no había tasa.</summary>
        [Column(TypeName = "decimal(18,6)")]
        public decimal? ExchangeRate { get; set; }

        public DateTime PaidAt { get; set; }

        [MaxLength(80)]
        public string? Reference { get; set; }

        [MaxLength(500)]
        public string? UserNote { get; set; }

        /// <summary>ES: pending | approved | rejected | cancelled.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "pending";

        public DateTime SubmittedAt { get; set; }

        public DateTime? ReviewedAt { get; set; }

        public Guid? ReviewerId { get; set; }

        /// <summary>ES: Motivo del rechazo (lo ve el usuario).</summary>
        [MaxLength(500)]
        public string? RejectReason { get; set; }

        /// <summary>ES: Nota interna del administrador (no la ve el usuario).</summary>
        [MaxLength(500)]
        public string? AdminNote { get; set; }

        /// <summary>ES: Valor recibido según el administrador (si difiere del reportado).</summary>
        public long? ReceivedAmountInCents { get; set; }

        [MaxLength(3)]
        public string? ReceivedCurrency { get; set; }

        public Guid? PaymentId { get; set; }

        public Guid? SubscriptionId { get; set; }

        /// <summary>ES: Hasta cuándo quedó el plan al aprobar.</summary>
        public DateTime? ActivatedUntil { get; set; }
    }

    /// <summary>ES: Comprobante de un pago manual. Se guarda en base de datos (el disco del hosting se pierde al redesplegar).</summary>
    [Table("ManualPaymentReceipt")]
    public class ManualPaymentReceipt
    {
        [Key]
        public Guid ManualPaymentId { get; set; }

        [MaxLength(60)]
        public string ContentType { get; set; } = string.Empty;

        public int SizeBytes { get; set; }

        /// <summary>ES: base64.</summary>
        public string Data { get; set; } = string.Empty;

        /// <summary>ES: Ruta en S3; null si el contenido está en la base de datos.</summary>
        [MaxLength(200)]
        public string? StorageKey { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// ES: Medio de pago que se muestra en la app para pagar un plan (cuenta bancaria, Nequi, PayPal...).
    /// Los datos de las cuentas se editan en el back office, nunca en el código.
    /// </summary>
    [Table("PaymentMethodSetting")]
    public class PaymentMethodSetting
    {
        /// <summary>ES: bancolombia, nequi, daviplata, paypal, wise.</summary>
        [Key]
        [MaxLength(20)]
        public string Key { get; set; } = string.Empty;

        [MaxLength(60)]
        public string Name { get; set; } = string.Empty;

        /// <summary>ES: Datos para pagar: tipo y número de cuenta, titular, documento... (texto libre, varias líneas).</summary>
        [MaxLength(1000)]
        public string? Details { get; set; }

        /// <summary>ES: Enlace de pago opcional (PayPal.me, Wise...).</summary>
        [MaxLength(300)]
        public string? Link { get; set; }

        /// <summary>ES: Moneda sugerida al reportar (COP o USD).</summary>
        [MaxLength(3)]
        public string Currency { get; set; } = "COP";

        public bool Enabled { get; set; }

        public int SortOrder { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }
}
