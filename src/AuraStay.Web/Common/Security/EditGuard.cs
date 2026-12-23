namespace AuraStay.Web.Common.Security;

/// <summary>El perfil deja ver la sección, pero no cambiarla.</summary>
public sealed class EditDeniedException() : InvalidOperationException(Text)
{
    public const string Text = "Tu perfil permite ver esta sección, pero no hacer cambios. Pide el permiso al administrador.";
}

/// <summary>
/// Si la persona de la sesión puede hacer cambios en un módulo.
/// </summary>
public interface IEditGuard
{
    Task<bool> AllowsAsync(string module);
}

/// <summary>
/// El permiso de editar, leído de la misma caché que protege las pantallas.
/// </summary>
public sealed class EditGuard(PrincipalAccessor principal, AccessGrantCache grants) : IEditGuard
{
    public async Task<bool> AllowsAsync(string module) =>
        principal.Current is { } user && (await grants.ForAsync(user)).Allows(module, AccessLevel.Edit);
}

/// <summary>La forma corta de exigirlo al principio de un método que escribe.</summary>
public static class EditGuardExtensions
{
    public static async Task RequireAsync(this IEditGuard guard, string module)
    {
        if (!await guard.AllowsAsync(module))
            throw new EditDeniedException();
    }
}
