using System.Security.Cryptography;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>
/// El centro de notificaciones contra SQL Server y contra n8n de verdad.
/// </summary>
public sealed class NotificationCenterService(
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    IDataProtectionProvider protection,
    WebhookSender sender,
    IEditGuard guard, ILogger<NotificationCenterService> log,
    StaffAlertMailer mailer,
    SessionUser session)
{
    /// <summary>El destinatario de los avisos de la campana: todo el equipo que ve el panel.</summary>
    public const string PanelRecipient = "panel";

    private readonly IDataProtector _secrets = protection.CreateProtector(SecretPurpose);

    /// <summary>El propósito de Data Protection con el que se cifran los secretos. Cambiarlo los invalida todos.</summary>
    public const string SecretPurpose = "AuraStay.Notifications.WebhookSecret.v1";

    public async Task<IReadOnlyList<AlertCard>> GetAlertsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var reader = await ReaderAsync(db, ct);
        return await CardsAsync(db, InApp(db, null, reader.Id).OrderByDescending(n => n.CreatedAtUtc), reader, ct);
    }

    public Task<IReadOnlyList<EventRuleRow>> GetRulesAsync(CancellationToken ct = default) => GetRulesAsync(PropertyId, ct);

    /// <summary>
    /// Las reglas de una propiedad dicha a mano.
    /// </summary>
    public async Task<IReadOnlyList<EventRuleRow>> GetRulesAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var work = await dbFactory.CreateDbContextAsync(ct);
        var rows = await work.EventRules.AsNoTracking().IgnoreQueryFilters()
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
    public async Task<(IReadOnlyList<AlertCard> Alerts, int Unread)> GetBellAsync(
        int take = 8, IReadOnlyCollection<string>? events = null, CancellationToken ct = default, IReadOnlyCollection<string>? without = null)
    {
        await using var bell = await BellContextAsync(ct);

        var reader = await ReaderAsync(bell, ct);
        var scoped = InApp(bell, events, reader.Id, without);
        var alerts = await CardsAsync(bell, scoped.OrderByDescending(n => n.CreatedAtUtc).Take(take), reader, ct);
        var unread = await Unread(scoped, reader).CountAsync(ct);

        return (alerts, unread);
    }

    public async Task<IReadOnlyList<WebhookEndpointCard>> GetEndpointsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.WebhookEndpoints
            .AsNoTracking()
            .Include(x => x.Subscriptions)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(ct);

        return [.. rows.Select(ToCard)];
    }

    public async Task<IReadOnlyList<WebhookDeliveryRow>> GetDeliveriesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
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
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var since = DateTime.UtcNow.AddHours(-24);

        var reader = await ReaderAsync(db, ct);
        var unread = await Unread(InApp(db, null, reader.Id), reader).CountAsync(ct);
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

    /// <summary>
    /// Marca un aviso leído para la persona de la sesión, o se lo devuelve a sin leer. Los demás lo siguen viendo como estaba.
    /// </summary>
    public async Task SetReadAsync(Guid id, bool read, CancellationToken ct = default)
    {
        await using var bell = await BellContextAsync(ct);

        var row = await bell.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct)
            ?? throw new InvalidOperationException("No se encontró la alerta.");

        var userId = ReaderId;
        var mine = await bell.NotificationReads.FirstOrDefaultAsync(r => r.NotificationId == id && r.UserId == userId, ct);

        if (!read)
        {
            if (mine is not null) bell.NotificationReads.Remove(mine);
        }
        else if (mine is null)
        {
            var now = DateTime.UtcNow;
            row.ReadAtUtc ??= now;
            bell.NotificationReads.Add(new E.NotificationRead { NotificationId = id, UserId = userId, ReadAtUtc = now });
        }

        await SaveReadsAsync(bell, ct);
    }

    /// <summary>
    /// Deja leídos para la persona de la sesión los avisos que ve.
    /// </summary>
    public async Task MarkAllReadAsync(IReadOnlyCollection<string>? events = null, CancellationToken ct = default, IReadOnlyCollection<string>? without = null)
    {
        await using var bell = await BellContextAsync(ct);

        var reader = await ReaderAsync(bell, ct);
        var pending = await Unread(InApp(bell, events, reader.Id, without), reader).ToListAsync(ct);
        var now = DateTime.UtcNow;

        foreach (var row in pending)
        {
            row.ReadAtUtc ??= now;
            bell.NotificationReads.Add(new E.NotificationRead { NotificationId = row.Id, UserId = reader.Id, ReadAtUtc = now });
        }

        await SaveReadsAsync(bell, ct);
    }

    /// <summary>Quién lee, y desde cuándo le cuentan los avisos: lo anterior a su cuenta no le sale sin leer.</summary>
    private sealed record Reader(Guid Id, DateTime Since);

    private Guid ReaderId => session.Id ?? throw new InvalidOperationException("No hay un usuario de sesión válido.");

    private async Task<Reader> ReaderAsync(AppDbContext db, CancellationToken ct)
    {
        var id = session.Id ?? Guid.Empty;
        var since = await db.Users.IgnoreQueryFilters().Where(u => u.Id == id).Select(u => (DateTime?)u.CreatedAtUtc).FirstOrDefaultAsync(ct);
        return new Reader(id, since ?? DateTime.MinValue);
    }

    /// <summary>Los avisos del panel. Acotados, los dirigidos a otra persona no salen. Sin acotar, el pedido de Housekeeping no sale: es el mismo que ya cuenta Atención al huésped. Con <paramref name="without"/>, tampoco salen esos, ni el platillo listo o el pedido asignado de otra persona.</summary>
    private static IQueryable<E.Notification> InApp(AppDbContext db, IReadOnlyCollection<string>? events, Guid readerId, IReadOnlyCollection<string>? without = null)
    {
        var rows = db.Notifications.Where(n => n.Channel == NotifyChannel.InApp);

        if (events is null && without is not null)
            rows = rows.Where(n => !without.Contains(n.EventType) && ((n.EventType != TableAlerts.OrderReady && n.EventType != GuestCareAlerts.AssignedEvent) || n.TargetUserId == null || n.TargetUserId == readerId));

        return events is null ? rows.Where(n => n.EventType != HousekeepingOrders.Event) : rows.Where(n => events.Contains(n.EventType) && (n.TargetUserId == null || n.TargetUserId == readerId));
    }

    private static IQueryable<E.Notification> Unread(IQueryable<E.Notification> rows, Reader reader) =>
        rows.Where(n => n.CreatedAtUtc >= reader.Since && !n.Reads.Any(r => r.UserId == reader.Id));

    private static async Task<IReadOnlyList<AlertCard>> CardsAsync(AppDbContext db, IQueryable<E.Notification> query, Reader reader, CancellationToken ct)
    {
        var rows = await query.AsNoTracking()
            .Select(n => new { Row = n, Read = n.CreatedAtUtc < reader.Since || n.Reads.Any(r => r.UserId == reader.Id) })
            .ToListAsync(ct);

        var orders = await OrderLinksAsync(db, [.. rows.Select(r => r.Row)], ct);
        return [.. rows.Select(r => ToAlert(r.Row, r.Read, orders))];
    }

    /// <summary>Guarda las lecturas. Si otra pestaña de la misma persona ya la guardó, está hecho.</summary>
    private static async Task SaveReadsAsync(AppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Un contexto corto para lo que consulta la campana de la barra superior.
    /// </summary>
    private Task<AppDbContext> BellContextAsync(CancellationToken ct) => dbFactory.CreateDbContextAsync(ct);

    public async Task SetRuleChannelAsync(RuleChannelChange change, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var definition = NotificationCatalog.Find(change.Event)
            ?? throw new InvalidOperationException("No se encontró el evento.");

        var row = await db.EventRules.FirstOrDefaultAsync(r => r.EventType == change.Event, ct);
        if (row is null)
        {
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
    public async Task<int> TestRuleAsync(string key, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        var rule = (await GetRulesAsync(ct)).FirstOrDefault(r => r.Key == key)
            ?? throw new InvalidOperationException("No se encontró el evento.");

        if (!rule.Active)
            throw new InvalidOperationException("Activa al menos un canal para probar este evento.");

        return await PublishAsync(rule, $"Prueba · {rule.Name}", $"Evento de prueba para {rule.Code}.", rule.Code, null, NotificationDisplay.ForProperty(rule.SampleJson, PropertyId), isTest: true, ct);
    }

    /// <summary>
    /// Emite un evento real de un módulo por los canales que tenga encendidos
    /// la propiedad. Con <paramref name="targetUserId"/>, el panel y el correo son solo para esa persona y para quien ve Notificaciones.
    /// </summary>
    public async Task<int> PublishAsync(Guid propertyId, string eventKey, string title, string message,
        string? code, Guid? relatedId, object data, CancellationToken ct = default, Guid? targetUserId = null)
    {
        var rule = (await GetRulesAsync(propertyId, ct)).FirstOrDefault(r => r.Key == eventKey)
            ?? throw new InvalidOperationException($"El evento «{eventKey}» no está en el catálogo.");

        if (!rule.Active) return 0;

        return await PublishAsync(propertyId, rule, title, message, code, relatedId,
            NotificationDisplay.Payload(eventKey, data, propertyId), isTest: false, ct, await mailer.TargetAsync(propertyId, eventKey, targetUserId, ct));
    }

    private Task<int> PublishAsync(EventRuleRow rule, string title, string message, string? code, Guid? relatedId, string payload, bool isTest, CancellationToken ct) =>
        PublishAsync(PropertyId, rule, title, message, code, relatedId, payload, isTest, ct);

    /// <summary>
    /// Emite por los canales encendidos con su propio contexto: lo llaman el chat del huésped, iCal y cualquier módulo, a veces con otra consulta en curso en el mismo circuito.
    /// </summary>
    private async Task<int> PublishAsync(Guid propertyId, EventRuleRow rule, string title, string message, string? code, Guid? relatedId, string payload, bool isTest, CancellationToken ct, StaffRecipient? target = null)
    {
        await using var work = await dbFactory.CreateDbContextAsync(ct);

        if (rule.Panel)
        {
            var alert = NewNotification(propertyId, NotifyChannel.InApp, NotifyStatus.Sent, rule.Key, title, message, code, relatedId, PanelRecipient);
            alert.TargetUserId = target?.Id;
            work.Notifications.Add(alert);
        }

        var recipients = !rule.Email ? []
            : isTest ? await mailer.TesterAsync(propertyId, session.Id, ct)
            : target is not null ? target.Email.Length > 0 ? [target] : []
            : await mailer.RecipientsAsync(propertyId, rule.Key, ct);

        if (rule.Email && recipients.Count == 0)
        {
            work.Notifications.Add(NewNotification(propertyId, NotifyChannel.Email, NotifyStatus.Failed, rule.Key, title, message, code, relatedId,
                $"perfil: {StaffEmailRules.ModuleName(StaffEmailRules.ModuleOf(rule.Key))}",
                isTest ? "Tu cuenta no tiene correo: la prueba no tiene a quién llegar."
                    : target is not null ? $"{target.Name} no tiene correo registrado." : StaffEmailRules.NoRecipientsMessage));
        }

        foreach (var person in recipients)
        {
            work.Notifications.Add(NewNotification(propertyId, NotifyChannel.Email, NotifyStatus.Sent, rule.Key, title, message, code, relatedId,
                person.Email.Length <= 200 ? person.Email : person.Email[..200]));
        }

        await work.SaveChangesAsync(ct);

        await mailer.SendAsync(propertyId, recipients, rule.Key, title, message, code, rule.Destination, relatedId, ct);

        if (!rule.Webhook)
            return 0;

        var targets = await work.WebhookEndpoints.IgnoreQueryFilters()
            .Include(x => x.Subscriptions)
            .Where(x => x.PropertyId == propertyId && x.IsActive && x.Subscriptions.Any(s => s.EventType == rule.Key))
            .ToListAsync(ct);

        foreach (var endpoint in targets)
            await DeliverAsync(work, endpoint, rule.Key, payload, ct);

        log.LogInformation("Evento {Event}{Test} emitido: panel={Panel} correo={Email} webhooks={Hooks}.",
            rule.Key, isTest ? " (prueba)" : "", rule.Panel, rule.Email, targets.Count);

        return targets.Count;
    }

    public async Task SetEndpointActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await RequireEndpointAsync(db, id, ct);
        row.IsActive = active;
        await db.SaveChangesAsync(ct);
    }

    public async Task<WebhookEndpointCard> SaveEndpointAsync(WebhookEndpointCard draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var clean = NotificationRules.NormalizeEndpoint(draft);

        var row = await db.WebhookEndpoints.Include(x => x.Subscriptions).FirstOrDefaultAsync(x => x.Id == clean.Id, ct);
        if (row is null)
        {
            row = new E.WebhookEndpoint { Id = clean.Id == Guid.Empty ? Guid.CreateVersion7() : clean.Id, PropertyId = PropertyId, CreatedAtUtc = DateTime.UtcNow };
            db.WebhookEndpoints.Add(row);
        }
        else if (row.Url != clean.Url)
        {
            row.LastHttpStatus = null;
            row.LastTriggeredAtUtc = null;
        }

        row.Name = clean.Name;
        row.Url = clean.Url;
        row.ProtectedSecret = _secrets.Protect(clean.Secret);
        row.IsActive = clean.Active;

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
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await RequireEndpointAsync(db, id, ct);
        db.WebhookEndpoints.Remove(row);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Webhook eliminado: {Name}. Su historial se conserva.", row.Name);
    }

    /// <summary>
    /// Prueba un endpoint que todavía no se ha guardado.
    /// </summary>
    public async Task<EndpointProbeResult> ProbeDraftAsync(WebhookEndpointCard draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        NotificationRules.ValidateEndpoint(draft);

        var body = NotificationDisplay.Payload("ping", new { message = "Prueba de conexión desde AuraStay" }, PropertyId);
        var response = await sender.SendAsync(draft.Url.Trim(), draft.Secret.Trim(), "ping", Guid.CreateVersion7(), body, ct);

        return response.Error is { } error && response.HttpStatus == 0
            ? throw new InvalidOperationException(error)
            : new EndpointProbeResult(response.HttpStatus, response.LatencyMs);
    }

    public async Task<EndpointProbeResult> TestEndpointAsync(Guid id, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.WebhookEndpoints.Include(x => x.Subscriptions).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("El webhook ya no está disponible. El historial se conserva para consulta.");

        if (!row.IsActive)
            throw new InvalidOperationException("Activa el webhook antes de enviar una prueba.");

        var key = NotificationRules.FirstEvent(ToCard(row));
        var response = await DeliverAsync(db, row, key, NotificationDisplay.ForProperty(NotificationCatalog.Find(key)!.SampleJson, row.PropertyId), ct);

        return new EndpointProbeResult(response.HttpStatus, response.LatencyMs);
    }

    /// <summary>Prueba todos los endpoints activos.</summary>
    public async Task<int> TestConnectionsAsync(CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.WebhookEndpoints.Include(x => x.Subscriptions).Where(x => x.IsActive).ToListAsync(ct);
        var ok = 0;

        foreach (var row in rows.Where(r => r.Subscriptions.Count > 0))
        {
            var key = NotificationRules.FirstEvent(ToCard(row));
            if ((await DeliverAsync(db, row, key, NotificationDisplay.ForProperty(NotificationCatalog.Find(key)!.SampleJson, row.PropertyId), ct)).Successful)
                ok++;
        }

        return ok;
    }

    /// <summary>
    /// Vuelve a enviar una entrega fallida, con el mismo cuerpo.
    /// </summary>
    public async Task RetryAsync(Guid id, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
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

        var response = await WebhookRetrier.SendAgainAsync(db, sender, ReadSecret(endpoint), delivery, endpoint, ct);

        if (!response.Successful)
            throw new InvalidOperationException($"El reintento también falló: {response.Error ?? $"HTTP {response.HttpStatus}"}. Queda en el historial con un intento más.");
    }

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("Selecciona una propiedad antes de configurar notificaciones.");

    private async Task<E.WebhookEndpoint> RequireEndpointAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        await db.WebhookEndpoints.FirstOrDefaultAsync(x => x.Id == id, ct)
        ?? throw new InvalidOperationException("El webhook ya no está disponible. El historial se conserva para consulta.");

    /// <summary>Envía un webhook y lo apunta en <paramref name="context"/>, el mismo que trajo <paramref name="endpoint"/>.</summary>
    private async Task<WebhookResponse> DeliverAsync(AppDbContext context, E.WebhookEndpoint endpoint, string key, string payload, CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        var response = await sender.SendAsync(endpoint.Url, ReadSecret(endpoint), key, id, payload, ct);

        context.WebhookDeliveries.Add(new E.WebhookDelivery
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

        await context.SaveChangesAsync(ct);
        return response;
    }

    private static E.Notification NewNotification(Guid propertyId, NotifyChannel channel, NotifyStatus status, string key,
        string title, string message, string? code, Guid? relatedId, string recipient, string? error = null) => new()
    {
        Id = Guid.CreateVersion7(),
        PropertyId = propertyId,
        Channel = channel,
        Status = status,
        EventType = key,
        Recipient = recipient,
        Title = title,
        MessageBody = message,
        ReferenceCode = code,
        RelatedEntityId = relatedId,
        CreatedAtUtc = DateTime.UtcNow,
        ErrorMessage = error
    };

    /// <summary>
    /// El secreto en claro, o vacío si las claves de Data Protection cambiaron.
    /// </summary>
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
    private static async Task<IReadOnlyDictionary<string, Guid>> OrderLinksAsync(AppDbContext context,
        IReadOnlyList<E.Notification> rows, CancellationToken ct)
    {
        var codes = rows
            .Where(r => (r.EventType == GuestCareAlerts.ServiceEvent || r.EventType == GuestCareAlerts.AssignedEvent) && !string.IsNullOrEmpty(r.ReferenceCode))
            .Select(r => r.ReferenceCode!)
            .Distinct()
            .ToArray();

        if (codes.Length == 0) return new Dictionary<string, Guid>();

        return await context.ServiceOrders.AsNoTracking()
            .Where(o => codes.Contains(o.Code))
            .ToDictionaryAsync(o => o.Code, o => o.Id, ct);
    }

    private static AlertCard ToAlert(E.Notification row, bool read, IReadOnlyDictionary<string, Guid> orders)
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

            Destination = TableAlerts.Events.Contains(row.EventType) ? TableAlerts.Destination(row.EventType, e!.Destination, row.RelatedEntityId)
                : GuestCareAlerts.Destination(row.EventType, e?.Destination ?? "/", row.RelatedEntityId,
                row.ReferenceCode is { } code && orders.TryGetValue(code, out var orderId) ? orderId : null),
            EventKey = row.EventType,

            Priority = isTest ? AlertPriority.Informational : e?.Priority ?? AlertPriority.Operational,

            CreatedAtUtc = Utc(row.CreatedAtUtc),
            IsRead = read
        };
    }

    /// <summary>EF devuelve <c>Unspecified</c>; la tarjeta calcula «hace N min» contra <c>UtcNow</c>.</summary>
    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
