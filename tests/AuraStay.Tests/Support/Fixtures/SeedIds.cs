using AuraStay.Web.Common.Persistence;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>
/// Identificadores fijos de los datos de prueba.
/// </summary>
public static class SeedIds
{
    /// <summary>Propiedad de prueba (Aura Cabañas).</summary>
    public static readonly Guid Property = new("0199c0de-0000-7000-8000-000000000001");

    /// <summary>El usuario de sistema de la aplicación.</summary>
    public static readonly Guid SystemUser = SystemIds.SystemUser;

    /// <summary>El <c>CurrentStaff = "Recepción"</c> de las vistas.</summary>
    public static readonly Guid Reception = new("0199c0de-0000-7000-8000-000000000003");

    /// <summary>El <c>CurrentStaff = "Gerencia"</c> de Reglas de tarifa.</summary>
    public static readonly Guid Management = new("0199c0de-0000-7000-8000-000000000004");
}
