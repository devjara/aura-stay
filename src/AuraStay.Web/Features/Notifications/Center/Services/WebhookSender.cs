using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>Lo que respondió un webhook. <c>HttpStatus = 0</c> es que no respondió.</summary>
public sealed record WebhookResponse(int HttpStatus, int LatencyMs, string? Error)
{
    public bool Successful => HttpStatus is >= 200 and < 300;
}

/// <summary>
/// Envía un evento firmado a un endpoint de n8n.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nunca lanza.</b> Un webhook caído es un resultado, no una excepción:
/// devuelve <c>HttpStatus = 0</c> con el motivo, y quien llama lo guarda en el
/// historial para poder reintentarlo.
/// </para>
/// <para>
/// <b>Solo conecta con direcciones públicas.</b> Quien da de alta el endpoint
/// escribe la URL, y sin esta barrera podría apuntar el servidor contra
/// <c>localhost</c>, la red interna del hotel o los metadatos de la nube
/// (<c>169.254.169.254</c>). La comprobación se hace en
/// <see cref="ConnectPublicOnlyAsync"/>, <b>al abrir el socket</b> y con la IP ya
/// resuelta: comprobar el nombre antes de enviar dejaría la puerta abierta a
/// un DNS que cambia de respuesta entre la comprobación y la conexión. Por lo
/// mismo, las redirecciones están desactivadas.
/// </para>
/// </remarks>
public sealed class WebhookSender(IHttpClientFactory factory, ILogger<WebhookSender> log)
{
    /// <summary>El nombre del <see cref="HttpClient"/> configurado en <c>Program.cs</c>.</summary>
    public const string ClientName = "webhooks";

    /// <summary>Cuánto se espera a n8n. Más y la pantalla se queda colgada en cada prueba.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<WebhookResponse> SendAsync(string url, string secret, string eventKey, Guid deliveryId, string body, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.Add(NotificationRules.EventHeader, eventKey);
        request.Headers.Add(NotificationRules.DeliveryHeader, deliveryId.ToString());
        request.Headers.Add(NotificationRules.SignatureHeader, NotificationRules.Sign(secret, body));

        var watch = Stopwatch.StartNew();
        try
        {
            using var response = await factory.CreateClient(ClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            return new((int)response.StatusCode, Elapsed(watch), null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // HttpClient envuelve lo que lanza el ConnectCallback en una
            // HttpRequestException: el bloqueo llega como excepción interna.
            var reason = ex switch
            {
                HttpRequestException { InnerException: BlockedDestinationException } => "Destino no permitido: la URL apunta a una dirección interna.",
                TaskCanceledException => $"Sin respuesta en {Timeout.TotalSeconds:0} s.",
                _ => "No se pudo conectar con el endpoint."
            };

            log.LogWarning(ex, "Webhook {Event} sin entregar a {Host}: {Reason}", eventKey, new Uri(url).Host, reason);
            return new(0, Elapsed(watch), reason);
        }
    }

    private static int Elapsed(Stopwatch watch) => (int)Math.Min(int.MaxValue, watch.ElapsedMilliseconds);

    /// <summary>
    /// Abre el socket solo contra una IP pública.
    /// </summary>
    /// <remarks>Se enchufa como <c>ConnectCallback</c> del <see cref="SocketsHttpHandler"/>.</remarks>
    public static async ValueTask<Stream> ConnectPublicOnlyAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
        var target = addresses.FirstOrDefault(IsPublic) ?? throw new BlockedDestinationException();

        var socket = new Socket(target.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(new IPEndPoint(target, context.DnsEndPoint.Port), ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Si una dirección es alcanzable desde Internet.
    /// </summary>
    /// <remarks>
    /// Rechaza loopback, redes privadas (10/8, 172.16/12, 192.168/16), CGNAT
    /// (100.64/10), enlace local (169.254/16, donde viven los metadatos de la
    /// nube), multidifusión y sus equivalentes IPv6. Un n8n en la red local del
    /// hotel queda fuera a propósito: se publica con su dominio HTTPS.
    /// </remarks>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            return false;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return !(b[0] == 0
                || b[0] == 10
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || b[0] >= 224);
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var first = address.GetAddressBytes()[0];
            return !(address.IsIPv6LinkLocal
                || address.IsIPv6SiteLocal
                || address.IsIPv6Multicast
                || (first & 0xFE) == 0xFC);   // fc00::/7, direcciones locales únicas
        }

        return false;
    }
}

/// <summary>El destino resolvió solo a direcciones internas.</summary>
public sealed class BlockedDestinationException() : IOException("Destino no permitido.");
