using AuraStay.Tests.Support.Fixtures;
using System.Security.Claims;
using System.Text;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Images;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Cms.Media.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Cms;

/// <summary>
/// La biblioteca de imágenes contra SQL Server. Cada prueba sube lo que
/// necesita y el contenido CMS de la propiedad se borra antes y después.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class CmsMediaServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    public Task InitializeAsync() => CleanAsync();
    public Task DisposeAsync() => CleanAsync();

    /// <summary>
    /// Una imagen válida va a Cloudinary como pública y en la base queda su
    /// referencia con el tipo y las medidas de su cabecera, aunque el nombre
    /// diga otra cosa.
    /// </summary>
    [Fact]
    public async Task An_image_is_stored_with_the_type_and_size_of_its_header()
    {
        var bytes = ImageHeaderTests.Sample("png", 1600, 900);
        var result = await Service().UploadAsync("C:\\fotos\\portada.jpg", Stream(bytes));

        Assert.True(result.Ok, result.Message);
        var (publicId, image) = _images.Stored.Single();
        Assert.Equal(bytes, image.Content);
        Assert.Equal(ImageAccess.Public, image.Access);
        await using var db = database.CreateContext();
        var stored = await db.MediaAssets.SingleAsync(m => m.PropertyId == SeedIds.Property);
        Assert.Equal(("portada.jpg", "image/png", 1600, 900), (stored.FileName, stored.ContentType, stored.Width, stored.Height));
        Assert.Equal((publicId, SeedIds.Management), (stored.PublicId, stored.UploadedByUserId));
        Assert.Equal(_images.PublicUrl(publicId, 1),
            await CmsMediaEndpoint.LocateAsync(stored.Id, new Factory(database), _images, default));
    }

    /// <summary>
    /// Si Cloudinary falla, el usuario recibe el aviso y no queda una fila sin imagen.
    /// </summary>
    [Fact]
    public async Task A_failed_upload_leaves_nothing_behind()
    {
        _images.Fails = true;

        var result = await Service().UploadAsync("foto.png", Stream(ImageHeaderTests.Sample("png", 10, 10)));

        Assert.Equal((false, CloudinaryImageStore.UploadFailedMessage), (result.Ok, result.Message));
        await using var db = database.CreateContext();
        Assert.False(await db.MediaAssets.AnyAsync(m => m.PropertyId == SeedIds.Property));
    }

    /// <summary>
    /// Un SVG, un archivo de más de 4 MB o una imagen gigante no entran.
    /// </summary>
    [Fact]
    public async Task Svg_oversized_files_and_huge_images_are_rejected()
    {
        var service = Service();

        Assert.False((await service.UploadAsync("logo.svg", Stream(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"/>")))).Ok);
        Assert.False((await service.UploadAsync("grande.png", Stream(new byte[CmsMediaService.MaxBytes + 1]))).Ok);
        Assert.False((await service.UploadAsync("enorme.png", Stream(ImageHeaderTests.Sample("png", CmsMediaService.MaxSide + 1, 10)))).Ok);

        await using var db = database.CreateContext();
        Assert.False(await db.MediaAssets.AnyAsync(m => m.PropertyId == SeedIds.Property));
    }

    /// <summary>
    /// Una imagen que usa una sección dice dónde y no se borra; una sin usar sí.
    /// </summary>
    [Fact]
    public async Task An_image_in_use_says_where_and_cannot_be_deleted()
    {
        var service = Service();
        await service.UploadAsync("usada.png", Stream(ImageHeaderTests.Sample("png", 10, 10)));
        await service.UploadAsync("libre.png", Stream(ImageHeaderTests.Sample("png", 10, 10)));
        var items = await service.ListAsync();
        var used = items.Single(i => i.Media.Name == "usada.png").Media.Id;
        var free = items.Single(i => i.Media.Name == "libre.png").Media.Id;
        await UseAsync(used);

        var listed = (await service.ListAsync()).Single(i => i.Media.Id == used);
        Assert.Equal(["«Portada» (Inicio · ES)"], listed.UsedIn);

        var refused = await service.DeleteAsync(used);
        Assert.False(refused.Ok);
        Assert.Contains("«Portada»", refused.Message);
        Assert.True((await service.DeleteAsync(free)).Ok);

        await using var db = database.CreateContext();
        Assert.Equal([used], await db.MediaAssets.Where(m => m.PropertyId == SeedIds.Property).Select(m => m.Id).ToListAsync());
        Assert.Single(_images.Deleted);
        Assert.Single(_images.Stored);
    }

    /// <summary>Sin permiso de edición no se sube nada.</summary>
    [Fact]
    public async Task Without_edit_permission_nothing_is_uploaded()
    {
        var result = await Service(canEdit: false).UploadAsync("foto.png", Stream(ImageHeaderTests.Sample("png", 10, 10)));

        Assert.Equal(CmsMediaService.NoEditMessage, result.Message);
        await using var db = database.CreateContext();
        Assert.False(await db.MediaAssets.AnyAsync(m => m.PropertyId == SeedIds.Property));
    }

    private static MemoryStream Stream(byte[] bytes) => new(bytes);

    private async Task UseAsync(Guid mediaId)
    {
        await using var db = database.CreateContext();
        db.CmsPages.Add(new CmsPage
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, PageKey = "home",
            Blocks =
            [
                new CmsBlock
                {
                    Id = Guid.CreateVersion7(), BlockKey = "hero", BlockType = "hero", Name = "Portada",
                    Contents = [new CmsBlockContent { LanguageCode = "es", References = [new CmsBlockReference { RefKind = "media", RefId = mediaId }] }]
                }
            ]
        });
        await db.SaveChangesAsync();
    }

    private async Task CleanAsync()
    {
        await using var db = database.CreateContext();
        await db.CmsPages.Where(p => p.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
        await db.MediaAssets.Where(m => m.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
    }

    private CmsMediaService Service(bool canEdit = true)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Admin))
        ], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

        return new CmsMediaService(new Factory(database), new Tenant(), new SessionUser(principal), principal,
            new Authorization(canEdit), _images, TimeProvider.System, NullLogger<CmsMediaService>.Instance);
    }

    private readonly FakeImageStore _images = new();

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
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
