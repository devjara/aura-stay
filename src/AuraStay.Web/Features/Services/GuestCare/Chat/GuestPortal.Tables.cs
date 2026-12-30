using AuraStay.Web.Common.Ui.Empty;
using Microsoft.AspNetCore.Components;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Reservar mesa dentro del portal.</summary>
public partial class GuestPortal
{
    [Inject] private PortalTableService Tables { get; set; } = default!;

    private IReadOnlyList<PortalTable> _tables = [];
    private PortalVenue? _tableVenue;
    private PortalTable? _tableEditing, _tableOpen;
    private Guid _tableForm;
    private string? _tableError;

    private void BookTable(PortalVenue venue) => (_tableVenue, _tableEditing, _tableForm) = (venue, null, Guid.NewGuid());

    private void ManageTable(PortalTable table)
    {
        _phonesOpen = _orderOpen = false;
        (_tableOpen, _tableError, _sheetPending) = (table, null, true);
    }

    private void ChangeTable(PortalTable table)
    {
        if (_venues.FirstOrDefault(v => v.Id == table.VenueId) is not { } venue) return;
        CloseSheet();
        (_tableVenue, _tableEditing, _tableForm) = (venue, table, Guid.NewGuid());
    }

    private void CloseTableForm() => (_tableVenue, _tableEditing, _tableOpen) = (null, null, null);

    private async Task TableSavedAsync()
    {
        CloseTableForm();
        _tab = PortalTab.Home;
        await ReloadAsync();
    }

    /// <summary>Un grupo grande lo acomoda recepción: se abre la conversación con el mensaje empezado.</summary>
    private Task AskLargeGroupAsync()
    {
        _text = $"Hola, somos más de {PortalTableRules.MaxPeople} personas y queremos una mesa en {_tableVenue?.Name}.";
        CloseTableForm();
        return OpenChatAsync();
    }

    private async Task CancelTableAsync(PortalTable table)
    {
        if (_busy || _session is not { } current) return;
        _busy = true; _tableError = null;
        await _dbGate.WaitAsync(_lifetime.Token);
        try
        {
            await Tables.CancelAsync(current, table.Id, _lifetime.Token);
            CloseSheet();
            await ReloadCoreAsync();
        }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            _tableError = ex.Message;
            await ReloadCoreAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.LogWarning(ex, "El portal no pudo cancelar una mesa.");
            _tableError = "No pudimos cancelar tu mesa. Inténtalo de nuevo o escribe a recepción.";
        }
        finally { _dbGate.Release(); _busy = false; }
    }
}
