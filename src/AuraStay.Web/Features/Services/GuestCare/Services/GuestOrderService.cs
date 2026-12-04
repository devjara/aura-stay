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
/// <remarks>
/// <para>
/// Resuelve <b>quién</b> pide y <b>qué propiedad</b> es —de la sesión del
/// personal o del token del portal— y deja el resto a
/// <see cref="GuestOrderStore"/>. Ni el panel ni el portal mandan la propiedad:
/// se lee aquí.
/// </para>
/// <para>
/// <b>El catálogo es la carta del restaurante más el catálogo propio de
/// servicios</b> (<see cref="GuestCareCatalog"/>), los dos de la base desde el
/// 4 de diciembre de 2026. Cambiarlo no toca los pedidos ya guardados: sus
/// líneas guardan copia del nombre y del precio.
/// </para>
/// </remarks>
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
    /// <param name="propertyId">
    /// La del portal, que no tiene sesión del personal. Sin ella, la de la
    /// sesión.
    /// </param>
    public async Task<IReadOnlyList<CareCatalogItem>> GetCatalogAsync(Guid? propertyId = null)
    {
        var property = propertyId ?? PropertyId;
        if (_catalog is not null && _catalogProperty == property) return _catalog;

        var menu = new PropertyMenuCatalog(dbFactory, property);
        var services = await Catalog.Services.ServiceCatalogService.ActiveForAsync(dbFactory, property);
        _catalogProperty = property;
        return _catalog = await GuestCareCatalog.BuildAsync(menu, services);
    }

    // ───────────────────────────── portal del huésped ─────────────────────────────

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
            order => alerts.ServiceRequestedAsync(current.PropertyId, stay.Id, order.Code));
    }

    // ───────────────────────────── panel del personal ─────────────────────────────

    public Task<IReadOnlyList<CareOrderRow>> GetStaffAsync(IReadOnlyList<InHouseStay> stays) =>
        store.GetAsync(PropertyId, [.. stays.Select(x => x.Id)]);

    /// <summary>
    /// Levanta un pedido por teléfono o en persona.
    /// </summary>
    /// <remarks>
    /// Va al mismo sitio que el del portal. Antes el panel guardaba los suyos
    /// en un mock aparte, así que la pantalla tenía dos listas que no sabían
    /// la una de la otra y cada botón preguntaba primero de dónde venía el
    /// pedido.
    /// </remarks>
    public async Task<CareOrderRow> CreateStaffAsync(Guid command, CareOrderDraft draft)
    {
        var stay = await RequireStaffAsync(draft.StayId);

        return await store.CreateAsync(PropertyId, stay, command, await GetCatalogAsync(), draft,
            ServiceOrderChannel.Phone, session.Id);
    }

    /// <summary>
    /// Mueve un pedido: a proceso, o entregado.
    /// </summary>
    /// <param name="collection">
    /// Cómo se recibió el dinero, si se cobró al entregar. Sin esto el importe
    /// queda cargado al folio y se liquida en recepción.
    /// </param>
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
    /// <remarks>
    /// Pide <c>Pagos y cortes · crítico</c>, no el permiso de atender pedidos:
    /// es devolver dinero. No exige que la estancia siga en casa —una queja
    /// puede llegar después del check-out—.
    /// </remarks>
    public async Task<CareOrderRow> ReverseAsync(CareOrderRow order, string reason)
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Payments, AccessLevel.Critical))
            throw new InvalidOperationException("Anular una entrega cobrada pide autorización crítica de Pagos.");

        var staff = session.Id ?? throw new InvalidOperationException("No hay un usuario de sesión válido.");
        return await store.ReverseAsync(PropertyId, order.Id, reason, staff);
    }

    // ──────────────────────────────── interno ────────────────────────────────

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");

    private async Task<PortalSession> Resume(PortalSession session) =>
        await portal.ResumeAsync(session.Token)
        ?? throw new InvalidOperationException("Tu sesión expiró o el PIN fue actualizado por recepción.");

    /// <summary>
    /// La estancia de un pedido que el personal va a mover, con permiso comprobado.
    /// </summary>
    /// <remarks>
    /// Acepta también las que ya salieron: un desayuno pedido a las 11:50 con
    /// salida a las 12:00 hay que poder entregarlo o cancelarlo, aunque su
    /// conversación ya no esté en la bandeja.
    /// </remarks>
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
