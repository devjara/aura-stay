using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;

namespace AuraStay.Web.Features.Notifications.GuestEmails.Services;

/// <summary>La escena de un correo y los colores que la acompañan.</summary>
public sealed record GuestEmailScene(string File, string Sky, string Ink, string Accent);

/// <summary>
/// Redacta los correos al huésped. La vista previa y el envío usan este mismo código. Todo lo que viene de fuera se escapa.
/// </summary>
public static class GuestEmailTemplate
{
    public const string ScenesPath = "/assets/images/email/";
    private const int SubjectMax = 200;
    private const string Muted = "#52606d";
    private const string Ink = "#1c2b36";

    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);

    public static EmailContent Build(string kind, string language, GuestEmailProperty property, GuestEmailStay stay, GuestEmailChoices choices)
    {
        var t = GuestEmailTexts.For(language);
        var copy = CopyOf(t, kind);
        var name = FirstName(stay.GuestName);
        var subject = Clip(copy.Subject(property.Name, stay.Code), SubjectMax);
        var heading = copy.Heading(name);
        var message = choices.Message.Trim();
        var scene = SceneOf(kind);
        var intro = kind == GuestEmailKinds.Arrival ? t.DaysLeft(Math.Max(1, stay.DaysLeft)) : copy.Body(stay.Code);
        var reply = !property.CanReply ? null : kind switch
        {
            GuestEmailKinds.Cancelled => t.ReplyIfUnexpected,
            GuestEmailKinds.Thanks => t.ReplyWithFeedback,
            _ => t.Reply
        };

        var html = new StringBuilder();
        var text = new StringBuilder();
        var cancelled = kind == GuestEmailKinds.Cancelled;

        html.Append("<!DOCTYPE html><html lang=\"").Append(t.Code).Append("\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><meta name=\"color-scheme\" content=\"light\"><title>").Append(E(subject)).Append("</title>");
        html.Append("<style>@media(max-width:480px){.mail-outer{padding:0!important}.mail-card{border-radius:0!important}.mail-heading{font-size:36px!important}.mail-day{font-size:50px!important}.mail-pad{padding-left:26px!important;padding-right:26px!important}}@media(max-width:340px){.mail-heading{font-size:30px!important}.mail-day{font-size:42px!important}.mail-pad{padding-left:18px!important;padding-right:18px!important}}</style></head>");
        html.Append("<body style=\"margin:0;padding:0;background:#f3f5f7;font-family:Inter,'Segoe UI',Helvetica,Arial,sans-serif;color:").Append(Ink).Append(";\">");
        html.Append("<div style=\"display:none;max-height:0;overflow:hidden;\">").Append(E(intro)).Append("</div>");
        html.Append("<table id=\"mail\" role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:#f3f5f7;\"><tr><td class=\"mail-outer\" align=\"center\" style=\"padding:18px 14px;\">");
        html.Append("<table class=\"mail-card\" role=\"presentation\" width=\"560\" cellpadding=\"0\" cellspacing=\"0\" style=\"width:100%;max-width:560px;background:#ffffff;border-radius:16px;overflow:hidden;\">");

        html.Append("<tr><td class=\"mail-pad\" bgcolor=\"").Append(scene.Sky).Append("\" style=\"padding:28px 36px 24px;background:").Append(scene.Sky).Append(";color:").Append(scene.Ink).Append(";\">");
        if (Image(property.LogoUrl) is { } logo)
            html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\"><tr><td bgcolor=\"#ffffff\" style=\"padding:8px 12px;border-radius:10px;background:#ffffff;\"><img src=\"").Append(E(logo)).Append("\" alt=\"").Append(E(property.Name)).Append("\" height=\"32\" style=\"display:block;height:32px;width:auto;max-width:200px;\"></td></tr></table>");
        else
            html.Append("<strong style=\"font-size:16px;font-weight:700;\">").Append(E(property.Name)).Append("</strong>");
        html.Append("<h1 class=\"mail-heading\" style=\"margin:24px 0 10px;font-size:42px;font-weight:700;line-height:1.1;letter-spacing:-1px;color:").Append(scene.Ink).Append(";\">").Append(E(heading)).Append("</h1>");
        html.Append("<p style=\"margin:0;font-size:17px;line-height:1.5;color:").Append(scene.Ink).Append(";\">").Append(E(intro)).Append("</p></td></tr>");
        text.AppendLine(heading).AppendLine().AppendLine(intro).AppendLine();

        AppendPicture(html, kind, property, scene);

        html.Append("<tr><td class=\"mail-pad\" style=\"padding:28px 36px 24px;font-size:15px;line-height:1.55;\">");

        if (kind == GuestEmailKinds.Payment)
            AppendMoney(html, text, t, stay, scene);
        else if (kind == GuestEmailKinds.Thanks)
        {
            var memory = t.Memory(stay.Unit);
            html.Append("<p style=\"margin:0 0 22px;font-size:17px;line-height:1.6;\">").Append(E(memory)).Append("</p>");
            text.AppendLine(memory).AppendLine();
        }
        else if (kind == GuestEmailKinds.Event)
            AppendEvent(html, text, t, stay.Event ?? throw new ArgumentException("Falta el evento del correo.", nameof(stay)), scene);
        else
            AppendStay(html, text, t, stay, scene, cancelled);

        if (kind == GuestEmailKinds.Arrival && choices.ShowSteps)
            AppendSteps(html, text, t, stay, property.HasWifi, scene);

        if (message.Length > 0)
        {
            html.Append("<p style=\"margin:0 0 20px;padding:16px 18px;border-radius:12px;font-size:15px;line-height:1.6;overflow-wrap:anywhere;background:").Append(scene.Sky).Append(";color:").Append(scene.Ink).Append(";\">")
                .Append(E(message.ReplaceLineEndings("\n")).Replace("&#xA;", "<br>").Replace("\n", "<br>")).Append("</p>");
            text.AppendLine(message).AppendLine();
        }

        if (property.WhatsAppNumber is { Length: > 0 } number)
        {
            var link = $"https://wa.me/{number}";
            html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" width=\"100%\" style=\"margin:2px 0 16px;\"><tr><td align=\"center\" bgcolor=\"").Append(scene.Accent).Append("\" style=\"border-radius:28px;background:").Append(scene.Accent).Append(";\">");
            html.Append("<a href=\"").Append(E(link)).Append("\" style=\"display:block;padding:16px 20px;font-size:16px;line-height:1.4;font-weight:600;color:#ffffff;text-decoration:none;\">").Append(E(t.WhatsApp)).Append("</a></td></tr></table>");
            text.Append(t.WhatsApp).Append(": ").AppendLine(link).AppendLine();
        }

        if (reply is not null)
        {
            html.Append("<p style=\"margin:0;font-size:14px;line-height:1.6;color:#52606d;\">").Append(E(reply)).Append("</p>");
            text.AppendLine(reply).AppendLine();
        }

        var footer = t.Footer(property.Name);
        html.Append("</td></tr><tr><td class=\"mail-pad\" align=\"center\" style=\"padding:0 36px 28px;text-align:center;font-size:13px;line-height:1.6;color:#5b6873;\">").Append(E(footer)).Append("</td></tr></table></td></tr></table></body></html>");
        text.Append(footer);

        return new(subject, html.ToString(), text.ToString());
    }

    /// <summary>La portada propia del alojamiento o, si no hay, la escena del correo. El pago y la cancelación llevan siempre su escena.</summary>
    private static void AppendPicture(StringBuilder html, string kind, GuestEmailProperty property, GuestEmailScene scene)
    {
        var photo = kind is GuestEmailKinds.Payment or GuestEmailKinds.Cancelled ? null : Image(property.PhotoUrl);
        var source = photo ?? (property.ScenesUrl is { Length: > 0 } root ? Image(root + scene.File) : null);
        if (source is null)
            return;

        html.Append("<tr><td bgcolor=\"").Append(scene.Sky).Append("\" style=\"padding:0;font-size:0;line-height:0;background:").Append(scene.Sky).Append(";\"><img src=\"").Append(E(source)).Append("\" alt=\"\" width=\"560\" style=\"display:block;width:100%;border:0;");
        html.Append(photo is null ? "height:auto;" : "height:240px;object-fit:cover;").Append("\"></td></tr>");
    }

    private static void AppendStay(StringBuilder html, StringBuilder text, GuestEmailTexts t, GuestEmailStay stay, GuestEmailScene scene, bool cancelled)
    {
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 22px;\"><tr>");
        AppendDayLabel(html, t.Arrival, "left");
        html.Append("<td></td>");
        AppendDayLabel(html, t.Departure, "right");
        html.Append("</tr><tr>");
        AppendDayNumber(html, stay.CheckIn, scene, cancelled, "left");
        html.Append("<td align=\"center\" valign=\"middle\" style=\"padding:0 8px;font-size:14px;line-height:20px;\"><span style=\"display:inline-block;padding:6px 11px;border-radius:20px;font-size:14px;line-height:20px;font-weight:600;white-space:nowrap;vertical-align:middle;background:").Append(scene.Sky).Append(";color:").Append(scene.Ink).Append(";\">").Append(E(t.Nights(stay.Nights))).Append("</span></td>");
        AppendDayNumber(html, stay.CheckOut, scene, cancelled, "right");
        html.Append("</tr><tr>");
        AppendDayDetail(html, t, stay.CheckIn, stay.CheckInTime, cancelled, "left");
        html.Append("<td></td>");
        AppendDayDetail(html, t, stay.CheckOut, stay.CheckOutTime, cancelled, "right");
        html.Append("</tr></table>");

        text.Append(t.Arrival).Append(": ").Append(stay.CheckIn.ToString("D", t.Format));
        text.AppendLine(cancelled ? "" : $" · {t.From(stay.CheckInTime)}");
        text.Append(t.Departure).Append(": ").Append(stay.CheckOut.ToString("D", t.Format));
        text.AppendLine(cancelled ? "" : $" · {t.Until(stay.CheckOutTime)}");

        List<(string, string)> rows = [(t.Accommodation, stay.Unit)];
        if (!cancelled)
            rows.Add((t.Guests, t.Occupancy(stay.Adults, stay.Children)));
        rows.Add((t.Booking, stay.Code));
        AppendRows(html, text, rows);
    }

    private static void AppendEvent(StringBuilder html, StringBuilder text, GuestEmailTexts t, GuestEmailEvent item, GuestEmailScene scene)
    {
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 22px;\"><tr>");
        AppendDayNumber(html, item.Date, scene, false, "left");
        html.Append("</tr><tr><td style=\"font-size:14px;line-height:1.5;color:").Append(Muted).Append(";\"><strong style=\"font-size:15px;font-weight:600;color:").Append(Ink).Append(";\">").Append(E(item.Date.ToString("MMMM yyyy", t.Format))).Append("</strong><br>").Append(E(item.Date.ToString("dddd", t.Format))).Append("</td></tr></table>");
        text.AppendLine(item.Date.ToString("D", t.Format));

        List<(string, string)> rows = [(t.EventKind, t.EventName(item)), (t.EventPeople, item.People.ToString("N0", t.Format))];
        if (!string.IsNullOrWhiteSpace(item.Coordinator))
            rows.Add((t.EventCoordinator, item.Coordinator));
        AppendRows(html, text, rows);

        html.Append("<p style=\"margin:0 0 20px;font-size:15px;line-height:1.6;\">").Append(E(t.EventNotHeld)).Append("</p>");
        text.AppendLine(t.EventNotHeld).AppendLine();
    }

    private static void AppendDayLabel(StringBuilder html, string label, string side) =>
        html.Append("<td width=\"36%\" align=\"").Append(side).Append("\" style=\"font-size:14px;line-height:1.5;color:").Append(Muted).Append(";\">").Append(E(label)).Append("</td>");

    private static void AppendDayNumber(StringBuilder html, DateOnly day, GuestEmailScene scene, bool cancelled, string side) =>
        html.Append("<td class=\"mail-day\" align=\"").Append(side).Append("\" valign=\"middle\" style=\"font-size:56px;font-weight:700;line-height:1.1;letter-spacing:-1.5px;color:").Append(scene.Ink).Append(cancelled ? ";text-decoration:line-through;\">" : ";\">").Append(day.Day.ToString(CultureInfo.InvariantCulture)).Append("</td>");

    private static void AppendDayDetail(StringBuilder html, GuestEmailTexts t, DateOnly day, TimeOnly hour, bool cancelled, string side)
    {
        html.Append("<td align=\"").Append(side).Append("\" valign=\"top\" style=\"font-size:14px;line-height:1.5;color:").Append(Muted).Append(";\"><strong style=\"font-size:15px;font-weight:600;color:").Append(Ink).Append(";\">").Append(E(day.ToString("MMMM", t.Format))).Append("</strong><br>").Append(E(day.ToString("dddd", t.Format)));
        if (!cancelled)
            html.Append("<br>").Append(E(t.Hour(hour)));
        html.Append("</td>");
    }

    private static void AppendMoney(StringBuilder html, StringBuilder text, GuestEmailTexts t, GuestEmailStay stay, GuestEmailScene scene)
    {
        var pending = Math.Max(0m, stay.Total - stay.Paid);
        var percent = stay.Total <= 0m ? 100 : (int)Math.Clamp(Math.Round(stay.Paid / stay.Total * 100m), 0m, 100m);
        var received = t.Money(stay.Payment, stay.Currency);
        var paid = t.Money(stay.Paid, stay.Currency);
        var due = t.Money(pending, stay.Currency);

        html.Append("<span style=\"font-size:14px;color:").Append(Muted).Append(";\">").Append(E(t.Received)).Append("</span><br><strong style=\"font-size:38px;line-height:1.25;letter-spacing:-1px;color:").Append(scene.Ink).Append(";\">").Append(E(received)).Append("</strong>");
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:14px 0 12px;border-radius:7px;overflow:hidden;background:").Append(scene.Sky).Append(";\"><tr>");
        if (percent > 0)
            html.Append("<td width=\"").Append(percent).Append("%\" height=\"14\" style=\"height:14px;font-size:0;line-height:0;background:").Append(scene.Accent).Append(";\">&nbsp;</td>");
        if (percent < 100)
            html.Append("<td height=\"14\" style=\"height:14px;font-size:0;line-height:0;background:").Append(scene.Sky).Append(";\">&nbsp;</td>");
        html.Append("</tr></table><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 22px;\"><tr>");
        html.Append("<td style=\"font-size:15px;\">").Append(E(t.Paid)).Append("<br><strong>").Append(E(paid)).Append("</strong></td>");
        html.Append("<td align=\"right\" style=\"font-size:15px;\">").Append(E(t.Pending)).Append("<br><strong>").Append(E(due)).Append("</strong></td></tr></table>");

        text.Append(t.Received).Append(": ").AppendLine(received);
        text.Append(t.Paid).Append(": ").AppendLine(paid);
        text.Append(t.Pending).Append(": ").AppendLine(due);
        AppendRows(html, text, [(t.Total, t.Money(stay.Total, stay.Currency)), (t.Booking, stay.Code)]);
    }

    private static void AppendSteps(StringBuilder html, StringBuilder text, GuestEmailTexts t, GuestEmailStay stay, bool hasWifi, GuestEmailScene scene)
    {
        string[] steps = [t.StepReception(stay.CheckInTime), t.StepPin, hasWifi ? t.StepPortalWithWifi : t.StepPortal];

        html.Append("<h2 style=\"margin:0 0 14px;font-size:18px;\">").Append(E(t.OnArrival)).Append("</h2><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 12px;\">");
        text.AppendLine(t.OnArrival);

        for (var i = 0; i < steps.Length; i++)
        {
            html.Append("<tr><td width=\"38\" valign=\"top\" style=\"padding:0 0 12px;\"><span style=\"display:inline-block;width:26px;height:26px;border-radius:13px;text-align:center;font-size:14px;line-height:26px;font-weight:700;background:").Append(scene.Sky).Append(";color:").Append(scene.Ink).Append(";\">").Append(i + 1).Append("</span></td>");
            html.Append("<td valign=\"top\" style=\"padding:2px 0 12px;font-size:15px;line-height:1.5;\">").Append(E(steps[i])).Append("</td></tr>");
            text.Append(i + 1).Append(". ").AppendLine(steps[i]);
        }

        html.Append("</table>");
        text.AppendLine();
    }

    private static void AppendRows(StringBuilder html, StringBuilder text, IReadOnlyList<(string Label, string Value)> rows)
    {
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 20px;\">");
        foreach (var (label, value) in rows)
        {
            html.Append("<tr><td style=\"padding:13px 14px 13px 0;border-top:1px solid #dfe5ea;font-size:15px;color:").Append(Muted).Append(";\">").Append(E(label)).Append("</td>");
            html.Append("<td align=\"right\" style=\"padding:13px 0;border-top:1px solid #dfe5ea;font-size:15px;font-weight:600;overflow-wrap:anywhere;\">").Append(E(value)).Append("</td></tr>");
            text.Append(label).Append(": ").AppendLine(value);
        }

        html.Append("</table>");
        text.AppendLine();
    }

    private static GuestEmailCopy CopyOf(GuestEmailTexts t, string kind) => kind switch
    {
        GuestEmailKinds.Confirmed => t.Confirmed,
        GuestEmailKinds.Payment => t.Payment,
        GuestEmailKinds.Arrival => t.Upcoming,
        GuestEmailKinds.Cancelled => t.Cancelled,
        GuestEmailKinds.Thanks => t.Thanks,
        GuestEmailKinds.Event => t.Event,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No es un correo al huésped.")
    };

    /// <summary>Cada correo tiene su escena. El cielo es el mismo color con el que empieza la imagen, para que el título y el dibujo se vean como una pieza.</summary>
    public static GuestEmailScene SceneOf(string kind) => kind switch
    {
        GuestEmailKinds.Confirmed => new("confirmed.png", "#cfe8ef", "#17404a", "#1f6b63"),
        GuestEmailKinds.Payment => new("payment.png", "#dcdcf5", "#2e3066", "#4a4e96"),
        GuestEmailKinds.Arrival => new("arrival.png", "#fde0c9", "#5a2c2a", "#9a4a3a"),
        GuestEmailKinds.Cancelled => new("cancelled.png", "#e3e3ee", "#3a3d57", "#575c7e"),
        GuestEmailKinds.Thanks => new("thanks.png", "#fff0bd", "#54390f", "#8a5a12"),
        GuestEmailKinds.Event => new("event.png", "#f6dbe6", "#56243f", "#9b3f68"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No es un correo al huésped.")
    };

    /// <summary>Una imagen que se puede poner: <c>https</c>, una ruta del propio panel en la vista previa o la propia máquina en desarrollo.</summary>
    private static string? Image(string? url) =>
        url is { Length: > 1 } && url[0] == '/' && url[1] != '/' ? url
        : Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ? uri.AbsoluteUri
        : null;

    private static string FirstName(string fullName) =>
        fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(p => p != "—") ?? "";

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];

    private static string E(string value) => Html.Encode(value);
}
