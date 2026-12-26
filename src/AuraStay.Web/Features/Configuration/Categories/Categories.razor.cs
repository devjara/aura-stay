using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Ui;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Configuration.Categories.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace AuraStay.Web.Features.Configuration.Categories;

public partial class Categories
{
    [SupplyParameterFromQuery(Name = "catalog")] private string? RequestedCatalog { get; set; }

    private readonly LatestLoad _latest = new();
    private IReadOnlyList<CatalogTab> _tabs = [];
    private IReadOnlyList<CategoryCard> _cards = [];
    private CategoryCatalog _catalog;
    private CategoryDraft? _draft, _saved;
    private List<Guid> _subKeys = [];
    private CategoryFilter _target = CategoryFilter.All;
    private string _search = "", _newSubcategory = "";
    private string? _error, _note;
    private Func<Task>? _leave;
    private bool _loading = true, _busy, _removing, _enterPressed;

    private LoadFailure? _failure;
    private CatalogTab? Tab => _tabs.FirstOrDefault(t => t.Info.Catalog == _catalog);
    private CategoryCard? Selected => _cards.FirstOrDefault(c => c.Option.Id == _draft?.Id);
    private IReadOnlyList<CategoryOption> Targets => [.. _cards.Where(c => c.Option.Id != _draft?.Id).Select(c => c.Option)];

    private IReadOnlyList<CategoryCard> Visible => string.IsNullOrWhiteSpace(_search) ? _cards
        : [.. _cards.Where(c => $"{c.Option.Name} {SubcategoryNames(c)}".Contains(_search.Trim(), StringComparison.CurrentCultureIgnoreCase))];

    private bool IsDirty => _draft is { } now && _saved is { } before
        && (now.Name != before.Name || now.Tone != before.Tone || !now.Subcategories.SequenceEqual(before.Subcategories) || !string.IsNullOrWhiteSpace(_newSubcategory));

