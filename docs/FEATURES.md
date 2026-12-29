# Funcionalidades por rol y por plan

Cada plan de suscripción decide qué funcionalidades de la app quedan habilitadas. Las que el plan no incluye se ven en la app con un **candado** y, al tocarlas, se invita al usuario a cambiar de plan.

- Catálogo actual: [`features-catalog.json`](features-catalog.json).
- Fuente de verdad: `Services/Features/FeatureCatalog.cs`.

## 1. Catálogo

| Rol | Clave | Funcionalidad | Siempre activa |
|---|---|---|---|
| Entrenador | `coach.dashboard` | Inicio | ✔ |
| Entrenador | `coach.teams` | Equipos | |
| Entrenador | `coach.athletes` | Atletas | |
| Entrenador | `coach.evaluations.strength` | Evaluación de fuerza | |
| Entrenador | `coach.evaluations.direction` | Evaluación de dirección | |
| Entrenador | `coach.evaluations.saremas` | Evaluación SAREMAS+ | |
| Entrenador | `coach.statistics` | Estadísticas | |
| Entrenador | `coach.body_map` | Mapa corporal | |
| Entrenador | `coach.wellness.team` | Bienestar del equipo | |
| Entrenador | `coach.planning.macrocycles` | Macrociclos | |
| Entrenador | `coach.planning.macrocycles.export` | Exportar macrociclo a Excel | |
| Entrenador | `coach.planning.training` | Entrenamiento | |
| Entrenador | `coach.planning.agenda` | Mi calendario (agenda) | |
| Entrenador | `coach.planning.training.rules` | Reglas de entrenamiento del equipo | |
| Entrenador | `coach.planning.theory` | Entrenamiento teórico | |
| Entrenador | `coach.evaluations.saremas.design` | Diseño de pruebas SAREMAS+ | |
| Deportista | `athlete.dashboard` | Inicio | ✔ |
| Deportista | `athlete.wellness.daily` | Cuestionario diario de bienestar | ✔ |
| Deportista | `athlete.calendar` | Mi calendario | |
| Deportista | `athlete.statistics` | Mis estadísticas | |
| Deportista | `athlete.wellness.history` | Mi bienestar | |
| Deportista | `athlete.body_map` | Mapa corporal | |
| Deportista | `athlete.achievements` | Mis logros (medallas y torneos) | |

Para agregar una funcionalidad nueva:

1. Súbele 1 a `FeatureCatalog.Revision` y añádela en `FeatureCatalog.cs` con `Since: <esa revisión>`.
2. En la app, agrega la misma clave en `lib/core/features/feature_keys.dart` y protégela
   (`FeatureGuard` en la ruta, `FeatureGate.check/run` en botones o `FeatureLocked` en tarjetas).

Qué pasa con los planes:
- Aparece sola en el back office, en cada plan, marcada como **Nueva**, con el aviso
  "N funcionalidades nuevas sin revisar".
- Mientras el administrador no guarde ese plan queda **habilitada** (no se le quita nada a nadie).
  Al guardarlo se aplica lo que haya marcado; el plan guarda `catalogRevision`.
- En los planes sin configurar queda habilitada.

En la web, al tocar una funcionalidad bloqueada se ven los planes del rol que la incluyen, con su precio, y se
pueden comprar ahí mismo.

## 2. Cómo se guarda en el plan

Se usa la columna que ya existía, `SubscriptionType.Features` (`longtext`), así que **no hace falta migración**:

```json
{ "version": 1, "features": ["coach.athletes", "coach.evaluations.strength", "coach.teams"] }
```

**Reglas:**
- **Plan sin configurar:** si `Features` está vacío o tiene texto que no sigue este formato, el plan tiene **todo habilitado**. Así los planes actuales no cambian hasta que se configuren.
- **Funcionalidades siempre activas** (`isCore`): no se guardan y no se pueden quitar.
- **Validación:** al crear o editar un plan, la API revisa el JSON. Si hay claves que no existen, responde `success:false` con el error.

**Cómo configurarlo:**
- Desde el back office, en **Planes → Editar → Funcionalidades** (casillas por rol).
- O con la propuesta inicial en `plan_features_seed.sql`:
  - **Free:** lo básico.
  - **Premium y Pro:** todo.

## 3. Qué plan se aplica a cada usuario

1. Su suscripción activa y vigente (no vencida, y sin prueba gratuita expirada).
2. Si no tiene, el plan marcado como **por defecto** (Free).
3. Si no hay ningún plan, todo queda habilitado.

> **Nota:** un deportista sin suscripción propia queda con el plan por defecto, y lo mismo pasa con el entrenador. Si prefieres que el deportista herede el plan de su entrenador, eso se ajusta en `FeatureAccessService.ResolveAsync`.

### Plan por defecto al registrarse

Todo usuario nuevo recibe una suscripción activa al plan por defecto (Free), sin vencimiento. Aplica al registro con correo, con Google, al atleta que crea un entrenador y al usuario que crea un administrador (`Repositories/Subscriptions/DefaultPlanAssigner.cs`).

