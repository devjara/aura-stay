namespace AuraStay.Web.Common.Security;

/// <summary>
/// Nombres de las claims propias de AuraStay.
/// </summary>
public static class AuthClaims
{
    /// <summary>
    /// Propiedad activa de la sesión, en formato <c>Guid</c>.
    /// </summary>
    public const string PropertyId = "property_id";

    /// <summary>
    /// Nombre para mostrar: «Gerencia», «Recepción».
    /// </summary>
    public const string FullName = "full_name";
}
