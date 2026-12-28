using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;

namespace AuraStay.Web.Features.Hospitality.Zone.Models;

/// <summary>Un periodo de noches. <c>To</c> no entra.</summary>
public readonly record struct ZoneRange(DateOnly From, DateOnly To)
{
    public int Days => To.DayNumber - From.DayNumber;
}

/// <summary>Contra qué se compara el periodo.</summary>
public enum ZoneComparison
{
    Previous,
    LastYear,
    None
}

/// <summary>Una estancia que ocupa una unidad. <c>To</c> es el día de salida.</summary>
public sealed record ZoneStay(Guid UnitId, DateOnly From, DateOnly To);

/// <summary>Una noche con su ocupación y la de la noche equivalente.</summary>
public sealed record ZoneNight(DateOnly Date, int Percent, int? Compared);

/// <summary>Lo vendido en un periodo.</summary>
public sealed record ZoneOccupancy(int Sold, int Available)
{
    public int Percent => Available == 0 ? 0 : (int)Math.Round(Sold * 100d / Available);
}

/// <summary>Una fecha fuerte del periodo y cómo le fue al alojamiento.</summary>
public sealed record ZonePeak(string Name, DateOnly From, DateOnly To, int Percent, int Difference);

/// <summary>Una publicación guardada.</summary>
public sealed record ZonePostItem(Guid Id, SocialNetwork Network, string Url, string? Topic, string? Note, bool IsOwn, Guid? CompetitorId, DateOnly PostedOn)
{
    public SocialLink? Link { get; } = SocialLink.Parse(Url);

    public bool IsVideo => Link?.IsVideo == true;
}

/// <summary>Una cuenta o un hashtag que se sigue.</summary>
public sealed record FollowedItem(Guid Id, SocialNetwork Network, string Handle, bool IsHashtag)
{
    public string Label => (IsHashtag ? "#" : "@") + Handle;

    public string Url => (Network, IsHashtag) switch
    {
        (SocialNetwork.Instagram, true) => $"https://www.instagram.com/explore/tags/{Uri.EscapeDataString(Handle)}/",
        (SocialNetwork.Instagram, _) => $"https://www.instagram.com/{Uri.EscapeDataString(Handle)}/",
        (SocialNetwork.Facebook, true) => $"https://www.facebook.com/hashtag/{Uri.EscapeDataString(Handle)}",
        (SocialNetwork.Facebook, _) => $"https://www.facebook.com/{Uri.EscapeDataString(Handle)}",
        (_, true) => $"https://www.tiktok.com/tag/{Uri.EscapeDataString(Handle)}",
        _ => $"https://www.tiktok.com/@{Uri.EscapeDataString(Handle)}"
    };
}

/// <summary>Todo lo de la pantalla. <c>Before</c> falta si no se compara o si no hay historia suficiente.</summary>
public sealed record ZoneBoard(DateOnly Today, ZoneRange Range, ZoneRange? ComparedRange, int Units, ZoneOccupancy Now, ZoneOccupancy? Before,
    IReadOnlyList<ZoneNight> Nights, IReadOnlyList<StrongDate> Dates, IReadOnlyList<ZonePeak> Peaks, MarketView Market,
    IReadOnlyList<ZonePostItem> Posts, IReadOnlyList<FollowedItem> Followed, IReadOnlyList<string> Topics)
{
    /// <summary>De quién es una publicación.</summary>
    public string AuthorOf(ZonePostItem post) => post.IsOwn
        ? "Tú"
        : Market.Competitors.FirstOrDefault(c => c.Id == post.CompetitorId)?.Name ?? post.Link?.Author ?? "Otra cuenta";
}

/// <summary>Una publicación tal como se teclea.</summary>
public sealed record ZonePostDraft(string Url, DateOnly PostedOn, bool IsOwn, Guid? CompetitorId, string? Topic, string? Note);

/// <summary>Cómo se dicen las redes y las fechas.</summary>
public static class ZoneText
{
    public static readonly CultureInfo Culture = OpportunityText.Culture;

    public static string Label(SocialNetwork network) => network switch
    {
        SocialNetwork.Instagram => "Instagram",
        SocialNetwork.Facebook => "Facebook",
        _ => "TikTok"
    };

    public static string Icon(SocialNetwork network) => network switch
    {
        SocialNetwork.Instagram => "ti ti-brand-instagram",
        SocialNetwork.Facebook => "ti ti-brand-facebook",
        _ => "ti ti-brand-tiktok"
    };

    /// <summary>«27 dic», y con el año si no es el de hoy.</summary>
    public static string Day(DateOnly day, DateOnly today) =>
        day.ToString("d MMM", Culture).TrimEnd('.') + (day.Year == today.Year ? "" : $" {day.Year}");

    /// <summary>El periodo con su último día incluido.</summary>
    public static string Range(ZoneRange range, DateOnly today) => range.Days == 1
        ? Day(range.From, today)
        : $"{Day(range.From, today)} al {Day(range.To.AddDays(-1), today)}";

    /// <summary>«8 puntos más», para comparar porcentajes.</summary>
    public static string Points(int difference) => difference switch
    {
        0 => "Igual",
        1 or -1 => $"1 punto {(difference > 0 ? "más" : "menos")}",
        _ => $"{Math.Abs(difference)} puntos {(difference > 0 ? "más" : "menos")}"
    };
}
