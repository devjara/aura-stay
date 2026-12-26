using System.Security.Claims;
using AuraStay.Web.Common.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AuraStay.Tests.Support;

/// <summary>Una sesión con la persona indicada, o sin nadie, para probar los servicios que anotan quién hizo algo.</summary>
public static class TestSession
{
    public static SessionUser For(Guid? user)
    {
        var identity = user is { } id ? new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "test") : new ClaimsIdentity();
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };

        return new SessionUser(new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance));
    }
}
