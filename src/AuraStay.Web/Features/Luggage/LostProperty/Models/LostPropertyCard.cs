namespace AuraStay.Web.Features.Luggage.LostProperty.Models;

public enum PropertyStatus { Found, Notified, Claimed, Disposed }

public sealed record LostPropertyCard
{
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "Electrónica";
    public bool HighValue { get; set; }
    public string? Photo { get; set; }
    public bool CommonArea { get; set; }
    public string Location { get; set; } = "Suite Aura";
    public string FoundBy { get; set; } = "";
    public DateTime FoundAt { get; set; } = DateTime.Now;
    public int RetentionDays { get; set; } = 30;
    public DateTime Deadline => FoundAt.AddDays(RetentionDays);
    public string Storage { get; set; } = "Almacén Recepción · Estante A";
    public string? StayCode { get; set; }
    public string? GuestName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public PropertyStatus Status { get; set; }
    public DateTime? NotifiedAtUtc { get; set; }
    public DateTime? ClaimedAtUtc { get; set; }
    public DateTime? DisposedAtUtc { get; set; }
    public string? NotificationChannel { get; set; }
    public string? NotificationMessage { get; set; }
    public string? DeliveryMethod { get; set; }
    public string? Receiver { get; set; }
    public string? Identification { get; set; }
    public string? Notes { get; set; }
    public string? DisposalReason { get; set; }
    public bool Pending => Status is PropertyStatus.Found or PropertyStatus.Notified;
    public int DaysLeft => (int)Math.Ceiling((Deadline - DateTime.Now).TotalDays);
    public string DeadlineLabel => !Pending ? "Resguardo cerrado" : DaysLeft < 0 ? $"Venció hace {-DaysLeft} días" : DaysLeft == 0 ? "Vence hoy" : $"{DaysLeft} días de resguardo";
    public string StatusLabel => Status switch { PropertyStatus.Found => "Encontrado", PropertyStatus.Notified => "Notificado", PropertyStatus.Claimed => "Reclamado", _ => "Descartado / Donado" };
    public string StatusColor => Status switch { PropertyStatus.Found => "warning", PropertyStatus.Notified => "info", PropertyStatus.Claimed => "success", _ => "secondary" };
}

public sealed record RecentPropertyStay(string Code, string Guest, string Unit, string Email, string Phone);

public static class PropertyOptions
{
    public static readonly string[] Categories = ["Electrónica", "Documentos / Valor", "Ropa y Accesorios", "Joyería", "Otros"];
    public static readonly string[] Units = ["Suite Aura", "Habitación 204", "Cabaña Brisa", "Villa Palma", "Loft Marea"];
    public static readonly string[] Areas = ["Beach Club", "Alberca Principal", "Restaurante", "Lobby", "Spa", "Estacionamiento"];
    public static readonly string[] Photos = [PropertyPhoto.Mock(0), PropertyPhoto.Mock(1), PropertyPhoto.Mock(2)];
}
