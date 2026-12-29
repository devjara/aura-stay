using System.Security.Claims;
using AuraStay.Web.Common.Images;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Ui.Categories;
using AuraStay.Web.Features.Cms.Media.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Restaurant.Menus.Services;

/// <summary>
/// Lo que la carta y las mesas leen de los restaurantes.
/// </summary>
public interface IMenuCatalog
{
    Task<IReadOnlyList<Venue>> VenuesAsync();

    Task<IReadOnlyList<Dish>> DishesAsync(Guid venueId);
}

/// <summary>
/// Los centros de consumo y su carta contra SQL Server.
/// </summary>
public sealed class MenuService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    IImageStore images) : IMenuCatalog
{
    public const string NoEditMessage = "Tu perfil permite ver los restaurantes, pero no cambiarlos.";

    private const string AuditModule = "restaurant";

    public async Task<IReadOnlyList<Venue>> VenuesAsync()
    {
        await RequireViewAsync();
        await using var db = await factory.CreateDbContextAsync();
        return await LoadVenuesAsync(db);
    }

    public async Task<IReadOnlyList<Dish>> DishesAsync(Guid venueId)
    {
        await RequireViewAsync();
        await using var db = await factory.CreateDbContextAsync();

        var rows = await db.Dishes.AsNoTracking()
            .Include(d => d.Tags)
            .Include(d => d.CustomTags)
            .Include(d => d.Category)
            .Include(d => d.Subcategory)
            .Where(d => d.RestaurantId == venueId)
            .ToListAsync();

        return [.. rows.Select(ToModel).OrderByCategory(d => d.Category).ThenBy(d => d.Name)];
    }

    /// <summary>Las categorías de platillos, en el orden de la carta.</summary>
    public async Task<IReadOnlyList<CategoryOption>> CategoriesAsync()
    {
        await RequireViewAsync();
        await using var db = await factory.CreateDbContextAsync();
        return await CategoryLookup.OptionsAsync(db, CategoryCatalog.Dishes, tenant.PropertyId);
    }

    /// <summary>Las etiquetas propias que ya usa algún platillo, para no escribirlas otra vez.</summary>
    public async Task<IReadOnlyList<string>> CustomTagsAsync()
    {
        await RequireViewAsync();
        await using var db = await factory.CreateDbContextAsync();
        return await db.Dishes.AsNoTracking()
            .SelectMany(d => d.CustomTags)
            .Select(t => t.Label)
            .Distinct()
            .OrderBy(label => label)
            .ToListAsync();
    }

    /// <summary>Los servicios que se pueden dar en un turno.</summary>
    public async Task<IReadOnlyList<CategoryOption>> ServicesAsync()
    {
        await RequireViewAsync();
        await using var db = await factory.CreateDbContextAsync();
        return await CategoryLookup.OptionsAsync(db, CategoryCatalog.MealServices, tenant.PropertyId);
    }

    /// <summary>
    /// Los indicadores de la cabecera.
    /// </summary>
    public async Task<MenuKpis> KpisAsync()
    {
        await RequireViewAsync();
        await using var db = await factory.CreateDbContextAsync();

        var venues = await db.Restaurants.AsNoTracking()
            .Select(r => new { r.Id, r.IsActive, r.MaxCapacityPerSlot, r.MenuPdfUrl })
            .ToListAsync();

        var ids = venues.Select(v => v.Id).ToList();
        var dishes = await db.Dishes.AsNoTracking()
            .Where(d => ids.Contains(d.RestaurantId))
            .Select(d => d.IsAvailableToday)
            .ToListAsync();

        return new MenuKpis(
            ActiveVenues: venues.Count(v => v.IsActive),
            TotalVenues: venues.Count,
            CapacityPerSlot: venues.Where(v => v.IsActive).Sum(v => v.MaxCapacityPerSlot),
            PublishedDishes: dishes.Count,
            SoldOutDishes: dishes.Count(available => !available),
            VenuesWithPdf: venues.Count(v => !string.IsNullOrWhiteSpace(v.MenuPdfUrl)));
    }

    /// <summary>Devuelve el error, o <c>null</c> si entró.</summary>
    public async Task<string?> SaveVenueAsync(Venue venue)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        if (MenuRules.ValidateVenue(venue) is { } invalid)
            return invalid;

