using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Text.Unicode;

namespace AuraStay.Web.Common.Email;

/// <summary>Cómo se ve la propiedad en sus correos.</summary>
public sealed record EmailBrand(string PropertyName, string? Color, string? LogoUrl)
{
    /// <summary>El teal de AuraStay, cuando la propiedad no tiene color propio.</summary>
    public const string DefaultColor = "#14786e";

    public string SafeColor => Color is { } c && HexColor.IsMatch(c) ? c : DefaultColor;

    private static readonly Regex HexColor = new("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled);
}

/// <summary>Un correo ya redactado, en HTML y en texto plano.</summary>
public sealed record EmailContent(string Subject, string Html, string Text);

/// <summary>
/// Los correos de AuraStay en castellano. Todo lo que viene de fuera se
/// escapa: nombres de personas, de la propiedad y del perfil.
/// </summary>
public static class EmailTemplates
{
    public const string StaffInvitationKind = "staff.invitation";
    public const string PasswordResetKind = "auth.password_reset";
    public const string InvoiceDataKind = "invoicing.customer_data";
    public const string InvoicePdfKind = "invoicing.custom_pdf";

    /// <summary>Escapa el marcado y deja los acentos y la eñe tal cual.</summary>
    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);

    /// <summary>Lo que dura el enlace para fijar contraseña: el plazo de los tokens de Identity.</summary>
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromDays(1);

    /// <summary>Alguien de la propiedad le dio de alta en el panel: que fije su contraseña.</summary>
    public static EmailContent StaffInvitation(EmailBrand brand, string personName, string roleName, string link) => Build(
        brand,
        subject: $"Tu acceso al panel de {brand.PropertyName}",
        preheader: "Fija tu contraseña para entrar al panel.",
        heading: Greeting(personName),
        paragraphs:
        [
            $"Te dieron de alta en el panel de {brand.PropertyName} con el perfil {roleName}.",
            "Para entrar, fija tu contraseña con el botón. Después entras con este correo y esa contraseña."
        ],
        action: ("Fijar mi contraseña", link),
        note: $"El enlace sirve una sola vez y caduca en {Hours(LinkLifetime)} horas. Si no esperabas este correo, puedes ignorarlo.");

    /// <summary>Pidió recuperar su contraseña desde la pantalla de entrada.</summary>
    public static EmailContent PasswordReset(EmailBrand brand, string personName, string link) => Build(
        brand,
        subject: $"Restablece tu contraseña de {brand.PropertyName}",
        preheader: "Elige una contraseña nueva para el panel.",
        heading: Greeting(personName),
        paragraphs:
        [
            "Alguien pidió restablecer la contraseña de tu cuenta en el panel.",
            "Si fuiste tú, elige una nueva con el botón. Tus sesiones abiertas se cerrarán."
        ],
        action: ("Elegir contraseña nueva", link),
        note: $"El enlace sirve una sola vez y caduca en {Hours(LinkLifetime)} horas. Si no lo pediste, ignora este correo: tu contraseña sigue igual.");

    /// <summary>El enlace para que un cliente escriba los datos de su factura.</summary>
    public static EmailContent InvoiceData(EmailBrand brand, string personName, string place, string link, DateOnly lastDay) => Build(
        brand,
        subject: $"Tus datos para la factura de {brand.PropertyName}",
        preheader: "Escríbelos desde tu celular, sin cuenta ni contraseña.",
        heading: Greeting(personName),
        paragraphs:
        [
            $"Para preparar la factura de {place} necesitamos tus datos fiscales.",
            "Escríbelos con el botón: no necesitas cuenta ni contraseña. Ten a la mano tu Constancia de Situación Fiscal."
        ],
        action: ("Escribir mis datos", link),
        note: $"El enlace sirve hasta el {lastDay.ToString("d 'de' MMMM", System.Globalization.CultureInfo.GetCultureInfo("es-MX"))} o hasta que salga tu factura. Si no la pediste, ignora este correo.");

    /// <summary>Un negocio nos pide su propio PDF de factura.</summary>
    public static EmailContent InvoicePdf(EmailBrand brand, string notes, string? link) => Build(
        brand,
        subject: $"PDF personalizado para {brand.PropertyName}",
        preheader: "Un cliente pide su propio diseño de factura.",
        heading: "Solicitud de PDF personalizado",
        paragraphs: [$"{brand.PropertyName} pide su propio PDF para las facturas.", notes],
        action: link is null ? null : ("Abrir su panel", link),
        note: "La solicitud también quedó guardada en Datos de facturación.");

