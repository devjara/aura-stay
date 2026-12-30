using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;


/// <summary>Una página del sitio público de una propiedad.</summary>
public class CmsPage
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>home</c>, <c>suites</c>, <c>dining</c>, <c>romance</c>, <c>events</c>.</summary>
    public string PageKey { get; set; } = "";

    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; }

    public List<CmsBlock> Blocks { get; set; } = [];
}

/// <summary>Un bloque de una página: la estructura, compartida por todos los idiomas.</summary>
public class CmsBlock
{
    public Guid Id { get; set; }
    public Guid PageId { get; set; }

    /// <summary>Clave estable dentro de la página: <c>hero</c>, <c>faq</c>, <c>offers-2</c>.</summary>
    public string BlockKey { get; set; } = "";

    /// <summary>Tipo del catálogo de bloques de C#: <c>hero</c>, <c>gallery</c>, <c>faq</c>.</summary>
    public string BlockType { get; set; } = "";

    /// <summary>Nombre con que el equipo reconoce el bloque en el editor; el público no lo ve.</summary>
    public string Name { get; set; } = "";

    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;

    /// <summary>No se puede eliminar, como la portada <c>home · hero</c>.</summary>
    public bool IsRequired { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public CmsPage? Page { get; set; }
    public List<CmsBlockContent> Contents { get; set; } = [];
}

/// <summary>El contenido de un bloque en un idioma, con borrador y publicado.</summary>
public class CmsBlockContent
{
    public Guid BlockId { get; set; }
    public string LanguageCode { get; set; } = "es";

    /// <summary>Versión del record del tipo de bloque con que se escribió el JSON.</summary>
    public int SchemaVersion { get; set; } = 1;

    public string DraftJson { get; set; } = "{}";

    /// <summary>Lo que ve el público; <c>null</c> si nunca se publicó en este idioma.</summary>
    public string? PublishedJson { get; set; }

    public DateTime? PublishedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public CmsBlock? Block { get; set; }
    public List<CmsBlockReference> References { get; set; } = [];
}

/// <summary>Una imagen, unidad o servicio que usa un bloque en un idioma.</summary>
public class CmsBlockReference
{
    public Guid BlockId { get; set; }
    public string LanguageCode { get; set; } = "es";

    /// <summary><c>media</c>, <c>unit</c> o <c>addon</c>.</summary>
    public string RefKind { get; set; } = "";

    public Guid RefId { get; set; }

    public CmsBlockContent? Content { get; set; }
}

/// <summary>Una imagen de la biblioteca del sitio, guardada en Cloudinary.</summary>
public class MediaAsset
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string FileName { get; set; } = "";

    /// <summary><c>image/png</c>, <c>image/jpeg</c> o <c>image/webp</c>, por la firma del archivo.</summary>
    public string ContentType { get; set; } = "";

    /// <summary>El <c>public_id</c> de Cloudinary.</summary>
    public string PublicId { get; set; } = "";

    /// <summary>La versión de Cloudinary, que va en la URL.</summary>
    public long Version { get; set; }

    public int SizeBytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public Guid? UploadedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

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

    public ICollection<ActivitySignup> Signups { get; set; } = [];
}

/// <summary>Las personas de una reserva que van a una actividad.</summary>
public class ActivitySignup
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid ActivityId { get; set; }
    public Guid BookingId { get; set; }

    /// <summary>Cuántas personas de la reserva van.</summary>
    public int People { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ResortActivity? Activity { get; set; }
    public Booking? Booking { get; set; }
}

/// <summary>Solicitud de boda o evento privado. Bandeja de leads.</summary>
public class PrivateEventInquiry
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public PrivateEventType EventType { get; set; }

    /// <summary>Qué evento es, cuando el tipo es «Otro evento».</summary>
    public string? CustomTypeName { get; set; }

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

    /// <summary>Cuándo se asignó a quien la lleva. Vacío si nació asignada.</summary>
    public DateTime? AssignedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Noches de hospedaje del grupo. Cero = nadie se queda a dormir.</summary>
    public int Nights { get; set; } = 1;

    /// <summary>Lo que se cobra por usar el lugar, aparte del hospedaje.</summary>
    public decimal VenueFee { get; set; }

    /// <summary>El porcentaje de impuestos que se suma al total. Cero si los precios ya los incluyen.</summary>
    public decimal TaxRatePercent { get; set; }

    /// <summary>Cuándo se confirmó por última vez.</summary>
    public DateTime? ConfirmedAtUtc { get; set; }

    public ICollection<InquiryGuest> Guests { get; set; } = [];
    public ICollection<InquiryUnit> Units { get; set; } = [];
    public ICollection<InquiryTask> Tasks { get; set; } = [];
}

