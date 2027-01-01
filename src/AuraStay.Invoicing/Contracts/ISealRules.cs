using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>El sello con el que firma el negocio.</summary>
public interface ISealRules
{
    /// <summary>Lo que le pasa a un archivo recién elegido, o nada si es el que toca. Todavía no hay contraseña.</summary>
    string? ProblemOf(SealFile file, string name, byte[] content, string taxId, DateTime nowUtc);

    /// <summary>Comprueba el sello. No guarda los archivos ni la contraseña.</summary>
    SealCheck Check(byte[] certificate, byte[] privateKey, string password, string taxId, DateTime nowUtc);

    /// <summary>Firma el archivo de una factura. El sello debe ser de quien la emite, y no se guarda.</summary>
    SignedFile Sign(string file, byte[] certificate, byte[] privateKey, string password, DateTime nowUtc);

    /// <summary>Pone en el archivo firmado el timbre que dio el proveedor. Nada si no es de esa factura.</summary>
    StampedFile? Attach(string signedFile, string stamp);
}
