using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>El sello con el que firma el negocio.</summary>
public interface ISealRules
{
    /// <summary>Comprueba el sello. No guarda los archivos ni la contraseña.</summary>
    SealCheck Check(byte[] certificate, byte[] privateKey, string password, string taxId, DateTime nowUtc);
}
