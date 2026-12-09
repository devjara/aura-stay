using AuraStay.Web.Features.Cms.Sections.Models;

namespace AuraStay.Web.Features.Cms.Sections.Services;

/// <summary>Catálogo de demostración aislado en memoria, sin acceso a EF Core.</summary>
public sealed class SectionMockService
{
    private readonly List<SectionBlock> _blocks = Seed();
    private DateTime _updatedAt = DateTime.Today.AddHours(9).AddMinutes(15);
    private string _updatedBy = "Lucía Torres";

    public Task<IReadOnlyList<SectionBlock>> AllAsync() => Task.FromResult<IReadOnlyList<SectionBlock>>(
        _blocks.OrderBy(b => SectionCatalog.Pages.ToList().FindIndex(p => p.Slug == b.PageSlug))
            .ThenBy(b => b.SortOrder).Select(b => b.Copy()).ToList());

    public Task<SectionKpis> KpisAsync()
    {
        int Coverage(string language) => _blocks.Count == 0 ? 100 : (int)Math.Round(_blocks.Count(b => b.IsComplete(language)) * 100m / _blocks.Count);
        return Task.FromResult(new SectionKpis(_blocks.Count, _blocks.Count(b => b.Translations.Values.Any(t => t.IsPublished)),
            Coverage("es"), Coverage("en"), _updatedAt, _updatedBy));
    }

    public Task<SectionResult> PrepareAsync(SectionCreateRequest request)
    {
        if (!SectionCatalog.Pages.Any(p => p.Slug == request.PageSlug) || !SectionCatalog.Kinds.Any(k => k.Key == request.Kind)
            || request.Language is not ("es" or "en") || string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 80)
            return Result(false, "Completa la página, el tipo de bloque y un nombre de hasta 80 caracteres.");
        if (_blocks.FirstOrDefault(b => b.PageSlug == request.PageSlug && b.SectionKey == request.Kind) is { } existing)
        {
            if (existing.Translation(request.Language) is not null)
                return Result(false, "Ya existe esa combinación de página, bloque e idioma. Edita la sección o usa Duplicar para una variante opcional.");
            var translationDraft = existing.Copy();
            translationDraft.Translations[request.Language] = new() { LanguageCode = request.Language, IsPublished = request.Publish };
            return Result(true, "Completa el idioma pendiente en el editor.", translationDraft);
        }
        var block = new SectionBlock
        {
            PageSlug = request.PageSlug, SectionKey = request.Kind, Name = request.Name.Trim(),
            SortOrder = _blocks.Where(b => b.PageSlug == request.PageSlug).Select(b => b.SortOrder).DefaultIfEmpty(0).Max() + 1,
            Translations = new() { [request.Language] = new() { LanguageCode = request.Language, IsPublished = request.Publish } }
        };
        return Result(true, "Completa el contenido para guardar la nueva sección.", block);
    }

    public Task<SectionResult> SaveAsync(SectionSaveRequest request)
    {
        var draft = request.Draft;
        if (request.Language is not ("es" or "en") || draft.Translation(request.Language) is not { } active)
            return Result(false, "Selecciona un idioma válido.");
        var errors = SectionRules.Validate(draft.SectionKey, active.Content, request.Publish);
        if (!active.Content.HasText) return Result(false, "Escribe contenido antes de guardar este idioma.");
        if (errors.Count > 0) return Result(false, errors[0]);
        foreach (var translation in draft.Translations.Values.Where(t => t.Content.HasText))
        {
            var issues = SectionRules.Validate(draft.SectionKey, translation.Content,
                translation.LanguageCode == request.Language ? request.Publish : translation.IsPublished);
            if (issues.Count > 0) return Result(false, $"{translation.LanguageCode.ToUpperInvariant()}: {issues[0]}");
        }
        var existing = _blocks.FirstOrDefault(b => b.Id == draft.Id);
        if (existing is not null && (existing.PageSlug != draft.PageSlug || existing.SectionKey != draft.SectionKey))
            return Result(false, "La página y el tipo de una sección existente no se pueden cambiar.");
        if (_blocks.Any(b => b.Id != draft.Id && b.PageSlug == draft.PageSlug && b.SectionKey == draft.SectionKey))
            return Result(false, "Ya existe esa combinación de página, bloque e idioma.");
        if (!SectionCatalog.Pages.Any(p => p.Slug == draft.PageSlug) || string.IsNullOrWhiteSpace(draft.Name) || draft.Name.Length > 80)
            return Result(false, "La página o el nombre de la sección no son válidos.");
        var saved = draft.Copy();
        saved.Translations = saved.Translations.Where(p => p.Value.Content.HasText && p.Key is "es" or "en")
            .ToDictionary(p => p.Key, p => p.Value);
        saved.Translations[request.Language].IsPublished = request.Publish;
        foreach (var translation in saved.Translations.Values) translation.Content.PanelName = saved.Name;
        saved.SortOrder = existing?.SortOrder ?? _blocks.Where(b => b.PageSlug == draft.PageSlug).Select(b => b.SortOrder).DefaultIfEmpty(0).Max() + 1;
        Touch(saved);
        if (existing is not null) _blocks.Remove(existing);
        _blocks.Add(saved);
        return Result(true, request.Publish ? "Sección publicada en la demostración." : "Borrador guardado en la demostración.", saved.Copy());
    }

