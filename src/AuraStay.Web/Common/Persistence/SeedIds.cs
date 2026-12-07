namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Identificadores fijos de la semilla.
/// </summary>
public static class SeedIds
{
    /// <summary>Propiedad de desarrollo (Aura Cabañas).</summary>
    public static readonly Guid Property = new("0199c0de-0000-7000-8000-000000000001");

    /// <summary>
    /// Usuario de sistema: lo que entra por web, iCal o webhook.
    /// </summary>
    public static readonly Guid SystemUser = new("0199c0de-0000-7000-8000-000000000002");

    /// <summary>El <c>CurrentStaff = "Recepción"</c> de las vistas.</summary>
    public static readonly Guid Reception = new("0199c0de-0000-7000-8000-000000000003");

    /// <summary>El <c>CurrentStaff = "Gerencia"</c> de Reglas de tarifa.</summary>
    public static readonly Guid Management = new("0199c0de-0000-7000-8000-000000000004");
}
