namespace AuraStay.Web.Common.Security;

/// <summary>
/// Decide si una URL recibida de fuera se puede usar para redirigir.
/// </summary>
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

        if (candidate.Any(char.IsControl))
            return "/";

        if (candidate[0] != '/')
            return "/";

        if (candidate.StartsWith("//", StringComparison.Ordinal)
            || candidate.StartsWith("/\\", StringComparison.Ordinal))
            return "/";

        return candidate;
    }
}