    public Task<SectionResult> SetPublishedAsync(Guid id, string language, bool published)
    {
        var block = _blocks.FirstOrDefault(b => b.Id == id);
        if (block?.Translation(language) is not { } translation) return Result(false, "Completa la traducción antes de publicarla.");
        var issues = SectionRules.Validate(block.SectionKey, translation.Content, published);
        if (issues.Count > 0) return Result(false, issues[0]);
        translation.IsPublished = published;
        Touch(block);
        return Result(true, $"«{block.Name}» {(published ? "visible" : "oculta")} en {language.ToUpperInvariant()} dentro de la demostración.");
    }

    public Task<SectionResult> MoveAsync(Guid id, int direction)
    {
        var block = _blocks.FirstOrDefault(b => b.Id == id);
        if (block is null || direction is not (-1 or 1)) return Result(false, "No se puede cambiar ese orden.");
        var siblings = _blocks.Where(b => b.PageSlug == block.PageSlug).OrderBy(b => b.SortOrder).ToList();
        var index = siblings.IndexOf(block);
        var target = index + direction;
        if (target < 0 || target >= siblings.Count) return Result(false, "La sección ya está en el extremo de su página.");
        (siblings[index], siblings[target]) = (siblings[target], siblings[index]);
        for (var i = 0; i < siblings.Count; i++) siblings[i].SortOrder = i + 1;
        Touch(block);
        Touch(siblings[index]);
        return Result(true, $"Orden actualizado en {SectionCatalog.PageName(block.PageSlug)} para ambos idiomas.");
    }

    public Task<SectionResult> DuplicateAsync(Guid id)
    {
        var source = _blocks.FirstOrDefault(b => b.Id == id);
        if (source is null) return Result(false, "La sección ya no está disponible.");
        var copy = source.Copy();
        copy.Id = Guid.NewGuid();
        var kind = SectionCatalog.Kind(source.SectionKey).Key;
        var suffix = 2;
        while (_blocks.Any(b => b.PageSlug == source.PageSlug && b.SectionKey == $"{kind}_{suffix}")) suffix++;
        copy.SectionKey = $"{kind}_{suffix}";
        copy.Name = source.Name.Length > 72 ? source.Name[..72] + " (copia)" : source.Name + " (copia)";
        foreach (var translation in copy.Translations.Values) translation.Content.PanelName = copy.Name;
        copy.SortOrder = _blocks.Where(b => b.PageSlug == source.PageSlug).Max(b => b.SortOrder) + 1;
        foreach (var translation in copy.Translations.Values) translation.IsPublished = false;
        Touch(copy);
        _blocks.Add(copy);
        return Result(true, "Copia creada como borrador en ambos idiomas.", copy.Copy());
    }

    public Task<SectionResult> DeleteAsync(Guid id)
    {
        var block = _blocks.FirstOrDefault(b => b.Id == id);
        if (block is null) return Result(false, "La sección ya no está disponible.");
        if (block.IsProtected) return Result(false, "La portada principal de Inicio está protegida y no puede eliminarse.");
        _blocks.Remove(block);
        var order = 1;
        foreach (var sibling in _blocks.Where(b => b.PageSlug == block.PageSlug).OrderBy(b => b.SortOrder)) sibling.SortOrder = order++;
        _updatedAt = DateTime.Now; _updatedBy = "Administración";
        return Result(true, "Sección eliminada de la demostración en todos sus idiomas.");
    }

    private void Touch(SectionBlock block) { _updatedAt = DateTime.Now; _updatedBy = "Administración"; block.UpdatedAt = _updatedAt; block.UpdatedBy = _updatedBy; }
    private static Task<SectionResult> Result(bool ok, string message, SectionBlock? block = null) => Task.FromResult(new SectionResult(ok, message, block));

