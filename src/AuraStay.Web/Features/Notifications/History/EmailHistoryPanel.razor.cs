using AuraStay.Web.Common.Ui;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Notifications.History.Models;

namespace AuraStay.Web.Features.Notifications.History;

public partial class EmailHistoryPanel
{
    private readonly LatestLoad _loads = new();
    private EmailHistoryFilter _filter = new();
    private EmailHistoryPage? _page;
    private LoadFailure? _failure;
    private bool _loading;

    private int Page => _page?.Slice.Page ?? 1;

    private string Pressed(EmailOutcome? outcome) => _filter.Outcome == outcome ? "true" : "false";

    protected override Task OnInitializedAsync() => LoadAsync(1);

    private Task ApplyAsync(EmailHistoryFilter filter)
    {
        _filter = filter;
        return LoadAsync(1);
    }

    private Task LoadAsync(int page) => _loads.RunAsync(async ticket =>
    {
        _loading = true;
        try
        {
            var loaded = await Store.GetAsync(_filter, page);
            if (!ticket.IsCurrent)
                return;

            _page = loaded;
            _failure = null;
        }
        catch (Exception ex) when (ticket.IsCurrent)
        {
            _failure = Log.ReportLoad(ex, "el historial de correos");
        }
        finally
        {
            if (ticket.IsCurrent)
                _loading = false;
        }
    });
}
