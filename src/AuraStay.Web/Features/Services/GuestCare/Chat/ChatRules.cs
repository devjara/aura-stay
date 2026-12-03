using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Un mensaje tal como lo guarda y lo devuelve <see cref="IChatMessageStore"/>.</summary>
public sealed record StoredMessage(Guid Id, Guid PropertyId, Guid BookingId, ChatAuthor Author, bool IsInternal,
    Guid? StaffUserId, string StaffName, string Body, DateTime SentAtUtc);

/// <summary>Lo que el panel necesita de cada conversación sin leer sus mensajes.</summary>
public sealed record ConversationState(Guid BookingId, DateTime LastMessageAtUtc, int UnreadForStaff);

/// <summary>
/// Las reglas del chat, compartidas por el panel, el portal y el archivado.
/// </summary>
/// <remarks>Las decisiones de fondo están en <c>guestcarechat.md</c>.</remarks>
public static class ChatRules
{
    public const int MaxBody = 1000;

    /// <summary>Mensajes por minuto que admite el portal a una misma estancia.</summary>
    public const int GuestMessagesPerMinute = 10;

    /// <summary>PIN fallidos seguidos antes de bloquear el portal de esa estancia.</summary>
    public const int MaxPinAttempts = 5;

    public static readonly TimeSpan PinLockout = TimeSpan.FromMinutes(15);

    public const int DefaultArchiveGraceHours = 24;

    /// <summary>Mensajes por hora que admite el portal a una misma estancia.</summary>
    public const int GuestMessagesPerHour = 60;

    /// <summary>
    /// El texto saneado de un mensaje del personal, o el motivo por el que no se puede enviar.
    /// </summary>
    /// <remarks>Los del huésped pasan además el filtro de basura completo (<see cref="ChatContentFilter"/>).</remarks>
    public static string CleanBody(string? text)
    {
        var verdict = ChatContentFilter.Inspect(text, ChatAuthor.Staff);
        return verdict.Accepted ? verdict.Body! : throw new InvalidOperationException(verdict.Reason);
    }

    /// <summary>Un PIN de cuatro dígitos, sin ceros a la izquierda que se pierdan al dictarlo.</summary>
    public static string NewPin() => RandomNumberGenerator.GetInt32(1000, 10000).ToString();

    public static bool IsPinShaped(string? pin) => pin is { Length: 4 } && pin.All(char.IsAsciiDigit);

    /// <summary>
    /// El instante de salida de una estancia, en UTC.
    /// </summary>
    /// <remarks>
    /// La hora pactada de la reserva o, si no hay, la de la casa. Se lee como
    /// hora local del servidor, igual que el resto de pantallas.
    /// </remarks>
    public static DateTime CheckoutUtc(DateOnly checkOut, TimeOnly? bookingTime, TimeOnly propertyTime) =>
        checkOut.ToDateTime(bookingTime ?? propertyTime, DateTimeKind.Local).ToUniversalTime();

    /// <summary>
    /// Si la estancia sigue en casa: no ha salido y aún no llegó su hora.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Una sola regla para los dos lados.</b> Decide a la vez si el portal
    /// abre y si la conversación sale en la bandeja del panel. Si fueran dos
    /// reglas, recepción podría contestar a las 12:05 un mensaje de las 11:55
    /// que el huésped ya no puede leer, porque su portal cerró a las 12:00.
    /// </para>
    /// <para>
    /// Para dar más tiempo se amplía la hora de salida en la reserva. Es la
    /// misma regla que <c>InHouseStay.HasAccess</c>, del lado del servidor.
    /// </para>
    /// </remarks>
    public static bool StillInHouse(BookingStatus status, DateTime checkoutUtc, DateTime nowUtc) =>
        status == BookingStatus.CheckedIn && nowUtc < checkoutUtc;

    /// <summary>Si el portal de una estancia admite entrar. Es <see cref="StillInHouse"/>.</summary>
    public static bool PortalOpen(BookingStatus status, DateTime checkoutUtc, DateTime nowUtc) =>
        StillInHouse(status, checkoutUtc, nowUtc);

    /// <summary>Si una conversación de una estancia que ya no está en casa toca archivarse.</summary>
    public static bool ShouldArchive(BookingStatus status, DateTime checkoutUtc, DateTime nowUtc, int graceHours) =>
        status != BookingStatus.CheckedIn && nowUtc >= checkoutUtc.AddHours(graceHours);

    /// <summary>
    /// Minutos promedio entre un mensaje del huésped y la primera respuesta del personal.
    /// </summary>
    /// <remarks>Las notas internas no cuentan como respuesta: el huésped no las ve.</remarks>
    public static int ResponseMinutes(IEnumerable<StoredMessage> messages)
    {
        var minutes = new List<double>();
        foreach (var thread in messages.GroupBy(m => m.BookingId))
        {
            DateTime? pending = null;
            foreach (var message in thread.OrderBy(m => m.SentAtUtc))
            {
                if (message.Author == ChatAuthor.Guest) pending ??= message.SentAtUtc;
                else if (message.Author == ChatAuthor.Staff && !message.IsInternal && pending is { } at)
                {
                    minutes.Add((message.SentAtUtc - at).TotalMinutes);
                    pending = null;
                }
            }
        }
        return minutes.Count == 0 ? 0 : (int)Math.Round(minutes.Average());
    }

    // ──────────────────────────────── histórico ──────────────────────────────

    private sealed record TranscriptLine(Guid Id, string Author, bool Internal, string Staff, string Body, DateTime At);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>El hilo como JSON comprimido con gzip, para <c>ops.GuestConversationArchives</c>.</summary>
    public static byte[] Compress(IEnumerable<StoredMessage> messages)
    {
        var lines = messages.OrderBy(m => m.SentAtUtc)
            .Select(m => new TranscriptLine(m.Id, m.Author.ToString(), m.IsInternal, m.StaffName, m.Body, m.SentAtUtc))
            .ToArray();

        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            JsonSerializer.Serialize(gzip, lines, Json);
        return output.ToArray();
    }

    /// <summary>Lo inverso de <see cref="Compress"/>.</summary>
    public static IReadOnlyList<StoredMessage> Decompress(byte[] transcript, Guid propertyId, Guid bookingId)
    {
        using var input = new MemoryStream(transcript);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        var lines = JsonSerializer.Deserialize<TranscriptLine[]>(gzip, Json) ?? [];
        return
        [
            .. lines.Select(l => new StoredMessage(l.Id, propertyId, bookingId, Enum.Parse<ChatAuthor>(l.Author), l.Internal,
                null, l.Staff, l.Body, DateTime.SpecifyKind(l.At, DateTimeKind.Utc)))
        ];
    }
}
