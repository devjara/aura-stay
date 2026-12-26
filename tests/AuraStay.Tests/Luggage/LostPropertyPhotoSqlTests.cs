using AuraStay.Tests.Cms;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Images;
using AuraStay.Web.Common.Persistence;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Features.Luggage.LostProperty.Models;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Luggage;

/// <summary>
/// La foto de un objeto perdido en Cloudinary, como privada, contra SQL Server.
/// Cada prueba crea su objeto y lo borra al terminar.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class LostPropertyPhotoSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private const string Description = "Cargador de prueba de fotos";
    private readonly FakeImageStore _images = new();

    public Task InitializeAsync() => CleanAsync();
    public Task DisposeAsync() => CleanAsync();

    /// <summary>
    /// La foto sube como privada sin dejar bytes en la base; la tarjeta la
    /// enseña por la ruta del panel, que da un enlace que caduca.
    /// </summary>
    [Fact]
    public async Task A_photo_is_uploaded_as_private_and_shown_through_a_signed_link()
    {
        await using var db = database.CreateContext();
        var bytes = ImageHeaderTests.Sample("png", 10, 10);

        var card = await Service(db).SaveAsync(Draft($"data:image/png;base64,{Convert.ToBase64String(bytes)}"));

        var (publicId, image) = _images.Stored.Single();
        Assert.Equal(bytes, image.Content);
        Assert.Equal(ImageAccess.Private, image.Access);
        var row = await db.LostItemPhotos.AsNoTracking().SingleAsync(p => p.PublicId == publicId);
        Assert.Null(row.Data);
        Assert.Equal(LostPropertyPhotos.Url(row.LostItemId, publicId), card.Photo);

        var located = await LostPropertyPhotos.LocateAsync(row.LostItemId, db, _images, default);
        Assert.Equal(_images.PrivateUrl(publicId, "image/png", LostPropertyPhotos.LinkLifetime), located?.Url);
    }

    /// <summary>
    /// Guardar sin tocar la foto la conserva; cambiarla borra la anterior y
    /// quitarla borra la última.
    /// </summary>
    [Fact]
    public async Task Keeping_replacing_and_removing_the_photo()
    {
        await using var db = database.CreateContext();
        var service = Service(db);
        var photo = $"data:image/png;base64,{Convert.ToBase64String(ImageHeaderTests.Sample("png", 10, 10))}";

        var card = await service.SaveAsync(Draft(photo));
        var first = _images.Stored.Keys.Single();

        card = await service.SaveAsync(card with { Description = Description });
        Assert.Equal([first], _images.Stored.Keys);
        Assert.Empty(_images.Deleted);

        card = await service.SaveAsync(card with { Photo = photo });
        Assert.Equal([first], _images.Deleted);

        await service.SaveAsync(card with { Photo = null });
        Assert.Empty(_images.Stored);
        Assert.False(await db.LostItemPhotos.AnyAsync(p => p.Item!.Description == Description));
    }

    private LostPropertyService Service(AppDbContext db) =>
        new(new SqlContextFactory(database), new Tenant(), _images, new RecordedStaffAlerts(), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<LostPropertyService>.Instance);

    private static LostPropertyCard Draft(string? photo) => new()
    {
        Description = Description,
        Category = LostTags.Electronics,
        CommonArea = true,
        Location = PropertyOptions.Areas[0],
        FoundBy = "Recepción",
        FoundAt = DateTime.Now.AddHours(-1),
        Photo = photo
    };

    private async Task CleanAsync()
    {
        await using var db = database.CreateContext();
        await db.LostItems.IgnoreQueryFilters().Where(i => i.Description == Description).ExecuteDeleteAsync();
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
