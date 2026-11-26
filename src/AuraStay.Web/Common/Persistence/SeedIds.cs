namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Identificadores fijos de la semilla.
/// </summary>
/// <remarks>
/// Fijos y no aleatorios para que la base de desarrollo se pueda volver a
/// crear sin que cambien los ids: así las consultas que escribes a mano, los
/// enlaces del navegador y los datos de ejemplo siguen valiendo entre
/// recreaciones.
/// </remarks>
public static class SeedIds
{
    /// <summary>Propiedad de desarrollo (Aura Cabañas).</summary>
    public static readonly Guid Property = new("0199c0de-0000-7000-8000-000000000001");

    /// <summary>
    /// Usuario de sistema: lo que entra por web, iCal o webhook.
    /// </summary>
    /// <remarks>
    /// Los tres usuarios existen porque <c>CreatedByUserId</c> es NOT NULL en
    /// bloqueos y reglas de tarifa: sin una fila en <c>auth.Users</c> no se
    /// puede sembrar ni un bloqueo.
    /// </remarks>
    public static readonly Guid SystemUser = new("0199c0de-0000-7000-8000-000000000002");

    /// <summary>El <c>CurrentStaff = "Recepción"</c> de las vistas.</summary>
    public static readonly Guid Reception = new("0199c0de-0000-7000-8000-000000000003");

    /// <summary>El <c>CurrentStaff = "Gerencia"</c> de Reglas de tarifa.</summary>
    public static readonly Guid Management = new("0199c0de-0000-7000-8000-000000000004");
}
