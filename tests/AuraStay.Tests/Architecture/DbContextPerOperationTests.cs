using System.Reflection;
using AuraStay.Web.Common.Persistence;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace AuraStay.Tests.Architecture;

/// <summary>
/// La regla «una operación, un contexto» de CLAUDE.md, comprobada en cada compilación: nadie recibe el <c>AppDbContext</c> del circuito salvo las excepciones contadas.
/// </summary>
public sealed class DbContextPerOperationTests
{
    /// <summary>
    /// Quienes pueden recibir el contexto, y por qué. Añadir uno aquí es una decisión, no un trámite: se explica en docs/technical/common/persistence.md.
    /// </summary>
    private static readonly Dictionary<string, string> Allowed = new()
    {
        ["AuraStay.Web.Features.Admin.Roles.Services.StaffAccessService"] = "UserManager va atado al contexto del circuito",
        ["AuraStay.Web.Features.Auth.Services.PasswordLinkService"] = "UserManager va atado al contexto del circuito",
        ["AuraStay.Web.Common.Email.EmailDispatcher"] = "corre en un ámbito por vuelta del servicio en segundo plano",
        ["AuraStay.Web.Common.Email.EmailEventHandler"] = "corre en un ámbito por petición del webhook",
    };

    /// <summary>
    /// Un servicio nuevo nace con <c>IDbContextFactory</c>: si alguien vuelve a inyectar el contexto, esto falla y dice quién.
    /// </summary>
    [Fact]
    public void No_service_takes_the_circuit_context_in_its_constructor()
    {
        var offenders = AppTypes()
            .Where(t => !Allowed.ContainsKey(t.FullName!))
            .Where(t => t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(AppDbContext))))
            .Select(t => t.FullName)
            .Order()
            .ToList();

        Assert.True(offenders.Count == 0,
            "Reciben AppDbContext en el constructor; pásalos a IDbContextFactory<AppDbContext>: " + string.Join(", ", offenders));
    }

    /// <summary>
    /// Lo mismo en las pantallas: un componente no inyecta el contexto, usa un servicio.
    /// </summary>
    [Fact]
    public void No_component_injects_the_circuit_context()
    {
        var offenders = AppTypes()
            .Where(t => typeof(IComponent).IsAssignableFrom(t))
            .Where(t => t.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Any(p => p.PropertyType == typeof(AppDbContext) && p.GetCustomAttribute<InjectAttribute>() is not null))
            .Select(t => t.FullName)
            .Order()
            .ToList();

        Assert.True(offenders.Count == 0, "Inyectan AppDbContext: " + string.Join(", ", offenders));
    }

    /// <summary>
    /// Una excepción que ya no hace falta se quita: la lista no crece sola.
    /// </summary>
    [Fact]
    public void Every_allowed_exception_still_exists_and_still_needs_it()
    {
        var stale = Allowed.Keys
            .Where(name =>
            {
                var type = typeof(AppDbContext).Assembly.GetType(name);
                return type is null || !type.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(AppDbContext)));
            })
            .ToList();

        Assert.True(stale.Count == 0, "Ya no reciben AppDbContext; quítalos de la lista: " + string.Join(", ", stale));
    }

    private static IEnumerable<Type> AppTypes() =>
        typeof(AppDbContext).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.FullName is not null)
            .Where(t => t != typeof(AppDbContext) && !t.FullName!.Contains(".Migrations."))
            .Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false));
}
