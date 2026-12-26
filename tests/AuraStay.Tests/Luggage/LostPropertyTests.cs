using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Luggage.LostProperty.Models;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Luggage;

/// <summary>El servicio de Objetos perdidos contra SQL Server. Cada prueba deshace lo que escribe.</summary>
[Collection(SqlCollection.Name)]
public sealed class LostPropertyTests(SqlTestDatabase database)
{
    private LostPropertyService Service() =>
        new(new SqlContextFactory(database), new Tenant(), new FakeImageStore(), new RecordedStaffAlerts(), TestGuard.Allow, NullLogger<LostPropertyService>.Instance);

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }

    [Fact]
    public async Task Seed_covers_pending_expiring_expired_and_closed_items()
    {
        var items = await Service().GetItemsAsync();
        Assert.Equal(8, items.Count);
        Assert.Contains(items, x => x.Pending && x.Deadline > DateTime.Now && x.Deadline < DateTime.Now.AddDays(7));
        Assert.Contains(items, x => x.Pending && x.Deadline < DateTime.Now);
        Assert.Contains(items, x => x.Status == PropertyStatus.Claimed && x.ClaimedAtUtc.HasValue);
        Assert.Contains(items, x => x.Status == PropertyStatus.Disposed);
        Assert.Contains(items, x => x.CommonArea && x.GuestName is null);
    }

    [Fact]
    public async Task Create_generates_unique_codes_and_keeps_high_value_items_in_safe()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var draft = new LostPropertyCard { Description = "Anillo", Category = LostTags.Jewelry, CommonArea = true, Location = PropertyOptions.Areas[0], FoundBy = "Ana Torres", HighValue = true, RetentionDays = 60 };
        var first = await store.SaveAsync(draft);
        var second = await store.SaveAsync(draft);
        Assert.Equal("OP-0120", first.Code);
        Assert.Equal("OP-0121", second.Code);
        Assert.Equal("Caja Fuerte", first.Storage);
        Assert.Equal(first.FoundAt.AddDays(60), first.Deadline);
        Assert.Equal(10, (await store.GetItemsAsync()).Count);
    }

    [Fact]
    public async Task Notify_and_claim_record_contact_and_delivery_audit()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        await store.NotifyAsync("OP-0112", "WhatsApp", "Hola Camila, encontramos tu cargador.");
        var item = await store.FindAsync(" op-0112 ");
        Assert.NotNull(item);
        Assert.Equal(PropertyStatus.Notified, item.Status);
        Assert.NotNull(item.NotifiedAtUtc);
        Assert.Equal("WhatsApp", item.NotificationChannel);
        await store.ClaimAsync(item.Code, "Envío por paquetería", "Camila Toledo", "GUIA123", "Envío autorizado");
        item = (await store.FindAsync(item.Code))!;
        Assert.Equal(PropertyStatus.Claimed, item.Status);
        Assert.NotNull(item.ClaimedAtUtc);
        Assert.False(item.Pending);
        Assert.Equal("GUIA123", item.Identification);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.NotifyAsync(item.Code, "Correo", "Aviso"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ClaimAsync(item.Code, "Recepción", "Otra persona", "ID", ""));
    }

    [Fact]
    public async Task Unidentified_item_cannot_be_notified_and_claim_requires_identification()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.NotifyAsync("OP-0118", "Correo", "Aviso"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ClaimAsync("OP-0112", "Recepción", "Camila", "", ""));
        Assert.Equal(PropertyStatus.Found, (await store.FindAsync("OP-0112"))!.Status);
    }

    [Fact]
    public async Task Disposal_requires_expiration_and_reason()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DisposeAsync("OP-0112", "Donación"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DisposeAsync("OP-0118", ""));
        await store.DisposeAsync("OP-0118", "Donación autorizada después del plazo");
        var item = await store.FindAsync("OP-0118");
        Assert.Equal(PropertyStatus.Disposed, item!.Status);
        Assert.NotNull(item.DisposedAtUtc);
        Assert.False(item.Pending);
    }

    [Fact]
    public async Task Editing_a_draft_does_not_mutate_saved_data_until_save()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = (await store.FindAsync("OP-0112"))!;
        var draft = item with { Description = "Cargador blanco" };
        Assert.Equal("Cargador USB-C Apple", item.Description);
        await store.SaveAsync(draft);
        Assert.Equal("Cargador blanco", (await store.FindAsync(item.Code))!.Description);
        Assert.Equal(8, (await store.GetItemsAsync()).Count);
    }
}
