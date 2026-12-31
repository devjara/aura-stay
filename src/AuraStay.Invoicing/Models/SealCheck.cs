namespace AuraStay.Invoicing.Models;

/// <summary>Lo que se puede guardar de un sello: nada secreto.</summary>
public sealed record SealFacts(string TaxId, string Serial, DateTime ExpiresAtUtc);

/// <summary>El sello leído, o la clave del texto que dice por qué no sirve.</summary>
public sealed record SealCheck(SealFacts? Facts, string? Problem);
