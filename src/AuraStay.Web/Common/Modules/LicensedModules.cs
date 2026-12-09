using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Common.Modules;

/// <summary>
/// Módulos que se contratan por propiedad. Su interruptor vive en
/// <c>core.PropertyModules</c> y se suma a los permisos de cada persona.
/// </summary>
public static class LicensedModules
{
    /// <summary>El sitio web con AuraStay: sin él no existe el editor del CMS.</summary>
    public const string Cms = "cms";

    /// <summary>El módulo contratado que exige un módulo de permisos, o nulo si no exige ninguno.</summary>
    public static string? For(string accessModule) => accessModule switch
    {
        ModuleAccess.Cms => Cms,
        _ => null
    };
}
