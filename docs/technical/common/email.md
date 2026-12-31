# Common/Email · notas técnicas

El correo sale por **Resend** desde el 14 de diciembre de 2026. Cada propiedad
firma de una de dos formas:

- **Sin dominio propio** (por omisión): con el de AuraStay, por ejemplo
  `"Aura Cabañas" <aura-cabanas@correo.aurastay.com>`, y con *reply-to* a la
  dirección que ponga la propiedad.
- **Con su dominio**, por ejemplo `"Aura Cabañas" <reservas@aura-cabanas.mx>`,
  en cuanto Resend lo verifica. Mientras falte el DNS sigue saliendo con el de
  AuraStay: un correo desde un dominio sin verificar lo rechaza Resend o cae
  en spam.

Por qué Resend, y no SES, Postmark o SMTP, está en el apartado 95 de la
bitácora. El proveedor queda detrás de `IEmailTransport` y
`IEmailDomainRegistry`: cambiarlo es escribir otra clase.

## Cómo fluye un correo

La configuración visual está en Configuración › Avisos, pestaña «Correo del alojamiento» (`/configuration/notifications`). `PropertyEmailPanel` llama al contrato existente `PropertyEmailService`; `PropertyEmailEditor` presenta el remitente, respuesta, dirección local, dominio y registros DNS. Usa el permiso de consulta/edición de Notificaciones y comprueba edición/ocupación antes de invocar los comandos. La retirada requiere confirmación. Sin `SendsForReal`, no permite conectar ni comprobar dominios; guardar el remitente sigue disponible.

Los registros DNS conservan el valor completo, seleccionable y con salto de línea para cadenas largas. Se distingue el dominio verificado del remitente efectivo mientras la verificación está pendiente. No se muestran claves del proveedor ni se añade un envío de prueba desde esta sección. Los correos al huésped tienen su propia pestaña desde el 26 de diciembre de 2026; ver «Correos al huésped» en [notifications.md](../modules/notifications.md).

1. Quien lo origina (la invitación al personal, la recuperación de contraseña,
   los avisos al equipo y los correos al huésped) llama a `EmailOutbox.EnqueueAsync()`. El correo queda en
   `notify.EmailMessages` como `queued`, ya redactado y con su remitente.
2. `EmailDispatchService` pasa cada 15 segundos y entrega lo que toca con
   `EmailDispatcher`.
3. Resend avisa por webhook (`POST /api/webhooks/resend`) de entregados,
   rebotes y quejas. `EmailEventHandler` actualiza la fila y, si rebotó de
   forma definitiva o lo marcaron como spam, suprime la dirección en
   `notify.EmailSuppressions`.

## Configuración

Sección `Email`:

| Clave | Qué es |
|---|---|
| `ResendApiKey` | **Secreto.** Vacía = los correos no salen: `LogEmailTransport` los da por enviados y los escribe en el log |
| `WebhookSecret` | **Secreto.** El `whsec_…` del webhook en Resend. Vacío = todo aviso se rechaza con 401 |
| `PlatformDomain` | El dominio de AuraStay, verificado en Resend: `correo.aurastay.com`. Ninguna propiedad lo puede reclamar como suyo |
| `SupportAddress` | A dónde nos escriben los clientes desde el panel, por ejemplo para pedir su PDF. Vacía = la solicitud se guarda y no llega correo |
| `PublicBaseUrl` | La raíz del panel en ese ambiente, para los enlaces. Vacía = no se mandan correos con enlace |
| `TestInboxUrl` | El buzón de pruebas de la propia máquina: `http://localhost:8025`. Solo en desarrollo y sin clave de Resend |
| `PollInterval` | Cada cuánto mira el worker la bandeja. Por omisión, 15 s |

Dónde se pone:

