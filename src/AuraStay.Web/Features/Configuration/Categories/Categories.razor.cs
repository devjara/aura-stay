using AuraStay.Web.Common.Ui;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Configuration.Categories.Models;
using Microsoft.AspNetCore.Components;

namespace AuraStay.Web.Features.Configuration.Categories;

public partial class Categories
{
    [SupplyParameterFromQuery(Name = "catalog")] private string? RequestedCatalog { get; set; }

    private IReadOnlyList<CatalogTab> _tabs = [];
    private LoadFailure? _failure;
    private string _current = "";
    private bool _loading = true;

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            _tabs = await Store.TabsAsync();
            _current = (_tabs.FirstOrDefault(t => t.Info.Key == RequestedCatalog) ?? _tabs.FirstOrDefault())?.Info.Key ?? "";
        }
        catch (Exception ex)
        {
            _failure = Log.ReportLoad(ex, "las categorías");
            _tabs = [];
        }

        _loading = false;
    }
}
