namespace AuraStay.Invoicing.Models;

/// <summary>Una tasa de IVA que marca la ley, en por ciento. <see cref="NeedsNotice"/>: pide un aviso presentado a Hacienda.</summary>
public sealed record VatRate(decimal Percent, string Name, string Help, bool Allowed, bool NeedsNotice);