- **Local:** `appsettings.Development.json` trae `PlatformDomain =
  correo.aurastay.test`, `PublicBaseUrl = https://localhost:7201` y
  `TestInboxUrl = http://localhost:8025`. Sin clave, el correo va al buzón de
  pruebas. Si además se vacía `TestInboxUrl`, se escribe en el log **con su
  cuerpo**, enlace incluido. Para enviar de verdad:
  `dotnet user-secrets set "Email:ResendApiKey" "re_…" --project src/AuraStay.Web`.
- **Dev y UAT:** `deploy-service.yml` los pasa al servicio como
  `Email__ResendApiKey`, `Email__WebhookSecret`, `Email__PlatformDomain` y
  `Email__PublicBaseUrl`. Salen de:
  - secretos de GitHub `DEV_RESEND_API_KEY`, `DEV_RESEND_WEBHOOK_SECRET`,
    `UAT_RESEND_API_KEY` y `UAT_RESEND_WEBHOOK_SECRET`;
  - variables `DEV_PUBLIC_URL`, `UAT_PUBLIC_URL` y `EMAIL_PLATFORM_DOMAIN`.

  En dev, sin esas variables, la dirección pública es la de `DEV_URLS` y el
  dominio, `correo.aurastay.test`: así el buzón de pruebas funciona sin
  configurar nada. Si falta algún otro, el despliegue avisa con un *warning* y sigue.
- **Producción (IIS):** como con Cloudinary, se ponen a mano en las variables
  del sitio.

**Ojo con dev:** el servicio de dev corre con `ASPNETCORE_ENVIRONMENT =
Development` y lee `appsettings.Development.json`. Por eso `PublicBaseUrl`
siempre se pasa desde el despliegue (si no, los enlaces apuntarían a
`localhost`). Por eso también `LogEmailTransport` decide si escribe el cuerpo
según la URL pública (`IsLocal`) y no según el ambiente: en un servidor, el
cuerpo lleva enlaces para fijar contraseñas y no debe quedar en el log.

## Buzón de pruebas (Mailpit) · 28 de diciembre de 2026

Recibe los correos completos, con su diseño y sus enlaces, y no se los entrega a nadie. Sirve para la demo y para revisar plantillas antes de tener Resend.

```bash
docker compose -f deploy/docker/mailpit.yml up -d
docker compose -f deploy/docker/mailpit.yml down
```

Se lee en `http://localhost:8025`, o desde Avisos › Correos al huésped, «Abrir el buzón de pruebas».

- **Recursos:** hasta 96 MB de memoria y un cuarto de núcleo. En reposo usa unos 7 MB.
- **Guarda** los últimos 300 correos. Al reiniciar el contenedor se vacía; el historial de AuraStay se conserva.
- **Con Docker cerrado,** los correos esperan en la bandeja con los reintentos normales. Al quinto intento, unas dos horas y media después, quedan como fallidos.
- **Una sola base, varias aplicaciones:** si DEV y una copia local corren a la vez, cualquiera de las dos puede entregar el correo.

## Puesta en marcha en Resend (una vez)

1. Crear la cuenta y una clave con permiso de envío y de dominios.
2. Dar de alta el dominio de AuraStay (el de `PlatformDomain`, mejor un
   subdominio solo para esto) y poner en su DNS los registros que da Resend:
   SPF, DKIM y el MX de rebotes. Añadir un DMARC (`_dmarc`, al menos `p=none`).
3. Crear el webhook a `https://<panel>/api/webhooks/resend` con los eventos
   `email.delivered`, `email.delivery_delayed`, `email.bounced`,
   `email.complained` y `email.failed`, y guardar su secreto.
4. Comprobar con mail-tester.com y con «Mostrar original» en Gmail que SPF,
   DKIM y DMARC dicen PASS.

## [`Common/Email/EmailSenderRules.cs`](../../../src/AuraStay.Web/Common/Email/EmailSenderRules.cs)

### `EmailSenderRules.Resolve()`

El dominio propio solo cuenta con `DomainStatus = Verified`. Cualquier otro
estado firma con el de AuraStay y el nombre corto de la propiedad
(`PlatformLocalPart`, del `Slug`).

