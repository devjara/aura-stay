using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Images;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Luggage.LostProperty.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Luggage.LostProperty.Services;

/// <summary>
/// Objetos perdidos contra SQL Server (<c>ops.LostItems</c>).
/// </summary>
public sealed class LostPropertyService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IImageStore images, IStaffAlerts alerts, IEditGuard guard, ILogger<LostPropertyService> log)
{
    /// <summary>Cuántos días atrás cuenta una estancia como «reciente» para vincular un hallazgo.</summary>
    public const int RecentStayDays = 30;

    public const string FoundEvent = "ops.lost_item_found";

    public async Task<IReadOnlyList<LostPropertyCard>> GetItemsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await Query(db, withPhoto: true)
            .OrderByDescending(x => x.FoundAtUtc)
            .ToListAsync(ct);

        return [.. rows.Select(ToCard)];
    }

    /// <summary>Búsqueda por folio, la del lector QR. Con foto: abre el detalle.</summary>
    public async Task<LostPropertyCard?> FindAsync(string code, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var clean = code.Trim().ToUpperInvariant();
        var row = await Query(db, withPhoto: true).FirstOrDefaultAsync(x => x.Code == clean, ct);
        return row is null ? null : ToCard(row);
    }

    /// <summary>
    /// Las estancias con las que se puede vincular un hallazgo.
    /// </summary>
    public async Task<IReadOnlyList<RecentPropertyStay>> GetRecentStaysAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var since = today.AddDays(-RecentStayDays);

        var rows = await db.Bookings
            .AsNoTracking()
            .Where(b => b.Status != BookingStatus.Cancelled && b.CheckIn <= today && b.CheckOut >= since)
            .OrderByDescending(b => b.CheckOut)
            .Select(b => new
            {
                b.BookingCode,
                Unit = b.Unit == null ? "" : b.Unit.Name,
                First = b.Guest == null ? null : b.Guest.FirstName,
                Last = b.Guest == null ? null : b.Guest.LastName,
                Email = b.Guest == null ? null : b.Guest.Email,
                Phone = b.Guest == null ? null : b.Guest.PhoneNational,
                Country = b.Guest == null ? null : b.Guest.PhoneCountryCode
            })
            .ToListAsync(ct);

        return
        [
            .. rows.Select(r => new RecentPropertyStay(
                r.BookingCode,
                $"{r.First} {r.Last}".Trim(),
                r.Unit,
                r.Email ?? "",
                FormatPhone(r.Phone, r.Country)))
        ];
    }

    /// <summary>Las categorías de objetos perdidos, en su orden.</summary>
    public async Task<IReadOnlyList<CategoryOption>> CategoriesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await CategoryLookup.OptionsAsync(db, CategoryCatalog.LostItems, tenant.PropertyId, ct);
    }

    /// <summary>Los nombres de las unidades activas, para el selector de lugar.</summary>
    public async Task<IReadOnlyList<string>> GetUnitsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Units
            .AsNoTracking()
            .Where(u => u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => u.Name)
            .ToListAsync(ct);
    }

    public async Task<LostPropertyCard> SaveAsync(LostPropertyCard draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.LostProperty);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var units = await db.Units
            .Where(u => u.Status == UnitStatus.Active)
            .Select(u => new { u.Id, u.Name })
            .ToListAsync(ct);

        var clean = LostPropertyRules.Normalize(draft, [.. units.Select(u => u.Name)], DateTime.Now);

        var propertyId = tenant.PropertyId ?? Guid.Empty;
        var category = await CategoryLookup.ResolveAsync(db, CategoryCatalog.LostItems, propertyId, clean.Category.Id, clean.Category.SubcategoryId, ct);

        Guid? bookingId = null;
        if (clean.StayCode is { Length: > 0 } stayCode)
        {
            bookingId = await db.Bookings
                .Where(b => b.BookingCode == stayCode)
                .Select(b => (Guid?)b.Id)
                .FirstOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("La estancia seleccionada ya no existe.");
        }

        var photo = clean.Photo is { } dataUrl && dataUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
            ? LostPropertyRules.DecodePhoto(dataUrl)
            : ((string, byte[])?)null;
        var keepPhoto = photo is null && clean.Photo is { Length: > 0 };

        E.LostItem row;
        var found = clean.Code.Length == 0;
        if (found)
        {
            row = new E.LostItem
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                Code = await NextCodeAsync(db, ct)
            };
            db.LostItems.Add(row);
        }
        else
        {
            row = await db.LostItems.Include(x => x.Photo).FirstOrDefaultAsync(x => x.Code == clean.Code, ct)
                ?? throw new InvalidOperationException("No se encontró el objeto.");
        }

        row.Description = clean.Description;
        row.CategoryId = category.Id;
        row.SubcategoryId = category.SubcategoryId;
        row.IsHighValue = clean.HighValue;
        row.UnitId = clean.CommonArea ? null : units.First(u => u.Name == clean.Location).Id;
        row.Area = clean.CommonArea ? clean.Location : null;
        row.FoundBy = clean.FoundBy;
        row.FoundAtUtc = clean.FoundAt.ToUniversalTime();
        row.RetentionDays = clean.RetentionDays;
        row.StorageLocation = clean.Storage;
        row.BookingId = bookingId;

        string? orphan = null;
        StoredImage? uploaded = null;
        if (photo is { } p)
        {
            try
            {
                uploaded = await images.UploadAsync(p.Item2, row.PropertyId, "lost-property", ImageAccess.Private, ct);
            }
            catch (ImageStoreException ex)
            {
                throw new InvalidOperationException(ex.Message);
            }

            row.Photo ??= new E.LostItemPhoto { LostItemId = row.Id };
            orphan = row.Photo.PublicId;
            row.Photo.ContentType = p.Item1;
            row.Photo.Data = null;
            row.Photo.PublicId = uploaded.PublicId;
        }
        else if (!keepPhoto && row.Photo is not null)
        {
            orphan = row.Photo.PublicId;
            db.LostItemPhotos.Remove(row.Photo);
        }

        try
        {
            await SaveOrExplainAsync(db, $"guardar el objeto {row.Code}", ct);
        }
        catch when (uploaded is not null)
        {
            await images.DeleteAsync(uploaded.PublicId, ImageAccess.Private, CancellationToken.None);
            throw;
        }

        if (orphan is not null)
            await images.DeleteAsync(orphan, ImageAccess.Private, CancellationToken.None);

        log.LogInformation("Objeto perdido guardado: {Code} · {Category} · {Place}.",
            row.Code, category.FullName, clean.Location);

        if (found)
            await alerts.RaiseAsync(row.PropertyId, new StaffAlert(FoundEvent,
                clean.HighValue ? "Objeto de alto valor hallado" : "Objeto perdido hallado",
                $"{clean.Description} · {clean.Location}. Lo encontró {clean.FoundBy}.", row.Code, row.Id,
                new { itemCode = row.Code, description = clean.Description, location = clean.Location, storage = clean.Storage }), ct);

        return (await FindAsync(row.Code, ct))!;
    }

    public async Task NotifyAsync(string code, string channel, string message, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.LostProperty);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (row, card) = await RequireAsync(db, code, ct);
        var clean = LostPropertyRules.NormalizeNotice(card, channel, message);

        row.NotifiedAtUtc = DateTime.UtcNow;
        row.NotifyChannel = LostPropertyRules.Channels[channel];
        row.NotificationMessage = clean;

        await SaveOrExplainAsync(db, $"registrar el aviso de {code}", ct);
        log.LogInformation("Objeto perdido notificado: {Code} por {Channel}.", code, row.NotifyChannel);
    }

    public async Task ClaimAsync(string code, string method, string receiver, string identification, string notes, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.LostProperty);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (row, card) = await RequireAsync(db, code, ct);
        var (who, id, note) = LostPropertyRules.NormalizeClaim(card, method, receiver, identification, notes);

        row.ClaimedAtUtc = DateTime.UtcNow;
        row.DeliveryMethod = LostPropertyRules.DeliveryMethods[method];
        row.ReceivedBy = who;
        row.ReceiverIdentification = id;
        row.ClaimNotes = note.Length == 0 ? null : note;

        await SaveOrExplainAsync(db, $"registrar la entrega de {code}", ct);
        log.LogInformation("Objeto perdido entregado: {Code} · {Method}.", code, row.DeliveryMethod);
    }

    public async Task DisposeAsync(string code, string reason, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.LostProperty);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (row, card) = await RequireAsync(db, code, ct);
        var clean = LostPropertyRules.NormalizeDisposal(card, reason, DateTime.Now);

        row.DisposedAtUtc = DateTime.UtcNow;
        row.DisposalReason = clean;

        await SaveOrExplainAsync(db, $"cerrar el resguardo de {code}", ct);
        log.LogInformation("Objeto perdido descartado: {Code}.", code);
    }

    private IQueryable<E.LostItem> Query(AppDbContext db, bool withPhoto)
    {
        var query = db.LostItems
            .AsNoTracking()
            .Include(x => x.Unit)
            .Include(x => x.Category)
            .Include(x => x.Subcategory)
            .Include(x => x.Booking!).ThenInclude(b => b.Guest)
            .AsQueryable();

        return withPhoto ? query.Include(x => x.Photo) : query;
    }

    /// <summary>
    /// La fila para escribir y su tarjeta para validar.
    /// </summary>
    private async Task<(E.LostItem Row, LostPropertyCard Card)> RequireAsync(AppDbContext db, string code, CancellationToken ct)
    {
        var row = await db.LostItems
            .Include(x => x.Unit)
            .Include(x => x.Category)
            .Include(x => x.Subcategory)
            .Include(x => x.Booking!).ThenInclude(b => b.Guest)
            .FirstOrDefaultAsync(x => x.Code == code, ct)
            ?? throw new InvalidOperationException("No se encontró el objeto.");

        return (row, ToCard(row));
    }

    /// <summary>
    /// El siguiente folio de la propiedad.
    /// </summary>
    private async Task<string> NextCodeAsync(AppDbContext db, CancellationToken ct)
    {
        var codes = await db.LostItems.Select(x => x.Code).ToListAsync(ct);
        var max = codes
            .Select(c => int.TryParse(c.AsSpan(3), out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"OP-{max + 1:0000}";
    }

    private async Task SaveOrExplainAsync(AppDbContext db, string what, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            log.LogWarning(ex, "No se pudo {What}.", what);
            throw new InvalidOperationException($"No se pudo {what}. Inténtalo de nuevo.");
        }
    }

    private static LostPropertyCard ToCard(E.LostItem row)
    {
        var guest = row.Booking?.Guest;

        return new LostPropertyCard
        {
            Code = row.Code,
            Description = row.Description,
            Category = CategoryLookup.Tag(row.Category, row.Subcategory),
            HighValue = row.IsHighValue,
            Photo = row.Photo is { } photo ? LostPropertyPhotos.Url(row.Id, photo.PublicId) : null,
            CommonArea = row.Area is not null,

            Location = row.Area ?? row.Unit?.Name ?? "Unidad dada de baja",

            FoundBy = row.FoundBy,
            FoundAt = DateTime.SpecifyKind(row.FoundAtUtc, DateTimeKind.Utc).ToLocalTime(),
            RetentionDays = row.RetentionDays,
            Storage = row.StorageLocation,
            StayCode = row.Booking?.BookingCode,
            GuestName = guest is null ? null : $"{guest.FirstName} {guest.LastName}".Trim(),
            Email = string.IsNullOrWhiteSpace(guest?.Email) ? null : guest.Email,
            Phone = guest?.PhoneNational is { Length: > 0 } ? FormatPhone(guest.PhoneNational, guest.PhoneCountryCode) : null,
            Status = LostPropertyRules.Status(row.NotifiedAtUtc, row.ClaimedAtUtc, row.DisposedAtUtc),
            NotifiedAtUtc = row.NotifiedAtUtc,
            ClaimedAtUtc = row.ClaimedAtUtc,
            DisposedAtUtc = row.DisposedAtUtc,
            NotificationChannel = row.NotifyChannel is { } channel ? LostPropertyRules.Label(channel) : null,
            NotificationMessage = row.NotificationMessage,
            DeliveryMethod = row.DeliveryMethod is { } method ? LostPropertyRules.Label(method) : null,
            Receiver = row.ReceivedBy,
            Identification = row.ReceiverIdentification,
            Notes = row.ClaimNotes,
            DisposalReason = row.DisposalReason
        };
    }

    private static string FormatPhone(string? national, string? country) =>
        string.IsNullOrWhiteSpace(national)
            ? ""
            : InputSanitizer.FormatPhoneInternational(national, PhoneCountries.Find(country));
}

