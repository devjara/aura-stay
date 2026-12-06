using System.Security;

namespace AuraStay.Web.Features.Devices.Registry.Models;

/// <summary>
/// El arte para grabar una placa o un tag: el marco, el nombre del negocio y
/// el folio alrededor del QR.
/// </summary>
/// <remarks>
/// El QR no se genera aquí: llega hecho de <c>BrandQrService</c>, en su
/// versión de grabado (a una tinta, con el logo del negocio si lo tiene).
/// Antes este archivo tenía un codificador propio de versión 1 a 5 con
/// corrección L, que no admitía logo encima.
/// </remarks>
public static class HardwareQr
{
    /// <summary>El SVG que se previsualiza y se descarga para láser o 3D.</summary>
    /// <param name="qrSvg">El QR que generó <c>BrandQrService</c> con <c>QrMedium.Engraving</c>.</param>
    /// <param name="businessName">Lo que va arriba: el nombre del negocio.</param>
    public static string Svg(HardwareExport item, bool circular, string qrSvg, string businessName, string frameText = "")
    {
        if (!qrSvg.StartsWith("<svg ", StringComparison.Ordinal))
            throw new ArgumentException("El QR tiene que ser un SVG.", nameof(qrSvg));

        var code = SecurityElement.Escape(item.Code);
        var name = SecurityElement.Escape(businessName);
        var caption = SecurityElement.Escape(frameText);
        var captionSvg = string.IsNullOrWhiteSpace(frameText) ? "" :
            $"<text x='50' y='14' text-anchor='middle' font-family='sans-serif' font-size='3' fill='black' textLength='70' lengthAdjust='spacingAndGlyphs'>{caption}</text>";
        var shape = circular
            ? "<circle cx='50' cy='50' r='49' fill='white' stroke='black' stroke-width='.4'/><circle cx='50' cy='6' r='2' fill='white' stroke='black' stroke-width='.3'/>"
            : "<rect x='1' y='1' width='98' height='104' rx='5' fill='white' stroke='black' stroke-width='.4'/>";

        // El QR va anidado, con su propio viewBox, en el hueco de 64 × 64.
        var qr = "<svg x='18' y='24' width='64' height='64' " + qrSvg[5..];

        return $"<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' width='70mm' height='{(circular ? 70 : 75)}mm' " +
               $"viewBox='0 0 100 {(circular ? 100 : 107)}' role='img' aria-label='QR de {code}'><title>{name} · {code}</title>{shape}" +
               $"{captionSvg}<text x='50' y='20' text-anchor='middle' font-family='serif' font-size='7' fill='black'>{name}</text>{qr}" +
               $"<text x='50' y='94' text-anchor='middle' font-family='monospace' font-size='4' fill='black'>{code}</text></svg>";
    }
}
