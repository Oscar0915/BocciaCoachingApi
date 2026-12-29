# Variables de entorno de la API

Los secretos **no** se guardan en `appsettings.json` ni en el repositorio. En Render se
definen en *Environment* del servicio de la API (en local, con `dotnet user-secrets` o
variables de entorno). El doble guion bajo (`__`) equivale a `:` en la configuración.

| Variable | Para qué | Obligatoria |
| --- | --- | --- |
| `ConnectionStrings__DefaultConnection` | Cadena de conexión de MySQL (`server=...;database=...;user=...;password=...;`) | Sí |
| `Jwt__SigningKey` | Clave para firmar los tokens (mínimo 32 bytes, aleatoria) | Sí |
| `EmailSettings__Password` | Contraseña SMTP del buzón de notificaciones | Si se usa SMTP |
| `EmailSettings__ApiToken` | Token de la API de Hostinger Mail | Si `UseApi = true` |
| `EmailSettings__MailboxId` | Buzón de Hostinger Mail | Si `UseApi = true` |
| `StripeSettings__PublishableKey` | Clave pública de Stripe | Para pagos |
| `StripeSettings__SecretKey` | Clave secreta de Stripe (`sk_...`) | Para pagos |
| `StripeSettings__WebhookSecret` | Secreto del webhook (`whsec_...`) | Para pagos |
| `Storage__Bucket` | Bucket de Amazon S3 para las imágenes (ver `imagenes-s3.md`) | Opcional; sin él se guardan en disco y base de datos |
| `Storage__Region` | Región del bucket (por defecto `us-east-2`) | Opcional |
| `ANTHROPIC_API_KEY` | Borrador de jugadas con IA | Opcional |
| `Firebase__CredentialsPath` | Ruta del JSON de la cuenta de servicio (Secret File en Render) | Para push y login con Google |

Generar una clave JWT nueva: `openssl rand -base64 48`.

Si alguna de estas claves estuvo alguna vez en el repositorio, hay que **rotarla** (crear una
nueva y anular la anterior) en el servicio correspondiente: Hostinger (MySQL, correo), Stripe
(Developers › API keys y el endpoint del webhook).
