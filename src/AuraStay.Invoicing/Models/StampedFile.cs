namespace AuraStay.Invoicing.Models;

/// <summary>La factura ya timbrada. La hora es la que puso quien la timbró.</summary>
public sealed record StampedFile(string Text, string FiscalId, DateTime StampedAt, string Serial, string Signature);
