namespace AuraStay.Invoicing.Models;

/// <summary>
/// Lo que un campo deja escribir: los caracteres que admite, lo escrito que todavía puede acabar bien y lo más que cabe. Las expresiones valen igual en el navegador y en el servidor.
/// </summary>
public sealed record FieldTyping(string Allowed, string Prefix, int MaxLength)
{
    /// <summary>El documento de quien vive fuera: cada país lo escribe a su manera.</summary>
    public static FieldTyping ForeignId { get; } = new("[A-Z0-9Ñ ./-]", "^[A-Z0-9Ñ ./-]*$", 40);

    /// <summary>Solo números, como un código postal.</summary>
    public static FieldTyping Digits(int length) => new("[0-9]", $"^[0-9]{{0,{length}}}$", length);
}
