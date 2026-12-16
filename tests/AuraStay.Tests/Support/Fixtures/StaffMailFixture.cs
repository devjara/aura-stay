using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>
/// Lo que el centro de notificaciones necesita para mandar avisos por correo en una prueba: permisos leídos de la base y una bandeja de salida real.
/// </summary>
public static class StaffMailFixture
{
    public static StaffAlertMailer Mailer(SqlTestDatabase database)
    {
        var scopes = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider()
            .GetRequiredService<IServiceScopeFactory>();

        var factory = new SqlContextFactory(database);
        var outbox = new EmailOutbox(factory, Options.Create(new EmailOptions { PublicBaseUrl = "https://panel.test" }),
            TimeProvider.System, NullLogger<EmailOutbox>.Instance);

        return new StaffAlertMailer(factory, new AccessGrantCache(scopes, NullLogger<AccessGrantCache>.Instance), outbox);
    }

    /// <summary>La sesión de <paramref name="userId"/>; sin id, nadie en sesión, como el worker de iCal.</summary>
    public static SessionUser Session(Guid? userId = null)
    {
        var identity = userId is { } id
            ? new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "test")
            : new ClaimsIdentity();

        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        return new SessionUser(new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance));
    }
}
