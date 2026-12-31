using System.Text;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using Xunit;
using Xunit.Abstractions;

namespace AuraStay.Tests.Invoicing;

/// <summary>
/// El sello, con los certificados de prueba que publica el SAT. Van en <c>docs/CSD</c>, fuera del repositorio.
/// </summary>
public sealed class SatSealTests(ITestOutputHelper output)
{
    private static readonly DateTime Now = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>Cada sello del SAT abre con su llave y su contraseña, también con Ñ o &amp; en el RFC.</summary>
    [SatFact]
    public void Every_official_seal_is_accepted()
    {
        var rules = new MexicoInvoicing().Seal!;
        var seals = SatMaterial.Seals();
        var failures = new List<string>();
        foreach (var seal in seals)
        {
            var (certificate, key) = (File.ReadAllBytes(seal.Certificate), File.ReadAllBytes(seal.Key));
            var picked = rules.ProblemOf(SealFile.Certificate, seal.Certificate, certificate, seal.TaxId, Now) ?? rules.ProblemOf(SealFile.PrivateKey, seal.Key, key, seal.TaxId, Now);
            var check = rules.Check(certificate, key, SatMaterial.Password, seal.TaxId, Now);
            if (picked is not null || check.Problem is not null || check.Facts is not { Serial.Length: 20 } facts || facts.TaxId != seal.TaxId || facts.ExpiresAtUtc <= Now)
                failures.Add($"{Path.GetFileName(seal.Certificate)}: {picked ?? check.Problem} {check.Facts}");
        }

        output.WriteLine($"{seals.Count} sellos, {seals.Select(s => s.TaxId).Distinct().Count()} RFC");
        Assert.NotEmpty(seals);
        Assert.Empty(failures);
    }

    [SatFact]
    public void Every_official_signature_is_refused()
    {
        var rules = new MexicoInvoicing().Seal!;
        var signatures = SatMaterial.Signatures();

        output.WriteLine($"{signatures.Count} e.firmas");
        Assert.NotEmpty(signatures);
        Assert.All(signatures, s => Assert.Equal("SealIsSignature", rules.ProblemOf(SealFile.Certificate, s.Certificate, File.ReadAllBytes(s.Certificate), s.TaxId, Now)));
    }

    [SatFact]
    public void An_official_seal_with_something_wrong_says_why()
    {
        var rules = new MexicoInvoicing().Seal!;
        var seals = SatMaterial.Seals();
        var (seal, other) = (seals[0], seals.First(s => s.TaxId != seals[0].TaxId));
        var (certificate, key) = (File.ReadAllBytes(seal.Certificate), File.ReadAllBytes(seal.Key));

        Assert.Equal("SealPasswordInvalid", rules.Check(certificate, key, "otra", seal.TaxId, Now).Problem);
        Assert.Equal("SealKeyMismatch", rules.Check(certificate, File.ReadAllBytes(other.Key), SatMaterial.Password, seal.TaxId, Now).Problem);
        Assert.Equal("SealOtherTaxId", rules.Check(certificate, key, SatMaterial.Password, other.TaxId, Now).Problem);
        Assert.Equal("SealExpired", rules.Check(certificate, key, SatMaterial.Password, seal.TaxId, Now.AddYears(5)).Problem);
    }
}

/// <summary>Corre solo donde está el material del SAT.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class SatFactAttribute : FactAttribute
{
    public SatFactAttribute()
    {
        if (SatMaterial.Folder is null)
            Skip = "Faltan los sellos de prueba del SAT en docs/CSD.";
    }
}

/// <summary>Los archivos de prueba del SAT, agrupados por RFC.</summary>
internal static class SatMaterial
{
    internal sealed record Pair(string TaxId, string Certificate, string Key);

    public static string? Folder { get; } = Find();

    /// <summary>La contraseña que el SAT escribe al final de su archivo de texto.</summary>
    public static string Password => File.ReadAllText(Directory.GetFiles(Folder!, "Contrase*.txt", SearchOption.AllDirectories).Single(), Encoding.Latin1).Split(':')[^1].Trim();

    public static IReadOnlyList<Pair> Seals() => [.. Pairs().Where(IsSeal)];

    public static IReadOnlyList<Pair> Signatures() => [.. Pairs().Where(p => !IsSeal(p))];

    /// <summary>El SAT pone cada sello en una carpeta «CSD_…»; el nombre del archivo no siempre lo dice.</summary>
    private static bool IsSeal(Pair pair) => Path.GetFileName(Path.GetDirectoryName(pair.Certificate))!.StartsWith("CSD_", StringComparison.Ordinal);

    private static IEnumerable<Pair> Pairs() =>
        Directory.GetFiles(Folder!, "*.cer", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => new Pair(TaxIdOf(file), file, KeyOf(file)));

    /// <summary>La llave con el mismo nombre o, si el SAT renombró el certificado, la única de su carpeta.</summary>
    private static string KeyOf(string file) =>
        Path.ChangeExtension(file, ".key") is var same && File.Exists(same) ? same : Directory.GetFiles(Path.GetDirectoryName(file)!, "*.key").Single();

    private static string TaxIdOf(string file) =>
        Path.GetRelativePath(Folder!, file).Split(Path.DirectorySeparatorChar).First(part => part.Contains("_20", StringComparison.Ordinal)).Split('_')[0].Normalize();

    private static string? Find()
    {
        for (var at = new DirectoryInfo(AppContext.BaseDirectory); at is not null; at = at.Parent)
            if (Directory.Exists(Path.Combine(at.FullName, "docs", "CSD")))
                return Path.Combine(at.FullName, "docs", "CSD");
        return null;
    }
}
