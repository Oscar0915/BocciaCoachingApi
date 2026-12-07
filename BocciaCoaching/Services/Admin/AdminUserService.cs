using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Admin;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Admin;
using BocciaCoaching.Repositories.Auth;
using BocciaCoaching.Services.Auth;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Utils;

namespace BocciaCoaching.Services.Admin
{
    public interface IAdminUserService
    {
        Task<ResponseContract<PagedResult<AdminUserListItemDto>>> SearchAsync(AdminUserQuery query, CancellationToken cancellationToken = default);
        Task<ResponseContract<AdminUserDetailDto>> GetAsync(Guid userId, CancellationToken cancellationToken = default);
        Task<ResponseContract<AdminCreatedUserDto>> CreateAsync(Guid actorId, AdminCreateUserDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<AdminUserDetailDto>> UpdateAsync(Guid actorId, Guid userId, AdminUpdateUserDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<AdminUserDetailDto>> SetStatusAsync(Guid actorId, Guid userId, AdminSetStatusDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<AdminUserDetailDto>> SetRolesAsync(Guid actorId, Guid userId, AdminSetRolesDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<bool>> SendPasswordResetCodeAsync(Guid actorId, Guid userId, CancellationToken cancellationToken = default);
        Task<ResponseContract<AdminTemporaryPasswordDto>> SetTemporaryPasswordAsync(Guid actorId, Guid userId, CancellationToken cancellationToken = default);
        Task<ResponseContract<bool>> RevokeSessionsAsync(Guid actorId, Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// ES: Gestión de usuarios del back office (solo Admin). Reglas de seguridad:
    /// - Nadie puede bloquearse ni quitarse el rol Admin a sí mismo.
    /// - Siempre debe quedar al menos un Admin activo.
    /// - Las contraseñas temporales se devuelven una sola vez y obligan a cambiarla al iniciar sesión.
    /// - Bloquear o restablecer la contraseña cierra todas las sesiones del usuario.
    /// </summary>
    public sealed class AdminUserService(
        IAdminUserRepository repository,
        IAuthRepository authRepository,
        IAuthService authService,
        BackOfficeNotifier notifier,
        ILogger<AdminUserService> logger) : IAdminUserService
    {
        private const string NotFoundMessage = "El usuario no existe.";

        public async Task<ResponseContract<PagedResult<AdminUserListItemDto>>> SearchAsync(AdminUserQuery query, CancellationToken cancellationToken = default)
        {
            if (!string.IsNullOrWhiteSpace(query.Role) && AuthRoles.ToRoleId(query.Role) is null)
                return ResponseContract<PagedResult<AdminUserListItemDto>>.Invalid(InvalidRolesMessage);

            return ResponseContract<PagedResult<AdminUserListItemDto>>.Ok(await repository.SearchAsync(query, cancellationToken));
        }

        public async Task<ResponseContract<AdminUserDetailDto>> GetAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var user = await repository.GetDetailAsync(userId, cancellationToken);
            return user is null
                ? ResponseContract<AdminUserDetailDto>.NotFound(NotFoundMessage)
                : ResponseContract<AdminUserDetailDto>.Ok(user);
        }

        public async Task<ResponseContract<AdminCreatedUserDto>> CreateAsync(Guid actorId, AdminCreateUserDto dto, CancellationToken cancellationToken = default)
        {
            if (!TryParseRoles(dto.Roles, out var roleIds))
                return ResponseContract<AdminCreatedUserDto>.Invalid(InvalidRolesMessage);

            if (await repository.EmailInUseAsync(dto.Email, null, cancellationToken))
                return ResponseContract<AdminCreatedUserDto>.Conflict("Ya existe un usuario con ese email.");

            var (place, geoError) = BocciaCoaching.Services.Geo.GeoCatalog.Current!.Normalize(
                dto.CountryCode, dto.SubdivisionCode, dto.MunicipalityCode, dto.City, dto.Country);
            if (geoError != null) return ResponseContract<AdminCreatedUserDto>.Invalid(geoError);

            var temporaryPassword = PasswordPolicy.GenerateTemporary();
            var user = new User
            {
                UserId = Guid.NewGuid(),
                FirstName = dto.FirstName.Trim(),
                LastName = dto.LastName?.Trim(),
                Email = dto.Email.Trim(),
                Dni = dto.Dni?.Trim(),
                Country = place.CountryName ?? dto.Country?.Trim(),
                CountryCode = place.CountryCode,
                SubdivisionCode = place.SubdivisionCode,
                MunicipalityCode = place.MunicipalityCode,
                City = place.City,
                Password = BCrypt.Net.BCrypt.HashPassword(temporaryPassword),
                MustChangePassword = true,
                Status = true,
                CreatedAt = DateTime.UtcNow
            };

            await repository.AddAsync(user, roleIds, cancellationToken);
            logger.LogInformation("Admin {ActorId} creó el usuario {UserId} con roles {Roles}", actorId, user.UserId, string.Join(",", dto.Roles));

            var detail = await repository.GetDetailAsync(user.UserId, cancellationToken);
            return ResponseContract<AdminCreatedUserDto>.Created(
                new AdminCreatedUserDto { User = detail!, TemporaryPassword = temporaryPassword },
                "Usuario creado. Entrega la contraseña temporal al usuario: no se volverá a mostrar.");
        }

        public async Task<ResponseContract<AdminUserDetailDto>> UpdateAsync(Guid actorId, Guid userId, AdminUpdateUserDto dto, CancellationToken cancellationToken = default)
        {
            var user = await repository.GetTrackedAsync(userId, cancellationToken);
            if (user is null)
                return ResponseContract<AdminUserDetailDto>.NotFound(NotFoundMessage);

            if (await repository.EmailInUseAsync(dto.Email, userId, cancellationToken))
                return ResponseContract<AdminUserDetailDto>.Conflict("Ya existe otro usuario con ese email.");

            user.FirstName = dto.FirstName.Trim();
            user.LastName = dto.LastName?.Trim();
            user.Email = dto.Email.Trim();
            user.Dni = dto.Dni?.Trim();
            var (place, geoError) = BocciaCoaching.Services.Geo.GeoCatalog.Current!.Normalize(
                dto.CountryCode, dto.SubdivisionCode, dto.MunicipalityCode, dto.City, dto.Country);
            if (geoError != null) return ResponseContract<AdminUserDetailDto>.Invalid(geoError);

            user.Address = dto.Address?.Trim();
            user.Country = place.CountryName ?? dto.Country?.Trim();
            user.CountryCode = place.CountryCode;
            user.SubdivisionCode = place.SubdivisionCode;
            user.MunicipalityCode = place.MunicipalityCode;
            user.City = place.City;
            user.Category = dto.Category?.Trim();
            user.UpdatedAt = DateTime.UtcNow;
            await repository.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Admin {ActorId} actualizó el usuario {UserId}", actorId, userId);
            return ResponseContract<AdminUserDetailDto>.Ok((await repository.GetDetailAsync(userId, cancellationToken))!, "Usuario actualizado");
        }

        public async Task<ResponseContract<AdminUserDetailDto>> SetStatusAsync(Guid actorId, Guid userId, AdminSetStatusDto dto, CancellationToken cancellationToken = default)
        {
            var user = await repository.GetTrackedAsync(userId, cancellationToken);
            if (user is null)
                return ResponseContract<AdminUserDetailDto>.NotFound(NotFoundMessage);

            if (!dto.Active)
            {
                if (userId == actorId)
                    return ResponseContract<AdminUserDetailDto>.Invalid("No puedes desactivar tu propia cuenta.");

                var roles = await repository.GetRoleIdsAsync(userId, cancellationToken);
                if (roles.Contains(RoleIds.Admin) && await repository.CountActiveAdminsAsync(userId, cancellationToken) == 0)
                    return ResponseContract<AdminUserDetailDto>.Conflict("No puedes desactivar al último administrador activo.");

                user.DisabledAt ??= DateTime.UtcNow;
                user.DisabledReason = dto.Reason?.Trim();
            }
            else
            {
                user.DisabledAt = null;
                user.DisabledReason = null;
            }

            user.UpdatedAt = DateTime.UtcNow;
            await repository.SaveChangesAsync(cancellationToken);

            if (!dto.Active)
            {
                await authRepository.RevokeAllForUserAsync(userId, "account-disabled", cancellationToken);
                await notifier.AccountDisabledAsync(user.Email, user.FirstName);
            }

            logger.LogInformation("Admin {ActorId} {Action} la cuenta {UserId}", actorId, dto.Active ? "reactivó" : "desactivó", userId);
            return ResponseContract<AdminUserDetailDto>.Ok((await repository.GetDetailAsync(userId, cancellationToken))!,
                dto.Active ? "Cuenta reactivada" : "Cuenta desactivada y sesiones cerradas");
        }

        public async Task<ResponseContract<AdminUserDetailDto>> SetRolesAsync(Guid actorId, Guid userId, AdminSetRolesDto dto, CancellationToken cancellationToken = default)
        {
            if (!TryParseRoles(dto.Roles, out var roleIds))
                return ResponseContract<AdminUserDetailDto>.Invalid(InvalidRolesMessage);

            var user = await repository.GetTrackedAsync(userId, cancellationToken);
            if (user is null)
                return ResponseContract<AdminUserDetailDto>.NotFound(NotFoundMessage);

            var current = await repository.GetRoleIdsAsync(userId, cancellationToken);
            var removesAdmin = current.Contains(RoleIds.Admin) && !roleIds.Contains(RoleIds.Admin);

            if (removesAdmin && userId == actorId)
                return ResponseContract<AdminUserDetailDto>.Invalid("No puedes quitarte el rol de administrador a ti mismo.");

            if (removesAdmin && user.DisabledAt == null && await repository.CountActiveAdminsAsync(userId, cancellationToken) == 0)
                return ResponseContract<AdminUserDetailDto>.Conflict("Debe quedar al menos un administrador activo.");

            await repository.SetRolesAsync(userId, roleIds, cancellationToken);
            logger.LogInformation("Admin {ActorId} cambió los roles de {UserId} a {Roles}", actorId, userId, string.Join(",", dto.Roles));

            return ResponseContract<AdminUserDetailDto>.Ok((await repository.GetDetailAsync(userId, cancellationToken))!,
                "Roles actualizados. Se aplican al renovar la sesión del usuario (máximo 15 minutos).");
        }

        public async Task<ResponseContract<bool>> SendPasswordResetCodeAsync(Guid actorId, Guid userId, CancellationToken cancellationToken = default)
        {
            var user = await repository.GetTrackedAsync(userId, cancellationToken);
            if (user is null)
                return ResponseContract<bool>.NotFound(NotFoundMessage);
            if (string.IsNullOrWhiteSpace(user.Email))
                return ResponseContract<bool>.Invalid("El usuario no tiene email registrado.");

            await authService.SendVerificationCodeAsync(user.Email);
            logger.LogInformation("Admin {ActorId} envió código de restablecimiento a {UserId}", actorId, userId);
            return ResponseContract<bool>.Ok(true, "Se envió al usuario un código para que restablezca su contraseña desde la app.");
        }

        public async Task<ResponseContract<AdminTemporaryPasswordDto>> SetTemporaryPasswordAsync(Guid actorId, Guid userId, CancellationToken cancellationToken = default)
        {
            var user = await repository.GetTrackedAsync(userId, cancellationToken);
            if (user is null)
                return ResponseContract<AdminTemporaryPasswordDto>.NotFound(NotFoundMessage);

            var temporaryPassword = PasswordPolicy.GenerateTemporary();
            user.Password = BCrypt.Net.BCrypt.HashPassword(temporaryPassword);
            user.MustChangePassword = true;
            user.UpdatedAt = DateTime.UtcNow;
            await repository.SaveChangesAsync(cancellationToken);

            await authRepository.RevokeAllForUserAsync(userId, "admin-password-reset", cancellationToken);
            await notifier.PasswordResetByAdminAsync(user.Email, user.FirstName);
            logger.LogInformation("Admin {ActorId} asignó contraseña temporal a {UserId}", actorId, userId);

            return ResponseContract<AdminTemporaryPasswordDto>.Ok(
                new AdminTemporaryPasswordDto { UserId = userId, TemporaryPassword = temporaryPassword },
                "Contraseña temporal generada. Entrégala al usuario: no se volverá a mostrar.");
        }

        public async Task<ResponseContract<bool>> RevokeSessionsAsync(Guid actorId, Guid userId, CancellationToken cancellationToken = default)
        {
            if (await repository.GetTrackedAsync(userId, cancellationToken) is null)
                return ResponseContract<bool>.NotFound(NotFoundMessage);

            await authRepository.RevokeAllForUserAsync(userId, "admin-revoked", cancellationToken);
            logger.LogInformation("Admin {ActorId} cerró las sesiones de {UserId}", actorId, userId);
            return ResponseContract<bool>.Ok(true, "Sesiones cerradas. El usuario deberá iniciar sesión de nuevo (máximo 15 minutos).");
        }

        // ---------------- helpers ----------------

        private static readonly string InvalidRolesMessage = $"Roles válidos: {string.Join(", ", AuthRoles.All)}.";

        private static bool TryParseRoles(IEnumerable<string>? names, out List<Guid> roleIds)
        {
            roleIds = new List<Guid>();
            foreach (var name in names ?? Enumerable.Empty<string>())
            {
                if (AuthRoles.ToRoleId(name) is not { } id)
                    return false;
                if (!roleIds.Contains(id))
                    roleIds.Add(id);
            }
            return roleIds.Count > 0;
        }
    }
}
