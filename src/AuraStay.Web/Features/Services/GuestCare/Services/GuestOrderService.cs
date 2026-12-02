using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>Costura temporal de pedidos; valida la sesión real y no registra cargos en el folio.</summary>
public sealed class GuestOrderService(GuestPortalService portal, GuestOrderMemoryStore memory,
    MenuMockService menus, BookingMockService bookings, ITenantContext tenant,
    PrincipalAccessor principal, AccessGrantCache grants, GuestCareChatService chat)
{
    private IReadOnlyList<CareCatalogItem>? _catalog;
    public async Task<IReadOnlyList<CareCatalogItem>> GetCatalogAsync()
    {
        if (_catalog is not null) return _catalog;
        // Solo proyecta los catálogos existentes; la lista de estancias vacía evita sembrar pedidos o mensajes.
        var source = new GuestCareMockService(menus, bookings);
        await source.InitializeAsync([]);
        return _catalog = (await source.GetSnapshotAsync()).Catalog;
    }
    public async Task<IReadOnlyList<CareOrderRow>> GetPortalAsync(PortalSession session)
    {
        var current = await portal.ResumeAsync(session.Token) ?? throw new InvalidOperationException("Tu sesión expiró o el PIN fue actualizado por recepción.");
        var stay = await portal.GetStayAsync(current);
        return await memory.GetAsync(current.PropertyId, [stay.Id]);
    }
    public async Task<CareOrderRow> SubmitAsync(PortalSession session, Guid command, CareOrderDraft draft)
    {
        var current = await portal.ResumeAsync(session.Token) ?? throw new InvalidOperationException("Tu sesión expiró o el PIN fue actualizado por recepción.");
        var stay = await portal.GetStayAsync(current);
        return await memory.CreateAsync(current.PropertyId, stay, command, await GetCatalogAsync(), draft);
    }
    public Task<IReadOnlyList<CareOrderRow>> GetStaffAsync(IReadOnlyList<InHouseStay> stays) =>
        memory.GetAsync(tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa."), stays.Select(x => x.Id).ToArray());

    private async Task<InHouseStay> RequireStaffAsync(Guid bookingId)
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Bookings, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil no permite atender pedidos.");
        return (await chat.GetSnapshotAsync()).Conversations.FirstOrDefault(x => x.Stay.Id == bookingId)?.Stay
            ?? throw new InvalidOperationException("La estancia ya no está en casa.");
    }
    public async Task AdvanceAsync(CareOrderRow order, bool confirmed = false)
    {
        var stay = await RequireStaffAsync(order.StayId);
        await memory.AdvanceAsync(tenant.PropertyId!.Value, stay, order.Id, order.State, confirmed);
    }
    public async Task CancelAsync(CareOrderRow order, string reason)
    {
        await RequireStaffAsync(order.StayId);
        await memory.CancelAsync(tenant.PropertyId!.Value, order.Id, reason);
    }
}
