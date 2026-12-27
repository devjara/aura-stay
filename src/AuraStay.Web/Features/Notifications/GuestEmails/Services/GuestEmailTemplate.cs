using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;

namespace AuraStay.Web.Features.Notifications.GuestEmails.Services;

/// <summary>
/// Redacta los correos al huésped. La vista previa y el envío usan este mismo código. Todo lo que viene de fuera se escapa.
/// </summary>
public static class GuestEmailTemplate
{
    public const string PlaceholderPath = "/assets/images/aurastay/email-placeholder.jpg";
    private const int SubjectMax = 200;
    private const string Muted = "#52627a";
    private const string Ink = "#14253d";

    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);

    public static EmailContent Build(string kind, string language, GuestEmailProperty property, GuestEmailStay stay, GuestEmailChoices choices)
    {
        var t = GuestEmailTexts.For(language);
        var copy = CopyOf(t, kind);
        var name = FirstName(stay.GuestName);
        var subject = Clip(copy.Subject(property.Name, stay.Code), SubjectMax);
        var heading = copy.Heading(name);
        var chip = kind == GuestEmailKinds.Arrival ? t.DaysLeft(Math.Max(1, stay.DaysLeft)) : copy.Chip;
        var message = choices.Message.Trim();
        var color = BrandRules.ReadableShade(property.Color);
        var soft = Soften(color);

        var body = copy.Body(stay.Code);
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
        html.Append("<style>@media(max-width:360px){.mail-outer{padding:10px 7px 14px!important}.mail-pad{padding:20px 16px!important}.mail-heading{font-size:23px!important}.mail-day{font-size:32px!important}.mail-date{padding:16px 4px!important;font-size:12px!important}.mail-row{font-size:13px!important}.mail-copy{font-size:14px!important}.mail-photo{height:140px!important}}</style></head>");
        html.Append("<body style=\"margin:0;padding:0;background:#f3f5f7;font-family:Inter,'Segoe UI',Helvetica,Arial,sans-serif;color:").Append(Ink).Append(";\">");
        html.Append("<div style=\"display:none;max-height:0;overflow:hidden;\">").Append(E(body)).Append("</div>");
        html.Append("<table id=\"mail\" role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:#f3f5f7;\"><tr><td class=\"mail-outer\" align=\"center\" style=\"padding:18px 14px;\">");
        html.Append("<table role=\"presentation\" width=\"560\" cellpadding=\"0\" cellspacing=\"0\" style=\"width:100%;max-width:560px;background:#ffffff;border:1px solid #e2e7ed;border-radius:12px;overflow:hidden;\">");

        html.Append("<tr><td class=\"mail-pad\" style=\"padding:20px 24px;\">");
        if (Image(property.LogoUrl) is { } logo)
            html.Append("<img src=\"").Append(E(logo)).Append("\" alt=\"").Append(E(property.Name)).Append("\" height=\"40\" style=\"display:block;height:40px;width:auto;max-width:220px;\">");
        else
        {
            var initial = property.Name.Length > 0 ? StringInfo.GetNextTextElement(property.Name) : "";
            html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\"><tr><td width=\"38\" height=\"38\" align=\"center\" style=\"width:38px;height:38px;border-radius:10px;font-size:23px;font-weight:700;background:").Append(soft).Append(";color:").Append(color).Append(";\">").Append(E(initial)).Append("</td>");
            html.Append("<td style=\"padding-left:12px;font-size:18px;font-weight:700;color:").Append(color).Append(";\">").Append(E(property.Name)).Append("</td></tr></table>");
        }
        html.Append("</td></tr>");

        if (kind is GuestEmailKinds.Confirmed or GuestEmailKinds.Arrival or GuestEmailKinds.Thanks && Image(property.PhotoUrl) is { } photo)
        {
            const int height = 168;
            html.Append("<tr><td style=\"padding:0;\"><img class=\"mail-photo\" src=\"").Append(E(photo)).Append("\" alt=\"\" width=\"560\" height=\"").Append(height)
                .Append("\" style=\"display:block;width:100%;height:").Append(height).Append("px;object-fit:cover;\"></td></tr>");
        }

        html.Append("<tr><td class=\"mail-pad\" style=\"padding:24px;font-size:15px;line-height:1.55;\">");
        if (chip.Length > 0)
        {
            var (chipBack, chipInk) = ChipColors(kind);
            html.Append("<span style=\"display:inline-block;padding:5px 11px;border-radius:6px;font-size:12px;font-weight:600;background:").Append(chipBack).Append(";color:").Append(chipInk).Append(";\">").Append(E(chip)).Append("</span>");
        }
        html.Append("<h1 class=\"mail-heading\" style=\"margin:16px 0 10px;font-size:26px;font-weight:700;line-height:1.25;letter-spacing:-.3px;\">").Append(E(heading)).Append("</h1>");
        html.Append("<p class=\"mail-copy\" style=\"margin:0 0 22px;font-size:15px;line-height:1.6;color:#475569;\">").Append(E(body)).Append("</p>");
        text.AppendLine(heading).AppendLine().AppendLine(body).AppendLine();

        if (kind == GuestEmailKinds.Payment)
            AppendMoney(html, text, t, stay, color, soft);
        else if (kind != GuestEmailKinds.Thanks)
            AppendStay(html, text, t, stay, cancelled ? "#eef1f4" : soft, cancelled);

        if (kind == GuestEmailKinds.Arrival && choices.ShowSteps)
            AppendSteps(html, text, t, stay, property.HasWifi, color, soft);

        if (message.Length > 0)
        {
            html.Append("<p style=\"margin:0 0 20px;padding:15px 16px;border-left:3px solid #bfa777;border-radius:0 8px 8px 0;background:#f8f3e9;font-size:14px;line-height:1.6;color:#62543b;overflow-wrap:anywhere;\">")
                .Append(E(message.ReplaceLineEndings("\n")).Replace("&#xA;", "<br>").Replace("\n", "<br>")).Append("</p>");
            text.AppendLine(message).AppendLine();
        }

        if (property.WhatsAppNumber is { Length: > 0 } number)
        {
            var link = $"https://wa.me/{number}";
            html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:2px 0 12px;\"><tr><td style=\"border-radius:8px;background:").Append(color).Append(";\">");
            html.Append("<a href=\"").Append(E(link)).Append("\" style=\"display:inline-block;padding:13px 18px;font-size:14px;line-height:1.4;font-weight:600;color:#ffffff;text-decoration:none;\">").Append(E(t.WhatsApp)).Append("</a></td></tr></table>");
            text.Append(t.WhatsApp).Append(": ").AppendLine(link).AppendLine();
        }

        if (reply is not null)
        {
            html.Append("<p style=\"margin:0;font-size:13px;line-height:1.6;color:#637084;\">").Append(E(reply)).Append("</p>");
            text.AppendLine(reply).AppendLine();
        }

        var footer = t.Footer(property.Name);
        html.Append("</td></tr><tr><td class=\"mail-pad\" style=\"padding:16px 24px;border-top:1px solid #e6ebf1;background:#f8fafb;font-size:12px;line-height:1.7;color:#637084;\"><strong style=\"display:block;margin-bottom:4px;font-size:14px;font-weight:600;color:#334c58;\">").Append(E(property.Name)).Append("</strong>").Append(E(footer)).Append("</td></tr></table></td></tr></table></body></html>");
        text.Append(footer);

        return new(subject, html.ToString(), text.ToString());
    }

    private static void AppendStay(StringBuilder html, StringBuilder text, GuestEmailTexts t, GuestEmailStay stay, string back, bool cancelled)
    {
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 14px;background:").Append(back).Append(";border:1px solid #dfeae7;border-radius:10px;\"><tr>");
        AppendDay(html, t, t.Arrival, stay.CheckIn, t.From(stay.CheckInTime), cancelled);
        html.Append("<td align=\"center\" style=\"padding:18px 0;\"><span style=\"display:inline-block;padding:5px 8px;border:1px solid #dce6e0;border-radius:20px;background:#ffffff;color:#476359;font-size:11px;white-space:nowrap;\">").Append(E(t.Nights(stay.Nights))).Append("</span></td>");
        AppendDay(html, t, t.Departure, stay.CheckOut, t.Until(stay.CheckOutTime), cancelled);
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

    private static void AppendDay(StringBuilder html, GuestEmailTexts t, string label, DateOnly day, string hour, bool cancelled)
    {
        html.Append("<td class=\"mail-date\" width=\"38%\" align=\"center\" style=\"padding:18px 6px;font-size:12px;line-height:1.55;color:#526779;\">").Append(E(label));
        html.Append("<br><strong class=\"mail-day\" style=\"font-size:38px;font-weight:700;line-height:1.3;color:").Append(Ink).Append(cancelled ? ";text-decoration:line-through;\">" : ";\">").Append(day.Day.ToString(CultureInfo.InvariantCulture)).Append("</strong>");
        html.Append("<br><strong style=\"font-size:14px;font-weight:600;color:").Append(Ink).Append(";\">").Append(E(day.ToString("MMMM", t.Format))).Append("</strong>");
        html.Append("<br>").Append(E(day.ToString("dddd", t.Format)));
        if (!cancelled)
            html.Append("<br><span style=\"display:inline-block;margin-top:8px;font-size:11px;\">").Append(E(hour)).Append("</span>");
        html.Append("</td>");
    }

    private static void AppendMoney(StringBuilder html, StringBuilder text, GuestEmailTexts t, GuestEmailStay stay, string color, string soft)
    {
        var pending = Math.Max(0m, stay.Total - stay.Paid);
        var percent = stay.Total <= 0m ? 100 : (int)Math.Clamp(Math.Round(stay.Paid / stay.Total * 100m), 0m, 100m);
        var received = t.Money(stay.Payment, stay.Currency);
        var paid = t.Money(stay.Paid, stay.Currency);
        var due = t.Money(pending, stay.Currency);

        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 14px;background:").Append(soft).Append(";border:1px solid #dfe8f0;border-radius:10px;\"><tr><td style=\"padding:20px;\">");
        html.Append("<span style=\"font-size:13px;color:#3f4e64;\">").Append(E(t.Received)).Append("</span><br><strong style=\"font-size:32px;line-height:1.3;\">").Append(E(received)).Append("</strong>");
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:12px 0 10px;border-radius:5px;overflow:hidden;background:#ffffff;\"><tr>");
        if (percent > 0)
            html.Append("<td width=\"").Append(percent).Append("%\" height=\"10\" style=\"height:10px;font-size:0;line-height:0;background:").Append(color).Append(";\">&nbsp;</td>");
        if (percent < 100)
            html.Append("<td height=\"10\" style=\"height:10px;font-size:0;line-height:0;background:#ffffff;\">&nbsp;</td>");
        html.Append("</tr></table><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\"><tr>");
        html.Append("<td style=\"font-size:14px;\">").Append(E(t.Paid)).Append("<br><strong>").Append(E(paid)).Append("</strong></td>");
        html.Append("<td align=\"right\" style=\"font-size:14px;\">").Append(E(t.Pending)).Append("<br><strong>").Append(E(due)).Append("</strong></td></tr></table></td></tr></table>");

        text.Append(t.Received).Append(": ").AppendLine(received);
        text.Append(t.Paid).Append(": ").AppendLine(paid);
        text.Append(t.Pending).Append(": ").AppendLine(due);
        AppendRows(html, text, [(t.Total, t.Money(stay.Total, stay.Currency)), (t.Booking, stay.Code)]);
    }

    private static void AppendSteps(StringBuilder html, StringBuilder text, GuestEmailTexts t, GuestEmailStay stay, bool hasWifi, string color, string soft)
    {
        string[] steps = [t.StepReception(stay.CheckInTime), t.StepPin, hasWifi ? t.StepPortalWithWifi : t.StepPortal];

        html.Append("<h2 style=\"margin:0 0 10px;font-size:17px;\">").Append(E(t.OnArrival)).Append("</h2><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 14px;\">");
        text.AppendLine(t.OnArrival);

        for (var i = 0; i < steps.Length; i++)
        {
            html.Append("<tr><td width=\"38\" valign=\"top\" style=\"padding:0 0 10px;\"><span style=\"display:inline-block;width:26px;height:26px;border-radius:13px;text-align:center;font-size:13px;line-height:26px;font-weight:700;background:").Append(soft).Append(";color:").Append(color).Append(";\">").Append(i + 1).Append("</span></td>");
            html.Append("<td valign=\"top\" style=\"padding:1px 0 10px;font-size:15px;line-height:1.5;\">").Append(E(steps[i])).Append("</td></tr>");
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
            html.Append("<tr><td class=\"mail-row\" style=\"padding:13px 14px 13px 0;border-bottom:1px solid #e6ebf1;font-size:14px;color:").Append(Muted).Append(";\">").Append(E(label)).Append("</td>");
            html.Append("<td class=\"mail-row\" align=\"right\" style=\"padding:13px 0;border-bottom:1px solid #e6ebf1;font-size:14px;font-weight:600;color:#243c4c;overflow-wrap:anywhere;\">").Append(E(value)).Append("</td></tr>");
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
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No es un correo al huésped.")
    };

    private static (string Back, string Ink) ChipColors(string kind) => kind switch
    {
        GuestEmailKinds.Confirmed => ("#dcf1e3", "#1f5a38"),
        GuestEmailKinds.Payment => ("#dde9f8", "#234f80"),
        GuestEmailKinds.Arrival => ("#fbe7d3", "#7a4413"),
        _ => ("#e9edf2", "#43526a")
    };

    /// <summary>El color del negocio mezclado con blanco, para los recuadros. Outlook no entiende transparencias.</summary>
    public static string Soften(string color)
    {
        static int Mix(int channel) => (int)Math.Round(255 - (255 - channel) * 0.11);

        var channels = new[] { 1, 3, 5 }.Select(i => Mix(int.Parse(color.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
        return "#" + string.Concat(channels.Select(c => c.ToString("x2", CultureInfo.InvariantCulture)));
    }

    /// <summary>Una imagen que se puede poner: <c>https</c>, o una ruta del propio panel en la vista previa.</summary>
    private static string? Image(string? url) =>
        url is { Length: > 1 } && url[0] == '/' && url[1] != '/' ? url
        : Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.AbsoluteUri
        : null;

    private static string FirstName(string fullName) =>
        fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(p => p != "—") ?? "";

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];

    private static string E(string value) => Html.Encode(value);
}