/// <summary>Una unidad elegida para el grupo de un evento privado.</summary>
public class InquiryUnit
{
    public Guid Id { get; set; }
    public Guid InquiryId { get; set; }
    public Guid UnitId { get; set; }

    /// <summary>El hospedaje de todas las noches, con el precio del día en que se eligió.</summary>
    public decimal StayAmount { get; set; }

    /// <summary>El bloqueo que la aparta. <c>null</c> mientras solo está elegida.</summary>
    public Guid? ManualBlockId { get; set; }

    public PrivateEventInquiry? Inquiry { get; set; }
}

/// <summary>Algo que hay que tener listo antes de la fecha de un evento.</summary>
public class InquiryTask
{
    public Guid Id { get; set; }
    public Guid InquiryId { get; set; }
    public string Name { get; set; } = "";
    public bool IsDone { get; set; }
    public int SortOrder { get; set; }

    public PrivateEventInquiry? Inquiry { get; set; }
}

/// <summary>Lo que la propiedad permite en cada tipo de evento.</summary>
public class EventTypeRule
{
    public Guid PropertyId { get; set; }
    public PrivateEventType EventType { get; set; }
    public int? MaxGuests { get; set; }
    public TimeOnly? MusicUntil { get; set; }
    public decimal? DamageDeposit { get; set; }
}

/// <summary>Un invitado con nombre de un evento privado.</summary>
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

    /// <summary>Adultos que vienen con esta persona, sin contarla.</summary>
    public int ExtraAdults { get; set; }

    /// <summary>Menores que vienen con esta persona.</summary>
    public int ExtraMinors { get; set; }

    /// <summary>
    /// Lo que hay que tener en cuenta de esa persona: alergias, movilidad,
    /// con quién se sienta.
    /// </summary>
    public string? Notes { get; set; }

    public int SortOrder { get; set; }

    public PrivateEventInquiry? Inquiry { get; set; }
}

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

    /// <summary>El servicio del turno: desayuno, comida, cena o el que dé de alta el negocio.</summary>
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }

    public TimeOnly OpenTime { get; set; }
    public TimeOnly CloseTime { get; set; }
}

/// <summary>Un platillo de la carta de un restaurante.</summary>
public class Dish
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid RestaurantId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid CategoryId { get; set; }

    /// <summary>Opcional: no todas las categorías se dividen.</summary>
    public Guid? SubcategoryId { get; set; }

    /// <summary>0 = incluido en la estancia.</summary>
    public decimal Price { get; set; }

    public string? PhotoUrl { get; set; }

    /// <summary>El <c>public_id</c> de la foto en Cloudinary. Una copia del platillo lo comparte.</summary>
    public string? PhotoPublicId { get; set; }

    /// <summary>Falso = agotado hoy: sigue en la carta, pero no se ofrece.</summary>
    public bool IsAvailableToday { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public Category? Category { get; set; }
    public Subcategory? Subcategory { get; set; }
    public ICollection<DishDietTag> Tags { get; set; } = [];
    public ICollection<DishCustomTag> CustomTags { get; set; } = [];
}

/// <summary>Una etiqueta escrita por el restaurante, fuera de las de siempre.</summary>
public class DishCustomTag
{
    public Guid DishId { get; set; }
    public string Label { get; set; } = "";
}

/// <summary>Una etiqueta de dieta o alérgeno de un platillo.</summary>
public class DishDietTag
{
    public Guid DishId { get; set; }
    public AuraStay.Web.Features.Restaurant.Menus.Models.DietTag Tag { get; set; }
}

/// <summary>
/// El PDF de la carta de un restaurante, guardado en la base.
/// </summary>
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

    /// <summary>Cuántas personas van en cada mesa física: <c>4,4,4</c>. <c>null</c> si nadie lo ha dicho.</summary>
    public string? TableSizes { get; set; }

    /// <summary>La mesa con la que se juntó y que ahora lleva su comanda; <c>null</c> si va por su cuenta.</summary>
    public Guid? JoinedIntoId { get; set; }

    /// <summary>La silla en la que empieza este grupo dentro de la mesa que lo recibió.</summary>
    public int? JoinedFirstSeat { get; set; }
}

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
    public string? ReferenceCode { get; set; }

    public NotifyStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    /// <summary>La primera vez que alguien del equipo lo leyó. Quién lo ha leído está en <see cref="Reads"/>.</summary>
    public DateTime? ReadAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<NotificationRead> Reads { get; set; } = [];
}

/// <summary>Una persona que leyó un aviso del panel. Sin fila, para ella sigue sin leer.</summary>
public class NotificationRead
{
    public Guid NotificationId { get; set; }
    public Guid UserId { get; set; }
    public DateTime ReadAtUtc { get; set; }

