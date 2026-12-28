# Back office: usuarios, contraseñas, PQRS y tickets

Todas las rutas requieren `Authorization: Bearer <accessToken>` y responden `{ success, message, data }` con el código HTTP correcto.

## Roles

| Rol | Puede |
|---|---|
| **Admin** | Todo: usuarios, contraseñas, roles, PQRS, tickets y dashboard |
| **Support** (nuevo, `00000000-0000-0000-0000-000000000004`) | PQRS, tickets y dashboard. **No** administra usuarios |
| Coach / Athlete | Solo radicar y seguir **sus** PQRS y tickets |

Los roles viajan en el access token: un cambio de rol se aplica cuando el usuario renueva la sesión (máximo 15 minutos).

## Configuración (opcional)

```json
"BackOffice": {
  "TimeZone": "America/Bogota",
  "SupportTeamEmail": "soporte@tu-dominio.com",
  "PqrsBusinessDays": { "Peticion": 15, "Queja": 15, "Reclamo": 15, "Sugerencia": 15 },
  "TicketSlaHours": { "Urgente": 4, "Alta": 24, "Media": 72, "Baja": 120 }
}
```

En Render basta la variable `BackOffice__SupportTeamEmail` para que el equipo reciba aviso de cada PQRS y ticket nuevo. Sin ella solo se notifica al usuario.

## Base de datos

- Migración EF: `20261130170256_BackOfficeSupport` (`dotnet ef database update`).
- Alternativa manual: `backoffice_support.sql` (idempotente).
- Crea las tablas `Pqrs`, `PqrsEvent`, `SupportTicket`, `TicketMessage` y `CaseSequence`.
- Agrega a `User` las columnas `LastLoginAt`, `MustChangePassword`, `DisabledAt` y `DisabledReason`, e inserta el rol Soporte.

Para dar el rol Soporte a alguien existente: `PUT /api/v1/admin/users/{id}/roles` con `{"roles":["Support"]}`.

---

## 1. Usuarios y contraseñas (`/api/v1/admin/users`, solo Admin)

| Método | Ruta | Descripción |
|---|---|---|
| GET | `/api/v1/admin/users?search=&role=&active=&page=1&pageSize=20` | Listado paginado |
| GET | `/api/v1/admin/users/{id}` | Detalle, con `activeSessions` y `teamsCount` |
| POST | `/api/v1/admin/users` | Crea un usuario y devuelve `temporaryPassword` **una sola vez** |
| PUT | `/api/v1/admin/users/{id}` | Edita los datos básicos |
| PUT | `/api/v1/admin/users/{id}/status` | `{ "active": false, "reason": "..." }`: bloquea, cierra sesiones y envía correo. `true` reactiva |
| PUT | `/api/v1/admin/users/{id}/roles` | `{ "roles": ["Coach","Support"] }` |
| POST | `/api/v1/admin/users/{id}/password-reset/send-code` | El usuario recibe un código y restablece la contraseña él mismo |
| POST | `/api/v1/admin/users/{id}/password-reset/temporary` | Genera una contraseña temporal, obliga a cambiarla y cierra sesiones |
| POST | `/api/v1/admin/users/{id}/revoke-sessions` | Cierra todas sus sesiones |

Crear un usuario:

```json
POST /api/v1/admin/users
{ "firstName": "Sofía", "lastName": "Ruiz", "email": "sofia@x.com", "dni": "123", "country": "Colombia", "roles": ["Support"] }
→ 201 { "data": { "user": { ... "mustChangePassword": true }, "temporaryPassword": "<contraseña temporal>" } }
```

**Reglas:**
- Nadie puede bloquearse ni quitarse el rol Admin a sí mismo.
- Siempre debe quedar al menos un Admin activo.
- El bloqueo usa `DisabledAt`, no `Status`, así que el usuario no puede reactivarse editando su perfil.
- Un usuario bloqueado no puede iniciar sesión ni renovar el token: recibe 401 con "Tu cuenta está desactivada. Contacta al administrador.".
- Las contraseñas temporales nunca se guardan en claro ni se envían por correo.

