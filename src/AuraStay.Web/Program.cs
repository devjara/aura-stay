using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Persistence.Interceptors;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Components;
using AuraStay.Web.Features.Auth.Identity;
using AuraStay.Web.Features.Auth.Services;
using Microsoft.AspNetCore.Identity;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using AuraStay.Web.Features.Hospitality.Coupons.Services;
using AuraStay.Web.Features.Hospitality.Addons.Services;
using AuraStay.Web.Features.Hospitality.Properties.Services;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Events.Agenda.Services;
using AuraStay.Web.Features.Events.Leads.Services;
using AuraStay.Web.Features.Hospitality.IcalSync.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using AuraStay.Web.Features.Hospitality.Units.Services;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Restaurant.TableBookings.Services;
using AuraStay.Web.Features.Luggage.Storage.Services;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Devices.Registry.Services;
using AuraStay.Web.Features.Admin.Roles.Services;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.Extensions.DependencyInjection.Extensions;
using BlazorColorPicker;

namespace AuraStay.Web
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Lo que genera la compilación (el CSS aislado de los componentes,
            // `_framework/blazor.web.js`) no vive en wwwroot: ASP.NET lo busca
            // en obj y en los paquetes, pero solo en Development. Sin esto,
            // UAT arrancado con `dotnet run` sirve la página sin Blazor. Una
            // app publicada ya los tiene copiados y esto no hace nada.
            builder.WebHost.UseStaticWebAssets();

            builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddCircuitOptions(options =>
            {
                // Solo en desarrollo: el hub admite circuitos anónimos (portal
                // del huésped) y el detalle de una excepción no puede llegarle
                // a un desconocido.
                options.DetailedErrors = builder.Environment.IsDevelopment();
            });

            // Claves de Data Protection: con ellas se cifran la cookie de
            // sesión del personal, el token del portal del huésped y el estado
            // que viaja del prerender al circuito.
            //
            // Sin configurarlas, según cómo se despliegue (servicio de Windows,
            // IIS sin perfil, contenedor) quedan en memoria o en una carpeta
            // temporal: cada reinicio cierra todas las sesiones, y dos
            // instancias no se entienden. Por eso se fija el nombre de la app y
            // una carpeta (DataProtection:KeysPath, por omisión App_Data/keys,
            // fuera de git). En Windows además se cifran en disco con DPAPI de la
            // máquina; para varias instancias o para mover las claves de
            // servidor hace falta un certificado (ProtectKeysWithCertificate).
            //
            // Perder esta carpeta no rompe datos guardados: solo obliga a todos
            // a volver a iniciar sesión y a pedir PIN nuevo. Por eso los mensajes
            // NO se cifran con estas claves: perderlas dejaría ilegible el
            // historial. El cifrado en reposo de la base es cosa de SQL Server
            // (TDE y respaldos cifrados).
            //
            // Un ambiente intermedio (UAT) corre en la misma máquina que el de
            // desarrollo, y las cookies de localhost no distinguen el puerto:
            // con el mismo nombre, entrar en uno cerraría la sesión del otro.
            // Por eso lleva su propio sufijo en la carpeta de claves, en el
            // nombre de la app (que también nombra la cookie antifalsificación)
            // y en la cookie de sesión. Lo decide el ambiente y no un ajuste:
            // la única configuración que cambia entre ambientes es la base.
            // Desarrollo y producción se quedan sin sufijo.
            var environmentSuffix = builder.Environment.IsDevelopment() || builder.Environment.IsProduction()
                ? ""
                : "-" + builder.Environment.EnvironmentName;
            var keysPath = builder.Configuration["DataProtection:KeysPath"]
                ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys" + environmentSuffix);
            var dataProtection = builder.Services.AddDataProtection()
                .SetApplicationName("AuraStay" + environmentSuffix)
                .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
            if (OperatingSystem.IsWindows()) dataProtection.ProtectKeysWithDpapi(protectToLocalMachine: true);
            builder.Services.AddColorPicker();
            builder.Services.AddSingleton<AppState>();
            builder.Services.AddScoped<StateService>();
            builder.Services.AddScoped<IActionService, ActionService>();
            builder.Services.AddWMBOS();
            builder.Services.AddWMBSC();
            builder.Services.AddScoped<MenuDataService>();
            builder.Services.AddScoped<NavScrollService>();
            builder.Services.AddScoped<SessionService>();
            builder.Services.AddScoped<ScriptLoaderService>();
            // ── Persistencia ──
            //
            // El ITenantContext va antes del DbContext porque los filtros
            // globales del modelo lo consumen.
            //
            // Dos implementaciones, y la elige el modo de arranque y no la
            // configuracion. Las herramientas de consola corren sin peticion y
            // sin sesion, asi que con el contexto de sesion no verian ninguna
            // fila y no podrian sembrar; y a la inversa, un interruptor de
            // "ver todo" que se pudiera activar en caliente, por configuracion
            // o por una cabecera, seria la forma mas silenciosa de anular el
            // aislamiento multi-propiedad.
            var consoleTool =
                args.Contains("--seed") || args.Contains("--set-password") || args.Contains("--setup");

            if (consoleTool)
            {
                builder.Services.AddScoped<ITenantContext, SystemTenantContext>();
            }
            else
            {
                builder.Services.AddScoped<ITenantContext, SessionTenantContext>();
            }

            // Sin estado, asi que singleton. Lo resuelve el AddDbContext de
            // abajo por la sobrecarga que recibe el proveedor de servicios.
            builder.Services.AddSingleton<SecurityStampInterceptor>();

            void ConfigureDb(IServiceProvider services, DbContextOptionsBuilder options) =>
                options
                    .UseSqlServer(
                        builder.Configuration.GetConnectionString("AuraStay"),
                        sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core"))
                    .AddInterceptors(services.GetRequiredService<SecurityStampInterceptor>());

            builder.Services.AddDbContext<AppDbContext>(ConfigureDb);

            // ── Un contexto aparte para quien consulta fuera del turno de la
            //    pantalla ──
            //
            // `AddDbContext` da un contexto scoped, y en Blazor Server eso es
            // uno por circuito: el mismo para la pagina y para todo lo que
            // viva en el layout. La campana de la barra superior consulta por
            // su cuenta -al iniciar, cada 60 s y cuando el huesped escribe-,
            // asi que antes o despues cae en medio de una consulta de la
            // pagina y EF levanta «A second operation was started on this
            // context instance». Pasaba de verdad: quedo anotado en la
            // bitacora del frontend al abrir Pagos.
            //
            // La fabrica es `Scoped` y no `Singleton` a proposito: asi los
            // contextos que crea siguen resolviendo `ITenantContext` del
            // circuito. Con un ambito nuevo -el apaño de `CreateScope()`-
            // `SessionTenantContext` nace sin `PrincipalAccessor`, `PropertyId`
            // sale null y los filtros globales no fallan: devuelven cero
            // filas. Una campana vacia sin un solo error en el log es peor que
            // una campana desactualizada.
            builder.Services.AddDbContextFactory<AppDbContext>(ConfigureDb, ServiceLifetime.Scoped);

            // ── Autenticacion: ASP.NET Core Identity con cookie HttpOnly ──
            //
            // Cookie y no JWT en el navegador: en Blazor Server el estado vive
            // en el circuito, un token accesible desde JavaScript quedaria
            // expuesto a cualquier XSS, y dentro del circuito SignalR no hay
            // respuesta HTTP donde rotarlo. Los JWT y auth.RefreshTokens son
            // para las Minimal APIs publicas de las cuatro pieles.
            //
            // AddIdentityCookies registra los tres esquemas de Identity -el de
            // aplicacion, el externo y el de segundo factor- y, sobre todo,
            // engancha SecurityStampValidator al evento OnValidatePrincipal de
            // la cookie de aplicacion. Ese enganche es lo que hace que
            // desactivar a alguien le cierre la sesion abierta.
            builder.Services
                .AddAuthentication(IdentityConstants.ApplicationScheme)
                .AddIdentityCookies();

            // «AuraStay.Auth» en desarrollo y producción; «AuraStay.Auth-UAT»
            // en UAT, para que las dos sesiones convivan en el mismo navegador.
            var authCookieName = AuthService.CookieName + environmentSuffix;

            builder.Services.ConfigureApplicationCookie(options =>
                {
                    options.Cookie.Name = authCookieName;
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.IsEssential = true;

                    options.LoginPath = "/login";
                    options.LogoutPath = "/logout";
                    // Con sesion pero sin permiso: mandarlo al login no le
                    // dice nada a quien ya ha entrado.
                    options.AccessDeniedPath = "/access-denied";
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.SlidingExpiration = true;
                    options.Events.OnRedirectToLogin = context =>
                    {
                        var expired = context.Request.Cookies.ContainsKey(authCookieName);

                        var target = context.RedirectUri;

                        if (expired)
                        {
                            target += (target.Contains('?', StringComparison.Ordinal) ? "&" : "?")
                                + "expired=true";
                        }

                        context.Response.Redirect(target);
                        return Task.CompletedTask;
                    };
                });

            // AddIdentityCore y no AddIdentity: la segunda monta tambien sus
            // esquemas de cookie por su cuenta, y los suyos ya los puso
            // AddIdentityCookies arriba con nuestras opciones. Identity entra
            // aqui como biblioteca -hasheo, bloqueo persistido, sello de
            // seguridad y proveedores de token- detras de nuestra pantalla.
            builder.Services
                .AddIdentityCore<User>(options =>
                {
                    options.User.RequireUniqueEmail = true;

                    options.SignIn.RequireConfirmedAccount = false;
                    options.SignIn.RequireConfirmedEmail = false;
                    options.SignIn.RequireConfirmedPhoneNumber = false;
                    options.Password.RequiredLength = PasswordPolicy.MinLength;
                    options.Password.RequiredUniqueChars = 1;
                    options.Password.RequireLowercase = false;
                    options.Password.RequireUppercase = false;
                    options.Password.RequireDigit = false;
                    options.Password.RequireNonAlphanumeric = false;
                    options.Lockout.MaxFailedAccessAttempts = 5;
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(1);
                    options.Lockout.AllowedForNewUsers = true;
                })
                .AddEntityFrameworkStores<AppDbContext>()
                .AddSignInManager<AuraStaySignInManager>()
                .AddClaimsPrincipalFactory<AuraStayClaimsFactory>()
                .AddPasswordValidator<AuraStayPasswordValidator>()
                .AddDefaultTokenProviders();

            // 600.000 iteraciones y no las 100.000 que trae Identity de serie.
            // Es el valor que ya usaba el hasher propio que esto sustituye, y
            // bajarlo al migrar seria debilitar el sistema mientras se le llama
            // blindarlo.
            builder.Services.Configure<PasswordHasherOptions>(options =>
            {
                options.IterationCount = 600_000;
            });

            // Cada cuanto se recomprueba el sello contra la base. Media hora
            // es el valor de serie y es demasiado para un panel de hotel:
            // despedir a alguien tiene que surtir efecto en minutos. Cinco
            // minutos cuestan una consulta por sesion y por ventana.
            builder.Services.Configure<SecurityStampValidatorOptions>(options =>
            {
                options.ValidationInterval = TimeSpan.FromMinutes(5);
            });

            builder.Services.AddAuthorization();

            // Permisos por modulo. Las politicas "module:{clave}:{nivel}" las
            // construye el proveedor a partir del nombre, y el manejador las
            // resuelve contra auth.AccessRoleGrants. La cache es singleton para
            // que invalidarla al guardar llegue a todas las sesiones.
            builder.Services.AddSingleton<IAuthorizationPolicyProvider, ModulePolicyProvider>();
            builder.Services.AddSingleton<AccessGrantCache>();
            builder.Services.AddSingleton<IAuthorizationHandler, ModuleAccessHandler>();

            // Hace llegar el usuario autenticado a AuthorizeRouteView y
            // AuthorizeView dentro del circuito.
            builder.Services.AddCascadingAuthenticationState();

            // Singleton: los contadores de intentos tienen que ser los mismos
            // para toda la aplicacion. Si fuera scoped, cada circuito
            // empezaria de cero y el freno no frenaria nada.
            builder.Services.AddSingleton<LoginThrottle>();
            builder.Services.AddScoped<LoginDecoy>();
            builder.Services.AddScoped<AuthService>();

            // Quien esta operando. PrincipalAccessor resuelve el principal una
            // sola vez por ambito -del HttpContext en una peticion, del
            // AuthenticationStateProvider dentro de un circuito- y de ahi beben
            // los dos que lo necesitan: SessionTenantContext para el alcance de
            // datos y SessionUser para el id que firma la bitacora de reservas
            // y los cobros.
            builder.Services.AddScoped<PrincipalAccessor>();
            builder.Services.AddScoped<SessionUser>();

            // ── Slices de dominio ──
            // El motor de cotización del alta es estático (BookingQuoteEngine):
            // no se registra.

            // Reservaciones ya no lee del mock: lee y escribe en SQL Server. La
            // vista inyecta IBookingStore, asi que pasar de uno a otro es esta
            // linea y nada mas.
            //
            // Van dos lineas y no una porque hay DOS formas de pedirlo y tienen
            // que dar LA MISMA instancia: Reservaciones pide el contrato, y la
            // pantalla de Propiedad pide la clase para invalidarle la cache de
            // la propiedad al guardar. Con dos AddScoped independientes serian
            // dos objetos por circuito, y se invalidaria la cache del que no
            // cotiza: el fallo no daria ningun error, solo precios viejos.
            builder.Services.AddScoped<BookingService>();
            builder.Services.AddScoped<IBookingStore>(sp => sp.GetRequiredService<BookingService>());

            // Datos maestros del hotel. core.Properties es la raiz del
            // aislamiento, asi que no lleva filtro global: el servicio nombra
            // el PropertyId de la sesion de forma explicita.
            builder.Services.AddScoped<PropertyService>();

            // Cupones nace ya contra SQL y no pasa por un mock: core.PromoCodes
            // existe entera desde la migracion inicial, asi que no hay nada que
            // simular ni que migrar despues.
            builder.Services.AddScoped<CouponService>();

            // Servicios premium, por el mismo motivo: core.Addons tiene todas
            // sus columnas desde la migracion inicial, PricingType incluida.
            // Esa columna estaba poblada y no la leia nadie, asi que el tipo de
            // cobro de un extra no se podia administrar: un desayuno por
            // huesped se cobraba como cargo unico.
            builder.Services.AddScoped<AddonService>();

            // Inventario de unidades. Las cinco tablas —Units, UnitCategories,
            // UnitImages, Amenities y UnitAmenities— existen enteras desde la
            // migracion inicial y las ocho unidades estan sembradas; lo que no
            // habia era forma de crear una, renombrarla ni retirarla. Las
            // cinco pantallas anteriores solo las consumian.
            builder.Services.AddScoped<UnitService>();

// Pagos y cortes. Scoped como los demás: lleva el AppDbContext del circuito,
// y además SessionUser, porque cada cobro de recepción guarda quién lo tecleó.
builder.Services.AddScoped<PaymentService>();

// Turnos y cortes de caja en `ops.CashShifts`. El almacén recibe la propiedad
// explícita y el servicio pone la sesión y los permisos, como los pedidos.
builder.Services.AddScoped<CashShiftStore>();
builder.Services.AddScoped<CashShiftService>();
builder.Services.AddScoped<ReportingService>();

// Padrón de reservas activas en CSV, el botón de Reservas para atender con
// una hoja de cálculo si el sistema se cae.
builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Bookings.Services.ActiveBookingsExport>();

// La marca del negocio (Configuración › Apariencia): su color y su logo en
// lugar de los de AuraStay. La caché es singleton, como la de permisos: la
// lee App.razor en cada página, antes de que haya circuito.
builder.Services.AddSingleton<AuraStay.Web.Features.Configuration.Appearance.Services.BrandingCache>();
builder.Services.AddScoped<AuraStay.Web.Features.Configuration.Appearance.Services.BrandingService>();

// La pieza única de los QR con la marca: carta, placas, etiquetas y tickets.
builder.Services.AddScoped<AuraStay.Web.Features.Configuration.Appearance.Services.BrandQrService>();

// Metas del personal en `ops.StaffGoals`: almacén con contexto propio por
// operación, servicio con sesión y permisos, y el estado de la pantalla.
builder.Services.AddScoped<StaffGoalStore>();
builder.Services.AddScoped<StaffGoalService>();
builder.Services.AddTransient<TeamGoalsState>();
builder.Services.AddScoped<AgendaService>();
builder.Services.AddScoped<LeadService>();
builder.Services.AddScoped<IcalSyncService>();

            // La descarga de calendarios de OTA, con la misma barrera que los
            // webhooks: la URL la escribe quien conecta el feed, así que el
            // ConnectCallback solo abre sockets contra IPs públicas. Aquí sí se
            // siguen redirecciones (algunas OTAs redirigen su enlace), porque
            // cada salto vuelve a pasar por el ConnectCallback, y
            // SocketsHttpHandler nunca baja de https a http.
            builder.Services.AddHttpClient(IcalFeedSync.ClientName, c =>
                {
                    c.Timeout = IcalFeedSync.Timeout;
                    c.DefaultRequestHeaders.UserAgent.ParseAdd("AuraStay-iCal/1.0");
                })
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    AllowAutoRedirect = true,
                    MaxAutomaticRedirections = 3,
                    AutomaticDecompression = System.Net.DecompressionMethods.All,
                    ConnectCallback = AuraStay.Web.Features.Notifications.Center.Services.WebhookSender.ConnectPublicOnlyAsync
                });
            builder.Services.AddScoped<IcalFeedSync>();
            builder.Services.AddScoped<IIcalAlerts, IcalAlerts>();
            builder.Services.AddHostedService<IcalAutoSyncService>();

            // Restaurantes, carta y reservas de mesa contra el esquema
            // restaurant (migracion RestaurantMenu). Los dos abren un contexto
            // por operacion y comprueban el permiso de Restaurante en el
            // servidor. La agenda de mesas lee los centros de la misma tabla
            // que la carta: una sola lista de restaurantes.
            builder.Services.AddScoped<MenuService>();
            builder.Services.AddScoped<TableBookingService>();

            // La carta pública que abre el QR de la mesa (/menu/{id}). Sin
            // sesión y solo lectura: un restaurante concreto, activo, con lo
            // disponible hoy.
            builder.Services.AddScoped<PublicMenuReader>();

            // Catálogo propio de servicios (ops.ServiceCatalogItems): spa,
            // asistencia y mantenimiento. Atención al huésped lo lee junto con
            // la carta; verlo pide Reservaciones y cambiarlo, Tarifas · editar.
            builder.Services.AddScoped<AuraStay.Web.Features.Services.Catalog.Services.ServiceCatalogService>();

            // Guardaequipaje NFC/QR, contra el esquema ops. Nacio como mock
            // porque no habia tabla ninguna; la migracion
            // LuggageStorageTables las creo y esto ya lee y escribe en ellas.
            //
            // Scoped, y no solo por el DbContext: el estado del lector NFC y
            // de la impresora NO se persiste —son aparatos de ESTE mostrador,
            // y guardarlos haria que pausar el lector en recepcion lo pausara
            // tambien en el bar—, asi que vive en el servicio y dura lo que
            // dura el circuito.
            builder.Services.AddScoped<LuggageService>();

            // LuggageMockService ya NO se registra: ninguna vista lo inyecta.
            // La clase sigue existiendo porque es la fuente de la SEMILLA
            // —DatabaseSeeder la construye con `new` y traduce sus cinco
            // folios a filas, igual que hace con las reservas y la
            // disponibilidad— y porque es el banco de pruebas de las reglas
            // del mostrador. Un registro que nadie resuelve es justo lo que
            // hace pensar que la pantalla sigue leyendo del mock.

            // Objetos perdidos, contra ops.LostItems. Mismo caso que el
            // guardaequipaje: LostPropertyMockService no se registra, solo lo
            // construye la semilla. Las reglas viven en LostPropertyRules y las
            // usan los dos, para que las pruebas del mock cubran tambien esto.
            builder.Services.AddScoped<LostPropertyService>();

            // Centro de notificaciones, contra notify.* y contra n8n de verdad.
            //
            // El cliente de webhooks NO sigue redirecciones y su ConnectCallback
            // solo abre sockets contra IPs publicas: la URL la escribe quien da
            // de alta el endpoint, y sin esa barrera el servidor se podria
            // apuntar contra localhost, la red del hotel o los metadatos de la
            // nube. Se comprueba al conectar y no antes, para que un DNS que
            // cambia de respuesta no se cuele entre la comprobacion y el envio.
            builder.Services.AddHttpClient(WebhookSender.ClientName, c => c.Timeout = WebhookSender.Timeout)
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    ConnectCallback = WebhookSender.ConnectPublicOnlyAsync
                });
            builder.Services.AddScoped<WebhookSender>();
            builder.Services.AddScoped<NotificationCenterService>();

            // Dispositivos. Los tags NO tienen tabla propia: son ops.LuggageTags,
            // la misma del guardaequipaje, y su "en uso" se deduce de los folios
            // abiertos igual que alli. Dos inventarios del mismo objeto fisico
            // acabarian contradiciendose.
            builder.Services.AddScoped<HardwareService>();

            // Usuarios y roles, sobre auth.Users y con UserManager: las cuentas
            // pasan por los validadores, el hash y la rotacion del sello.
            builder.Services.AddScoped<StaffAccessService>();

            // Insumos y almacén, contra ops.SupplyItems y ops.SupplyMovements.
            // Como en las demás, SupplyMockService no se registra: lo construye
            // la semilla y lo usan las pruebas de SupplyRules.
            builder.Services.TryAddSingleton(TimeProvider.System);
            builder.Services.AddScoped<SupplyService>();

            // Conteos físicos en `ops.SupplyCounts`: el lote entero en una
            // transacción, con el mismo patrón almacén/servicio que caja.
            builder.Services.AddScoped<SupplyCountStore>();
            builder.Services.AddScoped<SupplyCountService>();

            // Chat de Atención al huésped (guestcarechat.md). El repartidor es
            // singleton porque une circuitos distintos: el panel y el portal.
            // Con varias instancias se cambia por uno sobre Redis o Azure
            // SignalR. El almacén es SQL; MongoDB solo entra si la prueba de
            // carga lo justifica.
            builder.Services.AddSingleton<IChatBroadcaster, InMemoryChatBroadcaster>();
            builder.Services.AddSingleton<ChatThrottle>();
            builder.Services.AddScoped<IChatMessageStore, SqlChatMessageStore>();
            builder.Services.AddScoped<GuestCareChatService>();
            builder.Services.AddScoped<GuestPortalService>();

            // Lo que el huésped pide entra al centro de notificaciones por
            // aquí, para que la campana del panel suene y lo recuerde.
            builder.Services.AddScoped<GuestCareAlertService>();
            // Scoped y no singleton: ya no guarda pedidos en memoria, los lee
            // y los escribe en `ops.ServiceOrders` con el contexto del ámbito.
            builder.Services.AddScoped<AuraStay.Web.Features.Services.GuestCare.Services.GuestOrderStore>();
            builder.Services.AddScoped<AuraStay.Web.Features.Services.GuestCare.Services.GuestOrderService>();
            builder.Services.AddHostedService<ChatArchiveService>();

            // Reglas de tarifa contra core.RateRules.
            // Scoped como los demas, y por un motivo extra: lleva una
            // instantanea de reglas y unidades que dura el circuito, porque
            // resolver "quien cobra esta noche" se pregunta una vez por noche.
            builder.Services.AddScoped<RateRuleService>();

            // Extras y cupones del simulador de Tarifas, de core.Addons y
            // core.PromoCodes: los mismos que ve el alta.
            builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Pricing.Services.PricingCatalog>();

            // Disponibilidad, Bloqueos manuales y el simulador de tarifas leen
            // SQL: reservas por IBookingStore, bloqueos y retenciones web por
            // ManualBlockStore. Los tres comparten AvailabilityService, así
            // que un bloqueo liberado en una pantalla se ve en las otras.
            builder.Services.AddScoped<ManualBlockStore>();
            builder.Services.AddScoped<AvailabilityService>();
            builder.Services.AddScoped<ManualBlockService>();

            // BookingMockService, AvailabilityMockService y RateRuleMockService
            // ya no se registran: no los lee ninguna pantalla. Siguen como
            // clases porque DatabaseSeeder los construye con `new` para generar
            // la semilla, y las pruebas los usan como datos de ejemplo.

            builder.Services.AddHttpContextAccessor();    
            builder.Services.AddDistributedMemoryCache();  
            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30); // Adjust timeout as needed
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
            });

            var app = builder.Build();

            // `dotnet run -- --seed` siembra y termina, sin levantar Kestrel.
            //
            // Un interruptor y no una siembra automática al arrancar: así se
            // ve cuándo se tocan los datos, se puede repetir sin servidor, y
            // la aplicación no queda corriendo bloqueando el .dll para la
            // compilación siguiente.
            if (args.Contains("--seed"))
            {
                using var scope = app.Services.CreateScope();
                Common.Persistence.Seed.DatabaseSeeder.RunAsync(scope.ServiceProvider).GetAwaiter().GetResult();
                return;
            }

            // `dotnet run -- --set-password <correo> <contrasena>` fija una
            // contrasena y termina.
            //
            // Por consola y no por una ruta web, y sin ninguna contrasena por
            // defecto en el repositorio: la semilla deja un centinela que no
            // verifica nunca, asi que la primera credencial real la pone quien
            // administra la instalacion y no llega a estar escrita en el
            // codigo ni en el historial de Git.
            var passwordSwitch = Array.IndexOf(args, "--set-password");

            if (passwordSwitch >= 0)
            {
                if (args.Length < passwordSwitch + 3)
                {
                    Console.Error.WriteLine(
                        "Uso: dotnet run -- --set-password <correo> <contrasena>");
                    Environment.ExitCode = 2;
                    return;
                }

                using var scope = app.Services.CreateScope();
                var auth = scope.ServiceProvider.GetRequiredService<AuthService>();

                var ok = auth
                    .SetPasswordAsync(args[passwordSwitch + 1], args[passwordSwitch + 2])
                    .GetAwaiter().GetResult();

                Environment.ExitCode = ok ? 0 : 1;
                return;
            }

            // `dotnet run -- --setup "<negocio>" <correo> <contrasena>` deja
            // una base LIMPIA lista para entrar: migra, crea la propiedad, su
            // administrador y el usuario de sistema, y fija la contrasena.
            //
            // Es lo contrario de `--seed`, que llena la base de datos de
            // prueba. Es lo que necesita UAT y cualquier instalacion real. Si
            // la base ya tiene una propiedad no toca nada.
            var setupSwitch = Array.IndexOf(args, "--setup");

            if (setupSwitch >= 0)
            {
                if (args.Length < setupSwitch + 4)
                {
                    Console.Error.WriteLine(
                        "Uso: dotnet run -- --setup \"<nombre del negocio>\" <correo> <contrasena>");
                    Environment.ExitCode = 2;
                    return;
                }

                using var scope = app.Services.CreateScope();
                var setupLog = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Setup");

                try
                {
                    var outcome = Common.Persistence.Setup.InstallationSetup.RunAsync(
                            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
                            args[setupSwitch + 1], args[setupSwitch + 2],
                            scope.ServiceProvider.GetRequiredService<TimeProvider>())
                        .GetAwaiter().GetResult();

                    if (outcome == Common.Persistence.Setup.InstallationSetup.Outcome.AlreadyInstalled)
                    {
                        setupLog.LogWarning("La base ya tiene una propiedad: no se tocó nada.");
                        Environment.ExitCode = 1;
                        return;
                    }

                    var passwordSet = scope.ServiceProvider.GetRequiredService<AuthService>()
                        .SetPasswordAsync(args[setupSwitch + 2], args[setupSwitch + 3])
                        .GetAwaiter().GetResult();

                    if (!passwordSet)
                    {
                        setupLog.LogError("La base quedó preparada, pero la contraseña no se aceptó. Fíjala con --set-password.");
                        Environment.ExitCode = 1;
                        return;
                    }

                    setupLog.LogWarning("Base preparada en el ambiente {Environment}. Ya se puede entrar con {Email}.",
                        app.Environment.EnvironmentName, args[setupSwitch + 2].Trim().ToLowerInvariant());
                }
                catch (ArgumentException ex)
                {
                    setupLog.LogError("{Message}", ex.Message);
                    Environment.ExitCode = 2;
                }

                return;
            }

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();

            // ── Cabeceras de seguridad ──
            app.Use(async (context, next) =>
            {
                var headers = context.Response.Headers;

                // El navegador respeta el Content-Type declarado en vez de
                // adivinarlo. Sin esto, un archivo subido puede acabar
                // ejecutandose como script.
                headers["X-Content-Type-Options"] = "nosniff";

                // Nadie incrusta el panel en un iframe: evita que una pagina
                // ajena lo superponga invisible y recoja los clics del
                // personal (clickjacking) sobre el formulario de acceso.
                headers["X-Frame-Options"] = "DENY";

                // La URL del panel no viaja a sitios externos. Las rutas
                // llevan identificadores de reservas y de huespedes.
                headers["Referrer-Policy"] = "no-referrer";

                // Permisos de dispositivo que el panel no usa.
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

                // El login no se guarda en cache ni en el historial: en un
                // equipo compartido de recepcion, el boton "atras" no debe
                // repintar un formulario con datos.
                if (context.Request.Path.StartsWithSegments("/login")
                    || context.Request.Path.StartsWithSegments("/logout"))
                {
                    headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                    headers["Pragma"] = "no-cache";
                }

                await next();
            });

            app.UseSession();

            // Autenticacion antes de autorizacion, y las dos antes del
            // antiforgery y de los endpoints.
            app.UseAuthentication();
            app.UseAuthorization();

            app.UseAntiforgery();

            app.MapStaticAssets();

            // El PDF de la carta: lo abre el huésped desde la carta pública,
            // sin sesión, y el personal desde el panel. Las reglas de quién ve
            // cuál están en MenuPdfEndpoint. Sin caché compartida: la dirección
            // lleva ?v= con la hora de subida, y un PDF sustituido no debe
            // quedarse en un proxy.
            app.MapGet("/menu/{venueId:guid}/pdf", async (Guid venueId, HttpContext http,
                    Microsoft.EntityFrameworkCore.IDbContextFactory<AuraStay.Web.Common.Persistence.AppDbContext> factory,
                    AuraStay.Web.Common.Persistence.AppDbContext scoped, CancellationToken ct) =>
                {
                    var file = await MenuPdfEndpoint.ReadAsync(venueId, http.User.Identity?.IsAuthenticated == true,
                        factory, scoped, ct);

                    if (file is null)
                        return Results.NotFound();

                    http.Response.Headers.CacheControl = "private, max-age=300";
                    http.Response.Headers["X-Content-Type-Options"] = "nosniff";

                    // inline: se abre en el visor del teléfono en lugar de
                    // descargarse, y si se guarda, se guarda con su nombre.
                    var disposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline");
                    disposition.SetHttpFileName(file.FileName);
                    http.Response.Headers.ContentDisposition = disposition.ToString();

                    return Results.Bytes(file.Content, "application/pdf");
                })
                .AllowAnonymous();

            // El logo del negocio. Sin sesión: lo ven el huésped y la carta del
            // QR, y un logo no es un secreto. Caché pública de un día: la
            // dirección lleva ?v= con la hora de subida, así que un logo nuevo
            // es otra dirección y nadie se queda con el viejo.
            app.MapGet("/branding/{propertyId:guid}/logo/{variant}", async (Guid propertyId, string variant,
                    HttpContext http,
                    Microsoft.EntityFrameworkCore.IDbContextFactory<AuraStay.Web.Common.Persistence.AppDbContext> factory,
                    CancellationToken ct) =>
                {
                    var file = await AuraStay.Web.Features.Configuration.Appearance.Services.BrandingEndpoint
                        .ReadAsync(propertyId, variant, factory, ct);

                    if (file is null)
                        return Results.NotFound();

                    http.Response.Headers.CacheControl = "public, max-age=86400";
                    http.Response.Headers["X-Content-Type-Options"] = "nosniff";

                    return Results.Bytes(file.Content, file.ContentType);
                })
                .AllowAnonymous();

            // El calendario que leen las OTAs. Sin sesión: lo protege el token
            // de la unidad, y un token equivocado da 404 igual que una unidad
            // que no existe, para no confirmar cuál es cuál. Sin caché
            // compartida: una reserva nueva tiene que verse en la próxima
            // lectura de la OTA.
            app.MapGet("/api/ical/{unitId:guid}/{token}.ics", async (Guid unitId, string token, HttpContext http,
                    Microsoft.EntityFrameworkCore.IDbContextFactory<AuraStay.Web.Common.Persistence.AppDbContext> factory,
                    CancellationToken ct) =>
                {
                    var calendar = await IcalFeedSync.ExportAsync(factory, unitId, token, ct);

                    if (calendar is null)
                        return Results.NotFound();

                    http.Response.Headers.CacheControl = "no-cache";
                    http.Response.Headers["X-Content-Type-Options"] = "nosniff";

                    return Results.Text(calendar, "text/calendar; charset=utf-8");
                })
                .AllowAnonymous();

            // RequireAuthorization aqui y no una politica de respaldo global:
            // una politica de respaldo alcanzaria tambien a los endpoints de
            // MapStaticAssets, y el login se serviria sin CSS ni iconos.
            // Asi solo las paginas exigen sesion, y /login la salta con su
            // [AllowAnonymous].
            //
            // El hub del circuito (/_blazor) sí se abre sin sesión: el portal
            // del huésped (/guest/{unidad}) es interactivo y anónimo. No
            // destapa el panel, porque dentro del circuito AuthorizeRouteView
            // vuelve a comprobar el [Authorize] de cada página. Que ninguna
            // página routable se quede sin [Authorize] o [AllowAnonymous] lo
            // vigila RouteAuthorizationTests.
            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode()
                .RequireAuthorization()
                .Add(endpoint =>
                {
                    if (endpoint is RouteEndpointBuilder { RoutePattern.RawText: { } route }
                        && route.StartsWith("/_blazor", StringComparison.OrdinalIgnoreCase))
                        endpoint.Metadata.Add(new Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute());
                });

            app.Run();
        }
    }
}
