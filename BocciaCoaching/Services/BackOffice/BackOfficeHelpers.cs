using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Services.BackOffice
{
    /// <summary>ES: Reloj del back office: "ahora" en UTC y "hoy" en la zona horaria configurada (Colombia).</summary>
    public sealed class BackOfficeClock(TimeProvider timeProvider, IOptions<BackOfficeOptions> options)
    {
        private readonly TimeZoneInfo _zone = options.Value.ResolveTimeZone();

        public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

        public DateTime LocalToday => TimeZoneInfo.ConvertTimeFromUtc(UtcNow, _zone).Date;
    }

    /// <summary>ES: Consultas comunes sobre el personal del back office (Admin y Support).</summary>
    public static class StaffQueries
    {
        /// <summary>true si el usuario existe, no está bloqueado y tiene rol Admin o Support.</summary>
        public static Task<bool> IsActiveStaffAsync(this ApplicationDbContext context, Guid userId, CancellationToken cancellationToken)
            => context.UserRoles.AnyAsync(ur => ur.UserId == userId
                                                && (ur.RolId == RoleIds.Admin || ur.RolId == RoleIds.Support)
                                                && ur.User!.DisabledAt == null, cancellationToken);

        public static string? FullName(User? user)
            => user is null ? null : $"{user.FirstName} {user.LastName}".Trim();
    }
}
