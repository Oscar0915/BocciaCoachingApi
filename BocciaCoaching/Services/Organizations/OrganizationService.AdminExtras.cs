using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Organizations
{
    /// <summary>ES: Pago o renovación del paquete de una entidad, registrado en el back office.</summary>
    public sealed class OrgPaymentDto
    {
        public Guid OrganizationPaymentId { get; set; }
        public long AmountInCents { get; set; }
        public string Currency { get; set; } = "COP";
        public string? Method { get; set; }
        public string? Reference { get; set; }
        public string? Notes { get; set; }
        public DateTime PaidAt { get; set; }
        public DateTime? PreviousEndsAt { get; set; }
        public DateTime? NewEndsAt { get; set; }
        public string RecordedByName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public sealed class SaveOrgPaymentDto
    {
        public long AmountInCents { get; set; }
        public string Currency { get; set; } = "COP";
        public string? Method { get; set; }
        public string? Reference { get; set; }
        public string? Notes { get; set; }
        /// <summary>ES: Fecha del pago; sin ella se usa hoy.</summary>
        public DateTime? PaidAt { get; set; }
        /// <summary>ES: Meses que se suman a la vigencia (desde el vencimiento actual o desde hoy si ya venció).</summary>
        public int? ExtendMonths { get; set; }
        /// <summary>ES: O la nueva fecha de vencimiento exacta (gana sobre ExtendMonths).</summary>
        public DateTime? NewEndsAt { get; set; }
    }

    public sealed partial class OrganizationService
    {
        /// <summary>ES: Miembros de la entidad, para el back office (sin ser su administrador).</summary>
        public async Task<ResponseContract<List<OrgMemberDto>>> AdminMembersAsync(Guid orgId, CancellationToken ct = default)
        {
            if (!await context.Organizations.AsNoTracking().AnyAsync(o => o.OrganizationId == orgId, ct))
                return ResponseContract<List<OrgMemberDto>>.NotFound("La entidad no existe.");
            return await MembersCoreAsync(orgId, ct);
        }

        /// <summary>ES: Equipos de la entidad, para el back office.</summary>
        public async Task<ResponseContract<List<OrgTeamDto>>> AdminTeamsAsync(Guid orgId, CancellationToken ct = default)
        {
            if (!await context.Organizations.AsNoTracking().AnyAsync(o => o.OrganizationId == orgId, ct))
                return ResponseContract<List<OrgTeamDto>>.NotFound("La entidad no existe.");
            return await TeamsCoreAsync(orgId, ct);
        }

        public async Task<ResponseContract<List<OrgPaymentDto>>> AdminPaymentsAsync(Guid orgId, CancellationToken ct = default)
        {
            if (!await context.Organizations.AsNoTracking().AnyAsync(o => o.OrganizationId == orgId, ct))
                return ResponseContract<List<OrgPaymentDto>>.NotFound("La entidad no existe.");
            var rows = await context.OrganizationPayments.AsNoTracking()
                .Where(p => p.OrganizationId == orgId)
                .OrderByDescending(p => p.PaidAt)
                .ToListAsync(ct);
            var byIds = rows.Select(r => r.RecordedById).Distinct().ToList();
            var names = await context.Users.AsNoTracking().Where(u => byIds.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = (u.FirstName + " " + u.LastName).Trim() })
                .ToDictionaryAsync(u => u.UserId, u => u.Name, ct);
            return ResponseContract<List<OrgPaymentDto>>.Ok(rows.Select(p => new OrgPaymentDto
            {
                OrganizationPaymentId = p.OrganizationPaymentId,
                AmountInCents = p.AmountInCents,
                Currency = p.Currency,
                Method = p.Method,
                Reference = p.Reference,
                Notes = p.Notes,
                PaidAt = Utc(p.PaidAt),
                PreviousEndsAt = Utc(p.PreviousEndsAt),
                NewEndsAt = Utc(p.NewEndsAt),
                RecordedByName = names.TryGetValue(p.RecordedById, out var n) && n.Length > 0 ? n : "—",
                CreatedAt = Utc(p.CreatedAt),
            }).ToList());
        }

        /// <summary>
        /// ES: Registra un pago del paquete y, si se pidió, extiende la vigencia (desde el vencimiento
        /// actual, o desde hoy si ya venció). Avisa a los administradores de la entidad.
        /// </summary>
        public async Task<ResponseContract<OrganizationDetailDto>> AdminAddPaymentAsync(Guid actorId, Guid orgId, SaveOrgPaymentDto dto, CancellationToken ct = default)
        {
            var org = await context.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == orgId, ct);
            if (org == null) return ResponseContract<OrganizationDetailDto>.NotFound("La entidad no existe.");
            if (dto.AmountInCents < 0) return ResponseContract<OrganizationDetailDto>.Invalid("El valor no puede ser negativo.");
            var currency = (dto.Currency ?? "COP").Trim().ToUpperInvariant();
            if (currency.Length is < 3 or > 8) return ResponseContract<OrganizationDetailDto>.Invalid("Moneda no válida.");
            if (dto.ExtendMonths is < 0 or > 60) return ResponseContract<OrganizationDetailDto>.Invalid("Los meses deben estar entre 1 y 60.");

            var now = DateTime.UtcNow;
            var previous = org.EndsAt;
            DateTime? newEnds = null;
            if (dto.NewEndsAt is { } exact) newEnds = exact.ToUniversalTime();
            else if (dto.ExtendMonths is { } months and > 0)
            {
                var from = previous is { } p && p > now ? p : now;
                newEnds = from.AddMonths(months);
            }
            if (newEnds is { } ne && ne <= now)
                return ResponseContract<OrganizationDetailDto>.Invalid("La nueva vigencia quedaría en el pasado.");

            context.OrganizationPayments.Add(new OrganizationPayment
            {
                OrganizationId = orgId,
                AmountInCents = dto.AmountInCents,
                Currency = currency,
                Method = Clean(dto.Method, 60),
                Reference = Clean(dto.Reference, 120),
                Notes = Clean(dto.Notes, 500),
                PaidAt = (dto.PaidAt ?? now).ToUniversalTime(),
                PreviousEndsAt = newEnds == null ? null : previous,
                NewEndsAt = newEnds,
                RecordedById = actorId,
                CreatedAt = now,
            });
            if (newEnds is { } ends) org.EndsAt = ends;
            await context.SaveChangesAsync(ct);

            if (newEnds is { } until)
            {
                var admins = await context.OrganizationMembers.AsNoTracking()
                    .Where(m => m.OrganizationId == orgId && m.Role == "admin" && m.Status == "active" && m.UserId != null)
                    .Select(m => m.UserId!.Value).ToListAsync(ct);
                foreach (var a in admins)
                    await notifier.NotifyAsync(a, actorId, Notifications.NotificationKinds.General,
                        $"El paquete de {org.Name} fue renovado",
                        $"Queda vigente hasta el {until:dd/MM/yyyy}.", orgId, ct, TargetHome);
            }
            return await AdminGetAsync(orgId, ct);
        }
    }
}
