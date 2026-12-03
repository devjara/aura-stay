using System.Security.Cryptography;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>
/// El centro de notificaciones contra SQL Server y contra n8n de verdad.
/// </summary>
/// <remarks>
/// <para>
/// <b>Misma superficie pública que <see cref="NotificationCenterMockService"/></b>.
/// Lo que cambia es que ya nada está simulado salvo lo que se dice:
/// </para>
/// <list type="bullet">
/// <item><b>Panel:</b> filas <c>in_app</c> de <c>notify.Notifications</c>.</item>
/// <item><b>Webhooks:</b> POST firmado de verdad, vía <see cref="WebhookSender"/>,
/// y el resultado real queda en <c>notify.WebhookDeliveries</c>.</item>
/// <item><b>Correo:</b> se encola como fila <c>email</c> en estado
/// <c>pending</c>. <b>No hay emisor de correo todavía</b>: la fila espera a que
/// lo haya, y la pantalla lo dice.</item>
/// </list>
/// <para>
/// Ningún evento de los demás módulos se dispara todavía desde aquí: lo único
/// que emite eventos hoy es el botón «Probar». Conectar cada módulo con
/// <c>PublishAsync</c> es el paso siguiente.
/// </para>
/// </remarks>
public sealed class NotificationCenterService(
    AppDbContext db,
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    IDataProtectionProvider protection,
    WebhookSender sender,
    ILogger<NotificationCenterService> log)
{
    /// <summary>A quién va el correo de un evento. No hay lista de destinatarios todavía.</summary>
    public const string StaffRecipient = "rol: staff";

    private readonly IDataProtector _secrets = protection.CreateProtector(SecretPurpose);

    /// <summary>El propósito de Data Protection con el que se cifran los secretos. Cambiarlo los invalida todos.</summary>
    public const string SecretPurpose = "AuraStay.Notifications.WebhookSecret.v1";

    // ──────────────────────────────── lectura ────────────────────────────────

    public async Task<IReadOnlyList<AlertCard>> GetAlertsAsync(CancellationToken ct = default)
    {
        var rows = await db.Notifications
            .AsNoTracking()
            .Where(n => n.Channel == NotifyChannel.InApp)
            .OrderByDescending(n => n.CreatedAtUtc)
            .ToListAsync(ct);

        var orders = await OrderLinksAsync(db, rows, ct);
        return [.. rows.Select(r => ToAlert(r, orders))];
    }

    public Task<IReadOnlyList<EventRuleRow>> GetRulesAsync(CancellationToken ct = default) => GetRulesAsync(PropertyId, ct);

    /// <summary>
    /// Las reglas de una propiedad dicha a mano.
    /// </summary>
    /// <remarks>
    /// Lo usa quien emite un evento sin sesión de personal: el portal del
    /// huésped no la tiene, así que la propiedad la pone quien llama y la
    /// consulta salta los filtros globales.
    /// </remarks>
    public async Task<IReadOnlyList<EventRuleRow>> GetRulesAsync(Guid propertyId, CancellationToken ct = default)
    {
        var rows = await db.EventRules.AsNoTracking().IgnoreQueryFilters()
            .Where(r => r.PropertyId == propertyId)
            .ToDictionaryAsync(r => r.EventType, ct);

        return
        [
            .. NotificationCatalog.Events.Select(e =>
            {
                rows.TryGetValue(e.Key, out var row);
                return new EventRuleRow
                {
                    Key = e.Key, Name = e.Name, Group = e.Group, Module = e.Module,
                    Destination = e.Destination, Code = e.SampleCode, SampleJson = e.SampleJson,

                    // Sin fila, los canales por defecto del catálogo.
                    Panel = row?.PanelEnabled ?? e.Panel,
                    Email = row?.EmailEnabled ?? e.Email,
                    Webhook = row?.WebhookEnabled ?? e.Webhook
                };
            })
        ];
    }

    /// <summary>
    /// Los últimos avisos del panel y cuántos quedan sin leer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Es lo que pide la campana de la barra superior, que se relee a menudo:
    /// trae solo las filas que caben en el menú y cuenta las demás en la base,
    /// en vez de traerlas todas para contarlas aquí.
    /// </para>
    /// <para>
    /// <paramref name="events"/> acota la campana a unos eventos. Lo usa quien
    /// puede ver Atención al huésped pero no el centro de notificaciones: oye
    /// lo que el huésped pide sin que se le enseñen los avisos de los módulos
    /// que no le toca ver. <c>null</c> es la campana completa.
    /// </para>
    /// <para>
    /// <b>Contexto propio y no el del circuito.</b> La campana vive en el
    /// layout y relee cuando le toca a ella, no cuando la pantalla termina:
    /// con el contexto compartido las dos consultas se cruzaban y EF cortaba
    /// la segunda. Ver <see cref="BellContextAsync"/>.
    /// </para>
    /// </remarks>
    public async Task<(IReadOnlyList<AlertCard> Alerts, int Unread)> GetBellAsync(
        int take = 8, IReadOnlyCollection<string>? events = null, CancellationToken ct = default)
    {
        await using var bell = await BellContextAsync(ct);

        // El filtro se añade en C# y no dentro de la expresión: así la consulta
        // sin acotar no arrastra una comparación con null que traducir.
        var scoped = bell.Notifications.Where(n => n.Channel == NotifyChannel.InApp);
        if (events is not null) scoped = scoped.Where(n => events.Contains(n.EventType));

        var rows = await scoped
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(take)
            .ToListAsync(ct);

        var unread = await scoped.CountAsync(n => n.ReadAtUtc == null, ct);
        var orders = await OrderLinksAsync(bell, rows, ct);

        return ([.. rows.Select(r => ToAlert(r, orders))], unread);
    }

    public async Task<IReadOnlyList<WebhookEndpointCard>> GetEndpointsAsync(CancellationToken ct = default)
    {
        var rows = await db.WebhookEndpoints
            .AsNoTracking()
            .Include(x => x.Subscriptions)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(ct);

        return [.. rows.Select(ToCard)];
    }

    public async Task<IReadOnlyList<WebhookDeliveryRow>> GetDeliveriesAsync(CancellationToken ct = default)
    {
        var rows = await db.WebhookDeliveries
            .AsNoTracking()
            .OrderByDescending(x => x.RetriedAtUtc ?? x.CreatedAtUtc)
            .Take(200)
            .ToListAsync(ct);

        return
        [
            .. rows.Select(x => new WebhookDeliveryRow
            {
                Id = x.Id,
                EndpointId = x.WebhookEndpointId ?? Guid.Empty,
                EndpointName = x.EndpointName,
                Event = x.EventType,
                Payload = x.Payload,
                CreatedAtUtc = Utc(x.CreatedAtUtc),
                HttpStatus = x.HttpStatus,
                LatencyMs = x.LatencyMs,
                Attempts = x.Attempts,
                PreviousHttpStatus = x.PreviousHttpStatus,
                RetriedAtUtc = x.RetriedAtUtc is { } r ? Utc(r) : null
            })
        ];
    }

    public async Task<NotificationKpis> GetKpisAsync(CancellationToken ct = default)
    {
        var since = DateTime.UtcNow.AddHours(-24);

        var unread = await db.Notifications.CountAsync(n => n.Channel == NotifyChannel.InApp && n.ReadAtUtc == null, ct);
        var rules = await GetRulesAsync(ct);
        var endpoints = await db.WebhookEndpoints.Select(x => new { x.IsActive, x.LastHttpStatus }).ToListAsync(ct);
        var recent = await db.WebhookDeliveries
            .Where(x => (x.RetriedAtUtc ?? x.CreatedAtUtc) >= since)
            .Select(x => x.HttpStatus)
            .ToListAsync(ct);

        return new NotificationKpis(
            unread,
            rules.Count(r => r.Active),
            rules.Count,
            endpoints.Count(x => x.IsActive && x.LastHttpStatus is >= 200 and < 300),
            endpoints.Count,
            recent.Count(s => s is >= 200 and < 300),
            recent.Count(s => s is < 200 or >= 300));
    }

    // ──────────────────────────────── alertas ────────────────────────────────

    /// <summary>
    /// Marca un aviso leído, o lo devuelve a sin leer.
    /// </summary>
    /// <remarks>
    /// Con contexto propio, porque también lo llama la campana del layout
    /// mientras la pantalla de debajo está consultando lo suyo.
    /// </remarks>
    public async Task SetReadAsync(Guid id, bool read, CancellationToken ct = default)
    {
        await using var bell = await BellContextAsync(ct);

        var row = await bell.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct)
            ?? throw new InvalidOperationException("No se encontró la alerta.");

        row.ReadAtUtc = read ? DateTime.UtcNow : null;
        await bell.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Deja leídos los avisos del panel.
    /// </summary>
    /// <remarks>
    /// <paramref name="events"/> acota igual que en <see cref="GetBellAsync"/>:
    /// quien solo ve los avisos del chat no puede marcar leído lo que no ve.
    /// </remarks>
    public async Task MarkAllReadAsync(IReadOnlyCollection<string>? events = null, CancellationToken ct = default)
    {
        await using var bell = await BellContextAsync(ct);

        // ExecuteUpdate y no cargar las filas: puede haber cientos, y aquí no
        // hay interceptor ni regla que necesite verlas una a una.
        var scoped = bell.Notifications.Where(n => n.Channel == NotifyChannel.InApp && n.ReadAtUtc == null);
        if (events is not null) scoped = scoped.Where(n => events.Contains(n.EventType));

        await scoped.ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAtUtc, DateTime.UtcNow), ct);
    }

    /// <summary>
    /// Un contexto corto para lo que consulta la campana de la barra superior.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>AppDbContext</c> es <i>scoped</i>, y en Blazor Server eso es uno por
    /// circuito: el mismo para la pantalla y para la campana del layout. Como
    /// la campana relee sola —al abrir, cada 60 s y cuando el huésped
    /// escribe—, caía en medio de una consulta de la pantalla y EF cortaba con
    /// <i>«A second operation was started on this context instance»</i>. La
    /// campana capturaba el error y se quedaba con el contador viejo.
    /// </para>
    /// <para>
    /// La fábrica es <i>scoped</i>, así que lo que crea sigue viendo el
    /// <c>ITenantContext</c> del circuito y los filtros por propiedad siguen
    /// en pie. <b>Un ámbito nuevo no serviría:</b> sin el
    /// <c>PrincipalAccessor</c> del circuito la propiedad sale <c>null</c> y
    /// los filtros devuelven cero filas sin un solo error.
    /// </para>
    /// </remarks>
    private Task<AppDbContext> BellContextAsync(CancellationToken ct) => dbFactory.CreateDbContextAsync(ct);

    // ──────────────────────────────── reglas ────────────────────────────────

    public async Task SetRuleChannelAsync(RuleChannelChange change, CancellationToken ct = default)
    {
        var definition = NotificationCatalog.Find(change.Event)
            ?? throw new InvalidOperationException("No se encontró el evento.");

        var row = await db.EventRules.FirstOrDefaultAsync(r => r.EventType == change.Event, ct);
        if (row is null)
        {
            // La primera vez que se toca, la fila nace con los valores por
            // defecto y luego se aplica el cambio: así no se apagan de golpe
            // los otros dos canales.
            row = new E.EventRule
            {
                Id = Guid.CreateVersion7(),
                PropertyId = PropertyId,
                EventType = definition.Key,
                PanelEnabled = definition.Panel,
                EmailEnabled = definition.Email,
                WebhookEnabled = definition.Webhook
            };
            db.EventRules.Add(row);
        }

        switch (change.Channel)
        {
            case NotificationChannel.Panel: row.PanelEnabled = change.Enabled; break;
            case NotificationChannel.Email: row.EmailEnabled = change.Enabled; break;
            case NotificationChannel.Webhook: row.WebhookEnabled = change.Enabled; break;
        }

        await db.SaveChangesAsync(ct);
        log.LogInformation("Regla de notificación {Event}: {Channel} = {Enabled}.", change.Event, change.Channel, change.Enabled);
    }

    /// <summary>
    /// Dispara un evento de prueba por sus canales encendidos.
    /// </summary>
    /// <returns>A cuántos webhooks se envió.</returns>
    public async Task<int> TestRuleAsync(string key, CancellationToken ct = default)
    {
        var rule = (await GetRulesAsync(ct)).FirstOrDefault(r => r.Key == key)
            ?? throw new InvalidOperationException("No se encontró el evento.");

        if (!rule.Active)
            throw new InvalidOperationException("Activa al menos un canal para probar este evento.");

        return await PublishAsync(rule, $"Prueba · {rule.Name}", $"Evento de prueba para {rule.Code}.", rule.Code, null, rule.SampleJson, isTest: true, ct);
    }

    /// <summary>
    /// Emite un evento real de un módulo por los canales que tenga encendidos
    /// la propiedad.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Es la puerta por la que entran los demás módulos. La propiedad se dice
    /// a mano porque quien emite puede no tener sesión de personal: el primero
    /// en usarla es el chat del huésped, que nace en un circuito anónimo.
    /// </para>
    /// <para>
    /// <b>Un evento apagado no es un error.</b> Si la propiedad no quiere ese
    /// aviso, no se escribe nada y devuelve cero.
    /// </para>
    /// </remarks>
    /// <returns>A cuántos webhooks se envió.</returns>
    public async Task<int> PublishAsync(Guid propertyId, string eventKey, string title, string message,
        string? code, Guid? relatedId, object data, CancellationToken ct = default)
    {
        var rule = (await GetRulesAsync(propertyId, ct)).FirstOrDefault(r => r.Key == eventKey)
            ?? throw new InvalidOperationException($"El evento «{eventKey}» no está en el catálogo.");

        if (!rule.Active) return 0;

        return await PublishAsync(propertyId, rule, title, message, code, relatedId,
            NotificationDisplay.Payload(eventKey, data), isTest: false, ct);
    }

    private Task<int> PublishAsync(EventRuleRow rule, string title, string message, string? code, Guid? relatedId, string payload, bool isTest, CancellationToken ct) =>
        PublishAsync(PropertyId, rule, title, message, code, relatedId, payload, isTest, ct);

    private async Task<int> PublishAsync(Guid propertyId, EventRuleRow rule, string title, string message, string? code, Guid? relatedId, string payload, bool isTest, CancellationToken ct)
    {
        if (rule.Panel)
            db.Notifications.Add(NewNotification(propertyId, NotifyChannel.InApp, NotifyStatus.Sent, rule.Key, title, message, code, relatedId));

        if (rule.Email)
            db.Notifications.Add(NewNotification(propertyId, NotifyChannel.Email, NotifyStatus.Pending, rule.Key, title, message, code, relatedId));

        await db.SaveChangesAsync(ct);

        if (!rule.Webhook)
            return 0;

        var targets = await db.WebhookEndpoints.IgnoreQueryFilters()
            .Include(x => x.Subscriptions)
            .Where(x => x.PropertyId == propertyId && x.IsActive && x.Subscriptions.Any(s => s.EventType == rule.Key))
            .ToListAsync(ct);

        foreach (var endpoint in targets)
            await DeliverAsync(endpoint, rule.Key, payload, ct);

        log.LogInformation("Evento {Event}{Test} emitido: panel={Panel} correo={Email} webhooks={Hooks}.",
            rule.Key, isTest ? " (prueba)" : "", rule.Panel, rule.Email, targets.Count);

        return targets.Count;
    }

    // ──────────────────────────────── endpoints ────────────────────────────────

    public async Task SetEndpointActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        var row = await RequireEndpointAsync(id, ct);
        row.IsActive = active;
        await db.SaveChangesAsync(ct);
    }

    public async Task<WebhookEndpointCard> SaveEndpointAsync(WebhookEndpointCard draft, CancellationToken ct = default)
    {
        var clean = NotificationRules.NormalizeEndpoint(draft);

        var row = await db.WebhookEndpoints.Include(x => x.Subscriptions).FirstOrDefaultAsync(x => x.Id == clean.Id, ct);
        if (row is null)
        {
            row = new E.WebhookEndpoint { Id = clean.Id == Guid.Empty ? Guid.CreateVersion7() : clean.Id, PropertyId = PropertyId, CreatedAtUtc = DateTime.UtcNow };
            db.WebhookEndpoints.Add(row);
        }
        else if (row.Url != clean.Url)
        {
            // Otro destino: lo que respondió el anterior ya no dice nada.
            row.LastHttpStatus = null;
            row.LastTriggeredAtUtc = null;
        }

        row.Name = clean.Name;
        row.Url = clean.Url;
        row.ProtectedSecret = _secrets.Protect(clean.Secret);

        // Diferencia y no «vaciar y volver a llenar»: la clave es (endpoint,
        // evento), y borrar y añadir la misma clave en un solo guardado choca
        // con la identidad que EF ya tiene rastreada.
        foreach (var gone in row.Subscriptions.Where(s => !clean.Events.Contains(s.EventType)).ToList())
            row.Subscriptions.Remove(gone);
        foreach (var key in clean.Events.Where(k => row.Subscriptions.All(s => s.EventType != k)))
            row.Subscriptions.Add(new E.WebhookSubscription { WebhookEndpointId = row.Id, EventType = key });

        await db.SaveChangesAsync(ct);
        log.LogInformation("Webhook guardado: {Name} · {Count} eventos.", row.Name, clean.Events.Count);

        return ToCard(row);
    }

    public async Task DeleteEndpointAsync(Guid id, CancellationToken ct = default)
    {
        var row = await RequireEndpointAsync(id, ct);
        db.WebhookEndpoints.Remove(row);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Webhook eliminado: {Name}. Su historial se conserva.", row.Name);
    }

    /// <summary>
    /// Prueba un endpoint que todavía no se ha guardado.
    /// </summary>
    /// <remarks>
    /// Envía un <c>ping</c> firmado con el secreto del formulario y <b>no lo
    /// registra</b>: el endpoint aún no existe, y su historial no puede
    /// empezar antes que él.
    /// </remarks>
    public async Task<EndpointProbeResult> ProbeDraftAsync(WebhookEndpointCard draft, CancellationToken ct = default)
    {
        NotificationRules.ValidateEndpoint(draft);

        var body = NotificationDisplay.Payload("ping", new { message = "Prueba de conexión desde AuraStay" });
        var response = await sender.SendAsync(draft.Url.Trim(), draft.Secret.Trim(), "ping", Guid.CreateVersion7(), body, ct);

        return response.Error is { } error && response.HttpStatus == 0
            ? throw new InvalidOperationException(error)
            : new EndpointProbeResult(response.HttpStatus, response.LatencyMs);
    }

    public async Task<EndpointProbeResult> TestEndpointAsync(Guid id, CancellationToken ct = default)
    {
        var row = await db.WebhookEndpoints.Include(x => x.Subscriptions).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("El webhook ya no está disponible. El historial se conserva para consulta.");

        if (!row.IsActive)
            throw new InvalidOperationException("Activa el webhook antes de enviar una prueba.");

        var key = NotificationRules.FirstEvent(ToCard(row));
        var response = await DeliverAsync(row, key, NotificationCatalog.Find(key)!.SampleJson, ct);

        return new EndpointProbeResult(response.HttpStatus, response.LatencyMs);
    }

    /// <summary>Prueba todos los endpoints activos.</summary>
    /// <returns>Cuántos respondieron bien.</returns>
    public async Task<int> TestConnectionsAsync(CancellationToken ct = default)
    {
        var rows = await db.WebhookEndpoints.Include(x => x.Subscriptions).Where(x => x.IsActive).ToListAsync(ct);
        var ok = 0;

        foreach (var row in rows.Where(r => r.Subscriptions.Count > 0))
        {
            var key = NotificationRules.FirstEvent(ToCard(row));
            if ((await DeliverAsync(row, key, NotificationCatalog.Find(key)!.SampleJson, ct)).Successful)
                ok++;
        }

        return ok;
    }

    /// <summary>
    /// Vuelve a enviar una entrega fallida, con el mismo cuerpo.
    /// </summary>
    /// <remarks>
    /// Se reescribe la misma fila y no se crea otra: el historial enseña un
    /// envío con varios intentos, que es lo que pasó. Si vuelve a fallar,
    /// queda fallida con un intento más.
    /// </remarks>
    public async Task RetryAsync(Guid id, CancellationToken ct = default)
    {
        var delivery = await db.WebhookDeliveries.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("No se encontró el envío.");

        if (delivery.HttpStatus is >= 200 and < 300)
            throw new InvalidOperationException("Este envío ya fue entregado.");

        var endpoint = delivery.WebhookEndpointId is { } endpointId
            ? await db.WebhookEndpoints.FirstOrDefaultAsync(x => x.Id == endpointId, ct)
            : null;

        if (endpoint is null)
            throw new InvalidOperationException("El webhook ya no está disponible. El historial se conserva para consulta.");
        if (!endpoint.IsActive)
            throw new InvalidOperationException("Activa el webhook antes de reintentar.");

        var response = await sender.SendAsync(endpoint.Url, ReadSecret(endpoint), delivery.EventType, delivery.Id, delivery.Payload, ct);

        delivery.PreviousHttpStatus = delivery.HttpStatus;
        delivery.HttpStatus = response.HttpStatus;
        delivery.LatencyMs = response.LatencyMs;
        delivery.ErrorMessage = response.Error;
        delivery.Attempts++;
        delivery.RetriedAtUtc = DateTime.UtcNow;

        endpoint.LastHttpStatus = response.HttpStatus;
        endpoint.LastTriggeredAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        if (!response.Successful)
            throw new InvalidOperationException($"El reintento también falló: {response.Error ?? $"HTTP {response.HttpStatus}"}. Queda en el historial con un intento más.");
    }

    // ──────────────────────────────── internos ───────────────────────────────

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("Selecciona una propiedad antes de configurar notificaciones.");

    private async Task<E.WebhookEndpoint> RequireEndpointAsync(Guid id, CancellationToken ct) =>
        await db.WebhookEndpoints.FirstOrDefaultAsync(x => x.Id == id, ct)
        ?? throw new InvalidOperationException("El webhook ya no está disponible. El historial se conserva para consulta.");

    private async Task<WebhookResponse> DeliverAsync(E.WebhookEndpoint endpoint, string key, string payload, CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        var response = await sender.SendAsync(endpoint.Url, ReadSecret(endpoint), key, id, payload, ct);

        db.WebhookDeliveries.Add(new E.WebhookDelivery
        {
            Id = id,
            PropertyId = endpoint.PropertyId,
            WebhookEndpointId = endpoint.Id,
            EndpointName = endpoint.Name,
            EventType = key,
            Payload = payload,
            HttpStatus = response.HttpStatus,
            LatencyMs = response.LatencyMs,
            ErrorMessage = response.Error,
            CreatedAtUtc = DateTime.UtcNow
        });

        endpoint.LastHttpStatus = response.HttpStatus;
        endpoint.LastTriggeredAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return response;
    }

    private static E.Notification NewNotification(Guid propertyId, NotifyChannel channel, NotifyStatus status, string key, string title, string message, string? code, Guid? relatedId) => new()
    {
        Id = Guid.CreateVersion7(),
        PropertyId = propertyId,
        Channel = channel,
        Status = status,
        EventType = key,
        Recipient = StaffRecipient,
        Title = title,
        MessageBody = message,
        ReferenceCode = code,
        RelatedEntityId = relatedId,
        CreatedAtUtc = DateTime.UtcNow,
        ErrorMessage = channel == NotifyChannel.Email ? "Sin emisor de correo configurado todavía." : null
    };

    /// <summary>
    /// El secreto en claro, o vacío si las claves de Data Protection cambiaron.
    /// </summary>
    /// <remarks>
    /// Vacío y no una excepción: la pantalla tiene que poder abrir el
    /// endpoint para generarle uno nuevo. Un envío con secreto vacío lleva una
    /// firma que n8n rechazará, que es lo correcto.
    /// </remarks>
    private string ReadSecret(E.WebhookEndpoint endpoint)
    {
        try
        {
            return _secrets.Unprotect(endpoint.ProtectedSecret);
        }
        catch (CryptographicException ex)
        {
            log.LogWarning(ex, "No se pudo descifrar el secreto del webhook {Name}; hay que generar otro.", endpoint.Name);
            return "";
        }
    }

    private WebhookEndpointCard ToCard(E.WebhookEndpoint row) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Url = row.Url,
        Secret = ReadSecret(row),
        Events = [.. row.Subscriptions.Select(s => s.EventType)],
        Active = row.IsActive,
        LastHttpStatus = row.LastHttpStatus,
        LastTriggeredAtUtc = row.LastTriggeredAtUtc is { } t ? Utc(t) : null
    };

    /// <summary>
    /// El pedido de cada aviso de servicio, buscado por su folio.
    /// </summary>
    /// <remarks>
    /// El aviso guarda el folio <c>SRV-…</c> en <c>ReferenceCode</c> desde que
    /// nació, y el folio es único por propiedad: no hace falta otra columna.
    /// Una consulta para toda la lista, no una por aviso. Un pedido que ya no
    /// exista se queda sin enlace y el aviso abre la pestaña, como antes.
    /// </remarks>
    private static async Task<IReadOnlyDictionary<string, Guid>> OrderLinksAsync(AppDbContext context,
        IReadOnlyList<E.Notification> rows, CancellationToken ct)
    {
        var codes = rows
            .Where(r => r.EventType == GuestCareAlerts.ServiceEvent && !string.IsNullOrEmpty(r.ReferenceCode))
            .Select(r => r.ReferenceCode!)
            .Distinct()
            .ToArray();

        if (codes.Length == 0) return new Dictionary<string, Guid>();

        return await context.ServiceOrders.AsNoTracking()
            .Where(o => codes.Contains(o.Code))
            .ToDictionaryAsync(o => o.Code, o => o.Id, ct);
    }

    private static AlertCard ToAlert(E.Notification row, IReadOnlyDictionary<string, Guid> orders)
    {
        var e = NotificationCatalog.Find(row.EventType);
        var isTest = row.Title.StartsWith("Prueba · ", StringComparison.Ordinal);

        return new AlertCard
        {
            Id = row.Id,
            Title = row.Title,
            Message = row.MessageBody,
            Module = e?.Module ?? "Sistema",
            Code = row.ReferenceCode ?? "",
            RelatedId = row.RelatedEntityId,

            // El aviso del chat abre el hilo de esa estancia; los demás, por
            // ahora, su pantalla. Ver `GuestCareAlerts.Destination`.
            Destination = GuestCareAlerts.Destination(row.EventType, e?.Destination ?? "/", row.RelatedEntityId,
                row.ReferenceCode is { } code && orders.TryGetValue(code, out var orderId) ? orderId : null),
            EventKey = row.EventType,

            // Una prueba nunca pide acción, aunque el evento real sí la pida.
            Priority = isTest ? AlertPriority.Informational : e?.Priority ?? AlertPriority.Operational,

            CreatedAtUtc = Utc(row.CreatedAtUtc),
            IsRead = row.ReadAtUtc.HasValue
        };
    }

    /// <summary>EF devuelve <c>Unspecified</c>; la tarjeta calcula «hace N min» contra <c>UtcNow</c>.</summary>
    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
