using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Components;
using AuraStay.Web.Features.Auth.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using BlazorColorPicker;

namespace AuraStay.Web
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddCircuitOptions(options => 
            {
                options.DetailedErrors = true;
            });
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
            var herramientaDeConsola =
                args.Contains("--seed") || args.Contains("--set-password");

            if (herramientaDeConsola)
            {
                builder.Services.AddScoped<ITenantContext, SystemTenantContext>();
            }
            else
            {
                builder.Services.AddScoped<ITenantContext, SessionTenantContext>();
            }

            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(
                    builder.Configuration.GetConnectionString("AuraStay"),
                    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core")));

            // ── Autenticacion ──
            //
            // Cookie HttpOnly y no JWT en el navegador: en Blazor Server el
            // estado vive en el circuito, un token accesible desde JavaScript
            // quedaria expuesto a cualquier XSS, y dentro del circuito SignalR
            // no hay respuesta HTTP donde rotarlo. Los JWT y auth.RefreshTokens
            // son para las Minimal APIs publicas de las cuatro pieles.
            builder.Services
                .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.Name = AuthService.CookieName;

                    // Inaccesible desde JavaScript: un XSS no puede leer la
                    // sesion ni enviarla a otro sitio.
                    options.Cookie.HttpOnly = true;

                    // Solo por HTTPS. En desarrollo tambien, porque la
                    // aplicacion ya corre con UseHttpsRedirection.
                    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

                    // Lax y no Strict: con Strict, llegar al panel desde un
                    // enlace externo (un correo de aviso, por ejemplo) no
                    // enviaria la cookie y pareceria que la sesion se perdio.
                    // Lax ya corta el envio en peticiones POST de otros
                    // dominios, que es lo que importa para CSRF.
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.IsEssential = true;

                    options.LoginPath = "/login";
                    options.LogoutPath = "/logout";
                    options.AccessDeniedPath = "/login";

                    // Ocho horas de inactividad, renovadas a mitad de camino.
                    // Un turno de recepcion cabe de sobra, y un equipo
                    // olvidado abierto no queda con sesion indefinida.
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.SlidingExpiration = true;

                    options.Events.OnRedirectToLogin = context =>
                    {
                        // Si el navegador mando la cookie y aun asi estamos
                        // aqui, es que caduco o dejo de ser valida. Eso
                        // distingue "se cerro tu sesion" de "nunca entraste",
                        // que son dos mensajes distintos para el personal.
                        var expired = context.Request.Cookies.ContainsKey(AuthService.CookieName);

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

            builder.Services.AddAuthorization();

            // Hace llegar el usuario autenticado a AuthorizeRouteView y
            // AuthorizeView dentro del circuito.
            builder.Services.AddCascadingAuthenticationState();

            // Singleton: los contadores de intentos tienen que ser los mismos
            // para toda la aplicacion. Si fuera scoped, cada circuito
            // empezaria de cero y el freno no frenaria nada.
            builder.Services.AddSingleton<LoginThrottle>();
            builder.Services.AddScoped<AuthService>();

            // ── Slices de dominio ──
            builder.Services.AddSingleton<PricingEngineMock>();      // sin estado
            builder.Services.AddScoped<BookingMockService>();        // una copia por circuito
            builder.Services.AddScoped<AvailabilityMockService>();   // depende del de reservas
            builder.Services.AddScoped<ManualBlockMockService>();    // lee los bloqueos del de disponibilidad
            builder.Services.AddScoped<RateRuleMockService>();       // dueño de las reglas de tarifa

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

            // RequireAuthorization aqui y no una politica de respaldo global:
            // una politica de respaldo alcanzaria tambien a los endpoints de
            // MapStaticAssets, y el login se serviria sin CSS ni iconos.
            // Asi solo las paginas exigen sesion, y /login la salta con su
            // [AllowAnonymous].
            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode()
                .RequireAuthorization();

            app.Run();
        }
    }
}