### Contraseña temporal / cambio obligatorio

Con contraseña temporal, el login responde `data.mustChangePassword: true`.

Mientras no la cambie, cualquier ruta devuelve **403** con la cabecera `X-Password-Change-Required: true`. Las excepciones son:
- `POST /api/v1/auth/change-password`
- `refresh`, `logout`, `logout-all` y `me`

El front debe llevarlo a la pantalla de cambio de contraseña.

**Política de contraseñas** (aplica en cambio y restablecimiento): de 8 a 128 caracteres, con al menos una letra y un número.

### Plan de suscripción del usuario (`/api/v1/admin/users/{id}/subscription`, solo Admin)

Asignación **manual** de planes (cortesías, convenios, pagos por transferencia, pruebas), sin pasar por Stripe.

| Método | Ruta | Descripción |
|---|---|---|
| GET | `/api/v1/admin/users/{id}/subscription` | Plan actual, plan que realmente se aplica (`effectivePlanName`, o el plan por defecto) e historial |
| PUT | `/api/v1/admin/users/{id}/subscription` | `{ "subscriptionTypeId": "guid", "endDate": "2027-01-31T23:59:59Z" \| null, "isTrial": false, "notes": "...", "replacePaid": false }` |
| DELETE | `/api/v1/admin/users/{id}/subscription` | Retira el plan: el usuario vuelve al plan por defecto |

**Reglas:**
- Asignar un plan reemplaza el actual: el anterior queda `canceled` en el historial. Sin `endDate`, el plan no vence.
- Si el usuario paga con Stripe, hay que enviar `replacePaid: true`. **El cobro en Stripe no se cancela**: hay que cancelarlo en Stripe. Una suscripción pagada no se puede retirar desde aquí.
- Si un plan asignado vence, el usuario pasa al plan por defecto sin hacer nada más.
- Al asignar o retirar un plan, el usuario recibe un correo.

El listado `GET /api/v1/admin/users` ahora incluye `planName` (null = plan por defecto) y acepta el filtro `planId`.

## 2. PQRS

**Plazo:** 15 días hábiles (Ley 1755 de 2015), contados desde el día siguiente a la radicación. No cuentan fines de semana ni festivos de Colombia (Ley Emiliani y Semana Santa).

**Radicado:** `PQRS-2026-000001`, consecutivo por año.

**Flujo:** `Radicada → EnTramite → Respondida → Cerrada`. El solicitante puede reabrir una PQRS Respondida.

### Usuario (`/api/v1/pqrs`)

| Método | Ruta | Cuerpo |
|---|---|---|
| POST | `/api/v1/pqrs` | `{ "type": "Peticion\|Queja\|Reclamo\|Sugerencia", "subject": "...", "description": "..." }` → 201 |
| GET | `/api/v1/pqrs?status=&page=&pageSize=` | Mis PQRS |
| GET | `/api/v1/pqrs/{id}` | Detalle + historial, sin notas internas |
| POST | `/api/v1/pqrs/{id}/comments` | `{ "message": "..." }` |
| POST | `/api/v1/pqrs/{id}/reopen` | `{ "message": "por qué" }` (solo si está Respondida) |
| POST | `/api/v1/pqrs/{id}/close` | — |

### Back office (`/api/v1/admin/pqrs`, Admin y Support)

| Método | Ruta | Descripción |
|---|---|---|
| GET | `?status=&type=&search=&assignedToId=&unassigned=true&overdue=true&openOnly=true` | Bandeja |
| GET | `/{id}` | Detalle con notas internas y email del solicitante |
| PUT | `/{id}/assign` | `{ "assignedToId": "guid" \| null }`. Si estaba Radicada pasa a EnTramite |
| PUT | `/{id}/status` | `{ "status": "EnTramite\|Cerrada", "message": "..." }` |
| POST | `/{id}/respond` | `{ "response": "..." }`: queda Respondida y se envía por correo |
| POST | `/{id}/comments` | `{ "message": "...", "isInternal": true }` |