    private static List<SectionBlock> Seed()
    {
        var rows = new List<SectionBlock>();
        void Add(string page, string key, string name, string es, string en, string image = "", bool published = true, bool missing = false)
        {
            SectionContent Content(string headline, bool english)
            {
                var media = SectionCatalog.Media.FirstOrDefault(m => m.Id == image);
                return new()
                {
                    PanelName = name, Eyebrow = english ? "AUREA · YOUR NEXT ESCAPE" : "AUREA · TU PRÓXIMA PAUSA",
                    Headline = headline,
                    Description = english ? "Discover a place to slow down, share special moments and feel at home." : "Un lugar para bajar el ritmo, compartir momentos especiales y sentirte en casa.",
                    ButtonText = english ? "Discover more" : "Descubre más", Link = "/unidades", ImageUrl = media?.Url ?? "", ImageAlt = media?.Alt ?? "",
                    Items = SectionCatalog.IsCards(key) ?
                    [new() { Label = "01", Title = english ? "Time for yourself" : "Tiempo para ti", Description = english ? "Spaces designed for a peaceful stay." : "Espacios para disfrutar tu estancia con calma." },
                     new() { Label = "02", Title = english ? "Local flavors" : "Sabores de origen", Description = english ? "Seasonal ingredients and thoughtful details." : "Ingredientes de temporada y detalles cuidados." },
                     new() { Label = "03", Title = english ? "Personal attention" : "Atención cercana", Description = english ? "A team ready to help you plan your stay." : "Un equipo que te acompaña a planear tu estancia." }]
                    : key == "faq" ?
                    [new() { Title = english ? "What time can I arrive?" : "¿A qué hora puedo llegar?", Description = english ? "Standard arrival is from 15:00. Contact us for special arrangements." : "La entrada habitual es a partir de las 15:00. Escríbenos para acordar un horario especial." },
                     new() { Title = english ? "Can I request a transfer?" : "¿Puedo solicitar un traslado?", Description = english ? "Our concierge can help you organize transport before your arrival." : "Nuestro concierge puede ayudarte a organizar el transporte antes de tu llegada." }]
                    : []
                };
            }
            var row = new SectionBlock
            {
                PageSlug = page, SectionKey = key, Name = name, SortOrder = rows.Count(r => r.PageSlug == page) + 1,
                UpdatedAt = DateTime.Today.AddHours(9).AddMinutes(15), UpdatedBy = "Lucía Torres",
                Translations = new() { ["es"] = new() { LanguageCode = "es", Content = Content(es, false), IsPublished = published } }
            };
            if (!missing) row.Translations["en"] = new() { LanguageCode = "en", Content = Content(en, true), IsPublished = published };
            rows.Add(row);
        }
        Add("home", "hero", "Portada principal (Hero)", "El arte de no tener prisa.", "The art of slowing down.", "resort");
        Add("home", "manifesto", "Nuestra esencia", "Una estancia que se siente tuya.", "A stay that feels like yours.");
        Add("home", "trust_bar", "Beneficios de reservar directo", "Tu próxima escapada, sin intermediarios.", "Your next escape, booked directly.");
        Add("home", "announcement_bar", "Banner de temporada", "Haz una pausa este invierno.", "Take a break this winter.", published: false);
        Add("suites", "hero", "Portada de unidades", "Tu espacio para desconectar.", "Your space to disconnect.", "suite");
        Add("suites", "highlights", "Detalles de cada unidad", "El descanso está en los detalles.", "Rest is in the details.");
        Add("dining", "hero", "Portada gastronómica", "Sabores que cuentan una historia.", "Flavors that tell a story.", "dining");
        Add("dining", "highlights", "Sabores y propuestas", "De la temporada a tu mesa.", "From the season to your table.", missing: true);
        Add("experiences", "hero", "Portada de experiencias", "Descubre tu propia manera de explorar.", "Find your own way to explore.", "experience");
        Add("experiences", "offers", "Experiencias y privilegios", "Momentos que se quedan contigo.", "Moments that stay with you.", missing: true);
        Add("concierge", "faq", "Preguntas antes de tu llegada", "Todo listo para recibirte.", "Everything ready for your arrival.");
        Add("concierge", "cta", "Contacto con concierge", "Hagamos especial tu próxima estancia.", "Let's make your next stay special.", "concierge", published: false);
        return rows;
    }
}
