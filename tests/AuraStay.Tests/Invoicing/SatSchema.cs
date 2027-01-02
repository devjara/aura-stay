using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace AuraStay.Tests.Invoicing;

/// <summary>El esquema y los catálogos que publica el SAT.</summary>
internal static class SatSchema
{
    private const string Folder = "AuraStay.Tests.Invoicing.Sat.";
    private static readonly Lazy<XmlSchemaSet> Schemas = new(Load);

    public static IReadOnlyList<string> ProblemsOf(string file)
    {
        var problems = new List<string>();
        XDocument.Parse(file).Validate(Schemas.Value, (_, e) => problems.Add(e.Message));
        return problems;
    }

    /// <summary>La factura que SW timbró de verdad en su ambiente de pruebas el 1 de enero de 2027.</summary>
    public static string RealStamped()
    {
        using var reader = new StreamReader(Open("stamped.xml"));
        return reader.ReadToEnd();
    }

    private static XmlSchemaSet Load()
    {
        var schemas = new XmlSchemaSet { XmlResolver = new LocalSchemas() };
        foreach (var name in new[] { "cfdv40.xsd", "implocal.xsd", "TimbreFiscalDigitalv11.xsd" })
        {
            using var reader = XmlReader.Create(Open(name));
            schemas.Add(null, reader);
        }
        schemas.Compile();
        return schemas;
    }

    private static Stream Open(string name) => typeof(SatSchema).Assembly.GetManifestResourceStream(Folder + name) is { } plain
        ? plain
        : new GZipStream(typeof(SatSchema).Assembly.GetManifestResourceStream($"{Folder}{name}.gz")!, CompressionMode.Decompress);

    private sealed class LocalSchemas : XmlResolver
    {
        public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) => Open(absoluteUri.Segments[^1]);
    }
}