Cada PQRS incluye `dueDate` (fecha local), `isOverdue` y `businessDaysRemaining` (negativo si está vencida; `null` si ya fue respondida o cerrada).

## 3. Tickets de soporte

**Número:** `TCK-2026-000001`, consecutivo por año.

**SLA:** `dueAt = createdAt + horas de la prioridad`. Por defecto: Urgente 4 h, Alta 24 h, Media 72 h, Baja 120 h.

**Flujo:** `Abierto → EnProgreso ⇄ EsperandoUsuario → Resuelto → Cerrado`.

### Usuario (`/api/v1/tickets`)

| Método | Ruta | Cuerpo |
|---|---|---|
| POST | `/api/v1/tickets` | `{ "subject", "description", "category": "Cuenta\|Suscripcion\|ErrorTecnico\|Evaluaciones\|Otro", "priority": "Baja\|Media\|Alta" }` |
| GET | `/api/v1/tickets?status=` | Mis tickets |
| GET | `/api/v1/tickets/{id}` | Detalle + conversación, sin notas internas |
| POST | `/api/v1/tickets/{id}/messages` | `{ "message" }`. Si soporte esperaba respuesta, el ticket vuelve a EnProgreso |
| POST | `/api/v1/tickets/{id}/reopen` | `{ "message" }` (solo si está Resuelto) |
| POST | `/api/v1/tickets/{id}/close` | — |

El usuario no puede elegir prioridad "Urgente": se guarda como Alta y solo soporte puede subirla.

### Back office (`/api/v1/admin/tickets`, Admin y Support)

| Método | Ruta | Descripción |
|---|---|---|
| GET | `?status=&priority=&category=&search=&assignedToId=&unassigned=&overdue=&openOnly=` | Bandeja |
| GET | `/{id}` | Detalle con notas internas |
| PUT | `/{id}/assign` | `{ "assignedToId": "guid" \| null }` |
| PUT | `/{id}/status` | `{ "status", "message"? }` (el mensaje es visible para el usuario) |
| PUT | `/{id}/priority` | `{ "priority" }`: recalcula el SLA |
| POST | `/{id}/messages` | `{ "message", "isInternal": false, "status"?: "EsperandoUsuario\|Resuelto..." }` |

La primera respuesta pública registra `firstResponseAt` y, si el ticket no tenía responsable, se lo asigna a quien respondió. Los cambios de estado, prioridad y asignación quedan como mensajes de sistema (`isSystem: true`).

## 4. Dashboard (`GET /api/v1/admin/dashboard`, Admin y Support)

Incluye:
- **Usuarios:** totales, bloqueados, nuevos y activos en los últimos 30 días, y conteo por rol.
- **PQRS:** abiertas, vencidas, por vencer en 3 días hábiles, por estado y por tipo.
- **Tickets:** abiertos, con SLA vencido, sin asignar, por estado y abiertos por prioridad.

## Correos automáticos

Todos los correos usan la plantilla de marca (`Services/Email/EmailTemplate.cs`):
- encabezado azul con el logo,
- tipografía y colores de la app,
- recuadros para respuestas y códigos,
- pie con el sitio web.

El logo se sirve desde `wwwroot/email/boccia-logo-crema.png`. Con `EmailSettings:LogoUrl` y `EmailSettings:WebsiteUrl` se cambia el logo y el sitio del pie.

| Evento | Destinatario |
|---|---|
| PQRS radicada | Solicitante + equipo |
| Cambio de estado de PQRS | Solicitante |
| Respuesta de PQRS (incluye el texto) | Solicitante |
| PQRS reabierta | Equipo |
| Ticket creado | Usuario + equipo |
| Respuesta pública en un ticket | Usuario |
| Cambio de estado de ticket | Usuario |
| Ticket reabierto | Equipo |
| Cuenta bloqueada | Usuario |
| Contraseña restablecida por admin | Usuario |

Si un correo falla, se registra en el log y no se interrumpe la operación.

Los enums se envían y reciben como texto (`"Queja"`, `"EnProgreso"`).
