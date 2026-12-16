using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace BocciaCoaching.Services.Email
{
    /// <summary>
    /// ES: Plantilla HTML de marca para todos los correos (colores y logo de la app Boccia Coaching).
    /// Usa tablas y estilos en línea para que se vea bien en Gmail, Outlook y Apple Mail.
    /// El logo se sirve desde la API: <c>wwwroot/email/boccia-logo-crema.png</c>
    /// (configurable con <c>EmailSettings:LogoUrl</c>).
    /// </summary>
    public static partial class EmailTemplate
    {
        // Tokens de marca (boccia_coaching_app/lib/core/theme/app_colors.dart)
        private const string Primary = "#477D9E";
        private const string PrimaryDark = "#2F536A";
        private const string Secondary = "#A9D9DB";
        private const string Background = "#F4F6F9";
        private const string TextColor = "#2C3A4B";
        private const string Heading = "#09101D";
        private const string Muted = "#6D7580";
        private const string Border = "#EBEEF2";
        private const string Highlight = "#EEF4F8";
        private const string Font = "'Roboto','Helvetica Neue',Helvetica,Arial,sans-serif";

        /// <summary>ES: URL pública del logo (crema, para el encabezado oscuro). Se asigna al arrancar desde la configuración.</summary>
        public static string LogoUrl { get; set; } = "https://bocciacoachingapi.onrender.com/email/boccia-logo-crema.png";

        /// <summary>ES: Sitio que se enlaza en el pie del correo.</summary>
        public static string WebsiteUrl { get; set; } = "https://bocciacoaching.com";

        public sealed record Button(string Text, string Url);

        /// <summary>
        /// ES: Correo completo. <paramref name="blocks"/> son fragmentos HTML ya construidos con
        /// <see cref="Paragraph"/>, <see cref="Box"/>, <see cref="Code"/>… (el texto de usuarios debe ir codificado con <see cref="E"/>).
        /// </summary>
        public static string Render(string title, IEnumerable<string> blocks, Button? button = null, string? preheader = null)
        {
            var body = new StringBuilder();
            foreach (var block in blocks)
                body.Append(block);

            if (button is not null)
            {
                body.Append($"""
                    <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:24px 0 8px">
                      <tr><td bgcolor="{Primary}" style="border-radius:10px">
                        <a href="{E(button.Url)}" target="_blank" style="display:inline-block;padding:14px 28px;font-family:{Font};font-size:15px;font-weight:600;color:#FFFFFF;text-decoration:none;border-radius:10px">{E(button.Text)}</a>
                      </td></tr>
                    </table>
                    <p style="margin:0 0 16px;font-family:{Font};font-size:12px;line-height:1.5;color:{Muted}">Si el botón no funciona, copia este enlace en tu navegador:<br><a href="{E(button.Url)}" style="color:{Primary};word-break:break-all">{E(button.Url)}</a></p>
                    """);
            }

            var pre = E(preheader ?? title);
            return $"""
                <!DOCTYPE html>
                <html lang="es">
                <head>
                  <meta charset="utf-8">
                  <meta name="viewport" content="width=device-width,initial-scale=1">
                  <meta name="color-scheme" content="light">
                  <title>{E(title)}</title>
                </head>
                <body style="margin:0;padding:0;background:{Background}">
                  <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:transparent">{pre}</div>
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{Background}" style="background:{Background}">
                    <tr><td align="center" style="padding:32px 12px">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:600px">
                        <!-- Encabezado con logo -->
                        <tr><td bgcolor="{PrimaryDark}" style="background:{PrimaryDark};background-image:linear-gradient(160deg,{PrimaryDark} 0%,{Primary} 100%);border-radius:16px 16px 0 0;padding:28px 32px">
                          <img src="{E(LogoUrl)}" width="180" alt="Boccia Coaching" style="display:block;width:180px;max-width:60%;height:auto;border:0;color:#F2F7ED;font-family:{Font};font-size:22px;font-weight:700">
                        </td></tr>
                        <tr><td bgcolor="{Secondary}" style="height:4px;line-height:4px;font-size:0">&nbsp;</td></tr>
                        <!-- Contenido -->
                        <tr><td bgcolor="#FFFFFF" style="background:#FFFFFF;padding:32px;border:1px solid {Border};border-top:0;border-radius:0 0 16px 16px">
                          <h1 style="margin:0 0 20px;font-family:{Font};font-size:22px;line-height:1.3;font-weight:700;color:{Heading}">{E(title)}</h1>
                          {body}
                          <p style="margin:24px 0 0;font-family:{Font};font-size:15px;line-height:1.6;color:{TextColor}">Equipo <strong>Boccia Coaching</strong></p>
                        </td></tr>
                        <!-- Pie -->
                        <tr><td align="center" style="padding:20px 24px;font-family:{Font};font-size:12px;line-height:1.6;color:{Muted}">
                          Este es un mensaje automático, por favor no respondas a este correo.<br>
                          <a href="{E(WebsiteUrl)}" style="color:{Primary};text-decoration:none">{E(WebsiteUrl.Replace("https://", string.Empty))}</a> · © {DateTime.UtcNow.Year} Boccia Coaching
                        </td></tr>
                      </table>
                    </td></tr>
                  </table>
                </body>
                </html>
                """;
        }

        /// <summary>ES: Párrafo. <paramref name="html"/> puede traer &lt;b&gt;; el texto de usuarios debe ir codificado.</summary>
        public static string Paragraph(string html)
            => $"""<p style="margin:0 0 16px;font-family:{Font};font-size:15px;line-height:1.6;color:{TextColor}">{html}</p>""";

        /// <summary>ES: Recuadro destacado (citas, respuestas, avisos).</summary>
        public static string Box(string html)
            => $"""
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 16px">
                  <tr><td bgcolor="{Highlight}" style="background:{Highlight};border-left:4px solid {Primary};border-radius:8px;padding:16px 18px;font-family:{Font};font-size:15px;line-height:1.6;color:{TextColor};white-space:pre-line">{html}</td></tr>
                </table>
                """;

        /// <summary>
        /// ES: Código de verificación grande y centrado. Va en un solo bloque seleccionable
        /// (un toque lo selecciona completo) y sin espacios, para copiarlo y pegarlo tal cual.
        /// </summary>
        public static string Code(string code)
            => $"""
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:8px 0 8px">
                  <tr><td align="center" bgcolor="{Highlight}" style="background:{Highlight};border-radius:12px;padding:20px;font-family:'Roboto Mono',Menlo,Consolas,monospace;font-size:34px;font-weight:700;letter-spacing:6px;color:{PrimaryDark}"><span style="-webkit-user-select:all;user-select:all;white-space:nowrap">{E(code)}</span></td></tr>
                </table>
                <p style="margin:0 0 18px;text-align:center;font-family:{Font};font-size:12.5px;color:{Muted}">Mantén presionado el código para copiarlo.</p>
                """;

        /// <summary>ES: Texto pequeño y gris (notas de seguridad).</summary>
        public static string Note(string html)
            => $"""<p style="margin:0 0 12px;font-family:{Font};font-size:13px;line-height:1.5;color:{Muted}">{html}</p>""";

        /// <summary>ES: Codifica texto para HTML.</summary>
        public static string E(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);

        /// <summary>ES: Versión de texto plano a partir del HTML (para clientes sin HTML).</summary>
        public static string ToPlainText(string html)
        {
            var text = HeadOrHidden().Replace(html, string.Empty);
            text = Breaks().Replace(text, "\n");
            text = Tags().Replace(text, string.Empty);
            text = WebUtility.HtmlDecode(text);
            text = Spaces().Replace(text, " ");
            return BlankLines().Replace(text, "\n\n").Trim();
        }

        [GeneratedRegex(@"<head[\s\S]*?</head>|<div style=""display:none[\s\S]*?</div>", RegexOptions.IgnoreCase)]
        private static partial Regex HeadOrHidden();

        [GeneratedRegex(@"<br\s*/?>|</p>|</tr>|</h1>", RegexOptions.IgnoreCase)]
        private static partial Regex Breaks();

        [GeneratedRegex("<[^>]+>")]
        private static partial Regex Tags();

        [GeneratedRegex(@"[ \t\r]+")]
        private static partial Regex Spaces();

        [GeneratedRegex(@"\n\s*\n+")]
        private static partial Regex BlankLines();
    }
}
