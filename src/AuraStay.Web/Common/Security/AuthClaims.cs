namespace AuraStay.Web.Common.Security;

/// <summary>
/// Nombres de las claims propias de AuraStay.
/// </summary>
/// <remarks>
/// Viven aquí y no en el servicio de autenticación porque tienen <b>dos
/// extremos</b>: <c>AuthService</c> las escribe en la cookie y
/// <c>SessionTenantContext</c> las lee para aislar los datos. Si el nombre
/// estuviera en el emisor, la capa de persistencia tendría que depender de la
/// de características para leer su propia sesión, que es la dependencia al
/// revés.
///
/// Las claims estándar (<c>NameIdentifier</c>, <c>Name</c>, <c>Email</c>,
/// <c>Role</c>) no se repiten aquí: las nombra <c>ClaimTypes</c>.
/// </remarks>
public static class AuthClaims
{
    /// <summary>
    /// Propiedad activa de la sesión, en formato <c>Guid</c>.
    /// </summary>
    /// <remarks>
    /// <b>Ausente</b> cuando el usuario es <c>SuperAdmin</c>, no vacía: una
    /// cadena vacía no se distingue de un valor corrupto, y el alcance de los
    /// datos no es sitio para una ambigüedad. Quién ve todo se decide por el
    /// rol.
    /// </remarks>
    public const string PropertyId = "property_id";
}
