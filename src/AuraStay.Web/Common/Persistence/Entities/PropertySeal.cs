namespace AuraStay.Web.Common.Persistence.Entities;

/// <summary>El sello con que firma el negocio, cifrado. La clave que lo abre no está en la base.</summary>
public class PropertySeal
{
    public Guid PropertyId { get; set; }

    /// <summary>De quién es. Una factura solo se firma con el sello de quien la emite.</summary>
    public string TaxId { get; set; } = "";

    /// <summary>El certificado, la llave y la contraseña, cifrados juntos.</summary>
    public byte[] Content { get; set; } = [];

    public DateTime StoredAtUtc { get; set; }
    public Guid? StoredByUserId { get; set; }
}
