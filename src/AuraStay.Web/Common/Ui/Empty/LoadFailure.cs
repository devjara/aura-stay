using System.Security.Cryptography;

namespace AuraStay.Web.Common.Ui.Empty;

/// <summary>Una carga que falló: el código con el que quedó en el log, o el motivo si es uno que la persona puede entender.</summary>
public sealed record LoadFailure(string? Code, string? Reason = null)
{
    /// <summary>Un código corto, fácil de dictar.</summary>
    public static string NewCode()
    {
        var hex = RandomNumberGenerator.GetHexString(6);
        return $"{hex[..4]}-{hex[4..]}";
    }
}

/// <summary>Deja en el log lo que no cargó y devuelve lo que se enseña en pantalla.</summary>
public static class LoadFailures
{
    /// <summary>Registra el fallo. Un motivo escrito por AuraStay se enseña tal cual; cualquier otro error sale solo con su código.</summary>
    public static LoadFailure ReportLoad(this ILogger log, Exception exception, string what)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(exception);

        if (IsOurs(exception))
        {
            log.LogWarning(exception, "Carga fallida: {What}.", what);
            return new(null, exception.Message);
        }

        var code = LoadFailure.NewCode();
        log.LogError(exception, "Carga fallida: {What}. Código {Code}.", what, code);
        return new(code);
    }

    private static bool IsOurs(Exception exception) =>
        exception is InvalidOperationException { InnerException: null }
        && exception.Source?.StartsWith("AuraStay", StringComparison.Ordinal) == true;
}
