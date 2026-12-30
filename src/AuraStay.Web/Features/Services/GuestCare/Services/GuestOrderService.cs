using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// Los pedidos de servicio, desde el panel y desde el portal del huésped.
/// </summary>
public sealed class GuestOrderService(GuestPortalService portal, GuestOrderStore store,
    IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant,
    SessionUser session, PrincipalAccessor principal, AccessGrantCache grants, GuestCareChatService chat,
    GuestCareAlertService alerts)
{
    private IReadOnlyList<CareCatalogItem>? _catalog;
    private Guid _catalogProperty;

    /// <summary>
    /// Lo que se puede pedir en la propiedad: carta y extras de la base.
    /// </summary>
    public async Task<IReadOnlyList<CareCatalogItem>> GetCatalogAsync(Guid? propertyId = null)
    {
        var property = propertyId ?? PropertyId;
        if (_catalog is not null && _catalogProperty == property) return _catalog;

        var menu = new PropertyMenuCatalog(dbFactory, property);
        var services = await Catalog.Services.ServiceCatalogService.ActiveForAsync(dbFactory, property);
        _catalogProperty = property;
        return _catalog = await GuestCareCatalog.BuildAsync(menu, services);
    }

    public async Task<IReadOnlyList<CareOrderRow>> GetPortalAsync(PortalSession session)
    {
        var current = await Resume(session);
        var stay = await portal.GetStayAsync(current);
        return await store.GetAsync(current.PropertyId, [stay.Id]);
    }

    public async Task<CareOrderRow> SubmitAsync(PortalSession session, Guid command, CareOrderDraft draft)
    {
        var current = await Resume(session);
        var stay = await portal.GetStayAsync(current);

        return await store.CreateAsync(current.PropertyId, stay, command, await GetCatalogAsync(current.PropertyId), draft,
            ServiceOrderChannel.Portal, staffUserId: null,
            async order =>
            {
                await alerts.ServiceRequestedAsync(current.PropertyId, stay.Id, order.Code);
                await alerts.HousekeepingRequestedAsync(current.PropertyId, stay.Unit, order);
            });
    }

    public Task<IReadOnlyList<CareOrderRow>> GetStaffAsync(IReadOnlyList<InHouseStay> stays) =>
        store.GetAsync(PropertyId, [.. stays.Select(x => x.Id)]);

    /// <summary>
    /// Levanta un pedido por teléfono o en persona.
    /// </summary>
    public async Task<CareOrderRow> CreateStaffAsync(Guid command, CareOrderDraft draft)
    {
        var stay = await RequireStaffAsync(draft.StayId);

        return await store.CreateAsync(PropertyId, stay, command, await GetCatalogAsync(), draft,
            ServiceOrderChannel.Phone, session.Id,
            async order =>
            {
                await alerts.HousekeepingRequestedAsync(PropertyId, stay.Unit, order);
                await alerts.AssignedAsync(PropertyId, stay.Unit, order, session.Id);
            });
    }

    /// <summary>El equipo que puede hacerse cargo de un pedido.</summary>
    public Task<IReadOnlyList<CareStaff>> StaffAsync() => store.StaffAsync(PropertyId);

    /// <summary>
    /// Pone o quita al responsable de un área y se lo avisa.
    /// </summary>
    public async Task<CareOrderRow> AssignAsync(CareOrderRow order, string area, Guid? userId)
    {
        var stay = await RequireStaffAsync(order.StayId);
        var (saved, changed) = await store.AssignAsync(PropertyId, order.Id, area, userId);

        if (changed && userId is not null)
            await alerts.AssignedAsync(PropertyId, stay.Unit, saved with { Lines = [.. saved.Lines.Where(l => l.Area == area)] }, session.Id);

        return saved;
    }

    /// <summary>
    /// Mueve un pedido: a proceso, o entregado.
    /// </summary>
    public async Task<CareDelivery> AdvanceAsync(CareOrderRow order, bool confirmed = false,
        CareCollection? collection = null)
    {
        var stay = await RequireStaffAsync(order.StayId);
        return await store.AdvanceAsync(PropertyId, stay, order.Id, order.State, confirmed, session.Id, collection);
    }

    public async Task CancelAsync(CareOrderRow order, string reason)
    {
        await RequireStaffAsync(order.StayId);
        await store.CancelAsync(PropertyId, order.Id, reason, session.Id);
    }

    /// <summary>
    /// Anula una entrega ya cargada: retira el cargo y, si se cobró, lo reembolsa.
    /// </summary>
    public async Task<CareOrderRow> ReverseAsync(CareOrderRow order, string reason)
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Payments, AccessLevel.Critical))
            throw new InvalidOperationException("Anular una entrega cobrada pide autorización crítica de Pagos.");

        var staff = session.Id ?? throw new InvalidOperationException("No hay un usuario de sesión válido.");
        return await store.ReverseAsync(PropertyId, order.Id, reason, staff);
    }

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");

    private async Task<PortalSession> Resume(PortalSession session) =>
        await portal.ResumeAsync(session.Token)
        ?? throw new InvalidOperationException("Tu sesión expiró o el PIN fue actualizado por recepción.");

    /// <summary>
    /// La estancia de un pedido que el personal va a mover, con permiso comprobado.
    /// </summary>
    private async Task<InHouseStay> RequireStaffAsync(Guid bookingId)
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Bookings, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil no permite atender pedidos.");

        var snapshot = await chat.GetSnapshotAsync();

        return snapshot.Conversations.FirstOrDefault(x => x.Stay.Id == bookingId)?.Stay
            ?? snapshot.Departed.FirstOrDefault(x => x.Id == bookingId)
            ?? throw new InvalidOperationException("La estancia ya no está en casa.");
    }
}
