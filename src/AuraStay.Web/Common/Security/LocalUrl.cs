namespace AuraStay.Web.Common.Security;

/// <summary>
/// Decide si una URL recibida de fuera se puede usar para redirigir.
/// </summary>
/// <remarks>
/// <b>Qué evita.</b> El login acepta un <c>ReturnUrl</c> para devolver a la
/// persona a donde quería ir. Sin comprobarlo,
/// <c>/login?ReturnUrl=https://aurastay-falso/</c> sería un enlace que empieza
/// en el dominio real del hotel —y por eso resulta creíble— y termina en una
/// copia del panel pidiendo las credenciales otra vez. Es un redirector
/// abierto, y la defensa es no salir nunca del propio sitio.
///
/// Está en una clase aparte, y no dentro del componente, para poder probar
/// cada forma de escapar: las dos barras, la barra con contrabarra, el
/// esquema explícito y el salto de línea en la cabecera.
/// </remarks>
public static class LocalUrl
{
    /// <summary>
    /// Devuelve <paramref name="candidate"/> si es una ruta local, y
    /// <c>"/"</c> en cualquier otro caso.
    /// </summary>
    public static string SafeOrRoot(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
            return "/";

        // Un carácter de control dentro de la cabecera Location permitiría
        // partirla e inyectar otra (CRLF injection).
        if (candidate.Any(char.IsControl))
            return "/";

        // Tiene que empezar por una sola barra.
        if (candidate[0] != '/')
            return "/";

        // "//otro-dominio" y "/\otro-dominio" los resuelve el navegador como
        // absolutos, aunque empiecen por barra.
        if (candidate.StartsWith("//", StringComparison.Ordinal)
            || candidate.StartsWith("/\\", StringComparison.Ordinal))
            return "/";

        return candidate;
    }
}
