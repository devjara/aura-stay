# Program.cs y arranque · notas técnicas

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Program.cs`](../../../src/AuraStay.Web/Program.cs)

#### `Program.Main()`

En `builder.WebHost.UseStaticWebAssets();`:

Lo que genera la compilación (el CSS aislado de los componentes,
`_framework/blazor.web.js`) no vive en wwwroot: ASP.NET lo busca
en obj y en los paquetes, pero solo en Development. Sin esto,
UAT arrancado con `dotnet run` sirve la página sin Blazor. Una
app publicada ya los tiene copiados y esto no hace nada.

En `options.DetailedErrors = builder.Environment.IsDevelopment();`:

Solo en desarrollo: el hub admite circuitos anónimos (portal
del huésped) y el detalle de una excepción no puede llegarle
a un desconocido.

En `var environmentSuffix = builder.Environment.IsDevelopment() || builder.Environment.IsProduction()`:

Claves de Data Protection: con ellas se cifran la cookie de
sesión del personal, el token del portal del huésped y el estado
que viaja del prerender al circuito.

Sin configurarlas, según cómo se despliegue (servicio de Windows,
IIS sin perfil, contenedor) quedan en memoria o en una carpeta
temporal: cada reinicio cierra todas las sesiones, y dos
instancias no se entienden. Por eso se fija el nombre de la app y
una carpeta (DataProtection:KeysPath, por omisión App_Data/keys,
fuera de git). En Windows además se cifran en disco con DPAPI de la
máquina; para varias instancias o para mover las claves de
servidor hace falta un certificado (ProtectKeysWithCertificate).

Perder esta carpeta no rompe datos guardados: solo obliga a todos
a volver a iniciar sesión, a pedir PIN nuevo y a cargar otra vez el
sello de facturación y los secretos de los webhooks. Por eso los mensajes
NO se cifran con estas claves: perderlas dejaría ilegible el
historial. El cifrado en reposo de la base es cosa de SQL Server
(TDE y respaldos cifrados).

Un ambiente intermedio (UAT) corre en la misma máquina que el de
desarrollo, y las cookies de localhost no distinguen el puerto:
con el mismo nombre, entrar en uno cerraría la sesión del otro.
Por eso lleva su propio sufijo en la carpeta de claves, en el
nombre de la app (que también nombra la cookie antifalsificación)
y en la cookie de sesión. Lo decide el ambiente y no un ajuste:
la única configuración que cambia entre ambientes es la base.
Desarrollo y producción se quedan sin sufijo.

En `var consoleTool =`:

── Persistencia ──

El ITenantContext va antes del DbContext porque los filtros
globales del modelo lo consumen.

Dos implementaciones, y la elige el modo de arranque y no la
configuracion. Las herramientas de consola corren sin peticion y
sin sesion, asi que con el contexto de sesion no verian ninguna
fila y no podrian sembrar; y a la inversa, un interruptor de
"ver todo" que se pudiera activar en caliente, por configuracion
o por una cabecera, seria la forma mas silenciosa de anular el
aislamiento multi-propiedad.

En `builder.Services.AddSingleton<SecurityStampInterceptor>();`:

Sin estado, asi que singleton. Lo resuelve el AddDbContext de
abajo por la sobrecarga que recibe el proveedor de servicios.

En `builder.Services.AddDbContextFactory<AppDbContext>(ConfigureDb, ServiceLifetime.Scoped);`:

── Un contexto aparte para quien consulta fuera del turno de la
   pantalla ──

`AddDbContext` da un contexto scoped, y en Blazor Server eso es
uno por circuito: el mismo para la pagina y para todo lo que
viva en el layout. La campana de la barra superior consulta por
su cuenta -al iniciar, cada 60 s y cuando el huesped escribe-,
asi que antes o despues cae en medio de una consulta de la
pagina y EF levanta «A second operation was started on this
context instance». Pasaba de verdad: quedo anotado en la
bitacora del frontend al abrir Pagos.

La fabrica es `Scoped` y no `Singleton` a proposito: asi los
contextos que crea siguen resolviendo `ITenantContext` del
circuito. Con un ambito nuevo -el apaño de `CreateScope()`-
`SessionTenantContext` nace sin `PrincipalAccessor`, `PropertyId`
sale null y los filtros globales no fallan: devuelven cero
filas. Una campana vacia sin un solo error en el log es peor que
una campana desactualizada.

En `builder.Services`:

── Autenticacion: ASP.NET Core Identity con cookie HttpOnly ──

Cookie y no JWT en el navegador: en Blazor Server el estado vive
en el circuito, un token accesible desde JavaScript quedaria
expuesto a cualquier XSS, y dentro del circuito SignalR no hay
respuesta HTTP donde rotarlo. Los JWT y auth.RefreshTokens son
para las Minimal APIs publicas de las cuatro pieles.

AddIdentityCookies registra los tres esquemas de Identity -el de
aplicacion, el externo y el de segundo factor- y, sobre todo,
engancha SecurityStampValidator al evento OnValidatePrincipal de
la cookie de aplicacion. Ese enganche es lo que hace que
desactivar a alguien le cierre la sesion abierta.

En `var authCookieName = AuthService.CookieName + environmentSuffix;`:

«AuraStay.Auth» en desarrollo y producción; «AuraStay.Auth-UAT»
en UAT, para que las dos sesiones convivan en el mismo navegador.

En `options.AccessDeniedPath = "/access-denied";`:

Con sesion pero sin permiso: mandarlo al login no le
dice nada a quien ya ha entrado.

En `builder.Services`:

AddIdentityCore y no AddIdentity: la segunda monta tambien sus
esquemas de cookie por su cuenta, y los suyos ya los puso
AddIdentityCookies arriba con nuestras opciones. Identity entra
aqui como biblioteca -hasheo, bloqueo persistido, sello de
seguridad y proveedores de token- detras de nuestra pantalla.

En `builder.Services.Configure<PasswordHasherOptions>(options =>`:

600.000 iteraciones y no las 100.000 que trae Identity de serie.
Es el valor que ya usaba el hasher propio que esto sustituye, y
bajarlo al migrar seria debilitar el sistema mientras se le llama
blindarlo.

En `builder.Services.Configure<SecurityStampValidatorOptions>(options =>`:

Cada cuanto se recomprueba el sello contra la base. Media hora
es el valor de serie y es demasiado para un panel de hotel:
despedir a alguien tiene que surtir efecto en minutos. Cinco
minutos cuestan una consulta por sesion y por ventana.

En `builder.Services.AddSingleton<IAuthorizationPolicyProvider, ModulePolicyProvider>();`:

Permisos por modulo. Las politicas "module:{clave}:{nivel}" las
construye el proveedor a partir del nombre, y el manejador las
resuelve contra auth.AccessRoleGrants. La cache es singleton para
que invalidarla al guardar llegue a todas las sesiones.

En `builder.Services.AddCascadingAuthenticationState();`:

Hace llegar el usuario autenticado a AuthorizeRouteView y
AuthorizeView dentro del circuito.

En `builder.Services.AddSingleton<LoginThrottle>();`:

Singleton: los contadores de intentos tienen que ser los mismos
para toda la aplicacion. Si fuera scoped, cada circuito
empezaria de cero y el freno no frenaria nada.

En `builder.Services.AddScoped<PrincipalAccessor>();`:

Quien esta operando. PrincipalAccessor resuelve el principal una
sola vez por ambito -del HttpContext en una peticion, del
AuthenticationStateProvider dentro de un circuito- y de ahi beben
los dos que lo necesitan: SessionTenantContext para el alcance de
datos y SessionUser para el id que firma la bitacora de reservas
y los cobros.

En `builder.Services.AddScoped<BookingService>();`:

── Slices de dominio ──
El motor de cotización del alta es estático (BookingQuoteEngine):
no se registra.

En `builder.Services.AddScoped<BookingService>();`:

Reservaciones lee y escribe en SQL Server. La
vista inyecta IBookingStore, asi que pasar de uno a otro es esta
linea y nada mas.

Van dos lineas y no una porque hay DOS formas de pedirlo y tienen
que dar LA MISMA instancia: Reservaciones pide el contrato, y la
pantalla de Propiedad pide la clase para invalidarle la cache de
la propiedad al guardar. Con dos AddScoped independientes serian
dos objetos por circuito, y se invalidaria la cache del que no
cotiza: el fallo no daria ningun error, solo precios viejos.

En `builder.Services.AddScoped<PropertyService>();`:

Datos maestros del hotel. core.Properties es la raiz del
aislamiento, asi que no lleva filtro global: el servicio nombra
el PropertyId de la sesion de forma explicita.

En `builder.Services.AddScoped<CouponService>();`:

Cupones nace ya contra SQL y no pasa por un mock: core.PromoCodes
existe entera desde la migracion inicial, asi que no hay nada que
simular ni que migrar despues.

En `builder.Services.AddScoped<AddonService>();`:

Servicios premium, por el mismo motivo: core.Addons tiene todas
sus columnas desde la migracion inicial, PricingType incluida.
Esa columna estaba poblada y no la leia nadie, asi que el tipo de
cobro de un extra no se podia administrar: un desayuno por
huesped se cobraba como cargo unico.

En `builder.Services.AddScoped<UnitService>();`:

Inventario de unidades. Las cinco tablas —Units, Categories,
UnitImages, Amenities y UnitAmenities— existen enteras desde la
migracion inicial y las ocho unidades estan sembradas; lo que no
habia era forma de crear una, renombrarla ni retirarla. Las
cinco pantallas anteriores solo las consumian.

En `builder.Services.AddScoped<PaymentService>();`:

Pagos y cortes. Scoped como los demás: lleva el AppDbContext del circuito,
y además SessionUser, porque cada cobro de recepción guarda quién lo tecleó.

En `builder.Services.AddScoped<CashShiftStore>();`:

Turnos y cortes de caja en `ops.CashShifts`. El almacén recibe la propiedad
explícita y el servicio pone la sesión y los permisos, como los pedidos.

En `builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Bookings.Services.ActiveBookingsExport>();`:

Padrón de reservas activas en CSV, el botón de Reservas para atender con
una hoja de cálculo si el sistema se cae.

En `builder.Services.AddSingleton<AuraStay.Web.Features.Configuration.Appearance.Services.BrandingCache>();`:

La marca del negocio (Configuración › Apariencia): su color y su logo en
lugar de los de AuraStay. La caché es singleton, como la de permisos: la
lee App.razor en cada página, antes de que haya circuito.

En `builder.Services.AddScoped<AuraStay.Web.Features.Configuration.Appearance.Services.BrandQrService>();`:

La pieza única de los QR con la marca: carta, placas, etiquetas y tickets.

En `builder.Services.AddScoped<StaffGoalStore>();`:

Metas del personal en `ops.StaffGoals`: almacén con contexto propio por
operación, servicio con sesión y permisos, y el estado de la pantalla.

En `builder.Services.AddHttpClient(IcalFeedSync.ClientName, c =>`:

La descarga de calendarios de OTA, con la misma barrera que los
webhooks: la URL la escribe quien conecta el feed, así que el
ConnectCallback solo abre sockets contra IPs públicas. Aquí sí se
siguen redirecciones (algunas OTAs redirigen su enlace), porque
cada salto vuelve a pasar por el ConnectCallback, y
SocketsHttpHandler nunca baja de https a http.

En `builder.Services.AddScoped<MenuService>();`:

Restaurantes, carta y reservas de mesa contra el esquema
restaurant (migracion RestaurantMenu). Los dos abren un contexto
por operacion y comprueban el permiso de Restaurante en el
servidor. La agenda de mesas lee los centros de la misma tabla
que la carta: una sola lista de restaurantes.

En `builder.Services.AddScoped<PublicMenuReader>();`:

La carta pública que abre el QR de la mesa (/menu/{id}). Sin
sesión y solo lectura: un restaurante concreto, activo, con lo
disponible hoy.

En `builder.Services.AddScoped<AuraStay.Web.Features.Services.Catalog.Services.ServiceCatalogService>();`:

Catálogo propio de servicios (ops.ServiceCatalogItems): spa,
asistencia y mantenimiento. Atención al huésped lo lee junto con
la carta; verlo pide Reservaciones y cambiarlo, Tarifas · editar.

En `builder.Services.AddScoped<LuggageService>();`:

Guardaequipaje NFC/QR, contra el esquema ops. Nacio como mock
porque no habia tabla ninguna; la migracion
LuggageStorageTables las creo y esto ya lee y escribe en ellas.

Scoped, y no solo por el DbContext: el estado del lector NFC y
de la impresora NO se persiste —son aparatos de ESTE mostrador,
y guardarlos haria que pausar el lector en recepcion lo pausara
tambien en el bar—, asi que vive en el servicio y dura lo que
dura el circuito.

En `builder.Services.AddScoped<LostPropertyService>();`:

Objetos perdidos, contra ops.LostItems. Las reglas viven en
LostPropertyRules.

En `builder.Services.AddHttpClient(WebhookSender.ClientName, c => c.Timeout = WebhookSender.Timeout)`:

Centro de notificaciones, contra notify.* y contra n8n de verdad.

El cliente de webhooks NO sigue redirecciones y su ConnectCallback
solo abre sockets contra IPs publicas: la URL la escribe quien da
de alta el endpoint, y sin esa barrera el servidor se podria
apuntar contra localhost, la red del hotel o los metadatos de la
nube. Se comprueba al conectar y no antes, para que un DNS que
cambia de respuesta no se cuele entre la comprobacion y el envio.

En `builder.Services.AddScoped<HardwareService>();`:

Dispositivos. Los tags NO tienen tabla propia: son ops.LuggageTags,
la misma del guardaequipaje, y su "en uso" se deduce de los folios
abiertos igual que alli. Dos inventarios del mismo objeto fisico
acabarian contradiciendose.

En `builder.Services.AddScoped<StaffAccessService>();`:

Usuarios y roles, sobre auth.Users y con UserManager: las cuentas
pasan por los validadores, el hash y la rotacion del sello.

En `builder.Services.TryAddSingleton(TimeProvider.System);`:

Insumos y almacén, contra ops.SupplyItems y ops.SupplyMovements.

En `builder.Services.AddScoped<SupplyCountStore>();`:

Conteos físicos en `ops.SupplyCounts`: el lote entero en una
transacción, con el mismo patrón almacén/servicio que caja.

En `builder.Services.AddSingleton<IChatBroadcaster, InMemoryChatBroadcaster>();`:

Chat de Atención al huésped (guestcarechat.md). El repartidor es
singleton porque une circuitos distintos: el panel y el portal.
Con varias instancias se cambia por uno sobre Redis o Azure
SignalR. El almacén es SQL; MongoDB solo entra si la prueba de
carga lo justifica.

En `builder.Services.AddScoped<GuestCareAlertService>();`:

Lo que el huésped pide entra al centro de notificaciones por
aquí, para que la campana del panel suene y lo recuerde.

En `builder.Services.AddScoped<AuraStay.Web.Features.Services.GuestCare.Services.GuestOrderStore>();`:

Scoped y no singleton: ya no guarda pedidos en memoria, los lee
y los escribe en `ops.ServiceOrders` con el contexto del ámbito.

En `builder.Services.AddScoped<RateRuleService>();`:

Reglas de tarifa contra core.RateRules.
Scoped como los demas, y por un motivo extra: lleva una
instantanea de reglas y unidades que dura el circuito, porque
resolver "quien cobra esta noche" se pregunta una vez por noche.

En `builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Pricing.Services.PricingCatalog>();`:

Extras y cupones del simulador de Tarifas, de core.Addons y
core.PromoCodes: los mismos que ve el alta.

En `builder.Services.AddScoped<ManualBlockStore>();`:

Disponibilidad, Bloqueos manuales y el simulador de tarifas leen
SQL: reservas por IBookingStore, bloqueos y retenciones web por
ManualBlockStore. Los tres comparten AvailabilityService, así
que un bloqueo liberado en una pantalla se ve en las otras.

En `options.IdleTimeout = TimeSpan.FromMinutes(30);`:

Adjust timeout as needed

En `var passwordSwitch = Array.IndexOf(args, "--set-password");`:

`dotnet run -- --set-password <correo> <contrasena>` fija una
contrasena y termina.

Por consola y no por una ruta web, y sin ninguna contrasena por
defecto en el repositorio: las cuentas nacen sin contrasena (NULL), que no
verifica nunca, asi que la primera credencial real la pone quien
administra la instalacion y no llega a estar escrita en el
codigo ni en el historial de Git.

En `if (args.Contains("--migrate"))`:

Aplica las migraciones y termina. Lo corre el contenedor `migrate` de cada
cliente antes de levantar la aplicación; ver [Un contenedor por cliente](../../docker.md).

En `app.MapHealthChecks("/health")`:

Dice que la aplicación responde. No consulta la base: un corte de SQL no debe
reiniciar los contenedores de todos los clientes a la vez.

En `var setupSwitch = Array.IndexOf(args, "--setup");`:

`dotnet run -- --setup "<negocio>" <correo> <contrasena>` deja
una base LIMPIA lista para entrar: migra, crea la propiedad, su
administrador y el usuario de sistema, y fija la contrasena.

Es la unica forma de preparar una base: desde el 9 de diciembre
de 2026 no hay semilla. Es lo que necesitan desarrollo local, dev,
UAT y cualquier instalacion real. Si
la base ya tiene una propiedad no toca nada.

En `app.UseForwardedHeaders();` · 15 de diciembre de 2026:

Dev y UAT corren como servicio de Windows con Kestrel escuchando solo en `localhost` (`DEV_URLS` es `http://localhost:5152`), con un proxy o túnel delante en la misma máquina. Sin esto, todas las peticiones llegaban desde `127.0.0.1`. Los límites de intentos del login (`AuthService`) y del PIN del portal (`GuestPortal`) van por IP, así que trataban a todos como una sola persona: cinco fallos de uno bloqueaban a los demás.

Con `XForwardedFor` y `XForwardedProto`, la IP y el esquema salen de las cabeceras del proxy. Por omisión `ForwardedHeadersOptions` solo se fía de loopback (`KnownProxies`), así que una conexión directa de fuera no puede falsear su IP con una cabecera. En IIS (producción) el módulo de ASP.NET Core ya da la IP real y la cabecera se ignora, porque la conexión no viene de loopback.

Va primero en el pipeline, antes de HSTS y de la redirección a HTTPS, para que todo lo de después vea el esquema y la IP reales. **Comprobado el 16 de diciembre de 2026:** hoy no hay proxy ni túnel. Los servicios `AuraStay-DEV` y `AuraStay-UAT` escuchan solo en `localhost` (5152 y 5162), y en la máquina no corre nada que los publique fuera; solo está el runner de GitHub Actions que los despliega. Todas las visitas salen de la propia máquina, así que la IP `127.0.0.1` es la real. Si algún día se pone un túnel delante, la IP del visitante llega sin tocar nada, siempre que el túnel mande `X-Forwarded-For` y se conecte por loopback.

En `if (!app.Environment.IsDevelopment())`:

Configure the HTTP request pipeline.

En `app.UseHsts();`:

The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.

En `app.Use(async (context, next) =>`:

── Cabeceras de seguridad ──

En `headers["X-Content-Type-Options"] = "nosniff";`:

El navegador respeta el Content-Type declarado en vez de
adivinarlo. Sin esto, un archivo subido puede acabar
ejecutandose como script.

En `headers["X-Frame-Options"] = "DENY";`:

Nadie incrusta el panel en un iframe: evita que una pagina
ajena lo superponga invisible y recoja los clics del
personal (clickjacking) sobre el formulario de acceso.

En `headers["Referrer-Policy"] = "no-referrer";`:

La URL del panel no viaja a sitios externos. Las rutas
llevan identificadores de reservas y de huespedes.

En `headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";`:

Permisos de dispositivo que el panel no usa.

En `if (context.Request.Path.StartsWithSegments("/login")`:

El login no se guarda en cache ni en el historial: en un
equipo compartido de recepcion, el boton "atras" no debe
repintar un formulario con datos.

En `app.UseAuthentication();`:

Autenticacion antes de autorizacion, y las dos antes del
antiforgery y de los endpoints.

En `app.MapGet("/menu/{venueId:guid}/pdf", async (Guid venueId, HttpContext http,`:

El PDF de la carta: lo abre el huésped desde la carta pública,
sin sesión, y el personal desde el panel. Las reglas de quién ve
cuál están en MenuPdfEndpoint. Sin caché compartida: la dirección
lleva ?v= con la hora de subida, y un PDF sustituido no debe
quedarse en un proxy.

En `var disposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline");`:

inline: se abre en el visor del teléfono en lugar de
descargarse, y si se guarda, se guarda con su nombre.

En `app.MapGet("/branding/{propertyId:guid}/logo/{variant}", async (Guid propertyId, string variant,`:

El logo del negocio. Sin sesión: lo ven el huésped y la carta del
QR, y un logo no es un secreto. Caché pública de un día: la
dirección lleva ?v= con la hora de subida, así que un logo nuevo
es otra dirección y nadie se queda con el viejo.

En `app.MapGet("/api/ical/{unitId:guid}/{token}.ics", async (Guid unitId, string token, HttpContext http,`:

El calendario que leen las OTAs. Sin sesión: lo protege el token
de la unidad, y un token equivocado da 404 igual que una unidad
que no existe, para no confirmar cuál es cuál. Sin caché
compartida: una reserva nueva tiene que verse en la próxima
lectura de la OTA.

En `app.MapRazorComponents<App>()`:

RequireAuthorization aqui y no una politica de respaldo global:
una politica de respaldo alcanzaria tambien a los endpoints de
MapStaticAssets, y el login se serviria sin CSS ni iconos.
Asi solo las paginas exigen sesion, y /login la salta con su
[AllowAnonymous].

El hub del circuito (/_blazor) sí se abre sin sesión: el portal
del huésped (/guest/{unidad}) es interactivo y anónimo. No
destapa el panel, porque dentro del circuito AuthorizeRouteView
vuelve a comprobar el [Authorize] de cada página. Que ninguna
página routable se quede sin [Authorize] o [AllowAnonymous] lo
vigila RouteAuthorizationTests.
