using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Features.Automation;

/// <summary>La conexión de n8n con esta instalación.</summary>
public sealed class AutomationOptions
{
    public const string Section = "Automation";

    /// <summary>Con menos caracteres, la conexión queda apagada.</summary>
    public const int MinKeyLength = 32;

    /// <summary>La clave que n8n manda en cada consulta. Vacía, la conexión no existe.</summary>
    public string ApiKey { get; set; } = "";

    public bool Enabled => ApiKey.Length >= MinKeyLength;

    /// <summary>Compara sin revelar por el tiempo cuántos caracteres acertó.</summary>
    public bool Accepts(string? key) =>
        Enabled && !string.IsNullOrEmpty(key)
        && CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(key)), SHA256.HashData(Encoding.UTF8.GetBytes(ApiKey)));
}

/// <summary>Lo que n8n puede consultar: solo lectura, con clave y sin correo ni teléfono de nadie.</summary>
public static class AutomationEndpoints
{
    public const string KeyHeader = "X-AuraStay-Key";

    public static void MapAutomation(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/automation/{propertyId:guid}").AllowAnonymous();

        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var options = http.RequestServices.GetRequiredService<IOptions<AutomationOptions>>().Value;

            if (!options.Enabled)
                return Results.NotFound();

            if (!options.Accepts(http.Request.Headers[KeyHeader]))
                return Results.Unauthorized();

            http.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        group.MapGet("/today", async (Guid propertyId, AutomationReader reader, CancellationToken ct) =>
            await reader.TodayAsync(propertyId, ct) is { } day ? Results.Ok(day) : Results.NotFound());

        group.MapGet("/free-nights", async (Guid propertyId, int? days, AutomationReader reader, CancellationToken ct) =>
            await reader.FreeNightsAsync(propertyId, days ?? AutomationReader.DefaultDays, ct) is { } free ? Results.Ok(free) : Results.NotFound());
    }
}
