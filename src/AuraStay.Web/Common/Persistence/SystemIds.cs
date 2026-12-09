namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Identificadores fijos de la instalación.
/// </summary>
public static class SystemIds
{
    /// <summary>
    /// Usuario de sistema: lo que entra por web, iCal o webhook.
    /// </summary>
    public static readonly Guid SystemUser = new("0199c0de-0000-7000-8000-000000000002");
}
