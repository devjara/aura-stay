using AuraStay.Web.Features.Invoicing.Stamping.Models;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>Quien timbra las facturas. Recibe el archivo ya firmado, nunca el sello.</summary>
public interface IStampingProvider
{
    bool IsEnabled { get; }

    /// <summary>Lo que timbra no tiene validez fiscal.</summary>
    bool IsTest { get; }

    /// <summary>Manda a timbrar. Repetir con la misma <paramref name="key"/> devuelve el timbre que ya existía.</summary>
    Task<StampReply> StampAsync(string signedFile, Guid key, CancellationToken ct = default);

    /// <summary>Manda una solicitud de cancelación ya firmada. Repetirla no cancela dos veces.</summary>
    Task<CancelReply> CancelAsync(string signedRequest, CancellationToken ct = default);

    /// <summary>Lo que dice el SAT de una factura, o nada si no contestó.</summary>
    Task<FiscalStatus?> StatusAsync(string query, CancellationToken ct = default);

    /// <summary>Los timbres que quedan, o nada si no contestó.</summary>
    Task<StampBalance?> BalanceAsync(CancellationToken ct = default);
}
