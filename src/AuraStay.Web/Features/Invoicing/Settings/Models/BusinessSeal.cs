namespace AuraStay.Web.Features.Invoicing.Settings.Models;

/// <summary>El sello con el que firma un negocio, abierto. Solo pasa por memoria.</summary>
public sealed record BusinessSeal(byte[] Certificate, byte[] PrivateKey, string Password)
{
    /// <summary>Sin los datos, para que no lleguen a un registro por descuido.</summary>
    public override string ToString() => nameof(BusinessSeal);
}