/// <summary>
/// La foto de un objeto perdido: privada en Cloudinary, se ve con un enlace
/// que caduca y que solo da el panel a quien puede ver objetos perdidos.
/// </summary>
public static class LostPropertyPhotos
{
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(10);

    private const string Prefix = "/luggage/lost-property/photo/";

    /// <summary>La dirección del panel. Cambia con cada foto nueva para que el navegador no enseñe la anterior.</summary>
    public static string Url(Guid lostItemId, string? publicId) =>
        $"{Prefix}{lostItemId:N}?v={(publicId is null ? "db" : publicId[(publicId.LastIndexOf('/') + 1)..])}";

    /// <summary>Dónde está la foto: un enlace firmado de Cloudinary, o los bytes si el arranque aún no la subió.</summary>
    public static async Task<(string? Url, string ContentType, byte[]? Content)?> LocateAsync(Guid lostItemId, AppDbContext db, IImageStore images, CancellationToken ct)
    {
        var photo = await db.LostItems.AsNoTracking()
            .Where(i => i.Id == lostItemId && i.Photo != null)
            .Select(i => new { i.Photo!.ContentType, i.Photo.PublicId, i.Photo.Data })
            .FirstOrDefaultAsync(ct);

        if (photo is null)
            return null;

        if (photo.PublicId is { } publicId && images.PrivateUrl(publicId, photo.ContentType, LinkLifetime) is { Length: > 0 } url)
            return (url, photo.ContentType, null);

        return photo.Data is { } data ? (null, photo.ContentType, data) : null;
    }
}
