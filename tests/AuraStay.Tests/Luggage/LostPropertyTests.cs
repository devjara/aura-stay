using AuraStay.Web.Features.Luggage.LostProperty.Models;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using Xunit;

namespace AuraStay.Tests.Luggage;

public sealed class LostPropertyTests
{
    [Fact]
    public async Task Seed_covers_pending_expiring_expired_and_closed_items()
    {
        var items = await new LostPropertyMockService().GetItemsAsync();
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
        var store = new LostPropertyMockService();
        var draft = new LostPropertyCard { Description = "Anillo", FoundBy = "Ana Torres", HighValue = true, RetentionDays = 60 };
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
        var store = new LostPropertyMockService();
        await store.NotifyAsync("OP-0112", "WhatsApp (n8n)", "Hola Camila, encontramos tu cargador.");
        var item = await store.FindAsync(" op-0112 ");
        Assert.NotNull(item);
        Assert.Equal(PropertyStatus.Notified, item.Status);
        Assert.NotNull(item.NotifiedAtUtc);
        Assert.Equal("WhatsApp (n8n)", item.NotificationChannel);
        await store.ClaimAsync(item.Code, "Envío por paquetería", "Camila Toledo", "GUIA123", "Envío autorizado");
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
        var store = new LostPropertyMockService();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.NotifyAsync("OP-0118", "Correo", "Aviso"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ClaimAsync("OP-0112", "Recepción", "Camila", "", ""));
        Assert.Equal(PropertyStatus.Found, (await store.FindAsync("OP-0112"))!.Status);
    }

    [Fact]
    public async Task Disposal_requires_expiration_and_reason()
    {
        var store = new LostPropertyMockService();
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
        var store = new LostPropertyMockService();
        var item = (await store.FindAsync("OP-0112"))!;
        var draft = item with { Description = "Cargador blanco" };
        Assert.Equal("Cargador USB-C Apple", item.Description);
        await store.SaveAsync(draft);
        Assert.Equal("Cargador blanco", (await store.FindAsync(item.Code))!.Description);
        Assert.Equal(8, (await store.GetItemsAsync()).Count);
    }

    [Fact]
    public void Qr_contains_byte_payload_and_quiet_zone()
    {
        var cells = PropertyQr.Cells("OP-0112").ToHashSet();
        Assert.All(cells, x => { Assert.InRange(x.X, 4, 24); Assert.InRange(x.Y, 4, 24); });
        // Los primeros módulos recorren desde abajo a la derecha y se deshacen con la máscara 0.
        var bits = new List<int>();
        for (var y = 20; y >= 9 && bits.Count < 68; y--)
            for (var x = 20; x >= 19; x--)
                bits.Add((cells.Contains((x + 4, y + 4)) ^ ((x + y) % 2 == 0)) ? 1 : 0);
        for (var y = 9; y < 21 && bits.Count < 68; y++)
            for (var x = 18; x >= 17 && bits.Count < 68; x--)
                bits.Add((cells.Contains((x + 4, y + 4)) ^ ((x + y) % 2 == 0)) ? 1 : 0);
        for (var y = 20; y >= 9 && bits.Count < 68; y--)
            for (var x = 16; x >= 15 && bits.Count < 68; x--)
                bits.Add((cells.Contains((x + 4, y + 4)) ^ ((x + y) % 2 == 0)) ? 1 : 0);
        int Read(int start, int count) => bits.Skip(start).Take(count).Aggregate(0, (value, bit) => value * 2 + bit);
        Assert.Equal(4, Read(0, 4));
        Assert.Equal(7, Read(4, 8));
        Assert.Equal("OP-0112", new string(Enumerable.Range(0, 7).Select(i => (char)Read(12 + i * 8, 8)).ToArray()));
        Assert.Throws<ArgumentException>(() => PropertyQr.Cells(new string('A', 18)));
    }
}
