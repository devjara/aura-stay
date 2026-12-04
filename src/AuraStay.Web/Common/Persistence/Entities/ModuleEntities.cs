using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

// Entidades de los esquemas de módulo: `cms`, `events`, `restaurant` y
// `notify`. Van juntas porque ninguna tiene todavía slice que la consuma; se
// separarán en ficheros propios cuando esos módulos se construyan.

// ─────────────────────────── cms ───────────────────────────

/// <summary>Bloque de contenido de una página pública, por idioma.</summary>
public class CmsSection
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>home</c>, <c>suites</c>, <c>dining</c>, <c>romance</c>.</summary>
    public string PageSlug { get; set; } = "";

    /// <summary><c>hero</c>, <c>manifesto</c>, <c>offers</c>.</summary>
    public string SectionKey { get; set; } = "";

    public string LanguageCode { get; set; } = "es";

    /// <summary>Contenido flexible del bloque. Validado con <c>ISJSON</c> en BD.</summary>
    public string ContentJson { get; set; } = "{}";

    public int SortOrder { get; set; }
    public bool IsPublished { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Biblioteca de imágenes y PDFs de la propiedad.</summary>
public class MediaAsset
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string FileName { get; set; } = "";
    public string Url { get; set; } = "";
    public string MimeType { get; set; } = "";
    public long SizeBytes { get; set; }
    public Guid? UploadedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

// ────────────────────────── events ──────────────────────────

/// <summary>Agenda pública del resort: yoga, sunset DJ, cata.</summary>
public class ResortActivity
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly ActivityDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? Location { get; set; }
    public int? Capacity { get; set; }
    public bool IsPublished { get; set; }
}

/// <summary>Solicitud de boda o evento privado. Bandeja de leads.</summary>
public class PrivateEventInquiry
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public PrivateEventType EventType { get; set; }
    public string Title { get; set; } = "";
    public DateOnly DesiredDate { get; set; }
    public int EstimatedGuests { get; set; }
    public string ClientName { get; set; } = "";
    public string ClientEmail { get; set; } = "";
    public string? ClientPhone { get; set; }
    public string? Notes { get; set; }

    /// <summary>
    /// Reserva la fecha en exclusiva. La regla de «una boda confirmada por
    /// día» la hace cumplir un índice único filtrado, no esta columna sola.
    /// </summary>
    public bool BlocksWeddingDate { get; set; }

    public InquiryStatus Status { get; set; }
    public Guid? AssignedToUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<InquiryGuest> Guests { get; set; } = [];
}

/// <summary>Un invitado con nombre de un evento privado.</summary>
/// <remarks>
/// <para>
/// <b>La lista puede estar incompleta a propósito</b>, igual que la de
/// acompañantes de una reserva. <c>EstimatedGuests</c> es lo que el cliente
/// dijo al pedir presupuesto y sigue siendo lo que manda para el aforo y el
/// menú; esta tabla son los nombres que han ido llegando, que en una boda
/// aparecen con semanas de diferencia. De ahí el «12 de 90 capturados» de la
/// ficha, y de ahí que <b>no</b> haya <c>CHECK</c> que ate el número de filas
/// a la estimación: rompería el caso normal.
/// </para>
/// <para>
/// Sin <c>PropertyId</c> y sin filtro global, como las otras hijas: solo se
/// lee a través de su solicitud, que ya está filtrada.
/// </para>
/// </remarks>
public class InquiryGuest
{
    public Guid Id { get; set; }
    public Guid InquiryId { get; set; }
    public string Name { get; set; } = "";

    /// <summary>
    /// Adulto o menor. Ver <see cref="EventGuestKind"/>: no decide nada por sí
    /// solo, es lo que el coordinador cuenta para menús y asientos.
    /// </summary>
    public EventGuestKind Kind { get; set; } = EventGuestKind.Adult;

    /// <summary>
    /// Lo que hay que tener en cuenta de esa persona: alergias, movilidad,
    /// con quién se sienta.
    /// </summary>
    /// <remarks>
    /// Texto libre y corto a propósito. Un catálogo cerrado de alergias se
    /// queda corto el primer día, y lo que necesita el coordinador es poder
    /// escribir «sin gluten, va en silla de ruedas» y que se lea.
    /// </remarks>
    public string? Notes { get; set; }

    public int SortOrder { get; set; }

    public PrivateEventInquiry? Inquiry { get; set; }
}

// ──────────────────────── restaurant ────────────────────────

