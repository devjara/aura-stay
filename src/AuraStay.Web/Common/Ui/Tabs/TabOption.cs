namespace AuraStay.Web.Common.Ui.Tabs;

/// <summary>Una pestaña de navegación, sin acceso a datos ni contenido del panel.</summary>
public sealed record TabOption<TValue>(TValue Value, string Label, string Icon,
    string? Id = null, string? PanelId = null, int? Count = null, bool Attention = false, string? Hint = null);
