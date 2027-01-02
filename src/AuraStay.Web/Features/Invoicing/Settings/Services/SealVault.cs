using System.Security.Cryptography;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using Microsoft.AspNetCore.DataProtection;

namespace AuraStay.Web.Features.Invoicing.Settings.Services;

/// <summary>Cifra el sello de un negocio y lo vuelve a abrir. Lo de una propiedad no se abre con otra.</summary>
public sealed class SealVault(IDataProtectionProvider protection)
{
    private const string Purpose = "AuraStay.Invoicing.Seal";

    public byte[] Lock(Guid propertyId, BusinessSeal seal)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(seal.Certificate.Length);
            writer.Write(seal.Certificate);
            writer.Write(seal.PrivateKey.Length);
            writer.Write(seal.PrivateKey);
            writer.Write(seal.Password);
        }

        var open = stream.ToArray();
        try { return For(propertyId).Protect(open); }
        finally
        {
            CryptographicOperations.ZeroMemory(open);
            CryptographicOperations.ZeroMemory(stream.GetBuffer());
        }
    }

    /// <summary>El sello abierto, o nada si este equipo no tiene la clave con que se cifró.</summary>
    public BusinessSeal? Open(Guid propertyId, byte[] content)
    {
        byte[] open;
        try { open = For(propertyId).Unprotect(content); }
        catch (CryptographicException) { return null; }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(open));
            return new BusinessSeal(reader.ReadBytes(reader.ReadInt32()), reader.ReadBytes(reader.ReadInt32()), reader.ReadString());
        }
        finally { CryptographicOperations.ZeroMemory(open); }
    }

    private IDataProtector For(Guid propertyId) => protection.CreateProtector(Purpose, propertyId.ToString("N"));
}