/// <summary>Centro de consumo.</summary>
public class Restaurant
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";
    public string CuisineType { get; set; } = "";
    public string? DressCode { get; set; }

    /// <summary>Comensales máximos por turno.</summary>
    public int MaxCapacityPerSlot { get; set; }

    public string? MenuPdfUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }

    public ICollection<RestaurantSchedule> Schedules { get; set; } = [];
}

/// <summary>Horario de apertura por día y turno.</summary>
public class RestaurantSchedule
{
    public Guid Id { get; set; }
    public Guid RestaurantId { get; set; }

    /// <summary>
    /// Convenio de .NET: <c>0</c> = domingo. Distinto del bitmask de
    /// <see cref="RateRule"/>, que pone el lunes en el bit 0; aquí es un día
    /// suelto y no una máscara.
    /// </summary>
    public byte DayOfWeek { get; set; }

    public MealPeriod MealPeriod { get; set; }
    public TimeOnly OpenTime { get; set; }
    public TimeOnly CloseTime { get; set; }
}

/// <summary>Un platillo de la carta de un restaurante.</summary>
/// <remarks>
/// Lleva <c>PropertyId</c> aunque se alcance por el restaurante: los
/// indicadores de la carta cuentan platillos de toda la propiedad sin pasar
/// por uno, y el filtro global necesita la columna (sección 8.3).
/// </remarks>
public class Dish
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid RestaurantId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public AuraStay.Web.Features.Restaurant.Menus.Models.DishCategory Category { get; set; }

    /// <summary>0 = incluido en la estancia.</summary>
    public decimal Price { get; set; }

    public string? PhotoUrl { get; set; }

    /// <summary>Falso = agotado hoy: sigue en la carta, pero no se ofrece.</summary>
    public bool IsAvailableToday { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public ICollection<DishDietTag> Tags { get; set; } = [];
}

/// <summary>Una etiqueta de dieta o alérgeno de un platillo.</summary>
/// <remarks>
/// Tabla hija y no una máscara de bits: la solución ya tiene dos convenios de
/// días incompatibles y no necesita un tercero de etiquetas.
/// </remarks>
public class DishDietTag
{
    public Guid DishId { get; set; }
    public AuraStay.Web.Features.Restaurant.Menus.Models.DietTag Tag { get; set; }
}

/// <summary>
/// El PDF de la carta de un restaurante, guardado en la base.
/// </summary>
/// <remarks>
/// <para>
/// En la base y no en disco: la aplicación no tiene almacén de archivos, y
/// un PDF en <c>wwwroot</c> no sobrevive a un despliegue ni se respalda con
/// la base. Una carta pesa unos cientos de KB; el límite es 10 MB.
/// </para>
/// <para>
/// Uno por restaurante: subir otro lo sustituye. Se sirve en
/// <c>/menu/{id}/pdf</c>, sin sesión, igual que la carta pública.
/// </para>
/// </remarks>
public class RestaurantMenuDocument
{
    public Guid RestaurantId { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>El nombre con que se subió, para descargarlo con el mismo.</summary>
    public string FileName { get; set; } = "";

    public byte[] Content { get; set; } = [];
    public int SizeBytes { get; set; }
    public DateTime UploadedAtUtc { get; set; }
    public Guid? UploadedByUserId { get; set; }
}

/// <summary>Reserva de mesa.</summary>
public class RestaurantReservation
{
    public Guid Id { get; set; }
    public Guid RestaurantId { get; set; }

    /// <summary><c>null</c> si no es un huésped hospedado.</summary>
    public Guid? BookingId { get; set; }

    public DateOnly ReservationDate { get; set; }
    public TimeOnly TimeSlot { get; set; }
    public int PartySize { get; set; }
    public string GuestName { get; set; } = "";
    public string? GuestEmail { get; set; }
    public string? GuestPhone { get; set; }
    public string? DietaryNotes { get; set; }
    public TableStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

// ────────────────────────── notify ──────────────────────────

/// <summary>Plantilla de mensaje por evento, canal e idioma.</summary>
public class NotificationTemplate
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>
    /// Clave del evento disparador: <c>booking.confirmed</c>,
    /// <c>booking.cancelled</c>. Cadena libre, no el enum de eventos privados.
    /// </summary>
    public string EventType { get; set; } = "";

    public NotifyChannel Channel { get; set; }
    public string LanguageCode { get; set; } = "es";
    public string? Subject { get; set; }

    /// <summary>Texto con variables <c>{{GuestName}}</c>, <c>{{BookingCode}}</c>.</summary>
    public string BodyTemplate { get; set; } = "";

