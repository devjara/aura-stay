using System.Text;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>La carpeta con los sellos de prueba que publica el SAT. Solo sirve en desarrollo.</summary>
public sealed class TestSealOptions
{
    public const string Section = "Invoicing:TestSeals";

    /// <summary>Desde la carpeta del proyecto web. Vacía, no hay sello con qué firmar.</summary>
    public string Folder { get; set; } = "";
}

/// <summary>Los sellos de prueba, leídos del disco cada vez que se firma. Nunca con un proveedor de verdad.</summary>
public sealed class TestSealFolder(IOptions<TestSealOptions> options, IStampingProvider provider, IHostEnvironment host) : ISealSource
{
    public async Task<BusinessSeal?> FindAsync(string taxId, CancellationToken ct = default)
    {
        if (!host.IsDevelopment() || !provider.IsTest || options.Value.Folder.Length == 0 || taxId.Length == 0 || !taxId.All(char.IsLetterOrDigit))
            return null;

        var folder = Path.GetFullPath(options.Value.Folder, host.ContentRootPath);
        if (!Directory.Exists(folder))
            return null;

        var certificate = Directory.EnumerateFiles(folder, $"CSD_*{taxId}*.cer", SearchOption.AllDirectories).Order(StringComparer.Ordinal).FirstOrDefault();
        var notes = Directory.EnumerateFiles(folder, "Contrase*.txt", SearchOption.AllDirectories).FirstOrDefault();
        if (certificate is null || notes is null || Path.ChangeExtension(certificate, ".key") is var key && !File.Exists(key))
            return null;

        var password = (await File.ReadAllTextAsync(notes, Encoding.Latin1, ct)).Split(':')[^1].Trim();
        return new BusinessSeal(await File.ReadAllBytesAsync(certificate, ct), await File.ReadAllBytesAsync(key, ct), password);
    }
}
