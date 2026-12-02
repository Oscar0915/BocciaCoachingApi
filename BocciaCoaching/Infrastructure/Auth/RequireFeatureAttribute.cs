using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BocciaCoaching.Infrastructure.Auth;

/// <summary>
/// ES: Exige que el plan del usuario incluya la funcionalidad. Si no, responde
/// 403 con la cabecera <c>X-Feature-Locked: &lt;clave&gt;</c> para que la app muestre el candado.
/// <code>[RequireFeature("coach.evaluations.saremas")]</code>
/// Se puede poner en un controlador o en una acción concreta.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequireFeatureAttribute : TypeFilterAttribute
{
    public const string LockedHeader = "X-Feature-Locked";

    public RequireFeatureAttribute(string featureKey) : base(typeof(RequireFeatureFilter))
    {
        Arguments = [featureKey];
    }

    private sealed class RequireFeatureFilter(string featureKey, IFeatureAccessService features) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var user = context.HttpContext.User;
            if (user.Identity?.IsAuthenticated == true && !user.IsAdmin())
            {
                var enabled = await features.IsEnabledAsync(user.GetUserId(), featureKey, context.HttpContext.RequestAborted);
                if (!enabled)
                {
                    var name = FeatureCatalog.Find(featureKey)?.Name ?? featureKey;
                    context.HttpContext.Response.Headers[LockedHeader] = featureKey;
                    context.Result = new ObjectResult(new ResponseContract<object?>(false,
                        $"\"{name}\" no está incluida en tu plan. Cambia de plan para usarla.", null))
                    {
                        StatusCode = StatusCodes.Status403Forbidden,
                    };
                    return;
                }
            }
            await next();
        }
    }
}