Para los usuarios que ya existen, ejecuta `default_plan_backfill.sql`. Se puede correr varias veces.

### Planes separados por rol

Cada plan es de un solo rol (`SubscriptionType.Audience`):

| Valor | Para quién | Se vende en la app |
|---|---|---|
| `coach` | Entrenadores | Sí, solo a entrenadores |
| `athlete` | Atletas | Sí, solo a atletas |
| `organization` | Entidades (sirve para sus entrenadores y atletas) | No: se asigna a la entidad |
| `null` | Plan anterior, sin separar | A los dos roles |

- Cada rol tiene su propio plan por defecto.
- Un plan de entrenador no da funciones de atleta, ni al revés.
- Un plan sin separar se divide con **Separar por rol** en el back office
  (`POST /api/Subscription/types/{id}/split`): cada usuario queda en el de su rol, con las mismas funciones y vencimiento.
- **Antes de separar**, todas las API que usan la misma base de datos deben tener esta versión: las anteriores
  no saben de roles y podrían darle a un entrenador el plan de atleta.

La compra (planes, precios y comprobante) solo se ofrece en la web; en las apps de App Store y Google Play el
aviso de función bloqueada no muestra precios.

## 4. API

| Método | Ruta | Uso |
|---|---|---|
| GET | `/api/v1/features/catalog` | Catálogo completo (back office) |
| GET | `/api/v1/features/me` | Funcionalidades del usuario según su plan, para sus roles |

Ejemplo de `/me`:

```json
{
  "plan": { "subscriptionTypeId": "…", "name": "Free", "monthlyPrice": 0, "isDefault": true },
  "planConfigured": true,
  "features": [
    { "key": "coach.evaluations.saremas", "role": "Coach", "group": "Evaluaciones",
      "name": "Evaluación SAREMAS+", "enabled": false,
      "availableIn": [ { "name": "Premium", "monthlyPrice": 9.99 }, { "name": "Pro", "monthlyPrice": 19.99 } ] }
  ]
}
```

### Validación en el servidor

Para impedir el uso desde la API, no solo ocultarlo en la app:

```csharp
[RequireFeature("coach.evaluations.saremas")]
public async Task<...> CreateEvaluation(...)
```

**Cómo responde:**
- Si el plan no la incluye, responde **403** con la cabecera `X-Feature-Locked: coach.evaluations.saremas`. La app muestra el candado.
- Los administradores no se bloquean.

**Dónde ponerlo:** se aplica por acción, en los endpoints de **creación** del entrenador.

| Funcionalidad | Endpoint de creación |
|---|---|
| SAREMAS+ | Crear evaluación SAREMAS+ |
| Dirección | Crear evaluación de dirección |
| Fuerza | Crear evaluación de fuerza |
| Macrociclos | Crear macrociclo |
| Entrenamiento | Crear sesión |

**Ojo:** no se pone en lecturas que también usa el deportista, como sus estadísticas o su calendario. Esas tienen su propia clave `athlete.*`.

**CORS:** la API ahora expone las cabeceras `X-Feature-Locked` y `X-Password-Change-Required` para que la app web pueda leerlas.

## 5. App (Flutter)

**Cómo carga las funcionalidades:**
- `FeatureProvider` carga `/features/me` al iniciar sesión, al abrir la app y al cambiar de rol.
- Si la consulta falla, no bloquea nada. El servidor sigue validando.

**Dónde aparece el candado:**
- **Menú lateral:** las opciones bloqueadas muestran un candado y, al tocarlas, abren la hoja "Mejora tu plan".
- **Evaluaciones:** las tarjetas de fuerza, dirección y SAREMAS+ muestran un candado en lugar de iniciar la prueba.
- **Macrociclos:** el botón "Exportar a Excel" también queda con candado.
- **Rutas:** si se entra por URL a una pantalla bloqueada, la app vuelve al inicio y muestra la hoja.

**La hoja "Mejora tu plan":**
- Muestra la funcionalidad y los planes que la incluyen, con su precio.
- El botón **"Solicitar cambio de plan"** crea un ticket de soporte (categoría *Suscripción*) que el equipo atiende desde el back office.

## Funcionalidades disponibles (back office → Funciones por rol)

Antes de armar los planes, el administrador decide qué funcionalidades del catálogo están
**disponibles** en la app (`PUT /api/v1/features/{key}/availability` con `{ "available": false }`,
solo rol Admin; se guarda en la tabla `FeatureAvailability`, sin fila = disponible).

- Una funcionalidad **apagada** no se ofrece en ningún plan, la API la rechaza (`[RequireFeature]`)
  y en `GET /api/v1/features/me` llega con `hidden: true`: la app no la muestra (ni con candado).
- Las fijas (`isCore`) no se pueden apagar.
- `GET /api/v1/features/catalog` incluye `available` en cada funcionalidad.
- La disponibilidad se lee en memoria por 30 s; al cambiarla se renueva.
