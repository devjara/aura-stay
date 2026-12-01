namespace AuraStay.Web.Features.Configuration.Offline.Models;

public enum OperationMode { Cloud, Hybrid, Closed }
public enum OutboundKind { Ical, Webhook, Email, Replication }
public enum OutboundState { Waiting, Synced, Error }

/// <summary>Contrato de configuración de continuidad, independiente de la persistencia.</summary>
public sealed record NetworkDraft
{
    public OperationMode Mode { get; set; } = OperationMode.Hybrid;
    public string ServerIp { get; set; } = "192.168.1.10";
    public string LocalDomain { get; set; } = "http://aura.local";
    public int Port { get; set; } = 5000;
    public bool GuestPortal { get; set; } = true;
    public bool GracefulFallback { get; set; } = true;
    public bool ArrivalSheet { get; set; } = true;
    public string PlateBase { get; set; } = "automatic";
    public string DiskPath { get; set; } = @"D:\AuraStayData";
    public bool LocalMedia { get; set; } = true;
    public bool NightlyBackup { get; set; } = true;
    public bool CloudReplica { get; set; } = true;
    public bool DailyPackage { get; set; } = true;
    public string DailyTime { get; set; } = "06:00";
}

public sealed record OutboundEventRow(Guid Id, DateTime CreatedAt, OutboundKind Kind,
    string Description, string Reference, string Destination, string Payload)
{
    public int Attempts { get; set; }
    public OutboundState State { get; set; } = OutboundState.Waiting;
    public string Message { get; set; } = "Pendiente de conexión externa.";
    public DateTime? CompletedAt { get; set; }
}

public sealed record BackupHistoryRow(Guid Id, DateTime CreatedAt, string Destination,
    string Trigger, string Scope, decimal SizeGb);
public sealed record DailyOperationRow(string Reference, string Guest, string Unit,
    string Movement, DateOnly Arrival, DateOnly Departure);
public sealed record OfflineSnapshot(NetworkDraft Configuration, bool InternetAvailable,
    IReadOnlyList<OutboundEventRow> Events, IReadOnlyList<BackupHistoryRow> Backups, decimal UsedGb)
{
    public bool CanSend => InternetAvailable && Configuration.Mode != OperationMode.Closed;
    public int Pending => Events.Count(x => x.State != OutboundState.Synced);
    public bool DiskWarning => UsedGb >= 850;
}

public static class OfflineLabels
{
    public static string Kind(OutboundKind kind) => kind switch
    {
        OutboundKind.Ical => "iCal (OTAs)", OutboundKind.Webhook => "n8n / WhatsApp",
        OutboundKind.Email => "Correo", _ => "Replicación nube"
    };
    public static string Color(OutboundKind kind) => kind switch
    {
        OutboundKind.Ical => "info", OutboundKind.Webhook => "primary",
        OutboundKind.Email => "purple", _ => "dark"
    };
    public static string Icon(OutboundKind kind) => kind switch
    {
        OutboundKind.Ical => "ri-calendar-line", OutboundKind.Webhook => "ri-whatsapp-line",
        OutboundKind.Email => "ri-mail-line", _ => "ri-cloud-line"
    };
    public static string State(OutboundState state) => state switch
    {
        OutboundState.Waiting => "En espera", OutboundState.Synced => "Sincronizado", _ => "Error"
    };
    public static string StateColor(OutboundState state) => state switch
    {
        OutboundState.Waiting => "warning", OutboundState.Synced => "success", _ => "danger"
    };
}
