using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;

namespace AuraStay.Web.Features.Notifications.GuestEmails.Services;

/// <summary>El asunto, el título y el texto de un correo en un idioma.</summary>
public sealed record GuestEmailCopy(Func<string, string, string> Subject, Func<string, string> Heading, Func<string, string> Body);

/// <summary>Los textos fijos de los correos en un idioma, con su forma de escribir fechas, horas e importes.</summary>
public sealed record GuestEmailTexts
{
    public required string Code { get; init; }
    public required string Culture { get; init; }
    public required bool CurrencyFirst { get; init; }
    public required Func<TimeOnly, string> From { get; init; }
    public required Func<TimeOnly, string> Until { get; init; }
    public required Func<TimeOnly, string> Hour { get; init; }
    public required string Arrival { get; init; }
    public required string Departure { get; init; }
    public required string Accommodation { get; init; }
    public required string Guests { get; init; }
    public required string Booking { get; init; }
    public required string Received { get; init; }
    public required string Total { get; init; }
    public required string Paid { get; init; }
    public required string Pending { get; init; }
    public required string WhatsApp { get; init; }
    public required string Reply { get; init; }
    public required string ReplyIfUnexpected { get; init; }
    public required string ReplyWithFeedback { get; init; }
    public required string OnArrival { get; init; }
    public required Func<TimeOnly, string> StepReception { get; init; }
    public required string StepPin { get; init; }
    public required string StepPortal { get; init; }
    public required string StepPortalWithWifi { get; init; }
    public required Func<string, string> Footer { get; init; }
    public required Func<int, string> Nights { get; init; }
    public required Func<int, string> Adults { get; init; }
    public required Func<int, string> Children { get; init; }
    public required Func<int, string> DaysLeft { get; init; }
    public required Func<string, string> Memory { get; init; }
    public required GuestEmailCopy Confirmed { get; init; }
    public required GuestEmailCopy Payment { get; init; }
    public required GuestEmailCopy Upcoming { get; init; }
    public required GuestEmailCopy Cancelled { get; init; }
    public required GuestEmailCopy Thanks { get; init; }
    public required GuestEmailCopy Event { get; init; }
    public required string EventKind { get; init; }
    public required string EventPeople { get; init; }
    public required string EventCoordinator { get; init; }
    public required string EventNotHeld { get; init; }
    public required IReadOnlyDictionary<PrivateEventType, string> EventTypes { get; init; }

    /// <summary>El tipo de evento en este idioma, o lo que se escribió a mano.</summary>
    public string EventName(GuestEmailEvent item) =>
        item.Type == PrivateEventType.Other && !string.IsNullOrWhiteSpace(item.CustomType) ? item.CustomType : EventTypes[item.Type];

    public CultureInfo Format => CultureInfo.GetCultureInfo(Culture);

    public string Money(decimal amount, string currency)
    {
        var number = amount.ToString("N2", Format);
        return CurrencyFirst ? $"{currency} {number}" : $"{number} {currency}";
    }

    public string Occupancy(int adults, int children) =>
        children > 0 ? $"{Adults(adults)}, {Children(children)}" : Adults(adults);

    /// <summary>Los textos de un idioma. Uno que no se conoce cae en español.</summary>
    public static GuestEmailTexts For(string? language) => language?.Trim() switch
    {
        "en" => English,
        "fr" => French,
        "de" => German,
        _ => Spanish
    };

    private static Func<int, string> Count(string one, string many) => n => n == 1 ? $"1 {one}" : $"{n} {many}";

    /// <summary>«Te esperamos, Ana», o solo «Te esperamos» si no hay nombre.</summary>
    private static Func<string, string> Greet(string text) => name => name.Length == 0 ? text : $"{text}, {name}";

