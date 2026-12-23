using AuraStay.Web.Common.Security;

namespace AuraStay.Tests.Support;

/// <summary>Un permiso de editar fijo, para probar los servicios sin sesión.</summary>
public sealed class TestGuard(bool allows) : IEditGuard
{
    public static readonly TestGuard Allow = new(true);
    public static readonly TestGuard Deny = new(false);

    public Task<bool> AllowsAsync(string module) => Task.FromResult(allows);
}
