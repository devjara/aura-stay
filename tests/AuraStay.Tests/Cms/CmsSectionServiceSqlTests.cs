using AuraStay.Tests.Support.Fixtures;
using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Cms.Media.Services;
using AuraStay.Web.Features.Cms.Sections.Models;
using AuraStay.Web.Features.Cms.Sections.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Cms;

/// <summary>
/// El servicio del CMS contra SQL Server, sin datos de ejemplo: cada prueba
/// crea las pocas secciones que necesita y el contenido CMS de la propiedad
/// se borra antes y después.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class CmsSectionServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    public Task InitializeAsync() => CleanAsync();
    public Task DisposeAsync() => CleanAsync();

    /// <summary>
    /// Guardar un borrador no cambia lo que ve el público; publicar sí.
    /// </summary>
    [Fact]
    public async Task A_draft_keeps_the_published_version_until_it_is_published()
    {
        var service = Service();
        var block = await CreateAsync(service, "home", "hero", Hero("Primera versión"), publish: true);

        block.Translations["es"].Content.Headline = "Segunda versión";
        var saved = await service.SaveAsync(new(block, "es", Publish: false));

        Assert.True(saved.Ok, saved.Message);
        var stored = await ContentAsync(block.Id);
        Assert.Contains("Primera versión", stored.PublishedJson);
        Assert.Contains("Segunda versión", stored.DraftJson);
        var listed = Assert.Single(await service.AllAsync());
        Assert.True(listed.Translations["es"].IsPublished);
        Assert.Equal("Segunda versión", listed.Translations["es"].Content.Headline);

        Assert.True((await service.SetPublishedAsync(block.Id, "es", true)).Ok);
        Assert.Contains("Segunda versión", (await ContentAsync(block.Id)).PublishedJson);

        Assert.True((await service.SetPublishedAsync(block.Id, "es", false)).Ok);
        var hidden = await ContentAsync(block.Id);
        Assert.Null(hidden.PublishedJson);
        Assert.Contains("Segunda versión", hidden.DraftJson);
    }

    /// <summary>
    /// Dos personas con el mismo bloque abierto: la segunda en guardar recibe
    /// el aviso en lugar de borrar lo de la primera.
    /// </summary>
    [Fact]
    public async Task A_second_editor_gets_a_conflict_instead_of_overwriting()
    {
        var service = Service();
        await CreateAsync(service, "home", "hero", Hero("Base"), publish: false);
        var mine = Assert.Single(await service.AllAsync());
        var theirs = Assert.Single(await service.AllAsync());

        mine.Translations["es"].Content.Headline = "Mía";
        Assert.True((await service.SaveAsync(new(mine, "es", false))).Ok);

        theirs.Translations["es"].Content.Headline = "Suya";
        var late = await service.SaveAsync(new(theirs, "es", false));

        Assert.False(late.Ok);
        Assert.Equal(CmsSectionService.ConflictMessage, late.Message);
        Assert.Contains("Mía", (await ContentAsync(mine.Id)).DraftJson);
    }

    /// <summary>
    /// Solo se aceptan imágenes de la biblioteca de la propiedad, y la que
    /// sigue publicada queda referenciada aunque el borrador ya no la use.
    /// </summary>
    [Fact]
    public async Task Images_come_from_the_library_and_stay_referenced_while_published()
    {
        var service = Service();
        var image = await MediaAsync();
        var url = CmsMediaPaths.Url(image, DateTime.UtcNow);

        var foreign = await service.PrepareAsync(new("home", "hero", "Portada", "es", false));
        foreign.Block!.Translations["es"].Content = Hero("Con imagen ajena", "https://otro.example/foto.jpg");
        Assert.False((await service.SaveAsync(new(foreign.Block, "es", false))).Ok);

        var block = await CreateAsync(service, "home", "hero", Hero("Con imagen", url), publish: true);
        Assert.Equal([image], await ReferencesAsync(block.Id));

        var draft = Assert.Single(await service.AllAsync());
        draft.Translations["es"].Content.ImageUrl = "";
        draft.Translations["es"].Content.ImageAlt = "";
        Assert.True((await service.SaveAsync(new(draft, "es", false))).Ok);
        Assert.Equal([image], await ReferencesAsync(block.Id));

        Assert.True((await service.SetPublishedAsync(block.Id, "es", true)).Ok);
        Assert.Empty(await ReferencesAsync(block.Id));
    }

    /// <summary>
    /// La portada de Inicio no se borra; borrar otra sección cierra el hueco
    /// en el orden de su página.
    /// </summary>
    [Fact]
    public async Task The_home_hero_is_protected_and_deleting_renumbers_the_page()
    {
        var service = Service();
        var hero = await CreateAsync(service, "home", "hero", Hero("Portada"), publish: false);
        var manifesto = await CreateAsync(service, "home", "manifesto", Text("Esencia"), publish: false);
        var faq = await CreateAsync(service, "home", "faq", Text("Dudas"), publish: false);

        Assert.False((await service.DeleteAsync(hero.Id)).Ok);
        Assert.True((await service.DeleteAsync(manifesto.Id)).Ok);

        var order = (await service.AllAsync()).ToDictionary(b => b.Id, b => b.SortOrder);
        Assert.Equal(1, order[hero.Id]);
        Assert.Equal(2, order[faq.Id]);
        Assert.False(order.ContainsKey(manifesto.Id));
    }

    /// <summary>
    /// Una copia nace como borrador sin publicar, con clave propia, y no se
    /// puede mover más allá del final de su página.
    /// </summary>
    [Fact]
    public async Task A_duplicate_starts_unpublished_with_its_own_key_at_the_end()
    {
        var service = Service();
        var source = await CreateAsync(service, "home", "manifesto", Text("Esencia"), publish: true);

        Assert.True((await service.DuplicateAsync(source.Id)).Ok);

        var copy = Assert.Single(await service.AllAsync(), b => b.Id != source.Id);
        Assert.Equal("manifesto_2", copy.SectionKey);
        Assert.False(copy.Translations["es"].IsPublished);
        Assert.Equal(2, copy.SortOrder);
        Assert.False((await service.MoveAsync(copy.Id, 1)).Ok);
        Assert.True((await service.MoveAsync(copy.Id, -1)).Ok);
        Assert.Equal(1, Assert.Single(await service.AllAsync(), b => b.Id == copy.Id).SortOrder);
    }

    /// <summary>
    /// Sin propiedad en la sesión o sin permiso de edición no se escribe nada.
    /// </summary>
    [Fact]
    public async Task Without_a_property_or_edit_permission_nothing_is_written()
    {
        var draft = new SectionBlock
        {
            PageSlug = "home", SectionKey = "hero", Name = "Portada",
            Translations = new() { ["es"] = new() { LanguageCode = "es", Content = Hero("Intento") } }
        };

        var noProperty = await Service(withProperty: false).SaveAsync(new(draft, "es", true));
        var readOnly = await Service(canEdit: false).SaveAsync(new(draft, "es", true));

        Assert.Equal(CmsSectionService.NoPropertyMessage, noProperty.Message);
        Assert.Equal(CmsSectionService.NoEditMessage, readOnly.Message);
        Assert.Empty(await Service(withProperty: false).AllAsync());
        await using var db = database.CreateContext();
        Assert.False(await db.CmsBlocks.AnyAsync(b => b.Page!.PropertyId == SeedIds.Property));
    }

    private static async Task<SectionBlock> CreateAsync(CmsSectionService service, string page, string kind, SectionContent content, bool publish)
    {
        var prepared = await service.PrepareAsync(new(page, kind, $"Sección {kind}", "es", publish));
        Assert.True(prepared.Ok, prepared.Message);
        prepared.Block!.Translations["es"].Content = content;

        var saved = await service.SaveAsync(new(prepared.Block, "es", publish));
        Assert.True(saved.Ok, saved.Message);
        return Assert.Single(await service.AllAsync(), b => b.Id == prepared.Block.Id);
    }

    private static SectionContent Hero(string headline, string image = "") => new()
    {
        Headline = headline, ButtonText = "Reservar", Link = "/reservar",
        ImageUrl = image, ImageAlt = image.Length > 0 ? "Vista del alojamiento" : ""
    };

    private static SectionContent Text(string headline) => new() { Headline = headline, Description = "Texto" };

    private async Task<CmsBlockContent> ContentAsync(Guid blockId)
    {
        await using var db = database.CreateContext();
        return await db.CmsBlockContents.AsNoTracking().SingleAsync(c => c.BlockId == blockId && c.LanguageCode == "es");
    }

    private async Task<List<Guid>> ReferencesAsync(Guid blockId)
    {
        await using var db = database.CreateContext();
        return await db.CmsBlockReferences.Where(r => r.BlockId == blockId).Select(r => r.RefId).ToListAsync();
    }

    private async Task<Guid> MediaAsync()
    {
        await using var db = database.CreateContext();
        var id = Guid.CreateVersion7();
        db.MediaAssets.Add(new MediaAsset
        {
            Id = id, PropertyId = SeedIds.Property, FileName = "vista.png", ContentType = "image/png",
            PublicId = "test/vista", SizeBytes = 3, Width = 1, Height = 1
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task CleanAsync()
    {
        await using var db = database.CreateContext();
        await db.CmsPages.Where(p => p.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
        await db.MediaAssets.Where(m => m.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
    }

    private CmsSectionService Service(bool withProperty = true, bool canEdit = true)
    {
        var tenant = new Tenant(withProperty ? SeedIds.Property : null);
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Admin))
        ], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

        return new CmsSectionService(new Factory(database), tenant, new SessionUser(principal), principal,
            new Authorization(canEdit), TimeProvider.System, NullLogger<CmsSectionService>.Instance);
    }

    private sealed class Tenant(Guid? propertyId) : ITenantContext
    {
        public Guid? PropertyId => propertyId;
        public bool IsSuperAdmin => false;
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }

    private sealed class Authorization(bool allow) : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements) =>
            Task.FromResult(allow ? AuthorizationResult.Success() : AuthorizationResult.Failed());

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName) =>
            Task.FromResult(allow ? AuthorizationResult.Success() : AuthorizationResult.Failed());
    }
}
