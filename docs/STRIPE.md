# Pagos con Stripe y finanzas

Bosquejo de la integración de Stripe como pasarela de pago de Boccia Coaching y del
dashboard de finanzas del back office.

## Flujo

```
App (Flutter)                 API (.NET)                        Stripe
─────────────                 ──────────                        ──────
Elige plan ──POST /api/v1/payments/checkout──▶ crea Checkout Session ──▶
           ◀──────────── url ─────────────────
Abre url en el navegador ─────────────────────────────────────▶ paga
                                       ◀── webhook checkout.session.completed
                                           crea Subscription (StripeSubscriptionId)
                                       ◀── webhook invoice.paid
                                           registra Payment (ingreso)
Cada mes/año ...                       ◀── invoice.paid / invoice.payment_failed
Portal ────POST /api/v1/payments/portal──▶ portal de facturación (tarjeta, cambio de plan, cancelar)
                                       ◀── customer.subscription.updated / deleted
Reembolso desde el Dashboard de Stripe ◀── charge.refunded
```

El plan del usuario (funcionalidades habilitadas) sale de su suscripción activa más
reciente, igual que con los planes asignados desde el back office.

## Configuración (variables de entorno en Render)

| Variable | Valor |
|---|---|
| `StripeSettings__SecretKey` | `sk_test_…` (pruebas) o `sk_live_…` (producción) |
| `StripeSettings__PublishableKey` | `pk_test_…` / `pk_live_…` |
| `StripeSettings__WebhookSecret` | `whsec_…` del endpoint del webhook |
| `StripeSettings__Currency` | `USD` (o `COP`, debe coincidir con los precios de los planes) |
| `StripeSettings__SuccessUrl` | URL de la app a la que vuelve el usuario al pagar |
| `StripeSettings__CancelUrl` | URL si cancela el pago |
| `StripeSettings__PortalReturnUrl` | URL al salir del portal (opcional) |

No guardes las claves en `appsettings.json` del repositorio.

## Puesta en marcha

1. **Cuenta de Stripe** en modo de prueba.
2. **Variables** de la tabla anterior en Render.
3. **Webhook**: en Stripe → Developers → Webhooks → *Add endpoint*:
   `https://bocciacoachingapi.onrender.com/api/v1/payments/stripe/webhook`, con los eventos
   `checkout.session.completed`, `invoice.paid`, `invoice.payment_failed`,
   `customer.subscription.updated`, `customer.subscription.deleted`, `charge.refunded`.
   Copia el *Signing secret* (`whsec_…`) a `StripeSettings__WebhookSecret`.
4. **Planes**: en el back office → Finanzas → *Sincronizar planes con Stripe*. Crea el
   producto y los precios (mensual y, si tiene, anual) de cada plan de pago y guarda sus ids.
   Si cambias el precio de un plan, borra su `StripeMonthlyPriceId`/`StripeAnnualPriceId`
   y vuelve a sincronizar (Stripe no permite editar precios).
5. **Portal de clientes**: en Stripe → Settings → Billing → Customer portal, activa cambio
   de plan, cancelación y actualización de tarjeta.
6. **Pruebas** (tarjeta `4242 4242 4242 4242`) y, en local, `stripe listen --forward-to
   localhost:5000/api/v1/payments/stripe/webhook`.
7. **Producción**: cambia a las claves `live` y crea el webhook de producción.

## Endpoints

| Método | Ruta | Quién | Para qué |
|---|---|---|---|
| GET | `/api/v1/payments/config` | público | ¿pagos habilitados? clave pública |
| POST | `/api/v1/payments/checkout` | usuario | `{ planId, annual }` → `{ url }` de Checkout |
| POST | `/api/v1/payments/portal` | usuario | `{ url }` del portal de facturación |
| POST | `/api/v1/payments/stripe/webhook` | Stripe | eventos (firma verificada) |
| GET | `/api/v1/admin/finance/summary?from&to` | Admin | indicadores financieros |
| GET | `/api/v1/admin/finance/payments` | Admin | pagos paginados |
| GET | `/api/v1/admin/finance/subscriptions` | Admin | suscripciones paginadas |
| GET | `/api/v1/admin/finance/stripe/status` | Admin | estado de la integración |
| POST | `/api/v1/admin/finance/stripe/sync-plans` | Admin | crea productos y precios |

El endpoint antiguo `/api/Subscription/webhooks/stripe` es un marcador y no se usa.

## Indicadores (back office → Finanzas)

- **Ingresos brutos / reembolsos / netos** del periodo: pagos `succeeded` o `refunded`
  registrados por el webhook, comparados con el periodo anterior de igual duración.
- **MRR**: suma del valor mensual de las suscripciones activas o en mora pagadas en Stripe
  (las anuales cuentan su precio anual / 12). **ARR** = MRR × 12. **ARPU** = MRR / suscripciones de pago.
- **Asignadas manualmente**: suscripciones a planes de pago sin cobro en Stripe (asignadas en
  el back office); se muestra cuánto sumarían al MRR.
- **Churn** = cancelaciones de suscripciones de pago en el periodo / suscripciones de pago
  activas al inicio del periodo.
- Montos en centavos de `StripeSettings:Currency`; los pagos en otra moneda se cuentan aparte.
- No incluye comisiones de Stripe (requiere leer los *balance transactions*; pendiente).

## Pendiente para la app

- Pantalla de planes con botón *Mejorar plan* → `POST /payments/checkout` y abrir la `url`
  (`url_launcher`); al volver, recargar `/v1/features/me`.
- Botón *Administrar pagos* en el perfil → `POST /payments/portal`.
