using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Components;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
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
            builder.Services.AddSession();
            builder.Services.AddScoped<SessionService>();
            builder.Services.AddScoped<ScriptLoaderService>();
            // ── Persistencia ──
            // El ITenantContext va antes del DbContext porque los filtros
            // globales del modelo lo consumen.
            builder.Services.AddScoped<ITenantContext, DevTenantContext>();

            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(
                    builder.Configuration.GetConnectionString("AuraStay"),
                    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core")));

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

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();

            app.UseSession();

            app.UseAntiforgery();

            app.MapStaticAssets();

            app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

            app.Run();
        }
    }
}
