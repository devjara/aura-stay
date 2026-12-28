using System.Text.RegularExpressions;
using System.Web;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Zone.Models;

/// <summary>
/// El enlace a una publicación, limpio y con la dirección de su reproductor oficial. Sin reproductor, solo se puede abrir en su red.
/// </summary>
public sealed partial record SocialLink(SocialNetwork Network, string Url, bool IsVideo, string? EmbedUrl, string? Author = null)
{
    private const int MaxLength = 400;

    /// <summary>Lee lo que se pegó. <c>null</c> si no es una publicación de Instagram, Facebook o TikTok.</summary>
    public static SocialLink? Parse(string? text)
    {
        text = text?.Trim() ?? "";

        if (!text.Contains("://", StringComparison.Ordinal))
            text = "https://" + text;

        if (text.Length > 2000 || !Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")
            || uri.UserInfo.Length > 0 || !uri.IsDefaultPort)
            return null;

        var link = uri.IdnHost.ToLowerInvariant() switch
        {
            "instagram.com" or "www.instagram.com" or "m.instagram.com" => Instagram(uri.AbsolutePath),
            "tiktok.com" or "www.tiktok.com" or "m.tiktok.com" or "vm.tiktok.com" or "vt.tiktok.com" => TikTok(uri),
            "facebook.com" or "www.facebook.com" or "m.facebook.com" or "web.facebook.com" or "fb.watch" or "www.fb.watch" => Facebook(uri),
            _ => null
        };

        return link?.Url.Length <= MaxLength ? link : null;
    }

    private static SocialLink? Instagram(string path)
    {
        if (InstagramPost().Match(path) is not { Success: true } match)
            return null;

        var kind = match.Groups["kind"].Value == "p" ? "p" : "reel";
        var url = $"https://www.instagram.com/{kind}/{match.Groups["code"].Value}/";
        return new(SocialNetwork.Instagram, url, kind == "reel", url + "embed/", Handle(match.Groups["user"].Value));
    }

    private static SocialLink? TikTok(Uri uri)
    {
        if (uri.IdnHost.StartsWith('v') || uri.AbsolutePath.StartsWith("/t/", StringComparison.Ordinal))
        {
            var host = uri.IdnHost.StartsWith('v') ? uri.IdnHost.ToLowerInvariant() : "www.tiktok.com";
            return ShortCode().IsMatch(uri.AbsolutePath) ? new(SocialNetwork.TikTok, $"https://{host}{uri.AbsolutePath.TrimEnd('/')}/", true, null) : null;
        }

        if (TikTokPost().Match(uri.AbsolutePath) is not { Success: true } match)
            return null;

        var (user, id, isVideo) = (match.Groups["user"].Value, match.Groups["id"].Value, match.Groups["kind"].Value == "video");
        return new(SocialNetwork.TikTok, $"https://www.tiktok.com/@{user}/{(isVideo ? "video" : "photo")}/{id}", isVideo,
            isVideo ? $"https://www.tiktok.com/player/v1/{id}" : null, Handle(user));
    }

    private static SocialLink? Facebook(Uri uri)
    {
        var path = uri.AbsolutePath.TrimEnd('/');
        var query = HttpUtility.ParseQueryString(uri.Query);

        if (uri.IdnHost.EndsWith("fb.watch", StringComparison.OrdinalIgnoreCase))
            return ShortCode().IsMatch(path) ? new(SocialNetwork.Facebook, $"https://fb.watch{path}/", true, null) : null;

        if (path == "/watch" && IsNumber(query["v"]))
            return Embedded($"https://www.facebook.com/watch/?v={query["v"]}", true);

        if (path is "/photo" or "/photo.php" && IsNumber(query["fbid"]))
            return Embedded($"https://www.facebook.com/photo/?fbid={query["fbid"]}", false);

        if (path is "/permalink.php" or "/story.php" && IsPostId(query["story_fbid"]) && IsNumber(query["id"]))
            return Embedded($"https://www.facebook.com/permalink.php?story_fbid={query["story_fbid"]}&id={query["id"]}", false);

        if (FacebookShare().Match(path) is { Success: true } share)
            return new(SocialNetwork.Facebook, $"https://www.facebook.com{path}/", share.Groups["kind"].Value is "v" or "r", null);

        if (FacebookReel().IsMatch(path))
            return Embedded($"https://www.facebook.com{path}", true);

        if (FacebookPost().Match(path) is not { Success: true } match)
            return null;

        return Embedded($"https://www.facebook.com{path}", match.Groups["kind"].Value == "videos") with { Author = Handle(match.Groups["user"].Value) };
    }

    private static SocialLink Embedded(string url, bool isVideo) => new(SocialNetwork.Facebook, url, isVideo,
        $"https://www.facebook.com/plugins/{(isVideo ? "video" : "post")}.php?href={Uri.EscapeDataString(url)}&show_text={(isVideo ? "false" : "true")}");

    private static string? Handle(string user) => user.Length == 0 ? null : "@" + user;

    private static bool IsNumber(string? text) => text is { Length: > 0 and < 30 } && text.All(char.IsAsciiDigit);

    private static bool IsPostId(string? text) => text is { Length: > 0 and < 200 } && text.All(char.IsAsciiLetterOrDigit);

    [GeneratedRegex(@"^/(?:(?<user>[A-Za-z0-9._]{1,30})/)?(?<kind>p|reel|reels|tv)/(?<code>[A-Za-z0-9_-]{5,60})/?$")]
    private static partial Regex InstagramPost();

    [GeneratedRegex(@"^/@(?<user>[A-Za-z0-9._]{1,30})/(?<kind>video|photo)/(?<id>[0-9]{8,25})/?$")]
    private static partial Regex TikTokPost();

    [GeneratedRegex(@"^(/t)?/[A-Za-z0-9_-]{5,30}/?$")]
    private static partial Regex ShortCode();

    [GeneratedRegex(@"^/share/((?<kind>v|r|p)/)?[A-Za-z0-9_-]{5,60}$")]
    private static partial Regex FacebookShare();

    [GeneratedRegex(@"^/reel/[0-9]{5,25}$")]
    private static partial Regex FacebookReel();

    [GeneratedRegex(@"^/(?<user>[A-Za-z0-9.]{1,80})/(?<kind>videos|posts)/([A-Za-z0-9%._-]{1,150}/)?[A-Za-z0-9]{5,120}$")]
    private static partial Regex FacebookPost();
}
