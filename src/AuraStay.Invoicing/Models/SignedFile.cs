namespace AuraStay.Invoicing.Models;

/// <summary>El archivo firmado y el texto que se firmó, o la clave del texto que dice por qué no se pudo.</summary>
public sealed record SignedFile(string? Text, string? Original, string? Problem);