        await using var db = await factory.CreateDbContextAsync();

        var name = venue.Name.Trim();
        var lowered = name.ToLower();
        var clash = await db.Restaurants.AsNoTracking()
            .Where(r => r.Id != venue.Id && r.Name.ToLower() == lowered)
            .Select(r => r.Name)
            .FirstOrDefaultAsync();

        if (clash is not null)
            return $"Ya hay un restaurante llamado «{clash}».";

        var known = (await CategoryLookup.OptionsAsync(db, CategoryCatalog.MealServices, actor.PropertyId)).Select(o => o.Id).ToHashSet();
        if (venue.Schedules.FirstOrDefault(s => !known.Contains(s.Service.Id)) is { } gone)
            return $"El servicio «{gone.Service.Name}» ya no existe. Elige otro en ese turno.";

        var row = await db.Restaurants.Include(r => r.Schedules).FirstOrDefaultAsync(r => r.Id == venue.Id);
        var created = row is null;

        if (row is null)
        {
            row = new E.Restaurant { Id = venue.Id == Guid.Empty ? Guid.CreateVersion7() : venue.Id, PropertyId = actor.PropertyId };
            db.Restaurants.Add(row);
        }
        else
        {
            db.RestaurantSchedules.RemoveRange(row.Schedules);
            row.Schedules.Clear();
        }

        row.Name = name;
        row.CuisineType = venue.CuisineType?.Trim() ?? "";
        row.DressCode = string.IsNullOrWhiteSpace(venue.DressCode) ? null : venue.DressCode.Trim();
        row.MaxCapacityPerSlot = venue.MaxCapacityPerSlot;
        row.IsActive = venue.IsActive;

