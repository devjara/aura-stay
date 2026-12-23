using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Ui.Toasts;

namespace AuraStay.Web.Common.Ui;

/// <summary>
/// Avisa antes de abrir un formulario que no se va a poder guardar.
/// </summary>
public sealed class EditGate(IEditGuard guard, ToastService toasts)
{
    /// <summary>Si puede editar el módulo. Cuando no, lo dice con un aviso.</summary>
    public async Task<bool> CheckAsync(string module)
    {
        if (await guard.AllowsAsync(module))
            return true;

        toasts.Error(EditDeniedException.Text);
        return false;
    }
}
