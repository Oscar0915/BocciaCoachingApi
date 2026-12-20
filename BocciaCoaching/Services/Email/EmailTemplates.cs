using BocciaCoaching.Models.DTO.Auth;
using BocciaCoaching.Models.DTO.Email;
using static BocciaCoaching.Services.Email.EmailTemplate;

namespace BocciaCoaching.Services.Email
{
    /// <summary>ES: Correo listo para enviar (asunto, HTML de marca y texto plano).</summary>
    public sealed record EmailContent(string Subject, string Html, string Text);

    /// <summary>
    /// ES: Correos de la app con la plantilla de marca. Los usan tanto el envío por SMTP
    /// (<c>EmailService</c>) como por la API de Hostinger (<c>HostingerMailService</c>).
    /// </summary>
    public static class EmailTemplates
    {
        public static EmailContent SecurityCode(EmailParametersDto dto)
        {
            var minutes = dto.MinutesValid > 0 ? dto.MinutesValid : 5;
            // El código va al inicio del asunto: se ve en la notificación y el teléfono
            // lo puede sugerir en el teclado sin abrir el correo.
            var subject = $"{dto.Code} es tu código de Boccia Coaching";
            var html = Render("Tu código de verificación",
            [
                Paragraph("Hola,"),
                Paragraph("Usa este código para continuar en Boccia Coaching:"),
                Code(dto.Code),
                Paragraph($"El código vence en <b>{minutes} minutos</b>."),
                Note("Si no solicitaste este código, ignora este correo: tu cuenta sigue segura."),
            ], preheader: $"Tu código es {dto.Code}");
            return new EmailContent(subject, html, ToPlainText(html));
        }

        public static EmailContent TeamInvitation(TeamInvitationEmailDto dto)
        {
            var subject = dto.AsCoach ? $"Invitación a entrenar {dto.TeamName}" : $"Invitación al equipo {dto.TeamName}";
            var join = dto.AsCoach ? "ser <b>entrenador</b> del equipo" : "unirte al equipo";
            var hello = string.IsNullOrWhiteSpace(dto.AthleteName) ? "Hola," : $"Hola <b>{E(dto.AthleteName)}</b>,";
            var personal = string.IsNullOrWhiteSpace(dto.Message) ? null : Box($"“{E(dto.Message)}”<br>— {E(dto.CoachName)}");

            if (!dto.HasAccount)
            {
                // Aún no tiene cuenta: crearla con este mismo correo hace que la invitación le aparezca en la app.
                var blocks = new List<string>
                {
                    Paragraph(hello),
                    Paragraph($"El entrenador <b>{E(dto.CoachName)}</b> te invitó a {join} <b>{E(dto.TeamName)}</b> en Boccia Coaching, la app para planificar entrenamientos, evaluaciones y estadísticas de boccia."),
                };
                if (personal is not null) blocks.Add(personal);
                blocks.Add(Paragraph("<b>¿Cómo te unes?</b><br>" +
                                     $"1. Crea tu cuenta gratis como <b>{(dto.AsCoach ? "Entrenador" : "Deportista")}</b> con este mismo correo: <b>" + E(dto.ToEmail) + "</b>.<br>" +
                                     "2. Al entrar, verás la invitación en tus notificaciones.<br>" +
                                     "3. Acéptala y ya harás parte del equipo."));
                blocks.Add(Note("Puedes crear la cuenta con el botón (en la web) o desde la app Boccia Coaching en tu celular." +
                                (dto.ExpiresAt is { } exp ? $" La invitación vence el {exp.AddHours(-5):dd/MM/yyyy}." : string.Empty) +
                                " Si no esperabas este correo, ignóralo."));
                var newHtml = Render("¡Te invitaron a un equipo!", blocks,
                    new Button("Crear mi cuenta", dto.InvitationLink), preheader: $"{dto.CoachName} te invitó a {dto.TeamName}");
                return new EmailContent(subject, newHtml, ToPlainText(newHtml));
            }

            var existing = new List<string>
            {
                Paragraph(hello),
                Paragraph($"El entrenador <b>{E(dto.CoachName)}</b> te invitó a {join} <b>{E(dto.TeamName)}</b> en Boccia Coaching."),
            };
            if (personal is not null) existing.Add(personal);
            existing.Add(Paragraph(dto.AsCoach
                ? "Acepta la invitación desde tus notificaciones en la app para ver y gestionar a los deportistas, entrenamientos y evaluaciones del equipo."
                : "Acepta la invitación desde tus notificaciones en la app para ver tus sesiones, evaluaciones y estadísticas."));
            var html = Render("¡Te invitaron a un equipo!", existing,
                new Button("Ver invitación", dto.InvitationLink), preheader: subject);
            return new EmailContent(subject, html, ToPlainText(html));
        }

        public static EmailContent GeneralNotification(GeneralNotificationEmailDto dto)
        {
            var html = Render(dto.NotificationTitle,
            [
                Paragraph($"Hola <b>{E(dto.RecipientName)}</b>,"),
                Box((string.IsNullOrWhiteSpace(dto.NotificationType) ? string.Empty : $"<b>{E(dto.NotificationType)}</b><br>") + E(dto.NotificationMessage)),
                Paragraph("Puedes ver más detalles en la app Boccia Coaching."),
            ]);
            return new EmailContent(dto.NotificationTitle, html, ToPlainText(html));
        }
    }
}
