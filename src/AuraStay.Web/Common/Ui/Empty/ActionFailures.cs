namespace AuraStay.Web.Common.Ui.Empty;

/// <summary>Qué se le dice a la persona cuando una acción falla, y qué queda en el log.</summary>
public static class ActionFailures
{
    /// <summary>Lo que se dice cuando no se sabe si el cambio llegó a guardarse.</summary>
    public const string Unconfirmed = "No pudimos confirmar el resultado. Comprueba si el cambio se hizo antes de repetirlo.";

    /// <summary>Si el mensaje lo escribió AuraStay para la persona. Los de EF, .NET o SQL Server no lo son.</summary>
    public static bool IsExplained(this Exception exception) =>
        exception is InvalidOperationException { InnerException: null }
        && exception.Source?.StartsWith("AuraStay", StringComparison.Ordinal) == true;

    /// <summary>El texto para la pantalla: el motivo si es nuestro; si no, un aviso con el código con el que quedó en el log.</summary>
    public static string ReportAction(this ILogger log, Exception exception, string message = Unconfirmed)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(exception);

        if (exception.IsExplained())
            return exception.Message;

        var code = LoadFailure.NewCode();
        log.LogError(exception, "Acción fallida. Código {Code}.", code);
        return $"{message} Código {code}.";
    }
}
