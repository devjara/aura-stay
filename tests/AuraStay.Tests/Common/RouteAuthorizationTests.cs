using System.Reflection;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Endpoints;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El hub de Blazor admite conexiones sin sesión por el portal del huésped
/// (Program.cs). Dentro de un circuito, lo único que separa a un anónimo del
/// panel es el atributo de cada página. Estas pruebas impiden que una página
/// nueva se quede sin él.
/// </summary>
public sealed class RouteAuthorizationTests
{
    private static IEnumerable<Type> RoutableComponents() =>
        typeof(GuestPortal).Assembly.GetTypes().Where(t => t.GetCustomAttributes<RouteAttribute>().Any());

    /// <summary>
    /// Toda página interactiva declara si pide sesión. Las estáticas
    /// (<c>[ExcludeFromInteractiveRouting]</c>) quedan cubiertas por el
    /// RequireAuthorization del endpoint.
    /// </summary>
    [Fact]
    public void Every_interactive_page_declares_its_authorization()
    {
        var missing = RoutableComponents()
            .Where(t => t.GetCustomAttribute<ExcludeFromInteractiveRoutingAttribute>() is null)
            .Where(t => t.GetCustomAttribute<AuthorizeAttribute>(inherit: true) is null
                        && t.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is null)
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(missing);
    }

    /// <summary>Las puertas anónimas son las que son, y ninguna más sin que se note.</summary>
    [Fact]
    public void Only_the_known_pages_are_anonymous()
    {
        var anonymous = RoutableComponents()
            .Where(t => t.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null)
            .Select(t => t.Name)
            .Order()
            .ToArray();

        // PublicMenuPage es la carta que abre el QR de la mesa: solo lectura,
        // un restaurante activo y sus platillos disponibles hoy.
        Assert.Equal(["Error401", "GuestPortal", "Login", "PublicMenuPage"], anonymous);
    }
}