    /// <summary>
    /// Un aviso del panel por correo para quien, por su perfil, ve el módulo del tema. Sin enlace si la instalación no tiene dirección pública.
    /// </summary>
    public static EmailContent StaffAlert(EmailBrand brand, string personName, string title, string message, string? code,
        string? link, string module) => Build(
        brand,
        subject: string.IsNullOrWhiteSpace(code) ? $"{title} · {brand.PropertyName}" : $"{title} · {code}",
        preheader: message,
        heading: title,
        paragraphs:
        [
            $"{Greeting(personName)}.",
            message
        ],
        action: link is null ? null : ("Abrir en el panel", link),
        note: $"Te llega porque tu perfil ve {module}. Los avisos por correo se encienden o apagan por evento en Notificaciones.");

    private static EmailContent Build(EmailBrand brand, string subject, string preheader, string heading,
        IReadOnlyList<string> paragraphs, (string Label, string Url)? action, string note)
    {
        var e = (string s) => Html.Encode(s);
        var color = brand.SafeColor;

        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        html.Append("<title>").Append(e(subject)).Append("</title></head>");
        html.Append("<body style=\"margin:0;padding:0;background:#f4f6f8;font-family:Segoe UI,Helvetica,Arial,sans-serif;color:#1f2937;\">");
        html.Append("<div style=\"display:none;max-height:0;overflow:hidden;\">").Append(e(preheader)).Append("</div>");
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:#f4f6f8;padding:32px 12px;\"><tr><td align=\"center\">");
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:560px;background:#ffffff;border-radius:12px;overflow:hidden;\">");
        html.Append("<tr><td style=\"height:6px;background:").Append(color).Append(";\"></td></tr>");
        html.Append("<tr><td style=\"padding:28px 32px 8px;\">");

        if (brand.LogoUrl is { Length: > 0 } logo && Uri.TryCreate(logo, UriKind.Absolute, out var logoUri) && logoUri.Scheme == Uri.UriSchemeHttps)
            html.Append("<img src=\"").Append(e(logoUri.AbsoluteUri)).Append("\" alt=\"").Append(e(brand.PropertyName)).Append("\" style=\"max-height:48px;max-width:200px;display:block;\">");
        else
            html.Append("<div style=\"font-size:18px;font-weight:700;color:").Append(color).Append(";\">").Append(e(brand.PropertyName)).Append("</div>");

        html.Append("</td></tr><tr><td style=\"padding:16px 32px 8px;\">");
        html.Append("<h1 style=\"margin:0 0 16px;font-size:22px;line-height:1.3;color:#111827;\">").Append(e(heading)).Append("</h1>");
        foreach (var p in paragraphs)
            html.Append("<p style=\"margin:0 0 14px;font-size:15px;line-height:1.6;\">").Append(e(p)).Append("</p>");

        if (action is { } button)
        {
            html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:22px 0;\"><tr><td style=\"border-radius:8px;background:").Append(color).Append(";\">");
            html.Append("<a href=\"").Append(e(button.Url)).Append("\" style=\"display:inline-block;padding:12px 24px;font-size:15px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:8px;\">").Append(e(button.Label)).Append("</a>");
            html.Append("</td></tr></table>");
            html.Append("<p style=\"margin:0 0 8px;font-size:13px;line-height:1.5;color:#6b7280;\">Si el botón no funciona, copia este enlace en tu navegador:</p>");
            html.Append("<p style=\"margin:0 0 18px;font-size:12px;line-height:1.5;word-break:break-all;color:#6b7280;\">").Append(e(button.Url)).Append("</p>");
        }
        html.Append("<p style=\"margin:0 0 24px;font-size:13px;line-height:1.5;color:#6b7280;\">").Append(e(note)).Append("</p>");
        html.Append("</td></tr><tr><td style=\"padding:16px 32px 24px;border-top:1px solid #e5e7eb;font-size:12px;color:#9ca3af;\">");
        html.Append("Correo enviado por AuraStay en nombre de ").Append(e(brand.PropertyName)).Append('.');
        html.Append("</td></tr></table></td></tr></table></body></html>");

        var text = new StringBuilder();
        text.AppendLine(heading).AppendLine();
        foreach (var p in paragraphs)
            text.AppendLine(p).AppendLine();
        if (action is { } textButton)
            text.Append(textButton.Label).Append(": ").AppendLine(textButton.Url).AppendLine();
        text.AppendLine(note).AppendLine();
        text.Append("Correo enviado por AuraStay en nombre de ").Append(brand.PropertyName).Append('.');

        return new(subject, html.ToString(), text.ToString());
    }

    private static string Greeting(string name)
    {
        var first = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.IsNullOrEmpty(first) ? "Hola" : $"Hola, {first}";
    }

    private static int Hours(TimeSpan span) => (int)Math.Round(span.TotalHours);
}
