using BocciaCoaching.Models.DTO.General;

namespace BocciaCoaching.Infrastructure.Auth;

/// <summary>
/// ES: Si el access token trae el claim <c>pwd_change</c> (contraseña temporal asignada por el back office),
/// solo deja usar los endpoints necesarios para cambiarla; el resto responde 403 con un mensaje claro.
/// Tras cambiarla, los tokens nuevos ya no llevan el claim.
/// </summary>
public sealed class PasswordChangeRequiredMiddleware(RequestDelegate next)
{
    private static readonly string[] AllowedPaths =
    {
        "/api/v1/auth/change-password",
        "/api/v1/auth/logout",
        "/api/v1/auth/logout-all",
        "/api/v1/auth/refresh",
        "/api/v1/auth/me",
        "/api/user/updatepassword"
    };

    public const string ErrorMessage = "Debes cambiar tu contraseña antes de continuar.";

    public async Task InvokeAsync(HttpContext context)
    {
        var mustChange = context.User.Identity?.IsAuthenticated == true &&
                         context.User.HasClaim(TokenService.PasswordChangeRequiredClaim, "true");

        var path = context.Request.Path.Value?.TrimEnd('/').ToLowerInvariant() ?? string.Empty;
        if (mustChange && !AllowedPaths.Contains(path))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.Headers["X-Password-Change-Required"] = "true";
            await context.Response.WriteAsJsonAsync(new ResponseContract<object?>(false, ErrorMessage, null));
            return;
        }

        await next(context);
    }
}