    private string StatusText => IsDirty ? "Tienes cambios sin guardar."
        : _note ?? (_draft?.Id is null ? "Escribe el nombre de la categoría." : "Todo está guardado.");

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            _tabs = await Store.TabsAsync();
            var requested = _tabs.FirstOrDefault(t => t.Info.Key == RequestedCatalog) ?? _tabs.FirstOrDefault();
            if (requested is not null)
            {
                _catalog = requested.Info.Catalog;
                _cards = await Store.CardsAsync(_catalog);
            }
        }
        catch (Exception ex)
        {
            _failure = Log.ReportLoad(ex, "las categorías");
            _tabs = [];
        }

        _loading = false;
    }

    private Task PickTabAsync(CategoryCatalog catalog) =>
        _busy || catalog == _catalog ? Task.CompletedTask : LeaveAsync(() => OpenTabAsync(catalog));

    private async Task OpenTabAsync(CategoryCatalog catalog)
    {
        _catalog = catalog;
        _search = "";
        _cards = [];
        CloseDraft();

        try
        {
            if (!await _latest.RunAsync(() => Store.CardsAsync(catalog), cards => _cards = cards)) return;
        }
        catch (Exception ex)
        {
            _failure = Log.ReportLoad(ex, "las categorías");
            _tabs = [];
            return;
        }

        Navigation.NavigateTo(CategoryCatalogs.PathFor(catalog), replace: true);
    }

    private Task OpenAsync(CategoryCard card) => card.Option.Id == _draft?.Id ? Task.CompletedTask
        : LeaveAsync(() => { Open(card); return Task.CompletedTask; });

    private void Open(CategoryCard card) => Begin(new(card.Option.Id, _catalog, card.Option.Name, card.Option.Tone,
        [.. card.Option.Subcategories.Select(s => new SubcategoryDraft(s.Id, s.Name))]));

    private Task StartNew() => LeaveAsync(() =>
    {
        Begin(new(null, _catalog, "", CategoryRules.Tones[_cards.Count % CategoryRules.Tones.Count].Tone, []));
        return Task.CompletedTask;
    });

    private void Begin(CategoryDraft draft)
    {
        _draft = _saved = draft;
        _subKeys = [.. draft.Subcategories.Select(_ => Guid.NewGuid())];
        _newSubcategory = "";
        _error = _note = null;
        _removing = false;
        _leave = null;
    }

    private void CloseDraft()
    {
        _draft = _saved = null;
        _newSubcategory = "";
        _error = _note = null;
        _removing = false;
        _leave = null;
    }

    private Task CloseEditorAsync() => LeaveAsync(() => { CloseDraft(); return Task.CompletedTask; });

    private void Discard()
    {
        if (_saved is not { } saved) return;
        if (saved.Id is null) CloseDraft();
        else Begin(saved);
    }

    private void Change(CategoryDraft draft)
    {
        _draft = draft;
        _error = _note = null;
    }

    private void RenameSubcategory(int index, string? name)
    {
        if (_draft is not { } draft) return;
        var rows = draft.Subcategories.ToList();
        rows[index] = rows[index] with { Name = name ?? "" };
        Change(draft with { Subcategories = rows });
    }

    private void RemoveSubcategory(int index)
    {
        if (_draft is not { } draft) return;
        _subKeys.RemoveAt(index);
        Change(draft with { Subcategories = [.. draft.Subcategories.Where((_, i) => i != index)] });
    }

    private void NewSubcategoryKey(KeyboardEventArgs e)
    {
        _enterPressed = e.Key == "Enter";
        if (_enterPressed) AddSubcategory();
    }

    private void AddSubcategory()
    {
        var name = _newSubcategory.Trim();
        if (_draft is not { } draft || name.Length == 0) return;

        if (draft.Subcategories.Any(s => string.Equals(s.Name.Trim(), name, StringComparison.CurrentCultureIgnoreCase)))
        {
            _error = $"Ya está la subcategoría «{name}».";
            return;
        }

        _subKeys.Add(Guid.NewGuid());
        _newSubcategory = "";
        Change(draft with { Subcategories = [.. draft.Subcategories, new(null, name)] });
    }

    private async Task SaveAsync()
    {
        if (_busy || !IsDirty) return;

        _error = null;
        AddSubcategory();
        if (_error is not null || _draft is not { } draft) return;

        await RunAsync(async () =>
        {
            var id = await Store.SaveAsync(draft);
            await RefreshAsync();
            if (_cards.FirstOrDefault(c => c.Option.Id == id) is { } card) Open(card);
            _note = "Cambios guardados.";
        });
    }

    private Task MoveAsync(CategoryCard card, int offset) => RunAsync(async () =>
    {
        await Store.MoveAsync(_catalog, card.Option.Id, offset);
        await RefreshAsync();
    });

    private void AskRemove()
    {
        _removing = true;
        _target = new(Targets.FirstOrDefault()?.Id);
    }

    private void PickTarget(ChangeEventArgs e)
    {
        if (Guid.TryParse(e.Value?.ToString(), out var id)) _target = new(id);
    }

    private void PickTargetSubcategory(ChangeEventArgs e) =>
        _target = _target with { SubcategoryId = Guid.TryParse(e.Value?.ToString(), out var id) ? id : null };

    private Task RemoveAsync() => RunAsync(async () =>
    {
        if (Selected is not { } card) return;
        await Store.RemoveAsync(_catalog, card.Option.Id, card.MustMove ? _target.CategoryId : null, card.MustMove ? _target.SubcategoryId : null);
        CloseDraft();
        await RefreshAsync();
        Toasts.Success($"Se quitó «{card.Option.Name}».");
    });

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        _error = null;
        try
        {
            await action();
        }
        catch (InvalidOperationException ex)
        {
            Fail(ex.Message);
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "Falló un cambio de categorías.");
            Fail("No se pudo guardar el cambio. Inténtalo de nuevo.");
        }
        finally
        {
            _busy = false;
        }
    }

    private void Fail(string message)
    {
        if (_draft is null) Toasts.Error(message);
        else _error = message;
    }

    private async Task RefreshAsync()
    {
        _cards = await Store.CardsAsync(_catalog);
        _tabs = await Store.TabsAsync();
    }

    /// <summary>Hace lo pedido, o antes pregunta si hay cambios sin guardar.</summary>
    private Task LeaveAsync(Func<Task> action)
    {
        if (!IsDirty) return action();
        _leave = action;
        return Task.CompletedTask;
    }

    private Task ConfirmLeaveAsync()
    {
        var action = _leave;
        _leave = null;
        return action?.Invoke() ?? Task.CompletedTask;
    }

    private static string RemovalText(CatalogInfo info, CategoryCard card) => card.Uses == 0
        ? $"«{card.Option.Name}» conserva unidades dadas de baja."
        : $"«{card.Option.Name}» tiene {info.Counted(card.Uses)}.";

    private static string SubcategoryNames(CategoryCard card) => string.Join(" · ", card.Option.Subcategories.Select(s => s.Name));
    private static string Pressed(bool on) => on ? "true" : "false";

    private static EmptyArt Art(CategoryCatalog catalog) => catalog switch
    {
        CategoryCatalog.Units => EmptyArt.Units,
        CategoryCatalog.Dishes => EmptyArt.Dishes,
        CategoryCatalog.Services => EmptyArt.Services,
        CategoryCatalog.Supplies => EmptyArt.Supplies,
        _ => EmptyArt.LostProperty
    };
}
