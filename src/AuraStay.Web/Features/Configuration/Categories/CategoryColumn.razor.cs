using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Ui;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Configuration.Categories.Models;
using Microsoft.AspNetCore.Components;

namespace AuraStay.Web.Features.Configuration.Categories;

/// <summary>Un catálogo con su alta, su lista y la edición en la misma fila.</summary>
public partial class CategoryColumn
{
    [Parameter, EditorRequired] public CatalogTab Tab { get; set; } = null!;

    /// <summary>La que se ve en el teléfono, donde solo cabe una.</summary>
    [Parameter] public bool Current { get; set; }

    /// <summary>La que pidió el enlace desde un formulario o un filtro.</summary>
    [Parameter] public bool Asked { get; set; }

    private const int SearchFrom = 8;

    private IReadOnlyList<CategoryCard> _cards = [];
    private CategoryDraft? _draft, _saved;
    private List<Guid> _subKeys = [];
    private CategoryFilter _target = CategoryFilter.All;
    private string _search = "", _newName = "", _newSubcategory = "";
    private string? _error, _addError, _added;
    private Func<Task>? _leave;
    private bool _loading = true, _busy, _removing, _sorting, _focusName;
    private ElementReference _nameInput;

    private LoadFailure? _failure;
    private CatalogInfo Info => Tab.Info;
    private CategoryCard? Selected => _cards.FirstOrDefault(c => c.Option.Id == _draft?.Id);
    private IReadOnlyList<CategoryOption> Targets => [.. _cards.Where(c => c.Option.Id != _draft?.Id).Select(c => c.Option)];

    private IReadOnlyList<CategoryCard> Visible => string.IsNullOrWhiteSpace(_search) ? _cards
        : [.. _cards.Where(c => c.Option.Id == _draft?.Id || $"{c.Option.Name} {SubcategoryNames(c)}".Contains(_search.Trim(), StringComparison.CurrentCultureIgnoreCase))];

    private bool IsDirty => _draft is { } now && _saved is { } before
        && (now.Name != before.Name || now.Tone != before.Tone || !now.Subcategories.SequenceEqual(before.Subcategories) || !string.IsNullOrWhiteSpace(_newSubcategory));

    private bool ShowSearch => !_sorting && _cards.Count > SearchFrom;

    private string Summary()
    {
        var total = _cards.Sum(c => c.Uses);
        return $"{_cards.Count:N0} {(_cards.Count == 1 ? "categoría" : "categorías")}{(total == 0 ? "" : $" · {Info.Counted(total)}")}";
    }

    protected override Task OnInitializedAsync() => LoadAsync();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_focusName) return;
        _focusName = false;
        await _nameInput.FocusAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            _cards = await Store.CardsAsync(Info.Catalog);
            _failure = null;
        }
        catch (Exception ex)
        {
            _failure = Log.ReportLoad(ex, $"las categorías de {Info.Plural}");
        }

        _loading = false;
    }

    private Task OpenAsync(CategoryCard card) => card.Option.Id == _draft?.Id ? Task.CompletedTask
        : LeaveAsync(() => { Open(card); return Task.CompletedTask; });

    private void Open(CategoryCard card)
    {
        CloseDraft();
        _draft = _saved = new(card.Option.Id, Info.Catalog, card.Option.Name, card.Option.Tone,
            [.. card.Option.Subcategories.Select(s => new SubcategoryDraft(s.Id, s.Name))]);
        _subKeys = [.. card.Option.Subcategories.Select(_ => Guid.NewGuid())];
        _focusName = true;
    }

    private Task ToggleSortAsync() => LeaveAsync(() =>
    {
        CloseDraft();
        _search = "";
        _sorting = !_sorting;
        return Task.CompletedTask;
    });

    private void TypeName(ChangeEventArgs e)
    {
        _newName = e.Value?.ToString() ?? "";
        _addError = _added = null;
    }

    /// <summary>Crea la categoría escrita y deja el campo vacío para la siguiente.</summary>
    private async Task AddAsync()
    {
        if (_busy) return;

        var name = _newName.Trim();
        _added = null;
        _addError = name.Length == 0 ? "Escribe un nombre para agregarla."
            : _cards.Any(c => string.Equals(c.Option.Name, name, StringComparison.CurrentCultureIgnoreCase)) ? $"Ya existe «{name}» en este catálogo."
            : null;
        if (_addError is not null) return;

        _busy = true;
        _newName = "";
        try
        {
            await Store.SaveAsync(new(null, Info.Catalog, name, CategoryRules.NextTone(_cards.Select(c => c.Option.Tone)), []));
            _added = $"Se agregó «{name}». Puedes escribir otra.";
            _search = "";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            var message = Log.ReportAction(ex, "No se pudo agregar la categoría. Inténtalo de nuevo.");
            if (_added is null)
            {
                _addError = message;
                if (_newName.Length == 0) _newName = name;
            }
            else Toasts.Error("La categoría se agregó, pero la lista no se pudo actualizar. Recarga la página.");
        }
        finally
        {
            _busy = false;
        }
    }

    private void CloseDraft()
    {
        _draft = _saved = null;
        _newSubcategory = "";
        _error = null;
        _removing = false;
        _leave = null;
    }

    private void Change(CategoryDraft draft)
    {
        _draft = draft;
        _error = null;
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
        if (_busy) return;
        if (!IsDirty)
        {
            CloseDraft();
            return;
        }

        _error = null;
        AddSubcategory();
        if (_error is not null || _draft is not { } draft) return;

        await RunAsync(async () =>
        {
            await Store.SaveAsync(draft);
            CloseDraft();
            Toasts.Success($"Se guardó «{draft.Name.Trim()}».");
            await RefreshAsync();
        });
    }

    private Task MoveAsync(CategoryCard card, int offset) => RunAsync(async () =>
    {
        await Store.MoveAsync(Info.Catalog, card.Option.Id, offset);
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
        await Store.RemoveAsync(Info.Catalog, card.Option.Id, card.MustMove ? _target.CategoryId : null, card.MustMove ? _target.SubcategoryId : null);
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
        catch (Exception ex)
        {
            Fail(Log.ReportAction(ex, "No se pudo guardar el cambio. Inténtalo de nuevo."));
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

    private async Task RefreshAsync() => _cards = await Store.CardsAsync(Info.Catalog);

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
    private string Id(string part) => $"cat-{Info.Key}-{part}";
    private static string Pressed(bool on) => on ? "true" : "false";

    private static EmptyArt Art(CategoryCatalog catalog) => catalog switch
    {
        CategoryCatalog.Units => EmptyArt.Units,
        CategoryCatalog.Dishes => EmptyArt.Dishes,
        CategoryCatalog.MealServices => EmptyArt.Venues,
        CategoryCatalog.Services or CategoryCatalog.ServiceAreas => EmptyArt.Services,
        CategoryCatalog.Supplies => EmptyArt.Supplies,
        _ => EmptyArt.LostProperty
    };
}
