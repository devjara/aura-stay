using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.StaticAssets;

namespace AuraStay.Web.Common.Security;

/// <summary>Cuántas peticiones por minuto acepta la aplicación desde una misma conexión.</summary>
public static class RequestLimits
{
    /// <summary>Páginas y portales. Alto porque todo el hotel comparte una sola IP pública.</summary>
    public const int PagesPerMinute = 600;

    /// <summary>Las rutas de <c>/api</c>, que solo usan otros sistemas.</summary>
    public const int ApiPerMinute = 120;

    public static IServiceCollection AddRequestLimits(this IServiceCollection services) => services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(Partition);
        options.OnRejected = (context, _) =>
        {
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
                context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

            return ValueTask.CompletedTask;
        };
    });

    /// <summary>Quién pide. En IPv6 cuenta la red /64, porque un solo equipo dispone de toda ella.</summary>
    public static string ClientKey(IPAddress? address)
    {
        if (address is null)
            return "desconocida";

        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }

    private static RateLimitPartition<string> Partition(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/health") || context.GetEndpoint()?.Metadata.GetMetadata<StaticAssetDescriptor>() is not null)
            return RateLimitPartition.GetNoLimiter("libre");

        var api = context.Request.Path.StartsWithSegments("/api");

        return RateLimitPartition.GetSlidingWindowLimiter((api ? "api:" : "web:") + ClientKey(context.Connection.RemoteIpAddress), _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = api ? ApiPerMinute : PagesPerMinute,
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 6,
            QueueLimit = 0
        });
    }
}
