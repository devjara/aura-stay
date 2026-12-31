namespace AuraStay.Web.Common.Email;

/// <summary>
/// La cuenta de correo de la instalación: la clave de Resend, el dominio de
/// AuraStay desde el que firman las propiedades sin dominio propio y la URL
/// pública con la que se arman los enlaces de los correos.
/// </summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    /// <summary>La clave de la API de Resend. Vacía = los correos se escriben en el log y no salen.</summary>
    public string? ResendApiKey { get; set; }

    /// <summary>El secreto <c>whsec_…</c> del webhook de Resend, para comprobar sus avisos de entrega.</summary>
    public string? WebhookSecret { get; set; }

    /// <summary>El dominio de AuraStay, ya verificado en Resend: <c>correo.aurastay.com</c>.</summary>
    public string PlatformDomain { get; set; } = "";

    /// <summary>La raíz pública del panel, sin barra final: <c>https://dev.aurastay.com</c>.</summary>
    public string PublicBaseUrl { get; set; } = "";

    /// <summary>A dónde nos escriben los clientes desde el panel. Vacía = lo que piden se guarda y no se avisa por correo.</summary>
    public string SupportAddress { get; set; } = "";

    /// <summary>El buzón de pruebas de esta misma máquina: <c>http://localhost:8025</c>. Solo cuenta en desarrollo y sin clave de Resend.</summary>
    public string? TestInboxUrl { get; set; }

    /// <summary>Cada cuánto busca el worker correos pendientes.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(15);

    public bool SendsForReal => !string.IsNullOrWhiteSpace(ResendApiKey);

    /// <summary>La dirección del buzón de pruebas si se puede usar: sin envío real y en la propia máquina.</summary>
    public Uri? TestInbox =>
        !SendsForReal
        && Uri.TryCreate(TestInboxUrl, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https"
        && uri.IsLoopback
            ? uri
            : null;
}