### `EmailSenderRules.NormalizeDomain()`

Acepta el dominio como lo pegaría cualquiera (`https://Hotel.MX/contacto`) y
lo deja en ASCII (`IdnMapping`: `cabañas.mx` → `xn--cabaas-zwa.mx`). Rechaza
el de AuraStay y sus subdominios: una propiedad no puede firmar como otra
desde el dominio compartido.

### `EmailSenderRules.DisplayName()`

Siempre entre comillas, sin `"`, `\`, `<`, `>`, y con los saltos de línea
convertidos en espacio. Un nombre de propiedad no puede inyectar cabeceras.

## [`Common/Email/ResendClient.cs`](../../../src/AuraStay.Web/Common/Email/ResendClient.cs)

### `ResendClient`

HTTP directo y no el SDK: son cuatro llamadas y así no entra otra
dependencia. Es a la vez `IEmailTransport` e `IEmailDomainRegistry`.

### `ResendClient.SendAsync()`

- Manda `Idempotency-Key` con el `Id` de la fila: si el worker se cae entre
  enviar y guardar, el reintento no duplica el correo.
- **Se reintenta** un 429, un 408 o un 5xx, y también la falta de conexión.
  **No se reintenta** un 4xx (dominio sin verificar, dirección mala):
  fallaría igual.
- La etiqueta `kind` deja filtrar en el panel de Resend por tipo de correo.

## [`Common/Email/TestInboxTransport.cs`](../../../src/AuraStay.Web/Common/Email/TestInboxTransport.cs)

### `TestInboxTransport`

Usa la API HTTP de Mailpit (`POST /api/v1/send`) y no SMTP: basta un puerto y no entra otra dependencia. El id que guarda empieza por `inbox-`; con él, el historial enseña «Buzón de pruebas» y no «Enviado».

### `EmailOptions.TestInbox`

Los correos llevan enlaces para fijar contraseñas y el buzón no pide clave. Por eso solo vale una dirección de la propia máquina (`IsLoopback`), el contenedor publica el puerto únicamente en `127.0.0.1` y `Program.cs` borra la dirección fuera de `Development`. Con clave de Resend, el buzón no se usa.

## [`Common/Email/EmailOutbox.cs`](../../../src/AuraStay.Web/Common/Email/EmailOutbox.cs)

### `EmailOutbox` · un contexto por operación · 15 de diciembre de 2026

Recibe `IDbContextFactory<AppDbContext>`. `BrandAsync` y `EnqueueAsync` abren cada uno su contexto, y `EnqueueAsync` guarda **solo su correo**. Antes guardaba con el contexto del circuito y se llevaba de paso cualquier cambio pendiente de quien lo llamaba. Nadie dependía de eso: `PasswordLinkService` y `StaffAccessService` guardan lo suyo antes de encolar.

### `EmailOutbox.EnqueueAsync()`

Guarda el correo **ya redactado y con su remitente**. Si la propiedad cambia
de dominio después, lo que ya estaba en la bandeja sale como se redactó.

Lee con `IgnoreQueryFilters()` y la propiedad explícita: se llama también sin
sesión (la recuperación de contraseña es anónima), y ahí el filtro de
propiedad lo vaciaría todo.

#### `dedupKey` · 26 de diciembre de 2026

Opcional. Va a `EmailMessages.DedupKey`, con índice único filtrado: el segundo
intento de encolar el mismo correo falla en la base, aunque dos pasadas
coincidan. Lo usan los correos al huésped. Está antes de `ct` en la firma, así
que quien pasa el token sin clave escribe `ct: ct`.

### `EmailOutbox.BrandAsync()`

El logo del panel es una ruta relativa (`/branding/…`); en el correo se
vuelve absoluta con `PublicBaseUrl`. `EmailTemplates` solo pinta logos
`https`, así que en local (`https://localhost`) sale, pero el cliente de
correo no lo podrá cargar.

## [`Common/Email/EmailDispatcher.cs`](../../../src/AuraStay.Web/Common/Email/EmailDispatcher.cs)