        foreach (var schedule in venue.Schedules)
        {
            foreach (var day in schedule.Days.Distinct())
            {
                db.RestaurantSchedules.Add(new E.RestaurantSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RestaurantId = row.Id,
                    DayOfWeek = (byte)day,
                    CategoryId = schedule.Service.Id,
                    OpenTime = schedule.OpenTime,
                    CloseTime = schedule.CloseTime
                });
            }
        }

        Audit(db, actor, created ? $"Alta del restaurante «{name}»" : $"Edición del restaurante «{name}»");

        return await SaveAsync(db, $"Ya hay un restaurante llamado «{name}».");
    }

    public async Task<string?> ToggleVenueAsync(Guid venueId, bool active)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();
        var row = await db.Restaurants.FirstOrDefaultAsync(r => r.Id == venueId);

        if (row is null)
            return "Ese restaurante ya no está en la lista.";

        row.IsActive = active;
        Audit(db, actor, $"{(active ? "Activó" : "Desactivó")} el restaurante «{row.Name}»");

        return await SaveAsync(db, null);
    }

    /// <summary>
    /// Retira el centro y su carta.
    /// </summary>
    public async Task<string?> DeleteVenueAsync(Guid venueId)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();
        var row = await db.Restaurants.FirstOrDefaultAsync(r => r.Id == venueId);

        if (row is null)
            return "Ese restaurante ya no está en la lista.";

        if (await db.RestaurantReservations.AnyAsync(r => r.RestaurantId == venueId))
            return $"«{row.Name}» tiene reservas de mesa registradas. Desactívalo en lugar de borrarlo.";

        row.IsDeleted = true;
        row.IsActive = false;
        Audit(db, actor, $"Borró el restaurante «{row.Name}»");

        return await SaveAsync(db, null);
    }

    /// <summary>El PDF más grande que se acepta: 10 MB.</summary>
    public const int MaxPdfBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Sube o sustituye el PDF de la carta de un restaurante. Devuelve el
    /// error, o <c>null</c>.
    /// </summary>
    public async Task<string?> UploadPdfAsync(Guid venueId, string fileName, Stream content, CancellationToken ct = default)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        byte[] bytes;
        try
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;

            while ((read = await content.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > MaxPdfBytes)
                    return "El PDF pesa más de 10 MB. Redúcelo antes de subirlo.";

                buffer.Write(chunk, 0, read);
            }

            bytes = buffer.ToArray();
        }
        catch (IOException)
        {
            return "No se pudo leer el archivo. Vuelve a intentarlo.";
        }

        if (!MenuRules.IsPdf(bytes))
            return "El archivo no es un PDF.";

        await using var db = await factory.CreateDbContextAsync(ct);
        var venue = await db.Restaurants.FirstOrDefaultAsync(r => r.Id == venueId, ct);

        if (venue is null)
            return "Ese restaurante ya no está en la lista.";

        var document = await db.RestaurantMenuDocuments.FirstOrDefaultAsync(d => d.RestaurantId == venueId, ct);

        if (document is null)
        {
            document = new E.RestaurantMenuDocument { RestaurantId = venueId, PropertyId = venue.PropertyId };
            db.RestaurantMenuDocuments.Add(document);
        }

        var name = MenuRules.SafePdfName(fileName);
        document.FileName = name;
        document.Content = bytes;
        document.SizeBytes = bytes.Length;
        document.UploadedAtUtc = DateTime.UtcNow;
        document.UploadedByUserId = actor.UserId;

        venue.MenuPdfUrl = $"{MenuQr.PdfPathFor(venueId)}?v={document.UploadedAtUtc.Ticks}";

        Audit(db, actor, $"Subió el PDF de la carta de «{venue.Name}» ({name}, {bytes.Length / 1024} KB)");

        return await SaveAsync(db, null);
    }

    /// <summary>Quita el PDF de la carta. Devuelve el error, o <c>null</c>.</summary>
    public async Task<string?> RemovePdfAsync(Guid venueId)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();
        var venue = await db.Restaurants.FirstOrDefaultAsync(r => r.Id == venueId);

        if (venue is null)
            return "Ese restaurante ya no está en la lista.";

        var document = await db.RestaurantMenuDocuments.FirstOrDefaultAsync(d => d.RestaurantId == venueId);

        if (document is not null)
            db.RestaurantMenuDocuments.Remove(document);

        venue.MenuPdfUrl = null;
        Audit(db, actor, $"Quitó el PDF de la carta de «{venue.Name}»");

        return await SaveAsync(db, null);
    }

    /// <summary>
    /// Guarda un platillo. Con <paramref name="photo"/> sube la foto nueva; sin ella conserva la que había, o la quita si el platillo llega sin foto.
    /// </summary>
    public async Task<string?> SaveDishAsync(Dish dish, byte[]? photo = null)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        if (MenuRules.ValidateDish(dish) is { } invalid)
            return invalid;

        var (tags, customTags) = MenuRules.NormalizeTags(dish.Tags, dish.CustomTags);
        if (customTags.Count > MenuRules.MaxCustomTags)
            return $"Un platillo admite hasta {MenuRules.MaxCustomTags} etiquetas propias.";

        if (photo is not null && ValidatePhoto(photo) is { } badPhoto)
            return badPhoto;

        await using var db = await factory.CreateDbContextAsync();

        if (!await db.Restaurants.AnyAsync(r => r.Id == dish.VenueId))
            return "Ese restaurante ya no está en la lista.";

        var name = dish.Name.Trim();
        var lowered = name.ToLower();
        var clash = await db.Dishes.AsNoTracking()
            .Where(d => d.Id != dish.Id && d.RestaurantId == dish.VenueId && d.Name.ToLower() == lowered)
            .Select(d => d.Name)
            .FirstOrDefaultAsync();

        if (clash is not null)
            return $"Ese restaurante ya tiene un platillo llamado «{clash}».";

        try
        {
            await CategoryLookup.ResolveAsync(db, CategoryCatalog.Dishes, actor.PropertyId, dish.Category.Id, dish.Category.SubcategoryId);
        }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            return ex.Message;
        }

        var row = await db.Dishes.Include(d => d.Tags).Include(d => d.CustomTags).FirstOrDefaultAsync(d => d.Id == dish.Id);
        var created = row is null;

        if (row is null)
        {
            row = new E.Dish
            {
                Id = dish.Id == Guid.Empty ? Guid.CreateVersion7() : dish.Id,
                PropertyId = actor.PropertyId,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.Dishes.Add(row);
        }
        else
        {
            db.DishDietTags.RemoveRange(row.Tags);
            row.Tags.Clear();
            db.DishCustomTags.RemoveRange(row.CustomTags.Where(t => !customTags.Contains(t.Label)));
        }

        row.RestaurantId = dish.VenueId;
        row.Name = name;
        row.Description = dish.Description?.Trim() ?? "";
        row.CategoryId = dish.Category.Id;
        row.SubcategoryId = dish.Category.SubcategoryId;
        row.Price = dish.Price;
        row.IsAvailableToday = dish.IsAvailableToday;

        foreach (var tag in tags)
            db.DishDietTags.Add(new E.DishDietTag { DishId = row.Id, Tag = tag });

        foreach (var label in customTags.Where(l => row.CustomTags.All(t => t.Label != l)))
            db.DishCustomTags.Add(new E.DishCustomTag { DishId = row.Id, Label = label });

        var previous = row.PhotoPublicId;
        StoredImage? uploaded = null;

        if (photo is not null)
        {
            try
            {
                uploaded = await images.UploadAsync(photo, actor.PropertyId, "dishes", ImageAccess.Public);
            }
            catch (ImageStoreException ex)
            {
                return ex.Message;
            }

            row.PhotoPublicId = uploaded.PublicId;
            row.PhotoUrl = images.PublicUrl(uploaded.PublicId, uploaded.Version);
        }
        else if (!dish.HasPhoto)
        {
            row.PhotoPublicId = null;
            row.PhotoUrl = null;
        }

        Audit(db, actor, created ? $"Alta del platillo «{name}»" : $"Edición del platillo «{name}»");

        var saved = false;
        try
        {
            var error = await SaveAsync(db, $"Ese restaurante ya tiene un platillo llamado «{name}».");
            saved = error is null;
            if (saved && previous != row.PhotoPublicId)
                await ReleasePhotoAsync(db, previous);
            return error;
        }
        finally
        {
            if (!saved && uploaded is not null)
                await images.DeleteAsync(uploaded.PublicId, ImageAccess.Public);
        }
    }

    public async Task<string?> ToggleDishAsync(Guid dishId, bool available)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();
        var row = await db.Dishes.FirstOrDefaultAsync(d => d.Id == dishId);

        if (row is null)
            return "Ese platillo ya no está en la carta.";

        row.IsAvailableToday = available;
        Audit(db, actor, $"Marcó «{row.Name}» como {(available ? "disponible" : "agotado")}");

        return await SaveAsync(db, null);
    }

    /// <summary>
    /// Duplica un platillo. <b>La copia entra agotada</b>: se duplica para
    /// escribir una variante, y publicarla antes de terminarla es la comanda de
    /// algo que no existe.
    /// </summary>
    public async Task<string?> DuplicateDishAsync(Guid dishId)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();
        var original = await db.Dishes.AsNoTracking().Include(d => d.Tags).Include(d => d.CustomTags).FirstOrDefaultAsync(d => d.Id == dishId);

        if (original is null)
            return "Ese platillo ya no está en la carta.";

        var siblings = await db.Dishes.AsNoTracking()
            .Where(d => d.RestaurantId == original.RestaurantId)
            .Select(d => d.Name)
            .ToListAsync();

        var copyId = Guid.CreateVersion7();
        var name = MenuRules.NextCopyName(original.Name, siblings);

        db.Dishes.Add(new E.Dish
        {
            Id = copyId,
            PropertyId = original.PropertyId,
            RestaurantId = original.RestaurantId,
            Name = name,
            Description = original.Description,
            CategoryId = original.CategoryId,
            SubcategoryId = original.SubcategoryId,
            Price = original.Price,
            PhotoUrl = original.PhotoUrl,
            PhotoPublicId = original.PhotoPublicId,
            IsAvailableToday = false,
            CreatedAtUtc = DateTime.UtcNow,
            Tags = [.. original.Tags.Select(t => new E.DishDietTag { DishId = copyId, Tag = t.Tag })],
            CustomTags = [.. original.CustomTags.Select(t => new E.DishCustomTag { DishId = copyId, Label = t.Label })]
        });

        Audit(db, actor, $"Duplicó «{original.Name}» como «{name}»");

        return await SaveAsync(db, $"Ese restaurante ya tiene un platillo llamado «{name}».");
    }

    public async Task<string?> DeleteDishAsync(Guid dishId)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();
        var row = await db.Dishes.FirstOrDefaultAsync(d => d.Id == dishId);

        if (row is null)
            return "Ese platillo ya no está en la carta.";

        db.Dishes.Remove(row);
        Audit(db, actor, $"Borró el platillo «{row.Name}»");

        var error = await SaveAsync(db, null);
        if (error is null)
            await ReleasePhotoAsync(db, row.PhotoPublicId);
        return error;
    }

    /// <summary>Lo que está mal en una foto, o <c>null</c>. El tipo sale del contenido, no del nombre.</summary>
    private static string? ValidatePhoto(byte[] photo)
    {
        if (photo.Length > MenuRules.MaxPhotoBytes)
            return "La foto pesa más de 5 MB. Elige una más ligera.";

        return ImageHeader.Read(photo) is null ? "La foto tiene que ser JPG, PNG o WebP." : null;
    }

    /// <summary>Borra de Cloudinary una foto que ya no usa ningún platillo.</summary>
    private async Task ReleasePhotoAsync(AppDbContext db, string? publicId)
    {
        if (publicId is not null && !await db.Dishes.IgnoreQueryFilters().AnyAsync(d => d.PhotoPublicId == publicId))
            await images.DeleteAsync(publicId, ImageAccess.Public);
    }

    internal static async Task<IReadOnlyList<Venue>> LoadVenuesAsync(AppDbContext db)
    {
        var rows = await db.Restaurants.AsNoTracking()
            .Include(r => r.Schedules).ThenInclude(s => s.Category)
            .OrderBy(r => r.Name)
            .ToListAsync();

        var ids = rows.Select(r => r.Id).ToList();
        var withHistory = (await db.RestaurantReservations.AsNoTracking()
                .Where(r => ids.Contains(r.RestaurantId))
                .Select(r => r.RestaurantId)
                .Distinct()
                .ToListAsync())
            .ToHashSet();

        return [.. rows.Select(r => ToModel(r, withHistory.Contains(r.Id)))];
    }

    internal static Venue ToModel(E.Restaurant row, bool hasHistory) => new(
        row.Id,
        row.Name,
        row.CuisineType,
        row.DressCode ?? "",
        row.MaxCapacityPerSlot,
        row.MenuPdfUrl,
        row.IsActive,
        [
            .. row.Schedules
                .GroupBy(s => (s.CategoryId, s.OpenTime, s.CloseTime))
                .Select(g => new VenueSchedule(
                    CategoryLookup.Tag(g.First().Category, null),
                    [.. g.Select(s => (DayOfWeek)s.DayOfWeek).OrderBy(d => Array.IndexOf(WeekDays.MondayFirst, d))],
                    g.Key.OpenTime,
                    g.Key.CloseTime))
        ],
        hasHistory);

    internal static Dish ToModel(E.Dish row) => new(
        row.Id,
        row.RestaurantId,
        row.Name,
        row.Description,
        CategoryLookup.Tag(row.Category, row.Subcategory),
        row.Price,
        [.. row.Tags.Select(t => t.Tag).OrderBy(t => t)],
        row.PhotoUrl,
        row.IsAvailableToday)
    {
        CustomTags = [.. row.CustomTags.Select(t => t.Label).Order()]
    };

    private static async Task<string?> SaveAsync(AppDbContext db, string? duplicateMessage)
    {
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException ex) when (duplicateMessage is not null && SqlConflicts.IsDuplicate(ex))
        {
            return duplicateMessage;
        }
    }

    private void Audit(AppDbContext db, Actor actor, string action) =>
        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = actor.PropertyId,
            ActorUserId = actor.UserId,
            ActorName = actor.Name,
            ActorRole = actor.Role,
            Module = AuditModule,
            Action = action.Length > 500 ? action[..500] : action,
            AtUtc = DateTime.UtcNow
        });

    private async Task RequireViewAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Restaurant, AccessLevel.View))
            throw new InvalidOperationException("Tu perfil no permite ver los restaurantes.");
    }

    /// <summary>Quien escribe, si puede editar y hay propiedad activa; si no, <c>null</c>.</summary>
    private async Task<Actor?> ActorAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Restaurant, AccessLevel.Edit))
            return null;

        if (session.Id is not { } id || tenant.PropertyId is not { } propertyId)
            return null;

        return new Actor(propertyId, id, string.IsNullOrWhiteSpace(session.FullName) ? "Usuario" : session.FullName!,
            user.FindFirstValue(ClaimTypes.Role) ?? "");
    }

    private sealed record Actor(Guid PropertyId, Guid UserId, string Name, string Role);
}
