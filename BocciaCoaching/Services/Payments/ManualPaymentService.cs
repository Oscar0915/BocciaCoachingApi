using System.Globalization;
using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Features;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Payments
{
    // ── DTOs ─────────────────────────────────────────────────────────

    public sealed class PaymentMethodDto
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Details { get; set; }
        public string? Link { get; set; }
        public string Currency { get; set; } = "COP";
        public bool Enabled { get; set; }
        public int SortOrder { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class UpdatePaymentMethodDto
    {
        public string? Name { get; set; }
        public string? Details { get; set; }
        public string? Link { get; set; }
        public string? Currency { get; set; }
        public bool Enabled { get; set; }
        public int? SortOrder { get; set; }
    }

    public sealed class PayablePlanDto
    {
        public Guid SubscriptionTypeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int MonthlyPriceInCents { get; set; }
        public int AnnualPriceInCents { get; set; }
        /// <summary>ES: coach | athlete; null = plan sin separar.</summary>
        public string? Audience { get; set; }
        /// <summary>ES: Claves de las funcionalidades que incluye para los roles del usuario (sin las fijas ni las apagadas).</summary>
        public List<string> Features { get; set; } = new();
    }

    public sealed class MyManualPaymentDto
    {
        public Guid ManualPaymentId { get; set; }
        public Guid SubscriptionTypeId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public string Period { get; set; } = "monthly";
        public string Method { get; set; } = string.Empty;
        public string MethodName { get; set; } = string.Empty;
        public long AmountInCents { get; set; }
        public string Currency { get; set; } = "COP";
        public DateTime PaidAt { get; set; }
        public string? Reference { get; set; }
        public string Status { get; set; } = "pending";
        public DateTime SubmittedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? RejectReason { get; set; }
        public DateTime? ActivatedUntil { get; set; }
    }

    public sealed class MyPlanPaymentsDto
    {
        public string? CurrentPlanName { get; set; }
        public Guid? CurrentPlanId { get; set; }
        public DateTime? CurrentPlanEndDate { get; set; }
        /// <summary>ES: USD: moneda en la que están los precios de los planes.</summary>
        public string PriceCurrency { get; set; } = "USD";
        public List<PayablePlanDto> Plans { get; set; } = new();
        public List<PaymentMethodDto> Methods { get; set; } = new();
        /// <summary>ES: Moneda del país del usuario, como referencia del precio en dólares.</summary>
        public LocalCurrencyDto? LocalCurrency { get; set; }
        /// <summary>ES: Pesos colombianos por 1 USD, para los medios que reciben en pesos. Null si no hay tasa.</summary>
        public decimal? CopRate { get; set; }
        /// <summary>ES: Pago en revisión, si hay uno.</summary>
        public MyManualPaymentDto? Pending { get; set; }
        /// <summary>ES: Último pago decidido (aprobado o rechazado), para mostrar el resultado.</summary>
        public MyManualPaymentDto? Last { get; set; }
    }

    public sealed class SubmitManualPaymentDto
    {
        public Guid SubscriptionTypeId { get; set; }
        public string Period { get; set; } = "monthly";
        public string Method { get; set; } = string.Empty;
        /// <summary>ES: Valor pagado (unidades, no centavos), p. ej. 40000 o 9.99.</summary>
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "COP";
        public DateTime PaidAt { get; set; }
        public string? Reference { get; set; }
        public string? Note { get; set; }
        /// <summary>ES: Comprobante en base64 o data URL (JPG, PNG, WebP o PDF; máx. 5 MB).</summary>
        public string Receipt { get; set; } = string.Empty;
    }

    public sealed class AdminManualPaymentQuery : PageQuery
    {
        /// <summary>ES: pending (por defecto) | approved | rejected.</summary>
        public string? Status { get; set; }
    }

    public sealed class AdminManualPaymentListItemDto
    {
        public Guid ManualPaymentId { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public string Period { get; set; } = "monthly";
        public string Method { get; set; } = string.Empty;
        public string MethodName { get; set; } = string.Empty;
        public long AmountInCents { get; set; }
        public string Currency { get; set; } = "COP";
        public string Status { get; set; } = "pending";
        public DateTime SubmittedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
    }

    public sealed class AdminManualPaymentDetailDto
    {
        public Guid ManualPaymentId { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string Role { get; set; } = string.Empty;
        public string? CurrentPlanName { get; set; }
        public DateTime? CurrentPlanEndDate { get; set; }
        public Guid SubscriptionTypeId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public int PlanPriceInCents { get; set; }
        public string PlanCurrency { get; set; } = "USD";
        /// <summary>ES: Precio del plan en la moneda del pago con la tasa del día en que se reportó. Null si pagó en dólares o no había tasa.</summary>
        public long? ExpectedAmountInCents { get; set; }
        public decimal? ExchangeRate { get; set; }
        public string Period { get; set; } = "monthly";
        public string Method { get; set; } = string.Empty;
        public string MethodName { get; set; } = string.Empty;
        public long AmountInCents { get; set; }
        public string Currency { get; set; } = "COP";
        public DateTime PaidAt { get; set; }
        public string? Reference { get; set; }
        public string? UserNote { get; set; }
        public string Status { get; set; } = "pending";
        public DateTime SubmittedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewerName { get; set; }
        public string? RejectReason { get; set; }
        public string? AdminNote { get; set; }
        public long? ReceivedAmountInCents { get; set; }
        public string? ReceivedCurrency { get; set; }
        public DateTime? ActivatedUntil { get; set; }
        /// <summary>ES: Hasta cuándo quedaría el plan si se aprueba ahora.</summary>
        public DateTime? WouldActivateUntil { get; set; }
        /// <summary>ES: true si el plan pedido ya está vigente y se sumaría el periodo.</summary>
        public bool WouldExtend { get; set; }
        public string? ReceiptContentType { get; set; }
        public int ReceiptSizeBytes { get; set; }
        public int PreviousPayments { get; set; }
    }

    public sealed class ReceiptContentDto
    {
        public string ContentType { get; set; } = string.Empty;
        public string Data { get; set; } = string.Empty;
    }

    public sealed class ApproveManualPaymentDto
    {
        /// <summary>ES: Valor recibido (unidades). Vacío = el reportado.</summary>
        public decimal? ReceivedAmount { get; set; }
        public string? ReceivedCurrency { get; set; }
        public string? Note { get; set; }
    }

    public sealed class RejectManualPaymentDto
    {
        public string? Reason { get; set; }
        public string? Note { get; set; }
    }

    // ── Servicio ─────────────────────────────────────────────────────

    public interface IManualPaymentService
    {
        Task<ResponseContract<MyPlanPaymentsDto>> GetMineAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<MyPlanPaymentsDto>> SubmitAsync(Guid userId, SubmitManualPaymentDto dto, CancellationToken ct = default);
        Task<ResponseContract<MyPlanPaymentsDto>> CancelAsync(Guid userId, Guid id, CancellationToken ct = default);

        Task<ResponseContract<PagedResult<AdminManualPaymentListItemDto>>> AdminSearchAsync(AdminManualPaymentQuery query, CancellationToken ct = default);
        Task<ResponseContract<int>> AdminPendingCountAsync(CancellationToken ct = default);
        Task<ResponseContract<AdminManualPaymentDetailDto>> AdminGetAsync(Guid id, CancellationToken ct = default);
        Task<ResponseContract<ReceiptContentDto>> AdminReceiptAsync(Guid id, CancellationToken ct = default);
        Task<ResponseContract<AdminManualPaymentDetailDto>> AdminApproveAsync(Guid id, Guid adminId, ApproveManualPaymentDto dto, CancellationToken ct = default);
        Task<ResponseContract<AdminManualPaymentDetailDto>> AdminRejectAsync(Guid id, Guid adminId, RejectManualPaymentDto dto, CancellationToken ct = default);

        Task<ResponseContract<List<PaymentMethodDto>>> AdminMethodsAsync(CancellationToken ct = default);
        Task<ResponseContract<PaymentMethodDto>> AdminUpdateMethodAsync(string key, UpdatePaymentMethodDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Pagos manuales de planes. El usuario reporta el pago con su comprobante; un administrador lo
    /// valida. Al aprobar: se registra el <see cref="Payment"/> (aparece en Finanzas) y el plan queda activo
    /// un mes o un año; si el usuario ya tenía ese mismo plan vigente, el periodo se suma desde su vencimiento.
    /// </summary>
    public sealed class ManualPaymentService(ApplicationDbContext context, INotifier notifier, BackOfficeNotifier mail, ImageStore? imageStore = null,
        IExchangeRates? exchangeRates = null) : IManualPaymentService
    {
        private const int MaxReceiptBytes = 5 * 1024 * 1024;
        private const string Active = "active";
        public const string Target = "plan-payment";
        private static readonly string[] Currencies = ["COP", "USD"];

        private static string Name(string? first, string? last) => $"{first} {last}".Trim();
        private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
        private static DateTime? Utc(DateTime? d) => d is { } v ? Utc(v) : null;

        private static int AnnualPrice(SubscriptionType t) => t.AnnualPriceInCents ?? t.PriceInCents * 12;

        /// <summary>ES: "40.000 COP" / "9,99 USD".</summary>
        public static string Money(long cents, string currency)
        {
            var es = CultureInfo.GetCultureInfo("es-CO");
            var value = cents / 100m;
            var text = value == decimal.Truncate(value) ? value.ToString("#,0", es) : value.ToString("#,0.00", es);
            return $"{text} {currency}";
        }

        /// <summary>ES: Centavos de dólar en centavos de peso, redondeado a la centena de pesos (igual que en la app).</summary>
        public static long InPesos(int usdCents, decimal rate) =>
            (long)decimal.Round(usdCents / 100m * rate / 100m, 0, MidpointRounding.AwayFromZero) * 100 * 100;

        private Task<List<Guid>> RoleIdsAsync(Guid userId, CancellationToken ct) =>
            context.UserRoles.AsNoTracking().Where(r => r.UserId == userId).Select(r => r.RolId).ToListAsync(ct);

        private static string PeriodLabel(string period) => period == "annual" ? "anual" : "mensual";

        private async Task<Dictionary<string, string>> MethodNamesAsync(CancellationToken ct) =>
            await context.PaymentMethodSettings.AsNoTracking().ToDictionaryAsync(m => m.Key, m => m.Name, ct);

        private static PaymentMethodDto ToDto(PaymentMethodSetting m) => new()
        {
            Key = m.Key, Name = m.Name, Details = m.Details, Link = m.Link, Currency = m.Currency,
            Enabled = m.Enabled, SortOrder = m.SortOrder, UpdatedAt = Utc(m.UpdatedAt),
        };

        private async Task<Subscription?> CurrentAsync(Guid userId, CancellationToken ct) =>
            await context.Subscriptions.Include(s => s.SubscriptionType)
                .Where(s => s.UserId == userId && s.Status == Active)
                .OrderByDescending(s => s.StartDate)
                .FirstOrDefaultAsync(ct);

        private static bool IsVigente(Subscription s, DateTime now) =>
            (s.EndDate == null || s.EndDate > now) && !(s.IsTrial && s.TrialEndDate is { } t && t <= now);

        /// <summary>ES: Hasta cuándo quedaría el plan y si se suma al vigente.</summary>
        private static (DateTime Until, bool Extend) Projection(Subscription? current, Guid planId, string period, DateTime now)
        {
            var months = period == "annual" ? 12 : 1;
            if (current != null && current.SubscriptionTypeId == planId && !current.IsTrial &&
                current.EndDate is { } end && end > now)
                return (end.AddMonths(months), true);
            return (now.AddMonths(months), false);
        }

        private MyManualPaymentDto ToMine(ManualPayment p, string planName, Dictionary<string, string> methods) => new()
        {
            ManualPaymentId = p.ManualPaymentId,
            SubscriptionTypeId = p.SubscriptionTypeId,
            PlanName = planName,
            Period = p.Period,
            Method = p.Method,
            MethodName = methods.GetValueOrDefault(p.Method, p.Method),
            AmountInCents = p.AmountInCents,
            Currency = p.Currency,
            PaidAt = Utc(p.PaidAt),
            Reference = p.Reference,
            Status = p.Status,
            SubmittedAt = Utc(p.SubmittedAt),
            ReviewedAt = Utc(p.ReviewedAt),
            RejectReason = p.Status == "rejected" ? p.RejectReason : null,
            ActivatedUntil = Utc(p.ActivatedUntil),
        };

        // ── Usuario ──────────────────────────────────────────────────

        public async Task<ResponseContract<MyPlanPaymentsDto>> GetMineAsync(Guid userId, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var current = await CurrentAsync(userId, ct);
            // Solo los planes de su rol: un entrenador no ve los de atletas, ni al revés.
            var roles = PlanAudience.RolesOf(await RoleIdsAsync(userId, ct));
            var audiences = roles.Select(PlanAudience.ForRole).ToList();
            var off = await FeatureAvailabilityCache.OffAsync(context, ct);
            var plans = await context.SubscriptionTypes.AsNoTracking()
                .Where(t => t.IsActive && !t.IsDefault && t.PriceInCents > 0
                            && (t.Audience == null || audiences.Contains(t.Audience)))
                .OrderBy(t => t.PriceInCents)
                .ToListAsync(ct);
            var methods = await context.PaymentMethodSettings.AsNoTracking()
                .Where(m => m.Enabled && m.Details != null && m.Details != "")
                .OrderBy(m => m.SortOrder)
                .ToListAsync(ct);
            var names = await MethodNamesAsync(ct);
            var planNames = await context.SubscriptionTypes.AsNoTracking().ToDictionaryAsync(t => t.SubscriptionTypeId, t => t.Name, ct);

            var mine = await context.ManualPayments.AsNoTracking()
                .Where(p => p.UserId == userId && p.Status != "cancelled")
                .OrderByDescending(p => p.SubmittedAt)
                .Take(5)
                .ToListAsync(ct);
            var pending = mine.FirstOrDefault(p => p.Status == "pending");
            var last = mine.FirstOrDefault(p => p.Status != "pending");

            var rates = exchangeRates is null ? null : await exchangeRates.GetAsync(ct);
            var country = await context.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.CountryCode).FirstOrDefaultAsync(ct);
            var dto = new MyPlanPaymentsDto
            {
                CurrentPlanId = current != null && IsVigente(current, now) ? current.SubscriptionTypeId : null,
                CurrentPlanName = current != null && IsVigente(current, now) ? current.SubscriptionType?.Name : null,
                CurrentPlanEndDate = current != null && IsVigente(current, now) ? Utc(current.EndDate) : null,
                Plans = plans.Select(t => new PayablePlanDto
                {
                    SubscriptionTypeId = t.SubscriptionTypeId,
                    Name = t.Name,
                    Description = t.Description,
                    MonthlyPriceInCents = t.PriceInCents,
                    AnnualPriceInCents = AnnualPrice(t),
                    Audience = t.Audience,
                    Features = IncludedFeatures(t, roles, off),
                }).ToList(),
                Methods = methods.Select(ToDto).ToList(),
                LocalCurrency = LocalCurrencyDto.For(country, rates),
                CopRate = rates?.For("COP"),
                Pending = pending == null ? null : ToMine(pending, planNames.GetValueOrDefault(pending.SubscriptionTypeId, "—"), names),
                // El resultado solo interesa si es posterior al pago en revisión (o no hay uno).
                Last = last == null || (pending != null && last.SubmittedAt < pending.SubmittedAt)
                    ? null
                    : ToMine(last, planNames.GetValueOrDefault(last.SubscriptionTypeId, "—"), names),
            };
            return ResponseContract<MyPlanPaymentsDto>.Ok(dto);
        }

        private static List<string> IncludedFeatures(SubscriptionType plan, IReadOnlyCollection<string> roles, IReadOnlySet<string> off)
        {
            var features = PlanFeatures.Parse(plan.Features);
            return FeatureCatalog.All
                .Where(f => !f.IsCore && !off.Contains(f.Key) && roles.Contains(f.Role)
                            && PlanAudience.Includes(plan.Audience, f.Role) && features.IsEnabled(f.Key))
                .Select(f => f.Key)
                .ToList();
        }

        private static (string? Type, byte[]? Bytes, string? Error) Decode(string raw)
        {
            var data = (raw ?? "").Trim();
            if (data.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var comma = data.IndexOf(',');
                if (comma < 0) return (null, null, "Comprobante inválido.");
                data = data[(comma + 1)..];
            }
            if (data.Length == 0) return (null, null, "Sube el comprobante del pago.");
            byte[] bytes;
            try { bytes = Convert.FromBase64String(data); }
            catch { return (null, null, "Comprobante inválido."); }
            if (bytes.Length == 0) return (null, null, "El comprobante está vacío.");
            if (bytes.Length > MaxReceiptBytes) return (null, null, "El comprobante puede pesar máximo 5 MB.");
            // Tipo real por la firma del archivo (no por lo que diga el cliente).
            string? type = null;
            if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) type = "image/jpeg";
            else if (bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) type = "image/png";
            else if (bytes.Length > 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[8] == 0x57 && bytes[9] == 0x45) type = "image/webp";
            else if (bytes.Length > 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46) type = "application/pdf";
            return type == null
                ? (null, null, "Formato no admitido: usa una foto (JPG, PNG o WebP) o un PDF.")
                : (type, bytes, null);
        }

        private static string? Clean(string? text, int max)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var t = text.Trim();
            return t.Length > max ? t[..max] : t;
        }

        public async Task<ResponseContract<MyPlanPaymentsDto>> SubmitAsync(Guid userId, SubmitManualPaymentDto dto, CancellationToken ct = default)
        {
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, ct);
            if (user == null) return ResponseContract<MyPlanPaymentsDto>.NotFound("Usuario no encontrado.");

            if (await context.ManualPayments.AnyAsync(p => p.UserId == userId && p.Status == "pending", ct))
                return ResponseContract<MyPlanPaymentsDto>.Conflict("Ya tienes un pago en revisión. Espera la respuesta o cancélalo para enviar otro.");

            var plan = await context.SubscriptionTypes.AsNoTracking()
                .FirstOrDefaultAsync(t => t.SubscriptionTypeId == dto.SubscriptionTypeId && t.IsActive && !t.IsDefault, ct);
            if (plan == null) return ResponseContract<MyPlanPaymentsDto>.Invalid("Elige un plan válido.");
            if (PlanAudience.AssignError(plan, await RoleIdsAsync(userId, ct)) is { } audienceError)
                return ResponseContract<MyPlanPaymentsDto>.Invalid(audienceError);
            // Quien es entrenador y atleta: comprar el plan de un rol reemplazaría el que ya pagó para el otro.
            if (await CurrentAsync(userId, ct) is { SubscriptionType: { IsDefault: false, Audience: { } has } held } own
                && IsVigente(own, DateTime.UtcNow) && plan.Audience is { } wants && wants != has)
                return ResponseContract<MyPlanPaymentsDto>.Conflict(
                    $"Ya tienes activo el plan {held.Name}, que es de tu otro rol. Escríbenos por soporte antes de comprar este.");
            var period = (dto.Period ?? "").Trim().ToLowerInvariant();
            if (period is not ("monthly" or "annual")) return ResponseContract<MyPlanPaymentsDto>.Invalid("Elige si pagas el plan mensual o anual.");

            var methodKey = (dto.Method ?? "").Trim().ToLowerInvariant();
            var method = await context.PaymentMethodSettings.AsNoTracking().FirstOrDefaultAsync(m => m.Key == methodKey && m.Enabled, ct);
            if (method == null) return ResponseContract<MyPlanPaymentsDto>.Invalid("Elige un medio de pago disponible.");

            var currency = (dto.Currency ?? "").Trim().ToUpperInvariant();
            if (!Currencies.Contains(currency)) return ResponseContract<MyPlanPaymentsDto>.Invalid("La moneda debe ser COP o USD.");
            if (dto.Amount <= 0 || dto.Amount > 100_000_000m) return ResponseContract<MyPlanPaymentsDto>.Invalid("Escribe el valor que pagaste.");

            var now = DateTime.UtcNow;
            var paidAt = dto.PaidAt.Kind == DateTimeKind.Unspecified ? Utc(dto.PaidAt) : dto.PaidAt.ToUniversalTime();
            if (paidAt > now.AddDays(1)) return ResponseContract<MyPlanPaymentsDto>.Invalid("La fecha del pago no puede ser futura.");
            if (paidAt < now.AddDays(-90)) return ResponseContract<MyPlanPaymentsDto>.Invalid("La fecha del pago es muy antigua (máximo 90 días).");

            var (type, bytes, error) = Decode(dto.Receipt);
            if (error != null) return ResponseContract<MyPlanPaymentsDto>.Invalid(error);

            var payment = new ManualPayment
            {
                ManualPaymentId = Guid.NewGuid(),
                UserId = userId,
                SubscriptionTypeId = plan.SubscriptionTypeId,
                Period = period,
                Method = method.Key,
                AmountInCents = (long)decimal.Round(dto.Amount * 100m, 0, MidpointRounding.AwayFromZero),
                Currency = currency,
                ExchangeRate = currency == "USD" || exchangeRates is null ? null : (await exchangeRates.GetAsync(ct))?.For(currency),
                PaidAt = paidAt,
                Reference = Clean(dto.Reference, 80),
                UserNote = Clean(dto.Note, 500),
                Status = "pending",
                SubmittedAt = now,
            };
            var key = imageStore is null ? null : await imageStore.TryPutAsync(bytes!, type!, ImageStore.Receipts, ct);
            context.ManualPayments.Add(payment);
            context.ManualPaymentReceipts.Add(new ManualPaymentReceipt
            {
                ManualPaymentId = payment.ManualPaymentId,
                ContentType = type!,
                SizeBytes = bytes!.Length,
                Data = key is null ? Convert.ToBase64String(bytes) : string.Empty,
                StorageKey = key,
                CreatedAt = now,
            });
            await context.SaveChangesAsync(ct);

            await mail.ManualPaymentTeamAlertAsync(Name(user.FirstName, user.LastName), $"{plan.Name} {PeriodLabel(period)}",
                Money(payment.AmountInCents, currency), method.Name);
            return await GetMineAsync(userId, ct);
        }

        public async Task<ResponseContract<MyPlanPaymentsDto>> CancelAsync(Guid userId, Guid id, CancellationToken ct = default)
        {
            var changed = await context.ManualPayments
                .Where(p => p.ManualPaymentId == id && p.UserId == userId && p.Status == "pending")
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, "cancelled"), ct);
            if (changed == 0)
                return ResponseContract<MyPlanPaymentsDto>.Invalid("Ese pago ya no está en revisión.");
            var key = await context.ManualPaymentReceipts.Where(r => r.ManualPaymentId == id).Select(r => r.StorageKey).FirstOrDefaultAsync(ct);
            await context.ManualPaymentReceipts.Where(r => r.ManualPaymentId == id).ExecuteDeleteAsync(ct);
            if (imageStore != null) await imageStore.DeleteAsync(key);
            return await GetMineAsync(userId, ct);
        }

        // ── Back office ──────────────────────────────────────────────

        public async Task<ResponseContract<PagedResult<AdminManualPaymentListItemDto>>> AdminSearchAsync(
            AdminManualPaymentQuery query, CancellationToken ct = default)
        {
            var status = query.Status is "approved" or "rejected" ? query.Status : "pending";
            var q = context.ManualPayments.AsNoTracking().Where(p => p.Status == status);
            var total = await q.CountAsync(ct);
            var page = Math.Max(1, query.Page);
            var size = Math.Clamp(query.PageSize, 1, 100);
            var rows = await (status == "pending" ? q.OrderBy(p => p.SubmittedAt) : q.OrderByDescending(p => p.ReviewedAt))
                .Skip((page - 1) * size).Take(size)
                .Join(context.Users, p => p.UserId, u => u.UserId, (p, u) => new { p, u.FirstName, u.LastName, u.Email })
                .ToListAsync(ct);
            var names = await MethodNamesAsync(ct);
            var planNames = await context.SubscriptionTypes.AsNoTracking().ToDictionaryAsync(t => t.SubscriptionTypeId, t => t.Name, ct);
            return ResponseContract<PagedResult<AdminManualPaymentListItemDto>>.Ok(new PagedResult<AdminManualPaymentListItemDto>
            {
                Page = page,
                PageSize = size,
                TotalItems = total,
                Items = rows.Select(r => new AdminManualPaymentListItemDto
                {
                    ManualPaymentId = r.p.ManualPaymentId,
                    UserId = r.p.UserId,
                    Name = Name(r.FirstName, r.LastName) is { Length: > 0 } n ? n : (r.Email ?? "—"),
                    Email = r.Email,
                    PlanName = planNames.GetValueOrDefault(r.p.SubscriptionTypeId, "—"),
                    Period = r.p.Period,
                    Method = r.p.Method,
                    MethodName = names.GetValueOrDefault(r.p.Method, r.p.Method),
                    AmountInCents = r.p.AmountInCents,
                    Currency = r.p.Currency,
                    Status = r.p.Status,
                    SubmittedAt = Utc(r.p.SubmittedAt),
                    ReviewedAt = Utc(r.p.ReviewedAt),
                }).ToList(),
            });
        }

        public async Task<ResponseContract<int>> AdminPendingCountAsync(CancellationToken ct = default) =>
            ResponseContract<int>.Ok(await context.ManualPayments.CountAsync(p => p.Status == "pending", ct));

        public async Task<ResponseContract<AdminManualPaymentDetailDto>> AdminGetAsync(Guid id, CancellationToken ct = default)
        {
            var p = await context.ManualPayments.AsNoTracking().FirstOrDefaultAsync(x => x.ManualPaymentId == id, ct);
            if (p == null) return ResponseContract<AdminManualPaymentDetailDto>.NotFound("El pago no existe.");
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == p.UserId, ct);
            var plan = await context.SubscriptionTypes.AsNoTracking().FirstOrDefaultAsync(t => t.SubscriptionTypeId == p.SubscriptionTypeId, ct);
            var names = await MethodNamesAsync(ct);
            var now = DateTime.UtcNow;
            var current = await CurrentAsync(p.UserId, ct);
            var vigente = current != null && IsVigente(current, now);
            var (until, extend) = Projection(vigente ? current : null, p.SubscriptionTypeId, p.Period, now);
            var receipt = await context.ManualPaymentReceipts.AsNoTracking()
                .Where(r => r.ManualPaymentId == id)
                .Select(r => new { r.ContentType, r.SizeBytes })
                .FirstOrDefaultAsync(ct);
            var isCoach = await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == p.UserId && r.RolId == RoleIds.Coach, ct);

            var dto = new AdminManualPaymentDetailDto
            {
                ManualPaymentId = p.ManualPaymentId,
                UserId = p.UserId,
                Name = user == null ? "—" : Name(user.FirstName, user.LastName),
                Email = user?.Email,
                Role = isCoach ? "entrenador" : "atleta",
                CurrentPlanName = vigente ? current!.SubscriptionType?.Name : null,
                CurrentPlanEndDate = vigente ? Utc(current!.EndDate) : null,
                SubscriptionTypeId = p.SubscriptionTypeId,
                PlanName = plan?.Name ?? "—",
                PlanPriceInCents = plan == null ? 0 : (p.Period == "annual" ? AnnualPrice(plan) : plan.PriceInCents),
                ExchangeRate = p.ExchangeRate,
                ExpectedAmountInCents = plan == null || p.ExchangeRate is not { } rate
                    ? null
                    : InPesos(p.Period == "annual" ? AnnualPrice(plan) : plan.PriceInCents, rate),
                Period = p.Period,
                Method = p.Method,
                MethodName = names.GetValueOrDefault(p.Method, p.Method),
                AmountInCents = p.AmountInCents,
                Currency = p.Currency,
                PaidAt = Utc(p.PaidAt),
                Reference = p.Reference,
                UserNote = p.UserNote,
                Status = p.Status,
                SubmittedAt = Utc(p.SubmittedAt),
                ReviewedAt = Utc(p.ReviewedAt),
                RejectReason = p.RejectReason,
                AdminNote = p.AdminNote,
                ReceivedAmountInCents = p.ReceivedAmountInCents,
                ReceivedCurrency = p.ReceivedCurrency,
                ActivatedUntil = Utc(p.ActivatedUntil),
                WouldActivateUntil = p.Status == "pending" ? until : null,
                WouldExtend = p.Status == "pending" && extend,
                ReceiptContentType = receipt?.ContentType,
                ReceiptSizeBytes = receipt?.SizeBytes ?? 0,
                PreviousPayments = await context.ManualPayments.CountAsync(
                    x => x.UserId == p.UserId && x.ManualPaymentId != id && x.Status == "approved", ct),
            };
            if (p.ReviewerId is { } reviewer)
            {
                var rv = await context.Users.AsNoTracking().Where(u => u.UserId == reviewer)
                    .Select(u => new { u.FirstName, u.LastName }).FirstOrDefaultAsync(ct);
                dto.ReviewerName = rv == null ? null : Name(rv.FirstName, rv.LastName);
            }
            return ResponseContract<AdminManualPaymentDetailDto>.Ok(dto);
        }

        public async Task<ResponseContract<ReceiptContentDto>> AdminReceiptAsync(Guid id, CancellationToken ct = default)
        {
            var r = await context.ManualPaymentReceipts.AsNoTracking()
                .Where(x => x.ManualPaymentId == id)
                .Select(x => new { x.ContentType, x.Data, x.StorageKey })
                .FirstOrDefaultAsync(ct);
            var data = r == null ? null : await ImageStore.Base64Async(imageStore, r.StorageKey, r.Data, ct);
            return r == null || data == null
                ? ResponseContract<ReceiptContentDto>.NotFound("El comprobante no existe.")
                : ResponseContract<ReceiptContentDto>.Ok(new ReceiptContentDto { ContentType = r.ContentType, Data = data });
        }

        public async Task<ResponseContract<AdminManualPaymentDetailDto>> AdminApproveAsync(
            Guid id, Guid adminId, ApproveManualPaymentDto dto, CancellationToken ct = default)
        {
            var p = await context.ManualPayments.FirstOrDefaultAsync(x => x.ManualPaymentId == id, ct);
            if (p == null) return ResponseContract<AdminManualPaymentDetailDto>.NotFound("El pago no existe.");
            if (p.Status != "pending") return ResponseContract<AdminManualPaymentDetailDto>.Conflict("Este pago ya fue revisado.");
            var plan = await context.SubscriptionTypes.AsNoTracking().FirstOrDefaultAsync(t => t.SubscriptionTypeId == p.SubscriptionTypeId, ct);
            if (plan == null || !plan.IsActive)
                return ResponseContract<AdminManualPaymentDetailDto>.Invalid("El plan ya no existe o está inactivo: recházalo y pídele al usuario que elija otro.");

            var receivedCurrency = string.IsNullOrWhiteSpace(dto.ReceivedCurrency) ? p.Currency : dto.ReceivedCurrency.Trim().ToUpperInvariant();
            if (!Currencies.Contains(receivedCurrency)) return ResponseContract<AdminManualPaymentDetailDto>.Invalid("La moneda debe ser COP o USD.");
            if (dto.ReceivedAmount is { } ra && (ra <= 0 || ra > 100_000_000m))
                return ResponseContract<AdminManualPaymentDetailDto>.Invalid("El valor recibido no es válido.");
            var received = dto.ReceivedAmount is { } amount
                ? (long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero)
                : p.AmountInCents;

            var now = DateTime.UtcNow;
            var current = await CurrentAsync(p.UserId, ct);
            if (current != null && !string.IsNullOrEmpty(current.StripeSubscriptionId) && IsVigente(current, now))
                return ResponseContract<AdminManualPaymentDetailDto>.Conflict(
                    $"El usuario tiene una suscripción pagada con Stripe ({current.SubscriptionType?.Name}). Cancélala en Stripe antes de aprobar este pago.");

            // Reclama el pago: si otro administrador lo aprobó o rechazó al mismo tiempo, no se activa dos veces.
            var claimed = await context.ManualPayments
                .Where(x => x.ManualPaymentId == id && x.Status == "pending")
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "approving"), ct);
            if (claimed == 0) return ResponseContract<AdminManualPaymentDetailDto>.Conflict("Este pago ya fue revisado.");

            DateTime activatedUntil;
            try
            {
                var vigente = current != null && IsVigente(current, now);
                var (until, extend) = Projection(vigente ? current : null, plan.SubscriptionTypeId, p.Period, now);
                var label = $"{plan.Name} {PeriodLabel(p.Period)}";
                var note = $"Pago manual {Money(received, receivedCurrency)} ({p.Method}) validado en el back office ({adminId}).";

                Subscription subscription;
                if (extend)
                {
                    subscription = current!;
                    subscription.EndDate = until;
                    subscription.IsAnnual = p.Period == "annual";
                    subscription.Notes = AppendNote(subscription.Notes, $"{note} Se extiende hasta {until:dd/MM/yyyy}.");
                    subscription.UpdatedAt = now;
                }
                else
                {
                    if (current != null)
                    {
                        current.Status = "canceled";
                        current.CanceledAt = now;
                        current.EndDate = current.EndDate is { } e && e < now ? e : now;
                        current.Notes = AppendNote(current.Notes, $"Reemplazada por {label} tras validar un pago manual.");
                        current.UpdatedAt = now;
                    }
                    subscription = new Subscription
                    {
                        SubscriptionId = Guid.NewGuid(),
                        UserId = p.UserId,
                        SubscriptionTypeId = plan.SubscriptionTypeId,
                        Status = Active,
                        StartDate = now,
                        EndDate = until,
                        IsAnnual = p.Period == "annual",
                        PricePaidInCents = received > int.MaxValue ? int.MaxValue : (int)received,
                        Currency = receivedCurrency,
                        Notes = note,
                        CreatedAt = now,
                    };
                    context.Subscriptions.Add(subscription);
                }

                var payment = new Payment
                {
                    PaymentId = Guid.NewGuid(),
                    SubscriptionId = subscription.SubscriptionId,
                    UserId = p.UserId,
                    AmountInCents = received > int.MaxValue ? int.MaxValue : (int)received,
                    Currency = receivedCurrency,
                    Status = "succeeded",
                    PaymentMethod = p.Method,
                    Description = $"Pago manual · {label}",
                    PaymentDate = p.PaidAt,
                    ProcessedAt = now,
                    ReceiptNumber = p.Reference,
                    Metadata = JsonSerializer.Serialize(new { manualPaymentId = p.ManualPaymentId }),
                    CreatedAt = now,
                };
                context.Payments.Add(payment);

                p.Status = "approved";
                p.ReviewedAt = now;
                p.ReviewerId = adminId;
                p.AdminNote = Clean(dto.Note, 500);
                p.ReceivedAmountInCents = received;
                p.ReceivedCurrency = receivedCurrency;
                p.PaymentId = payment.PaymentId;
                p.SubscriptionId = subscription.SubscriptionId;
                p.ActivatedUntil = until;
                await context.SaveChangesAsync(ct);
                activatedUntil = until;
            }
            catch
            {
                // Nada se guardó: libera el pago para poder intentarlo de nuevo.
                context.ChangeTracker.Clear();
                await context.ManualPayments.Where(x => x.ManualPaymentId == id && x.Status == "approving")
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "pending"), CancellationToken.None);
                throw;
            }

            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == p.UserId, ct);
            await notifier.NotifyAsync(p.UserId, adminId, NotificationKinds.General,
                $"Validamos tu pago: ya tienes {plan.Name}",
                $"Tu plan {plan.Name} está activo hasta el {activatedUntil:dd/MM/yyyy}.",
                p.ManualPaymentId, ct, Target);
            await mail.ManualPaymentApprovedAsync(user?.Email, user?.FirstName, plan.Name, activatedUntil);
            return await AdminGetAsync(id, ct);
        }

        public async Task<ResponseContract<AdminManualPaymentDetailDto>> AdminRejectAsync(
            Guid id, Guid adminId, RejectManualPaymentDto dto, CancellationToken ct = default)
        {
            var reason = Clean(dto.Reason, 500);
            if (reason == null || reason.Length < 5)
                return ResponseContract<AdminManualPaymentDetailDto>.Invalid("Escribe el motivo del rechazo: lo verá el usuario.");
            var p = await context.ManualPayments.AsNoTracking().FirstOrDefaultAsync(x => x.ManualPaymentId == id, ct);
            if (p == null) return ResponseContract<AdminManualPaymentDetailDto>.NotFound("El pago no existe.");
            var changed = await context.ManualPayments
                .Where(x => x.ManualPaymentId == id && x.Status == "pending")
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, "rejected")
                    .SetProperty(x => x.ReviewedAt, DateTime.UtcNow)
                    .SetProperty(x => x.ReviewerId, adminId)
                    .SetProperty(x => x.RejectReason, reason)
                    .SetProperty(x => x.AdminNote, Clean(dto.Note, 500)), ct);
            if (changed == 0) return ResponseContract<AdminManualPaymentDetailDto>.Conflict("Este pago ya fue revisado.");

            var plan = await context.SubscriptionTypes.AsNoTracking().Where(t => t.SubscriptionTypeId == p.SubscriptionTypeId)
                .Select(t => t.Name).FirstOrDefaultAsync(ct) ?? "—";
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == p.UserId, ct);
            await notifier.NotifyAsync(p.UserId, adminId, NotificationKinds.General,
                "No pudimos validar tu pago",
                $"Motivo: {reason}. Puedes corregirlo y enviarlo de nuevo.",
                p.ManualPaymentId, ct, Target);
            await mail.ManualPaymentRejectedAsync(user?.Email, user?.FirstName, plan, reason);
            return await AdminGetAsync(id, ct);
        }

        // ── Medios de pago ───────────────────────────────────────────

        public async Task<ResponseContract<List<PaymentMethodDto>>> AdminMethodsAsync(CancellationToken ct = default) =>
            ResponseContract<List<PaymentMethodDto>>.Ok((await context.PaymentMethodSettings.AsNoTracking()
                .OrderBy(m => m.SortOrder).ToListAsync(ct)).Select(ToDto).ToList());

        public async Task<ResponseContract<PaymentMethodDto>> AdminUpdateMethodAsync(string key, UpdatePaymentMethodDto dto, CancellationToken ct = default)
        {
            var m = await context.PaymentMethodSettings.FirstOrDefaultAsync(x => x.Key == key, ct);
            if (m == null) return ResponseContract<PaymentMethodDto>.NotFound("El medio de pago no existe.");
            var name = Clean(dto.Name, 60);
            if (name != null) m.Name = name;
            m.Details = Clean(dto.Details, 1000);
            var link = Clean(dto.Link, 300);
            if (link != null && !(Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
                return ResponseContract<PaymentMethodDto>.Invalid("El enlace debe empezar por https://");
            m.Link = link;
            var currency = (dto.Currency ?? m.Currency).Trim().ToUpperInvariant();
            if (!Currencies.Contains(currency)) return ResponseContract<PaymentMethodDto>.Invalid("La moneda debe ser COP o USD.");
            m.Currency = currency;
            if (dto.Enabled && m.Details == null)
                return ResponseContract<PaymentMethodDto>.Invalid("Escribe los datos para pagar antes de activar este medio.");
            m.Enabled = dto.Enabled;
            if (dto.SortOrder is { } order) m.SortOrder = Math.Clamp(order, 0, 99);
            m.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<PaymentMethodDto>.Ok(ToDto(m), "Medio de pago guardado");
        }

        private static string AppendNote(string? existing, string note)
        {
            var text = string.IsNullOrWhiteSpace(existing) ? note : $"{existing}\n{note}";
            return text.Length > 2000 ? text[^2000..] : text;
        }
    }
}