### `EmailDispatchService.ExecuteAsync()` · 15 de diciembre de 2026

Una pasada fallida solo deja pasar el apagado (`when (!stoppingToken.IsCancellationRequested)`). Cualquier otra cancelación, como un tiempo agotado de Resend que se escapara, se registra y se reintenta en la siguiente vuelta, en lugar de detener la aplicación. El porqué está en `docs/technical/modules/ical-sync.md`, en `IcalAutoSyncService`.

### `EmailDispatcher.Backoff()`

1 min, 5 min, 30 min y 2 h. Al quinto intento fallido (`MaxAttempts`), el
correo queda `failed`.

### `EmailDispatchService`

Un solo worker por proceso, sin reclamar filas: hay un proceso por ambiente.
Si algún día hay varios, la clave de idempotencia evita duplicados en Resend
durante 24 h, pero convendría reclamar con `UPDATE … OUTPUT`.

## [`Common/Email/EmailWebhook.cs`](../../../src/AuraStay.Web/Common/Email/EmailWebhook.cs)

### El endpoint `POST /api/webhooks/resend` (en `Program.cs`) · 15 de diciembre de 2026

El cuerpo se acota a 256 KB **antes** de leerlo, con `IHttpMaxRequestBodySizeFeature`. Antes solo se miraba `Content-Length`; un envío por partes (chunked), que no trae esa cabecera, se leía entero en memoria antes de comprobar el tamaño, y el único límite real era el de Kestrel, de unos 30 MB. Como es anónimo y la firma se comprueba después de leer, cualquiera podía forzar esas lecturas. Si se pasa del tope, responde 413.

### `WebhookSignature`

Resend firma con el esquema de Svix: HMAC-SHA256 de `id.timestamp.cuerpo` con
el secreto en base64 tras `whsec_`. Puede llegar más de una firma separada por
espacio (cuando se rota el secreto). Se rechaza lo que tenga más de 5 minutos,
para que no se pueda reenviar un aviso capturado.

### `EmailEventHandler.ApplyAsync()`

Solo suprime con un rebote **definitivo** (`bounce.type` distinto de
`Transient`) o con una queja. Un buzón lleno no debe dejar a nadie sin sus
correos para siempre.

Un aviso de un correo que no está en la bandeja (de otro ambiente que comparte
cuenta, o ya borrado) responde 200 igualmente: si respondiera error, Resend lo
reintentaría durante días.

## [`Common/Email/EmailTemplates.cs`](../../../src/AuraStay.Web/Common/Email/EmailTemplates.cs)

HTML de tablas con estilos en línea: es lo único que respetan todos los
clientes de correo. Siempre va con versión de texto plano, que además ayuda a
no caer en spam.

Escapa con `HtmlEncoder.Create(UnicodeRanges.All)` y no con
`WebUtility.HtmlEncode`, que convierte las vocales acentuadas en entidades
numéricas.

El color de la propiedad solo entra si es `#RRGGBB`; si no, va el teal de
AuraStay. Así un valor raro no puede meter CSS.

## Pruebas

En `tests/AuraStay.Tests/Email/`:

- `EmailSenderRulesTests`, `EmailTemplatesTests` y `WebhookSignatureTests`:
  reglas puras.
- `ResendClientTests`: el cliente contra un `HttpMessageHandler` falso. Qué
  manda, cuándo reintenta y cómo lee los registros DNS.
- `TestInboxTransportTests`: el buzón de pruebas contra un servidor falso, y
  cuándo se puede usar.
- `EmailDeliverySqlTests`: la bandeja, el worker con `FakeTimeProvider`, los
  avisos de entrega y el dominio propio de la propiedad, contra SQL Server.
  Usa direcciones con un sufijo propio de la corrida y lo borra al terminar.
  Los dos correos que comparan el orden de entrega se encolan con un segundo
  de diferencia: con el mismo `NextAttemptAtUtc` el orden no está garantizado.
