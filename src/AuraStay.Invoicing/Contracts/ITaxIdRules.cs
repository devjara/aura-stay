using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>El identificador fiscal de un país.</summary>
public interface ITaxIdRules
{
    /// <summary>Cómo se llama ahí, ej. <c>RFC</c>.</summary>
    string Name { get; }

    TaxIdCheck Check(string? taxId);

    /// <summary>Si es el que se pone cuando el cliente no da el suyo.</summary>
    bool IsGeneric(string? taxId);

    /// <summary>Persona o empresa según el identificador; nada mientras no esté completo.</summary>
    PartyKind? KindOf(string? taxId);
}
