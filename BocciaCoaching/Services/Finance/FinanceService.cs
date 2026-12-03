using BocciaCoaching.Data;
using BocciaCoaching.Models.Configuration;
using BocciaCoaching.Models.DTO.Admin;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.BackOffice;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Services.Finance
{
    public interface IFinanceService
    {
        Task<ResponseContract<FinanceSummaryDto>> GetSummaryAsync(FinanceRangeQuery query, CancellationToken ct = default);
        Task<ResponseContract<PagedResult<FinancePaymentItemDto>>> SearchPaymentsAsync(FinancePaymentQuery query, CancellationToken ct = default);
        Task<ResponseContract<PagedResult<FinanceSubscriptionItemDto>>> SearchSubscriptionsAsync(FinanceSubscriptionQuery query, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Finanzas del back office: ingresos (pagos de Stripe registrados por el webhook),
    /// ingreso recurrente mensual (MRR), suscripciones por estado y por plan, cancelaciones y
    /// pagos fallidos. Todos los montos en centavos de <c>StripeSettings:Currency</c>.
    /// </summary>
    public sealed class FinanceService(ApplicationDbContext context, BackOfficeClock clock, IOptions<StripeSettings> stripe) : IFinanceService
    {
        private static readonly string[] RevenueStatuses = ["succeeded", "refunded"];
        private static readonly string[] LiveStatuses = ["active", "past_due"];

        private string Currency => (stripe.Value.Currency ?? "USD").ToUpperInvariant();

        private sealed class SubRow
        {
            public Guid SubscriptionId { get; set; }
            public Guid UserId { get; set; }
            public Guid PlanId { get; set; }
            public string Status { get; set; } = "";
            public bool IsTrial { get; set; }
            public bool IsAnnual { get; set; }
            public string? StripeSubscriptionId { get; set; }
            public DateTime StartDate { get; set; }
            public DateTime? CanceledAt { get; set; }
            public int PlanPrice { get; set; }
            public int? PlanAnnualPrice { get; set; }
        }

        private static long MonthlyValue(bool annual, int price, int? annualPrice) =>
            annual ? (long)Math.Round((annualPrice ?? price * 12) / 12.0) : price;

        private static bool IsStripe(SubRow s) => !string.IsNullOrEmpty(s.StripeSubscriptionId);

        public async Task<ResponseContract<FinanceSummaryDto>> GetSummaryAsync(FinanceRangeQuery query, CancellationToken ct = default)
        {
            var today = clock.LocalToday;
            var from = (query.From ?? new DateTime(today.Year, today.Month, 1)).Date;
            var to = (query.To ?? today).Date;
            if (from > to)
                return ResponseContract<FinanceSummaryDto>.Invalid("La fecha inicial no puede ser posterior a la final.");
            var toExclusive = to.AddDays(1);
            var length = toExclusive - from;
            var prevFrom = from - length;

            var currency = Currency;
            var firstMonth = new DateTime(today.Year, today.Month, 1).AddMonths(-11);
            var loadFrom = new[] { prevFrom, firstMonth }.Min();

            var payments = await (
                from p in context.Payments.AsNoTracking()
                join s in context.Subscriptions.AsNoTracking() on p.SubscriptionId equals s.SubscriptionId
                where p.PaymentDate >= loadFrom
                select new { p.Status, p.AmountInCents, p.RefundedAmountInCents, p.Currency, p.PaymentDate, PlanId = s.SubscriptionTypeId })
                .ToListAsync(ct);

            var others = payments.Count(p => !string.Equals(p.Currency, currency, StringComparison.OrdinalIgnoreCase));
            payments = payments.Where(p => string.Equals(p.Currency, currency, StringComparison.OrdinalIgnoreCase)).ToList();

            var subs = await (
                from s in context.Subscriptions.AsNoTracking()
                join t in context.SubscriptionTypes.AsNoTracking() on s.SubscriptionTypeId equals t.SubscriptionTypeId
                select new SubRow
                {
                    SubscriptionId = s.SubscriptionId, UserId = s.UserId, PlanId = t.SubscriptionTypeId,
                    Status = s.Status, IsTrial = s.IsTrial, IsAnnual = s.IsAnnual,
                    StripeSubscriptionId = s.StripeSubscriptionId, StartDate = s.StartDate, CanceledAt = s.CanceledAt,
                    PlanPrice = t.PriceInCents, PlanAnnualPrice = t.AnnualPriceInCents
                }).ToListAsync(ct);

            var plans = await context.SubscriptionTypes.AsNoTracking().OrderBy(p => p.PriceInCents).ToListAsync(ct);

            var inRange = payments.Where(p => p.PaymentDate >= from && p.PaymentDate < toExclusive).ToList();
            var prev = payments.Where(p => p.PaymentDate >= prevFrom && p.PaymentDate < from).ToList();

            static long GrossOf<T>(IEnumerable<T> list, Func<T, string> status, Func<T, int> amount) =>
                list.Where(x => RevenueStatuses.Contains(status(x))).Sum(x => (long)amount(x));

            var dto = new FinanceSummaryDto
            {
                Currency = currency,
                From = from,
                To = to,
                GeneratedAt = clock.UtcNow,
                OtherCurrencyPayments = others,
                GrossRevenue = GrossOf(inRange, p => p.Status, p => p.AmountInCents),
                Refunds = inRange.Sum(p => (long)(p.RefundedAmountInCents ?? 0)),
                SuccessfulPayments = inRange.Count(p => RevenueStatuses.Contains(p.Status)),
                FailedPayments = inRange.Count(p => p.Status == "failed"),
                FailedAmount = inRange.Where(p => p.Status == "failed").Sum(p => (long)p.AmountInCents),
                PaymentsByStatus = inRange.GroupBy(p => p.Status).ToDictionary(g => g.Key, g => g.Count())
            };
            dto.NetRevenue = dto.GrossRevenue - dto.Refunds;
            dto.PreviousNetRevenue = GrossOf(prev, p => p.Status, p => p.AmountInCents) - prev.Sum(p => (long)(p.RefundedAmountInCents ?? 0));
            dto.NetRevenueGrowth = dto.PreviousNetRevenue > 0
                ? Math.Round((dto.NetRevenue - dto.PreviousNetRevenue) * 100.0 / dto.PreviousNetRevenue, 1)
                : null;

            // ── Recurrente ─────────────────────────────────────────────
            var live = subs.Where(s => LiveStatuses.Contains(s.Status)).ToList();
            var paying = live.Where(s => IsStripe(s) && s.PlanPrice > 0 && !s.IsTrial).ToList();
            dto.PayingSubscriptions = paying.Count;
            dto.Mrr = paying.Sum(s => MonthlyValue(s.IsAnnual, s.PlanPrice, s.PlanAnnualPrice));
            dto.Arr = dto.Mrr * 12;
            dto.Arpu = paying.Count == 0 ? 0 : dto.Mrr / paying.Count;

            var manual = live.Where(s => !IsStripe(s) && s.PlanPrice > 0).ToList();
            dto.ManualPaidSubscriptions = manual.Count;
            dto.ManualPotentialMrr = manual.Sum(s => MonthlyValue(s.IsAnnual, s.PlanPrice, s.PlanAnnualPrice));

            dto.FreeSubscriptions = live.Count(s => s.PlanPrice <= 0);
            dto.TrialSubscriptions = live.Count(s => s.IsTrial);
            dto.PastDueSubscriptions = subs.Count(s => s.Status == "past_due");
            dto.SubscriptionsByStatus = subs.GroupBy(s => s.Status).ToDictionary(g => g.Key, g => g.Count());

            var stripeSubs = subs.Where(s => IsStripe(s) && s.PlanPrice > 0).ToList();
            dto.NewPaidSubscriptions = stripeSubs.Count(s => s.StartDate >= from && s.StartDate < toExclusive);
            dto.CanceledPaidSubscriptions = stripeSubs.Count(s => s.CanceledAt >= from && s.CanceledAt < toExclusive);
            var activeAtStart = stripeSubs.Count(s => s.StartDate < from && (s.CanceledAt == null || s.CanceledAt >= from));
            dto.ChurnRate = activeAtStart == 0 ? 0 : Math.Round(dto.CanceledPaidSubscriptions * 100.0 / activeAtStart, 1);

            // ── Por mes (12 meses) ─────────────────────────────────────
            for (var m = firstMonth; m <= today; m = m.AddMonths(1))
            {
                var next = m.AddMonths(1);
                var mp = payments.Where(p => p.PaymentDate >= m && p.PaymentDate < next).ToList();
                var gross = GrossOf(mp, p => p.Status, p => p.AmountInCents);
                var refunds = mp.Sum(p => (long)(p.RefundedAmountInCents ?? 0));
                dto.Monthly.Add(new MonthlyRevenueDto
                {
                    Month = m.ToString("yyyy-MM"),
                    Gross = gross,
                    Refunds = refunds,
                    Net = gross - refunds,
                    Payments = mp.Count(p => RevenueStatuses.Contains(p.Status)),
                    NewSubscriptions = stripeSubs.Count(s => s.StartDate >= m && s.StartDate < next),
                    Cancellations = stripeSubs.Count(s => s.CanceledAt >= m && s.CanceledAt < next)
                });
            }

            // ── Por plan ───────────────────────────────────────────────
            foreach (var plan in plans)
            {
                var planLive = live.Where(s => s.PlanId == plan.SubscriptionTypeId).ToList();
                var planPaying = planLive.Where(s => IsStripe(s) && !s.IsTrial && s.PlanPrice > 0).ToList();
                var revenue = inRange.Where(p => p.PlanId == plan.SubscriptionTypeId && RevenueStatuses.Contains(p.Status))
                    .Sum(p => (long)p.AmountInCents - (p.RefundedAmountInCents ?? 0));
                if (!plan.IsActive && planLive.Count == 0 && revenue == 0) continue;

                dto.ByPlan.Add(new PlanRevenueDto
                {
                    PlanId = plan.SubscriptionTypeId,
                    PlanName = plan.Name,
                    PriceMonthly = plan.PriceInCents,
                    PriceAnnual = plan.AnnualPriceInCents,
                    SyncedWithStripe = plan.PriceInCents <= 0 || !string.IsNullOrEmpty(plan.StripeMonthlyPriceId),
                    ActiveSubscriptions = planLive.Count,
                    PayingSubscriptions = planPaying.Count,
                    Mrr = planPaying.Sum(s => MonthlyValue(s.IsAnnual, s.PlanPrice, s.PlanAnnualPrice)),
                    RevenueInPeriod = revenue
                });
            }

            return ResponseContract<FinanceSummaryDto>.Ok(dto);
        }

        // ════════════════════════════════════════════════════════════════

        public async Task<ResponseContract<PagedResult<FinancePaymentItemDto>>> SearchPaymentsAsync(FinancePaymentQuery query, CancellationToken ct = default)
        {
            var rows =
                from p in context.Payments.AsNoTracking()
                join s in context.Subscriptions.AsNoTracking() on p.SubscriptionId equals s.SubscriptionId
                join t in context.SubscriptionTypes.AsNoTracking() on s.SubscriptionTypeId equals t.SubscriptionTypeId
                join u in context.Users.AsNoTracking() on p.UserId equals u.UserId
                select new { p, s, t, u };

            if (!string.IsNullOrWhiteSpace(query.Status))
            {
                var status = query.Status.Trim().ToLowerInvariant();
                rows = rows.Where(r => r.p.Status == status);
            }
            if (query.PlanId is { } planId) rows = rows.Where(r => r.t.SubscriptionTypeId == planId);
            if (query.From is { } from) rows = rows.Where(r => r.p.PaymentDate >= from.Date);
            if (query.To is { } to)
            {
                var end = to.Date.AddDays(1);
                rows = rows.Where(r => r.p.PaymentDate < end);
            }
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                rows = rows.Where(r =>
                    (r.u.FirstName != null && r.u.FirstName.Contains(term)) ||
                    (r.u.LastName != null && r.u.LastName.Contains(term)) ||
                    (r.u.Email != null && r.u.Email.Contains(term)) ||
                    (r.p.ReceiptNumber != null && r.p.ReceiptNumber.Contains(term)) ||
                    (r.p.StripeInvoiceId != null && r.p.StripeInvoiceId.Contains(term)));
            }

            var total = await rows.CountAsync(ct);
            var items = await rows
                .OrderByDescending(r => r.p.PaymentDate)
                .Skip(query.Skip).Take(query.PageSize)
                .Select(r => new FinancePaymentItemDto
                {
                    PaymentId = r.p.PaymentId,
                    PaymentDate = r.p.PaymentDate,
                    UserId = r.u.UserId,
                    UserName = ((r.u.FirstName ?? "") + " " + (r.u.LastName ?? "")).Trim(),
                    UserEmail = r.u.Email,
                    PlanName = r.t.Name,
                    Annual = r.s.IsAnnual,
                    Amount = r.p.AmountInCents,
                    Refunded = r.p.RefundedAmountInCents,
                    Currency = r.p.Currency,
                    Status = r.p.Status,
                    Description = r.p.Description,
                    ReceiptNumber = r.p.ReceiptNumber,
                    StripeInvoiceId = r.p.StripeInvoiceId,
                    StripePaymentIntentId = r.p.StripePaymentIntentId,
                    FailureReason = r.p.FailureReason
                })
                .ToListAsync(ct);

            return ResponseContract<PagedResult<FinancePaymentItemDto>>.Ok(new PagedResult<FinancePaymentItemDto>
            {
                Items = items, Page = query.Page, PageSize = query.PageSize, TotalItems = total
            });
        }

        public async Task<ResponseContract<PagedResult<FinanceSubscriptionItemDto>>> SearchSubscriptionsAsync(FinanceSubscriptionQuery query, CancellationToken ct = default)
        {
            var rows =
                from s in context.Subscriptions.AsNoTracking()
                join t in context.SubscriptionTypes.AsNoTracking() on s.SubscriptionTypeId equals t.SubscriptionTypeId
                join u in context.Users.AsNoTracking() on s.UserId equals u.UserId
                select new { s, t, u };

            if (!string.IsNullOrWhiteSpace(query.Status))
            {
                var status = query.Status.Trim().ToLowerInvariant();
                rows = status == "trial"
                    ? rows.Where(r => r.s.IsTrial && (r.s.Status == "active" || r.s.Status == "trialing"))
                    : rows.Where(r => r.s.Status == status);
            }
            if (query.PlanId is { } planId) rows = rows.Where(r => r.t.SubscriptionTypeId == planId);
            if (query.PaidOnly == true) rows = rows.Where(r => r.t.PriceInCents > 0);
            if (query.Source == "stripe") rows = rows.Where(r => r.s.StripeSubscriptionId != null);
            if (query.Source == "manual") rows = rows.Where(r => r.s.StripeSubscriptionId == null);
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                rows = rows.Where(r =>
                    (r.u.FirstName != null && r.u.FirstName.Contains(term)) ||
                    (r.u.LastName != null && r.u.LastName.Contains(term)) ||
                    (r.u.Email != null && r.u.Email.Contains(term)) ||
                    (r.s.StripeSubscriptionId != null && r.s.StripeSubscriptionId.Contains(term)));
            }

            var total = await rows.CountAsync(ct);
            var page = await rows
                .OrderByDescending(r => r.s.StartDate)
                .Skip(query.Skip).Take(query.PageSize)
                .Select(r => new
                {
                    r.s.SubscriptionId, r.u.UserId,
                    UserName = ((r.u.FirstName ?? "") + " " + (r.u.LastName ?? "")).Trim(),
                    r.u.Email, PlanName = r.t.Name, r.t.PriceInCents, r.t.AnnualPriceInCents,
                    r.s.IsAnnual, r.s.Status, r.s.IsTrial, r.s.StripeSubscriptionId,
                    r.s.StartDate, r.s.NextRenewalDate, r.s.EndDate, r.s.CanceledAt,
                    TotalPaid = context.Payments
                        .Where(p => p.SubscriptionId == r.s.SubscriptionId && (p.Status == "succeeded" || p.Status == "refunded"))
                        .Sum(p => (long?)p.AmountInCents - (p.RefundedAmountInCents ?? 0)) ?? 0
                })
                .ToListAsync(ct);

            var items = page.Select(r => new FinanceSubscriptionItemDto
            {
                SubscriptionId = r.SubscriptionId,
                UserId = r.UserId,
                UserName = r.UserName,
                UserEmail = r.Email,
                PlanName = r.PlanName,
                PlanPriceMonthly = r.PriceInCents,
                Annual = r.IsAnnual,
                Status = r.Status,
                IsTrial = r.IsTrial,
                Source = string.IsNullOrEmpty(r.StripeSubscriptionId) ? "manual" : "stripe",
                MonthlyValue = r.PriceInCents <= 0 ? 0 : MonthlyValue(r.IsAnnual, r.PriceInCents, r.AnnualPriceInCents),
                StartDate = r.StartDate,
                NextRenewalDate = r.NextRenewalDate,
                EndDate = r.EndDate,
                CanceledAt = r.CanceledAt,
                TotalPaid = r.TotalPaid,
                StripeSubscriptionId = r.StripeSubscriptionId
            }).ToList();

            return ResponseContract<PagedResult<FinanceSubscriptionItemDto>>.Ok(new PagedResult<FinanceSubscriptionItemDto>
            {
                Items = items, Page = query.Page, PageSize = query.PageSize, TotalItems = total
            });
        }
    }
}