    private static string English12(TimeOnly time) => time.ToString("h:mm tt", CultureInfo.InvariantCulture);
    private static string French24(TimeOnly time) => time.ToString("H' h 'mm", CultureInfo.InvariantCulture);
    private static string Plain24(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static readonly GuestEmailTexts Spanish = new()
    {
        Code = "es",
        Culture = "es-MX",
        CurrencyFirst = true,
        From = t => $"Desde las {Plain24(t)}",
        Until = t => $"Hasta las {Plain24(t)}",
        Hour = Plain24,
        Arrival = "Llegada",
        Departure = "Salida",
        Accommodation = "Alojamiento",
        Guests = "Huéspedes",
        Booking = "Reserva",
        Received = "Recibimos",
        Total = "Total de la estancia",
        Paid = "Pagado",
        Pending = "Pendiente",
        WhatsApp = "Escribir por WhatsApp",
        Reply = "¿Tienes alguna duda? Responde a este correo.",
        ReplyIfUnexpected = "Si tú no lo pediste, responde a este correo.",
        ReplyWithFeedback = "Si olvidaste algo o quieres contarnos cómo te fue, responde a este correo.",
        OnArrival = "Cuando llegues",
        StepReception = t => $"Pasa a recepción a partir de las {Plain24(t)}.",
        StepPin = "Ahí te damos un PIN de cuatro dígitos.",
        StepPortal = "Con el PIN pides servicios desde tu teléfono.",
        StepPortalWithWifi = "Con el PIN ves la clave del Wi-Fi y pides servicios desde tu teléfono.",
        Footer = p => $"Correo enviado por AuraStay en nombre de {p}.",
        Nights = Count("noche", "noches"),
        Adults = Count("adulto", "adultos"),
        Children = Count("niño", "niños"),
        DaysLeft = n => n == 1 ? "Falta 1 día para tu estancia." : $"Faltan {n} días para tu estancia.",
        Memory = u => $"Guardamos un buen recuerdo de tu estancia en {u}. Vuelve cuando quieras.",
        Confirmed = new((p, _) => $"Tu reserva en {p} está confirmada", Greet("Te esperamos"), _ => "Tu reserva está confirmada. Estos son los datos de tu estancia."),
        Payment = new((_, c) => $"Recibimos tu pago · {c}", Greet("Gracias por tu pago"), _ => "Ya lo registramos en tu reserva."),
        Upcoming = new((p, _) => $"Tu estancia en {p} empieza pronto", Greet("Ya casi llegas"), _ => "Tu estancia empieza pronto y te esperamos."),
        Cancelled = new((p, _) => $"Tu reserva en {p} fue cancelada", Greet("Cancelamos tu reserva"), c => $"La reserva {c} ya no está activa."),
        Thanks = new((p, _) => $"Gracias por tu estancia en {p}", Greet("Gracias por visitarnos"), _ => "Fue un gusto recibirte."),
        Event = new((p, _) => $"Recibimos tu solicitud de evento · {p}", Greet("Gracias por escribirnos"), _ => "Ya tenemos los datos de tu evento y te vamos a contactar para verlo contigo."),
        EventKind = "Evento",
        EventPeople = "Personas",
        EventCoordinator = "Te atiende",
        EventNotHeld = "Esta fecha todavía no está apartada. La apartamos cuando confirmemos el evento contigo.",
        EventTypes = new Dictionary<PrivateEventType, string>
        {
            [PrivateEventType.Wedding] = "Boda",
            [PrivateEventType.Honeymoon] = "Luna de miel",
            [PrivateEventType.PrivateDinner] = "Cena privada",
            [PrivateEventType.Corporate] = "Evento corporativo",
            [PrivateEventType.Quinceanera] = "XV años",
            [PrivateEventType.Birthday] = "Cumpleaños",
            [PrivateEventType.Gathering] = "Reunión de amigos",
            [PrivateEventType.Other] = "Evento"
        }
    };

    public static readonly GuestEmailTexts English = new()
    {
        Code = "en",
        Culture = "en-US",
        CurrencyFirst = true,
        From = t => $"From {English12(t)}",
        Until = t => $"By {English12(t)}",
        Hour = English12,
        Arrival = "Check-in",
        Departure = "Check-out",
        Accommodation = "Accommodation",
        Guests = "Guests",
        Booking = "Booking",
        Received = "Payment received",
        Total = "Total for your stay",
        Paid = "Paid",
        Pending = "Balance due",
        WhatsApp = "Message us on WhatsApp",
        Reply = "Any questions? Just reply to this email.",
        ReplyIfUnexpected = "If you did not request this, please reply to this email.",
        ReplyWithFeedback = "If you left something behind or want to tell us about your stay, reply to this email.",
        OnArrival = "When you arrive",
        StepReception = t => $"Come to reception any time from {English12(t)}.",
        StepPin = "We will give you a four-digit PIN.",
        StepPortal = "Use it to request services from your phone.",
        StepPortalWithWifi = "Use it to see the Wi-Fi password and request services from your phone.",
        Footer = p => $"Email sent by AuraStay on behalf of {p}.",
        Nights = Count("night", "nights"),
        Adults = Count("adult", "adults"),
        Children = Count("child", "children"),
        DaysLeft = n => n == 1 ? "Your stay is 1 day away." : $"Your stay is {n} days away.",
        Memory = u => $"We have fond memories of your stay in {u}. Come back any time.",
        Confirmed = new((p, _) => $"Your booking at {p} is confirmed", Greet("We look forward to seeing you"), _ => "Your booking is confirmed. Here are the details of your stay."),
        Payment = new((_, c) => $"We received your payment · {c}", Greet("Thank you for your payment"), _ => "It has been added to your booking."),
        Upcoming = new((p, _) => $"Your stay at {p} starts soon", Greet("See you soon"), _ => "Your stay starts soon and we are ready to welcome you."),
        Cancelled = new((p, _) => $"Your booking at {p} has been cancelled", Greet("Your booking is cancelled"), c => $"Booking {c} is no longer active."),
        Thanks = new((p, _) => $"Thank you for staying at {p}", Greet("Thank you for visiting us"), _ => "It was a pleasure to have you."),
        Event = new((p, _) => $"We received your event request · {p}", Greet("Thank you for getting in touch"), _ => "We have the details of your event and will contact you to go over them."),
        EventKind = "Event",
        EventPeople = "People",
        EventCoordinator = "Your contact",
        EventNotHeld = "This date is not held yet. We will hold it once we confirm the event with you.",
        EventTypes = new Dictionary<PrivateEventType, string>
        {
            [PrivateEventType.Wedding] = "Wedding",
            [PrivateEventType.Honeymoon] = "Honeymoon",
            [PrivateEventType.PrivateDinner] = "Private dinner",
            [PrivateEventType.Corporate] = "Corporate event",
            [PrivateEventType.Quinceanera] = "Quinceañera",
            [PrivateEventType.Birthday] = "Birthday",
            [PrivateEventType.Gathering] = "Gathering of friends",
            [PrivateEventType.Other] = "Event"
        }
    };

    public static readonly GuestEmailTexts French = new()
    {
        Code = "fr",
        Culture = "fr-FR",
        CurrencyFirst = false,
        From = t => $"À partir de {French24(t)}",
        Until = t => $"Avant {French24(t)}",
        Hour = French24,
        Arrival = "Arrivée",
        Departure = "Départ",
        Accommodation = "Hébergement",
        Guests = "Voyageurs",
        Booking = "Réservation",
        Received = "Paiement reçu",
        Total = "Total du séjour",
        Paid = "Payé",
        Pending = "Solde à régler",
        WhatsApp = "Nous écrire sur WhatsApp",
        Reply = "Une question ? Répondez simplement à cet e-mail.",
        ReplyIfUnexpected = "Si vous n’êtes pas à l’origine de cette demande, répondez à cet e-mail.",
        ReplyWithFeedback = "Si vous avez oublié quelque chose ou souhaitez nous parler de votre séjour, répondez à cet e-mail.",
        OnArrival = "À votre arrivée",
        StepReception = t => $"Présentez-vous à la réception à partir de {French24(t)}.",
        StepPin = "Nous vous remettrons un code PIN à quatre chiffres.",
        StepPortal = "Il vous permet de demander des services depuis votre téléphone.",
        StepPortalWithWifi = "Il vous permet de voir le mot de passe Wi-Fi et de demander des services depuis votre téléphone.",
        Footer = p => $"E-mail envoyé par AuraStay pour {p}.",
        Nights = Count("nuit", "nuits"),
        Adults = Count("adulte", "adultes"),
        Children = Count("enfant", "enfants"),
        DaysLeft = n => n == 1 ? "Votre séjour commence dans 1 jour." : $"Votre séjour commence dans {n} jours.",
        Memory = u => $"Nous gardons un bon souvenir de votre séjour : {u}. Revenez quand vous voulez.",
        Confirmed = new((p, _) => $"Votre réservation est confirmée · {p}", Greet("Au plaisir de vous accueillir"), _ => "Votre réservation est confirmée. Voici les détails de votre séjour."),
        Payment = new((_, c) => $"Nous avons bien reçu votre paiement · {c}", Greet("Merci pour votre paiement"), _ => "Il a été ajouté à votre réservation."),
        Upcoming = new((p, _) => $"Votre séjour commence bientôt · {p}", Greet("À très bientôt"), _ => "Votre séjour commence bientôt et nous sommes prêts à vous accueillir."),
        Cancelled = new((p, _) => $"Votre réservation a été annulée · {p}", Greet("Votre réservation est annulée"), c => $"La réservation {c} n’est plus active."),
        Thanks = new((p, _) => $"Merci pour votre séjour · {p}", Greet("Merci de votre visite"), _ => "Ce fut un plaisir de vous accueillir."),
        Event = new((p, _) => $"Nous avons reçu votre demande d’événement · {p}", Greet("Merci de nous avoir écrit"), _ => "Nous avons les détails de votre événement et vous contacterons pour en parler."),
        EventKind = "Événement",
        EventPeople = "Personnes",
        EventCoordinator = "Votre contact",
        EventNotHeld = "Cette date n’est pas encore réservée. Elle le sera lorsque nous aurons confirmé l’événement avec vous.",
        EventTypes = new Dictionary<PrivateEventType, string>
        {
            [PrivateEventType.Wedding] = "Mariage",
            [PrivateEventType.Honeymoon] = "Lune de miel",
            [PrivateEventType.PrivateDinner] = "Dîner privé",
            [PrivateEventType.Corporate] = "Événement d’entreprise",
            [PrivateEventType.Quinceanera] = "Quinceañera",
            [PrivateEventType.Birthday] = "Anniversaire",
            [PrivateEventType.Gathering] = "Réunion entre amis",
            [PrivateEventType.Other] = "Événement"
        }
    };

    public static readonly GuestEmailTexts German = new()
    {
        Code = "de",
        Culture = "de-DE",
        CurrencyFirst = false,
        From = t => $"Ab {Plain24(t)} Uhr",
        Until = t => $"Bis {Plain24(t)} Uhr",
        Hour = Plain24,
        Arrival = "Anreise",
        Departure = "Abreise",
        Accommodation = "Unterkunft",
        Guests = "Gäste",
        Booking = "Buchung",
        Received = "Zahlung erhalten",
        Total = "Gesamtpreis",
        Paid = "Bezahlt",
        Pending = "Offener Betrag",
        WhatsApp = "Per WhatsApp schreiben",
        Reply = "Haben Sie Fragen? Antworten Sie einfach auf diese E-Mail.",
        ReplyIfUnexpected = "Falls Sie das nicht veranlasst haben, antworten Sie bitte auf diese E-Mail.",
        ReplyWithFeedback = "Falls Sie etwas vergessen haben oder uns von Ihrem Aufenthalt erzählen möchten, antworten Sie auf diese E-Mail.",
        OnArrival = "Bei Ihrer Ankunft",
        StepReception = t => $"Kommen Sie ab {Plain24(t)} Uhr zur Rezeption.",
        StepPin = "Dort erhalten Sie eine vierstellige PIN.",
        StepPortal = "Damit können Sie Services per Handy anfragen.",
        StepPortalWithWifi = "Damit sehen Sie das WLAN-Passwort und können Services per Handy anfragen.",
        Footer = p => $"E-Mail gesendet von AuraStay im Namen von {p}.",
        Nights = Count("Nacht", "Nächte"),
        Adults = Count("Erwachsener", "Erwachsene"),
        Children = Count("Kind", "Kinder"),
        DaysLeft = n => n == 1 ? "Ihr Aufenthalt beginnt in 1 Tag." : $"Ihr Aufenthalt beginnt in {n} Tagen.",
        Memory = u => $"Wir erinnern uns gern an Ihren Aufenthalt: {u}. Kommen Sie jederzeit wieder.",
        Confirmed = new((p, _) => $"Ihre Buchung ist bestätigt · {p}", Greet("Wir freuen uns auf Sie"), _ => "Ihre Buchung ist bestätigt. Hier finden Sie die Angaben zu Ihrem Aufenthalt."),
        Payment = new((_, c) => $"Wir haben Ihre Zahlung erhalten · {c}", Greet("Vielen Dank für Ihre Zahlung"), _ => "Sie wurde Ihrer Buchung gutgeschrieben."),
        Upcoming = new((p, _) => $"Ihr Aufenthalt beginnt bald · {p}", Greet("Bis bald"), _ => "Ihr Aufenthalt beginnt bald und wir sind bereit, Sie zu empfangen."),
        Cancelled = new((p, _) => $"Ihre Buchung wurde storniert · {p}", Greet("Ihre Buchung ist storniert"), c => $"Die Buchung {c} ist nicht mehr aktiv."),
        Thanks = new((p, _) => $"Vielen Dank für Ihren Aufenthalt · {p}", Greet("Danke für Ihren Besuch"), _ => "Es war uns eine Freude, Sie zu Gast zu haben."),
        Event = new((p, _) => $"Wir haben Ihre Veranstaltungsanfrage erhalten · {p}", Greet("Danke für Ihre Nachricht"), _ => "Wir haben die Angaben zu Ihrer Veranstaltung und melden uns bei Ihnen, um sie zu besprechen."),
        EventKind = "Veranstaltung",
        EventPeople = "Personen",
        EventCoordinator = "Ihre Ansprechperson",
        EventNotHeld = "Dieser Termin ist noch nicht reserviert. Wir reservieren ihn, sobald wir die Veranstaltung mit Ihnen bestätigt haben.",
        EventTypes = new Dictionary<PrivateEventType, string>
        {
            [PrivateEventType.Wedding] = "Hochzeit",
            [PrivateEventType.Honeymoon] = "Flitterwochen",
            [PrivateEventType.PrivateDinner] = "Privates Abendessen",
            [PrivateEventType.Corporate] = "Firmenveranstaltung",
            [PrivateEventType.Quinceanera] = "Quinceañera",
            [PrivateEventType.Birthday] = "Geburtstag",
            [PrivateEventType.Gathering] = "Treffen mit Freunden",
            [PrivateEventType.Other] = "Veranstaltung"
        }
    };
}