    public bool IsActive { get; set; } = true;
}

/// <summary>Notificación enviada o pendiente, y bitácora de la campana.</summary>
public class Notification
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>Destino si el canal es <see cref="NotifyChannel.InApp"/>.</summary>
    public Guid? TargetUserId { get; set; }

    public NotifyChannel Channel { get; set; }
    public string EventType { get; set; } = "";

    /// <summary>Correo, teléfono o rol.</summary>
    public string Recipient { get; set; } = "";

    public string Title { get; set; } = "";
    public string MessageBody { get; set; } = "";

    /// <summary>Reserva, evento o reserva de mesa, para navegar al clic.</summary>
    public Guid? RelatedEntityId { get; set; }

    /// <summary>
    /// El folio legible del registro: <c>AUR-2026-0087</c>, <c>OP-0112</c>.
    /// </summary>
    /// <remarks>
    /// Añadido el 1 de diciembre de 2026 para el centro de notificaciones.
    /// <see cref="RelatedEntityId"/> sirve para navegar pero no se puede
    /// enseñar, y sacar el folio de él obligaría a saber en qué tabla buscar
    /// según el tipo de evento. Es un <i>snapshot</i>: la alerta dice el folio
    /// que tenía el registro cuando ocurrió.
    /// </remarks>
    public string? ReferenceCode { get; set; }

    public NotifyStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// Qué canales tiene encendidos un evento en una propiedad.
/// </summary>
/// <remarks>
/// Los eventos en sí no están en la base: son código
/// (<c>NotificationCatalog</c>), porque solo existe un evento si algo del
/// programa lo dispara. Sin fila para un evento valen los canales por defecto
/// del catálogo; la fila aparece la primera vez que alguien toca un
/// interruptor.
/// </remarks>
public class EventRule
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>booking.confirmed</c>. Una sola fila por evento y propiedad.</summary>
    public string EventType { get; set; } = "";

    public bool PanelEnabled { get; set; }
    public bool EmailEnabled { get; set; }
    public bool WebhookEnabled { get; set; }
}

/// <summary>Un receptor de webhooks, normalmente un flujo de n8n.</summary>
public class WebhookEndpoint
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Siempre HTTPS. Que no apunte a una dirección interna se comprueba al conectar.</summary>
    public string Url { get; set; } = "";

    /// <summary>
    /// El secreto de firma, <b>cifrado</b> con Data Protection.
    /// </summary>
    /// <remarks>
    /// Cifrado y no con hash, porque hay que poder recuperarlo para firmar
    /// cada envío. Si las claves de Data Protection se pierden, el secreto
    /// deja de poder leerse y hay que generar otro: es el precio de no tenerlo
    /// en claro en una copia de seguridad.
    /// </remarks>
    public string ProtectedSecret { get; set; } = "";

    public bool IsActive { get; set; } = true;

    /// <summary>Lo que respondió la última vez. <c>0</c> si no respondió; <c>null</c> si nunca se probó.</summary>
    public int? LastHttpStatus { get; set; }

    public DateTime? LastTriggeredAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<WebhookSubscription> Subscriptions { get; set; } = [];
}

/// <summary>Un evento al que está suscrito un endpoint.</summary>
public class WebhookSubscription
{
    public Guid WebhookEndpointId { get; set; }
    public string EventType { get; set; } = "";

    public WebhookEndpoint? Endpoint { get; set; }
}

/// <summary>
/// Un envío a un webhook, salga bien o mal.
/// </summary>
/// <remarks>
/// <b>Sobrevive al endpoint.</b> Borrar un endpoint deja su historial con la FK
/// en <c>null</c> y el nombre copiado en <see cref="EndpointName"/>: lo que se
/// le mandó a n8n sigue siendo un hecho aunque el receptor ya no exista.
/// </remarks>
public class WebhookDelivery
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid? WebhookEndpointId { get; set; }

    /// <summary>Copia del nombre del endpoint en el momento del envío.</summary>
    public string EndpointName { get; set; } = "";

    public string EventType { get; set; } = "";

    /// <summary>El cuerpo exacto que se envió y se firmó. Un reintento manda este mismo.</summary>
    public string Payload { get; set; } = "";

    /// <summary><c>0</c> si no hubo respuesta: caído, sin DNS, destino bloqueado o fuera de plazo.</summary>
    public int HttpStatus { get; set; }

    public int LatencyMs { get; set; }
    public int Attempts { get; set; } = 1;

    /// <summary>Qué respondió antes del último reintento.</summary>
    public int? PreviousHttpStatus { get; set; }

    public string? ErrorMessage { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? RetriedAtUtc { get; set; }
}
