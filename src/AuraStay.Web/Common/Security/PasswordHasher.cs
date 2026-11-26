using System.Security.Cryptography;

namespace AuraStay.Web.Common.Security;

/// <summary>
/// Hash de contraseñas con PBKDF2-SHA256.
/// </summary>
/// <remarks>
/// <b>Formato con versión al frente:</b>
/// <c>pbkdf2-sha256$&lt;iteraciones&gt;$&lt;sal-b64&gt;$&lt;hash-b64&gt;</c>.
///
/// Llevar el algoritmo y las iteraciones dentro del propio hash permite subir
/// el coste más adelante sin invalidar las contraseñas ya guardadas: cada fila
/// dice con qué parámetros se creó. Y lo que no cumple el formato
/// <b>no verifica nunca</b>, que es justo lo que hace inofensivo el centinela
/// <c>NO-LOGIN::…</c> de la semilla.
///
/// Las iteraciones salen de la recomendación de OWASP para PBKDF2-SHA256.
/// Cuestan unos cientos de milisegundos por intento, y ese coste es
/// deliberado: es el mismo freno para quien prueba contraseñas en masa.
/// </remarks>
public static class PasswordHasher
{
    private const string Prefix = "pbkdf2-sha256";
    private const int Iterations = 600_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    /// <summary>Longitud mínima aceptada al fijar una contraseña.</summary>
    public const int MinLength = 12;

    /// <summary>
    /// Tope de longitud. No es una restricción de seguridad sino de servicio:
    /// PBKDF2 procesa toda la entrada, así que una contraseña de un megabyte
    /// sería una denegación de servicio barata de provocar.
    /// </summary>
    public const int MaxLength = 256;

    /// <summary>
    /// Hash de una contraseña que nadie tiene, para gastar el mismo tiempo
    /// cuando el correo no existe.
    /// </summary>
    /// <remarks>
    /// Sin esto, un correo inexistente responde en microsegundos y uno real
    /// en cientos de milisegundos: la diferencia es un oráculo que permite
    /// enumerar las cuentas del hotel sin acertar ninguna contraseña.
    /// </remarks>
    public static readonly string DecoyHash = Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    public static string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);

        return string.Join('$',
            Prefix,
            Iterations.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
    }

    /// <summary>
    /// Comprueba una contraseña contra un hash guardado.
    /// </summary>
    /// <remarks>
    /// Devuelve <c>false</c> ante cualquier formato que no reconozca, en vez
    /// de lanzar: un hash corrupto o centinela es un intento fallido, no un
    /// error 500 que además delataría que esa cuenta existe.
    /// </remarks>
    public static bool Verify(string? storedHash, string? password)
    {
        if (string.IsNullOrEmpty(storedHash) || string.IsNullOrEmpty(password))
            return false;

        if (password.Length > MaxLength)
            return false;

        var parts = storedHash.Split('$');

        if (parts.Length != 4 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
            return false;

        if (!int.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out var iterations)
            || iterations is < 1 or > 10_000_000)
            return false;

        byte[] salt;
        byte[] expected;

        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length == 0 || expected.Length == 0)
            return false;

        var actual = Rfc2898DeriveBytes.Pbkdf2(
            password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

        // Comparación de tiempo fijo: un `==` sale en el primer byte distinto y
        // filtra, byte a byte, cuánto se acertó.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    /// <summary>
    /// Una contraseña vale para fijarla como nueva.
    /// </summary>
    /// <remarks>
    /// <b>No se sanea, se rechaza.</b> Limpiar caracteres de una contraseña la
    /// cambia en silencio: el usuario teclearía lo mismo mañana y no entraría,
    /// sin ninguna pista de por qué. Esa es la diferencia con los campos de
    /// texto normales, donde sanear es lo correcto.
    /// </remarks>
    public static bool IsAcceptable(string? password, out string? problem)
    {
        if (string.IsNullOrEmpty(password))
        {
            problem = "La contraseña no puede estar vacía.";
            return false;
        }

        if (password.Length < MinLength)
        {
            problem = $"La contraseña necesita al menos {MinLength} caracteres.";
            return false;
        }

        if (password.Length > MaxLength)
        {
            problem = $"La contraseña no puede pasar de {MaxLength} caracteres.";
            return false;
        }

        if (password.Any(char.IsControl))
        {
            problem = "La contraseña no puede contener caracteres de control.";
            return false;
        }

        var classes = 0;
        if (password.Any(char.IsLower)) classes++;
        if (password.Any(char.IsUpper)) classes++;
        if (password.Any(char.IsDigit)) classes++;
        if (password.Any(c => !char.IsLetterOrDigit(c))) classes++;

        if (classes < 3)
        {
            problem = "Combina al menos tres de estos: minúsculas, mayúsculas, dígitos y símbolos.";
            return false;
        }

        problem = null;
        return true;
    }
}
