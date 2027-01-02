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
using AuraStay.Web.Features.Restaurant.TableService.Services;
using AuraStay.Web.Features.Luggage.Storage.Services;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Devices.Registry.Services;
using AuraStay.Web.Features.Admin.Roles.Services;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting.WindowsServices;
using BlazorColorPicker;

namespace AuraStay.Web
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = args,
                ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : default
            });

            builder.Host.UseWindowsService(options => options.ServiceName = "AuraStay");
            builder.WebHost.UseStaticWebAssets();

            builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddCircuitOptions(options =>
            {
                options.DetailedErrors = builder.Environment.IsDevelopment();
            });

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
            builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(options =>
                options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                    | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto);
            builder.Services.AddScoped<StateService>();
            builder.Services.AddScoped<IActionService, ActionService>();
            builder.Services.AddWMBOS();
            builder.Services.AddWMBSC();
            builder.Services.AddScoped<MenuDataService>();
            builder.Services.AddScoped<NavScrollService>();
            builder.Services.AddScoped<SessionService>();
            builder.Services.AddScoped<ScriptLoaderService>();
            builder.Services.AddScoped<AuraStay.Web.Common.Ui.Toasts.ToastService>();
            var consoleTool =
                args.Contains("--set-password") || args.Contains("--setup") || args.Contains("--migrate");

            if (consoleTool)
            {
                builder.Services.AddScoped<ITenantContext, SystemTenantContext>();
            }
            else
            {
                builder.Services.AddScoped<ITenantContext, SessionTenantContext>();
            }

            builder.Services.AddSingleton<SecurityStampInterceptor>();

            void ConfigureDb(IServiceProvider services, DbContextOptionsBuilder options) =>
                options
                    .UseSqlServer(
                        builder.Configuration.GetConnectionString("AuraStay"),
                        sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core"))
                    .AddInterceptors(services.GetRequiredService<SecurityStampInterceptor>());

            builder.Services.AddDbContext<AppDbContext>(ConfigureDb);

            builder.Services.AddDbContextFactory<AppDbContext>(ConfigureDb, ServiceLifetime.Scoped);

            builder.Services
                .AddAuthentication(IdentityConstants.ApplicationScheme)
                .AddIdentityCookies();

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

            builder.Services.Configure<PasswordHasherOptions>(options =>
            {
                options.IterationCount = 600_000;
            });

            builder.Services.Configure<SecurityStampValidatorOptions>(options =>
            {
                options.ValidationInterval = TimeSpan.FromMinutes(5);
            });

            builder.Services.AddAuthorization();

            builder.Services.AddSingleton<IAuthorizationPolicyProvider, ModulePolicyProvider>();
            builder.Services.AddSingleton<AccessGrantCache>();
            builder.Services.AddSingleton<AuraStay.Web.Common.Modules.PropertyModuleCache>();
            builder.Services.AddSingleton<IAuthorizationHandler, ModuleAccessHandler>();

            builder.Services.AddCascadingAuthenticationState();

            builder.Services.AddSingleton<LoginThrottle>();
            builder.Services.AddScoped<LoginDecoy>();
            builder.Services.AddScoped<AuthService>();

            builder.Services.AddScoped<PrincipalAccessor>();
            builder.Services.AddScoped<AuraStay.Web.Common.Security.IEditGuard, AuraStay.Web.Common.Security.EditGuard>();
            builder.Services.AddScoped<AuraStay.Web.Common.Ui.EditGate>();
            builder.Services.AddScoped<SessionUser>();


            builder.Services.AddScoped<BookingService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Bookings.Services.BookingCodeHint>();
            builder.Services.AddScoped<IBookingStore>(sp => sp.GetRequiredService<BookingService>());

            builder.Services.AddScoped<PropertyService>();

            builder.Services.AddScoped<CouponService>();

            builder.Services.AddScoped<AddonService>();

            builder.Services.AddScoped<UnitService>();

builder.Services.AddScoped<PaymentService>();
builder.Services.AddSingleton<AuraStay.Invoicing.Contracts.IInvoicingCountries>(AuraStay.Invoicing.Countries.InvoicingCountries.BuiltIn);
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Invoices.Services.InvoiceService>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Invoices.Services.InvoiceCorrections>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Requests.Services.CustomerRequestService>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Requests.Services.CustomerDataService>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Settings.Services.BillingService>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Settings.Services.TaxSettingsService>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Settings.Services.InvoiceAddendas>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Settings.Services.InvoicePdfRequests>();
builder.Services.Configure<AuraStay.Web.Features.Invoicing.Stamping.Services.SwOptions>(
    builder.Configuration.GetSection(AuraStay.Web.Features.Invoicing.Stamping.Services.SwOptions.Section));
builder.Services.AddHttpClient(AuraStay.Web.Features.Invoicing.Stamping.Services.SwStampingProvider.ClientName, c =>
    {
        c.Timeout = TimeSpan.FromSeconds(60);
        c.MaxResponseContentBufferSize = 4 * 1024 * 1024;
    })
    .RemoveAllLoggers();
builder.Services.AddSingleton<AuraStay.Web.Features.Invoicing.Stamping.Services.IStampingProvider, AuraStay.Web.Features.Invoicing.Stamping.Services.SwStampingProvider>();
builder.Services.Configure<AuraStay.Web.Features.Invoicing.Stamping.Services.TestSealOptions>(builder.Configuration.GetSection(AuraStay.Web.Features.Invoicing.Stamping.Services.TestSealOptions.Section));
builder.Services.AddSingleton<AuraStay.Web.Features.Invoicing.Stamping.Services.TestSealFolder>();
builder.Services.AddSingleton<AuraStay.Web.Features.Invoicing.Settings.Services.SealVault>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Stamping.Services.ISealSource, AuraStay.Web.Features.Invoicing.Stamping.Services.StoredSeals>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Stamping.Services.StampSender>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Stamping.Services.InvoiceStampingService>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Stamping.Services.CancelSender>();
builder.Services.AddScoped<AuraStay.Web.Features.Invoicing.Stamping.Services.InvoiceCancelService>();
builder.Services.AddHostedService<AuraStay.Web.Features.Invoicing.Stamping.Services.StampWorker>();
builder.Services.AddScoped<TwoPinVerifier>();

builder.Services.AddScoped<CashShiftStore>();
builder.Services.AddScoped<CashShiftService>();
builder.Services.AddScoped<TableOrderStore>();
builder.Services.AddScoped<TableCheckStore>();
builder.Services.AddScoped<TableJoinStore>();
builder.Services.AddScoped<TipPayoutStore>();
builder.Services.AddScoped<TableHistoryStore>();
builder.Services.AddScoped<TableServiceDesk>();
builder.Services.AddScoped<ReportingService>();
builder.Services.AddScoped<AuraStay.Web.Features.Dashboard.Services.DashboardService>();
builder.Services.AddScoped<AuraStay.Web.Features.Dashboard.Services.ReceptionBoardService>();
builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Cleaning.Services.CleaningService>();
builder.Services.AddScoped<AuraStay.Web.Features.Dashboard.Services.RestaurantBoardService>();
builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Wristbands.Services.WristbandService>();

builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Bookings.Services.ActiveBookingsExport>();

builder.Services.AddSingleton<AuraStay.Web.Features.Configuration.Appearance.Services.BrandingCache>();
builder.Services.AddScoped<AuraStay.Web.Features.Configuration.Appearance.Services.BrandingService>();

builder.Services.AddScoped<AuraStay.Web.Features.Configuration.Appearance.Services.BrandQrService>();

builder.Services.AddScoped<StaffGoalStore>();
builder.Services.AddScoped<StaffGoalService>();
builder.Services.AddTransient<TeamGoalsState>();
builder.Services.AddScoped<AgendaService>();
builder.Services.AddScoped<ActivitySignupService>();
builder.Services.AddScoped<LeadService>();
builder.Services.AddScoped<EventPlanService>();
builder.Services.AddScoped<IcalSyncService>();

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

            builder.Services.AddScoped<AuraStay.Web.Features.Configuration.Categories.Services.CategoryService>();
            builder.Services.AddScoped<MenuService>();
            builder.Services.AddScoped<TableBookingService>();

            builder.Services.AddScoped<PublicMenuReader>();

            builder.Services.AddScoped<AuraStay.Web.Features.Services.Catalog.Services.ServiceCatalogService>();

            builder.Services.AddScoped<LuggageService>();


            builder.Services.AddScoped<LostPropertyService>();

            builder.Services.AddHttpClient(WebhookSender.ClientName, c => c.Timeout = WebhookSender.Timeout)
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    ConnectCallback = WebhookSender.ConnectPublicOnlyAsync
                });
            builder.Services.AddScoped<WebhookSender>();
            builder.Services.AddScoped<WebhookRetrier>();
            builder.Services.AddScoped<NotificationCenterService>();
            builder.Services.AddScoped<StaffAlertMailer>();
            builder.Services.AddSingleton<AuraStay.Web.Common.Live.LiveFeed>();
            builder.Services.AddScoped<AuraStay.Web.Features.Notifications.Center.Services.IStaffAlerts, AuraStay.Web.Features.Notifications.Center.Services.StaffAlerts>();

            builder.Services.AddScoped<HardwareService>();

            builder.Services.AddScoped<StaffAccessService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Admin.Roles.Services.StaffCardService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Admin.Roles.Services.MyActivityService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Admin.Modules.Services.ContractedModuleService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Cms.Sections.Services.CmsSectionService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Cms.Media.Services.CmsMediaService>();

            builder.Services.Configure<AuraStay.Web.Common.Images.CloudinaryOptions>(
                builder.Configuration.GetSection(AuraStay.Web.Common.Images.CloudinaryOptions.Section));
            builder.Services.AddHttpClient(AuraStay.Web.Common.Images.CloudinaryImageStore.HttpClientName,
                c => c.Timeout = TimeSpan.FromSeconds(15));
            builder.Services.AddSingleton<AuraStay.Web.Common.Images.IImageStore, AuraStay.Web.Common.Images.CloudinaryImageStore>();
            builder.Services.AddHostedService<AuraStay.Web.Common.Images.ImageBackfillService>();

            builder.Services.TryAddSingleton(TimeProvider.System);

            builder.Services.Configure<AuraStay.Web.Common.Email.EmailOptions>(
                builder.Configuration.GetSection(AuraStay.Web.Common.Email.EmailOptions.Section));
            builder.Services.AddHttpClient(AuraStay.Web.Common.Email.ResendClient.HttpClientName, c =>
            {
                c.BaseAddress = new Uri("https://api.resend.com/");
                c.Timeout = TimeSpan.FromSeconds(15);
            });
            builder.Services.AddSingleton<AuraStay.Web.Common.Email.ResendClient>();
            builder.Services.AddSingleton<AuraStay.Web.Common.Email.LogEmailTransport>();
            if (!builder.Environment.IsDevelopment())
                builder.Services.PostConfigure<AuraStay.Web.Common.Email.EmailOptions>(o => o.TestInboxUrl = null);
            builder.Services.AddHttpClient(AuraStay.Web.Common.Email.TestInboxTransport.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(5));
            builder.Services.AddSingleton<AuraStay.Web.Common.Email.TestInboxTransport>();
            builder.Services.AddSingleton<AuraStay.Web.Common.Email.IEmailDomainRegistry>(sp => sp.GetRequiredService<AuraStay.Web.Common.Email.ResendClient>());
            builder.Services.AddSingleton<AuraStay.Web.Common.Email.IEmailTransport>(sp =>
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuraStay.Web.Common.Email.EmailOptions>>().Value switch
                {
                    { SendsForReal: true } => sp.GetRequiredService<AuraStay.Web.Common.Email.ResendClient>(),
                    { TestInbox: not null } => sp.GetRequiredService<AuraStay.Web.Common.Email.TestInboxTransport>(),
                    _ => sp.GetRequiredService<AuraStay.Web.Common.Email.LogEmailTransport>()
                });
            builder.Services.AddScoped<AuraStay.Web.Common.Email.EmailOutbox>();
            builder.Services.AddScoped<AuraStay.Web.Common.Email.EmailDispatcher>();
            builder.Services.AddScoped<AuraStay.Web.Common.Email.EmailEventHandler>();
            builder.Services.AddScoped<AuraStay.Web.Features.Notifications.Email.Services.PropertyEmailService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Auth.Services.PasswordLinkService>();
            builder.Services.AddHostedService<AuraStay.Web.Common.Email.EmailDispatchService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Notifications.GuestEmails.Services.GuestEmailSettingsService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Notifications.GuestEmails.Services.GuestEmailSender>();
            builder.Services.AddScoped<AuraStay.Web.Features.Notifications.History.Services.EmailHistoryService>();
            builder.Services.AddHostedService<AuraStay.Web.Features.Notifications.GuestEmails.Services.GuestEmailWorker>();

            builder.Services.Configure<AuraStay.Web.Features.Automation.AutomationOptions>(
                builder.Configuration.GetSection(AuraStay.Web.Features.Automation.AutomationOptions.Section));
            builder.Services.AddScoped<AuraStay.Web.Features.Automation.AutomationReader>();
            builder.Services.AddScoped<AuraStay.Web.Features.Automation.EventEmitter>();
            builder.Services.AddScoped<AuraStay.Web.Features.Automation.BookingEventPublisher>();
            builder.Services.AddScoped<AuraStay.Web.Features.Automation.DailyEventPublisher>();
            builder.Services.AddScoped<AuraStay.Web.Features.Automation.ReminderPublisher>();
            builder.Services.AddHostedService<AuraStay.Web.Features.Automation.AutomationWorker>();

            builder.Services.AddScoped<SupplyService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Supplies.Services.SupplyAlertService>();

            builder.Services.AddScoped<SupplyCountStore>();
            builder.Services.AddScoped<SupplyCountService>();

            builder.Services.AddSingleton<IChatBroadcaster, InMemoryChatBroadcaster>();
            builder.Services.AddSingleton<ChatThrottle>();
            builder.Services.AddScoped<IChatMessageStore, SqlChatMessageStore>();
            builder.Services.AddScoped<GuestCareChatService>();
            builder.Services.AddScoped<GuestPortalService>();
            builder.Services.AddScoped<PortalTableService>();
            builder.Services.AddScoped<PortalInvoiceService>();

            builder.Services.AddScoped<GuestCareAlertService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Services.GuestCare.Services.GuestOrderStore>();
            builder.Services.AddScoped<AuraStay.Web.Features.Services.GuestCare.Services.GuestOrderService>();
            builder.Services.AddHostedService<ChatArchiveService>();

            builder.Services.AddScoped<RateRuleService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Opportunities.Services.OpportunityService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Zone.Services.ZoneService>();
            builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Zone.Services.PlanService>();
            builder.Services.Configure<AuraStay.Web.Features.Hospitality.Opportunities.Services.MarketPriceOptions>(
                builder.Configuration.GetSection(AuraStay.Web.Features.Hospitality.Opportunities.Services.MarketPriceOptions.Section));
            builder.Services.AddHttpClient(AuraStay.Web.Features.Hospitality.Opportunities.Services.MarketPriceClient.ClientName, (services, c) =>
                {
                    c.BaseAddress = new Uri(services.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuraStay.Web.Features.Hospitality.Opportunities.Services.MarketPriceOptions>>().Value.BaseUrl);
                    c.Timeout = TimeSpan.FromSeconds(30);
                    c.MaxResponseContentBufferSize = 4 * 1024 * 1024;
                })
                .RemoveAllLoggers();
            builder.Services.AddSingleton<AuraStay.Web.Features.Hospitality.Opportunities.Services.IMarketPriceSource,
                AuraStay.Web.Features.Hospitality.Opportunities.Services.MarketPriceClient>();
            builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Opportunities.Services.MarketPriceService>();
            builder.Services.AddHostedService<AuraStay.Web.Features.Hospitality.Opportunities.Services.MarketPriceWorker>();

            builder.Services.AddScoped<AuraStay.Web.Features.Hospitality.Pricing.Services.PricingCatalog>();

            builder.Services.AddScoped<ManualBlockStore>();
            builder.Services.AddScoped<AvailabilityService>();
            builder.Services.AddScoped<ManualBlockService>();


            builder.Services.AddHttpContextAccessor();    
            builder.Services.AddDistributedMemoryCache();  
            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
            });

            builder.Services.AddHealthChecks();
            RequestLimits.AddRequestLimits(builder.Services);

            var app = builder.Build();

            if (args.Contains("--migrate"))
            {
                using var scope = app.Services.CreateScope();
                scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync().GetAwaiter().GetResult();
                return;
            }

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

            app.UseForwardedHeaders();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();

            app.Use(async (context, next) =>
            {
                var headers = context.Response.Headers;

                headers["X-Content-Type-Options"] = "nosniff";

                headers["X-Frame-Options"] = "DENY";

                headers["Content-Security-Policy"] = "frame-ancestors 'none'; object-src 'none'; base-uri 'self'";

                headers["Referrer-Policy"] = "no-referrer";

                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

                if (context.Request.Path.StartsWithSegments("/login")
                    || context.Request.Path.StartsWithSegments("/logout"))
                {
                    headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                    headers["Pragma"] = "no-cache";
                }

                await next();
            });

            app.UseRateLimiter();

            app.UseSession();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseAntiforgery();

            app.MapHealthChecks("/health").AllowAnonymous();

            app.MapStaticAssets();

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

                    var disposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline");
                    disposition.SetHttpFileName(file.FileName);
                    http.Response.Headers.ContentDisposition = disposition.ToString();

                    return Results.Bytes(file.Content, "application/pdf");
                })
                .AllowAnonymous();

            app.MapGet("/branding/{propertyId:guid}/logo/{variant}", async (Guid propertyId, string variant,
                    HttpContext http,
                    Microsoft.EntityFrameworkCore.IDbContextFactory<AuraStay.Web.Common.Persistence.AppDbContext> factory,
                    AuraStay.Web.Common.Images.IImageStore images,
                    CancellationToken ct) =>
                {
                    var file = await AuraStay.Web.Features.Configuration.Appearance.Services.BrandingEndpoint
                        .ReadAsync(propertyId, variant, factory, images, ct);

                    if (file is null)
                        return Results.NotFound();

                    http.Response.Headers.CacheControl = "public, max-age=86400";
                    http.Response.Headers["X-Content-Type-Options"] = "nosniff";

                    return file.Url is { } url ? Results.Redirect(url) : Results.Bytes(file.Content!, file.ContentType);
                })
                .AllowAnonymous();

            app.MapGet("/cms/media/{id:guid}", async (Guid id, HttpContext http,
                    Microsoft.EntityFrameworkCore.IDbContextFactory<AuraStay.Web.Common.Persistence.AppDbContext> factory,
                    AuraStay.Web.Common.Images.IImageStore images,
                    CancellationToken ct) =>
                {
                    var url = await AuraStay.Web.Features.Cms.Media.Services.CmsMediaEndpoint.LocateAsync(id, factory, images, ct);

                    if (url is null)
                        return Results.NotFound();

                    http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";

                    return Results.Redirect(url);
                })
                .AllowAnonymous();

            app.MapGet("/luggage/lost-property/photo/{id:guid}", async (Guid id, HttpContext http,
                    AuraStay.Web.Common.Persistence.AppDbContext db,
                    AuraStay.Web.Common.Images.IImageStore images,
                    CancellationToken ct) =>
                {
                    var photo = await AuraStay.Web.Features.Luggage.LostProperty.Services.LostPropertyPhotos.LocateAsync(id, db, images, ct);

                    if (photo is not { } found)
                        return Results.NotFound();

                    http.Response.Headers.CacheControl = "private, max-age=300";
                    http.Response.Headers["X-Content-Type-Options"] = "nosniff";
                    http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";

                    return found.Url is { } url ? Results.Redirect(url) : Results.Bytes(found.Content!, found.ContentType);
                })
                .RequireAuthorization(AuraStay.Web.Common.Security.ModuleAccess.ViewLostProperty);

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

            AuraStay.Web.Features.Automation.AutomationEndpoints.MapAutomation(app);

            app.MapPost("/api/webhooks/resend", async (HttpContext http,
                    Microsoft.Extensions.Options.IOptions<AuraStay.Web.Common.Email.EmailOptions> options,
                    AuraStay.Web.Common.Email.EmailEventHandler handler, TimeProvider clock, CancellationToken ct) =>
                {
                    if (http.Request.ContentLength is > 262_144)
                        return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

                    if (http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                        limit.MaxRequestBodySize = 262_144;

                    using var reader = new StreamReader(http.Request.Body);
                    string body;
                    try { body = await reader.ReadToEndAsync(ct); }
                    catch (Microsoft.AspNetCore.Http.BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
                    {
                        return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
                    }
                    if (body.Length > 262_144)
                        return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

                    var headers = http.Request.Headers;
                    if (!AuraStay.Web.Common.Email.WebhookSignature.IsValid(options.Value.WebhookSecret,
                            headers["svix-id"], headers["svix-timestamp"], headers["svix-signature"], body, clock.GetUtcNow()))
                        return Results.Unauthorized();

                    return await handler.ApplyAsync(body, ct) ? Results.Ok() : Results.BadRequest();
                })
                .AllowAnonymous()
                .DisableAntiforgery();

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
