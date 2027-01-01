using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Xsl;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>La cadena original del CFDI, armada con la hoja que publica el SAT.</summary>
internal static class OriginalString
{
    private const string Folder = "AuraStay.Invoicing.Countries.Mexico.Sat.";
    private static readonly Lazy<XslCompiledTransform> Sheet = new(Load);

    public static string Of(XElement voucher)
    {
        using var text = new StringWriter();
        using var reader = voucher.CreateReader();
        Sheet.Value.Transform(reader, null, text);
        return text.ToString();
    }

    private static XslCompiledTransform Load()
    {
        using var reader = XmlReader.Create(Open("cadenaoriginal_4_0.xslt")!);
        var sheet = new XslCompiledTransform();
        sheet.Load(reader, XsltSettings.Default, new LocalSheets());
        return sheet;
    }

    private static Stream? Open(string name) => typeof(OriginalString).Assembly.GetManifestResourceStream(Folder + name);

    /// <summary>Busca las hojas incluidas en la DLL, nunca en internet. Las de complementos que no usamos van vacías.</summary>
    private sealed class LocalSheets : XmlResolver
    {
        private const string Empty = "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"/>";

        public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) =>
            Open(absoluteUri.Segments[^1]) ?? new MemoryStream(Encoding.UTF8.GetBytes(Empty));
    }
}
