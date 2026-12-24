using BocciaCoaching.Models.DTO.General;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BocciaCoaching.Infrastructure.Api;

/// <summary>
/// ES: Traduce el <c>message</c> de las respuestas al idioma que pide la app en la cabecera
/// <c>X-App-Language</c> (en | pt). Sin la cabecera (back office, servidores viejos) sale en español.
/// </summary>
public sealed class LocalizeMessageFilter : IAsyncResultFilter
{
    public const string Header = "X-App-Language";

    public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var lang = context.HttpContext.Request.Headers[Header].ToString().Trim().ToLowerInvariant();
        if (lang.Length > 2) lang = lang[..2];
        if (MessageLocalizer.Supports(lang) && context.Result is ObjectResult { Value: ILocalizableMessage body })
            body.Message = MessageLocalizer.Translate(body.Message, lang);
        return next();
    }
}
