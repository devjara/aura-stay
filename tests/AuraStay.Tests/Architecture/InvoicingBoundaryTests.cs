using AuraStay.Invoicing;
using Xunit;

namespace AuraStay.Tests.Architecture;

/// <summary>
/// Las fronteras de Facturación: la DLL solo tiene reglas fiscales y el módulo web no sabe de ningún país en concreto.
/// </summary>
public sealed class InvoicingBoundaryTests
{
    /// <summary>
    /// Ni base de datos, ni pantallas, ni el resto de AuraStay: así un país se agrega o se prueba sin levantar la aplicación.
    /// </summary>
    [Fact]
    public void The_rules_library_only_depends_on_the_runtime()
    {
        var outside = typeof(ICountryInvoicing).Assembly.GetReferencedAssemblies().Select(a => a.Name!)
            .Where(name => !name.StartsWith("System.") && name is not ("netstandard" or "mscorlib")).ToList();

        Assert.Empty(outside);
    }

    /// <summary>
    /// Lo propio de un país se pide por el contrato. Nombrar su carpeta desde la aplicación obligaría a tocarla con cada país nuevo.
    /// </summary>
    [Fact]
    public void The_application_never_names_a_country_folder()
    {
        var folders = InvoicingCountries.All.Select(c => c.GetType().Namespace!).Distinct().ToList();

        Assert.NotEmpty(folders);
        Assert.Empty(Sources("AuraStay.Web").Where(f => folders.Any(File.ReadAllText(f).Contains)));
    }

    /// <summary>
    /// Las facturas usan los datos del negocio, pero los datos del negocio no saben de facturas.
    /// </summary>
    [Fact]
    public void The_settings_slice_does_not_use_the_invoices_slice()
    {
        var settings = Sources("AuraStay.Web", "Features", "Invoicing", "Settings").ToList();

        Assert.NotEmpty(settings);
        Assert.Empty(settings.Where(f => File.ReadAllText(f).Contains("Features.Invoicing.Invoices")));
    }

    private static IEnumerable<string> Sources(params string[] folder)
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "AuraStay.sln")))
            root = Path.GetDirectoryName(root)!;

        return Directory.EnumerateFiles(Path.Combine([root, "src", .. folder]), "*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".razor")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
    }
}