    public Notification? Notification { get; set; }
}

/// <summary>Un correo de la bandeja de salida: se encola en la misma transacción que lo origina y un worker lo entrega.</summary>
public class EmailMessage
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>Qué correo es: <c>staff.invitation</c>, <c>auth.password_reset</c>.</summary>
    public string Kind { get; set; } = "";

    public string ToAddress { get; set; } = "";
    public string? ToName { get; set; }

    /// <summary>El remitente con el que salió, tal cual: <c>Aura Cabañas &lt;reservas@aura.mx&gt;</c>.</summary>
    public string FromAddress { get; set; } = "";
    public string? ReplyTo { get; set; }

    public string Subject { get; set; } = "";
    public string HtmlBody { get; set; } = "";
    public string TextBody { get; set; } = "";

    public EmailStatus Status { get; set; }

    /// <summary>El id que devolvió el proveedor; con él casan sus avisos de entrega.</summary>
    public string? ProviderMessageId { get; set; }

    public int Attempts { get; set; }
    public DateTime NextAttemptAtUtc { get; set; }
    public string? LastError { get; set; }

    /// <summary>Usuario, reserva o notificación que lo originó.</summary>
    public Guid? RelatedEntityId { get; set; }

    /// <summary>La clave que impide mandar dos veces el mismo aviso. <c>null</c> = se puede repetir.</summary>
    public string? DedupKey { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
}

/// <summary>Si un correo al huésped sale en una propiedad y desde cuándo.</summary>
public class GuestEmailRule
{
    public Guid PropertyId { get; set; }

    /// <summary><c>guest.confirmed</c>, <c>guest.payment</c>, <c>guest.arrival</c>, <c>guest.cancelled</c> o <c>guest.thanks</c>.</summary>
    public string Kind { get; set; } = "";

    public bool IsEnabled { get; set; }

    /// <summary>Lo que pasó antes de este momento no se avisa.</summary>
    public DateTime EnabledSinceUtc { get; set; }

    /// <summary>Con cuántos días de antelación sale. Solo en <c>guest.arrival</c>.</summary>
    public int? DaysBefore { get; set; }

    /// <summary>Si explica cómo usar el portal al llegar. Solo cuenta en <c>guest.arrival</c>.</summary>
    public bool ShowSteps { get; set; } = true;

    public DateTime UpdatedAtUtc { get; set; }
    public Guid? UpdatedByUserId { get; set; }
}

/// <summary>Una dirección a la que ya no se escribe: rebotó o marcó un correo como spam.</summary>
public class EmailSuppression
{
    public Guid Id { get; set; }

    /// <summary>En minúsculas y sin espacios.</summary>
    public string Address { get; set; } = "";

    /// <summary><c>bounced</c> o <c>complained</c>.</summary>
    public string Reason { get; set; } = "";

    public string? ProviderMessageId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Cómo firma sus correos una propiedad: con el dominio de AuraStay o con el suyo, ya verificado.</summary>
public class PropertyEmailSettings
{
    public Guid PropertyId { get; set; }

    /// <summary>El nombre que ve el huésped en el remitente. <c>null</c> = el de la propiedad.</summary>
    public string? SenderName { get; set; }

    /// <summary>A dónde llegan las respuestas. <c>null</c> = sin respuesta posible.</summary>
    public string? ReplyTo { get; set; }

    /// <summary>El dominio propio, en minúsculas: <c>aura-cabanas.mx</c>. <c>null</c> = el de AuraStay.</summary>
    public string? CustomDomain { get; set; }

    /// <summary>La parte antes de la arroba con el dominio propio: <c>reservas</c>.</summary>
    public string CustomLocalPart { get; set; } = "reservas";

    public string? ProviderDomainId { get; set; }
    public EmailDomainStatus? DomainStatus { get; set; }

    /// <summary>Los registros DNS que pide el proveedor, en JSON, para enseñarlos tal cual.</summary>
    public string? DnsRecordsJson { get; set; }

    public DateTime? DomainCheckedAtUtc { get; set; }
    public DateTime? DomainVerifiedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Qué canales tiene encendidos un evento en una propiedad.
/// </summary>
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

/// <summary>
/// Un evento de reserva o de cobro que ya se emitió. Evita que dos pasadas lo repitan.
/// </summary>
public class PublishedEvent
{
    /// <summary><c>booking.confirmed</c>, o <c>start</c> en la fila que dice desde cuándo emite la propiedad.</summary>
    public string EventType { get; set; } = "";

    /// <summary>El cambio de estado o el cobro que lo originó.</summary>
    public Guid SourceId { get; set; }

    public Guid PropertyId { get; set; }
    public DateTime PublishedAtUtc { get; set; }
}
