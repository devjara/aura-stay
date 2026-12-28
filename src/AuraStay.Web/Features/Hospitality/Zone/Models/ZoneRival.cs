using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;

namespace AuraStay.Web.Features.Hospitality.Zone.Models;

/// <summary>Una medida de la tarjeta con su barra. <c>Share</c> va de 0 a 100.</summary>
public sealed record RivalMeasure(string Label, string Value, int Share);

/// <summary>El negocio propio o un competidor, listo para compararse. Sin <c>Id</c> es el propio.</summary>
public sealed record ZoneRival(Guid? Id, string Name, decimal? Price, IReadOnlyList<RivalMeasure> Measures, int Trend, string Position, string Detail,
    string BestLabel, string Best, int Posts)
{
    public bool IsOwn => Id is null;

    /// <summary>El propio primero y después los competidores, medidos contra el más alto de todos.</summary>
    public static IReadOnlyList<ZoneRival> From(ZoneBoard board)
    {
        var market = board.Market;
        var topPrice = Math.Max(market.Own ?? 0m, market.Competitors.Select(c => c.Price).DefaultIfEmpty().Max());
        var ownPosts = board.Posts.Where(p => p.IsOwn).ToList();
        var topPosts = market.Competitors.Select(c => board.Posts.Count(p => p.CompetitorId == c.Id)).Append(ownPosts.Count).Max();

        IReadOnlyList<RivalMeasure> Measures(decimal? price, IReadOnlyList<ZonePostItem> posts)
        {
            var share = topPrice > 0m ? (int)Math.Round(100m * (price ?? 0m) / topPrice) : 0;
            var videos = VideosOfTen(posts);
            return
            [
                new("Precio frente al más caro", price is null ? "—" : $"{share} %", share),
                new("Publicaciones guardadas", posts.Count.ToString(ZoneText.Culture), topPosts == 0 ? 0 : 100 * posts.Count / topPosts),
                new("Videos de cada 10", videos?.ToString(ZoneText.Culture) ?? "—", 10 * (videos ?? 0))
            ];
        }

        var gap = market.Own - market.Typical;
        var own = new ZoneRival(null, "Tú", market.Own, Measures(market.Own, ownPosts), Math.Sign(gap ?? 0m),
            gap switch { null => "Aún sin precio típico", 0m => "Cobras lo típico", { } value => $"{Money.Format(Math.Abs(value))} {(value > 0m ? "más" : "menos")} que lo típico" },
            $"{market.Occupancy} % ocupado ese fin de semana", ownPosts.Count == 0 ? "Te falta" : "Lo que más publicas",
            ownPosts.Count == 0 ? "Guardar tus publicaciones" : Favorite(ownPosts), ownPosts.Count);

        return
        [
            own,
            .. market.Competitors.Select(c =>
            {
                var posts = board.Posts.Where(p => p.CompetitorId == c.Id).ToList();
                var difference = c.Price - market.Own;
                return new ZoneRival(c.Id, c.Name, c.Price, Measures(c.Price, posts), Math.Sign(difference ?? 0m),
                    difference switch { null => "Falta tu precio para comparar", 0m => "Cobra lo mismo que tú", { } value => $"{Money.Format(Math.Abs(value))} {(value > 0m ? "más" : "menos")} que tú" },
                    OpportunityText.Seen(c), "Lo que más publica", posts.Count == 0 ? "Aún no guardas nada suyo" : Favorite(posts), posts.Count);
            })
        ];
    }

    private static int? VideosOfTen(IReadOnlyList<ZonePostItem> posts) => posts.Count == 0 ? null : (int)Math.Round(10d * posts.Count(p => p.IsVideo) / posts.Count);

    private static string Favorite(IReadOnlyList<ZonePostItem> posts) =>
        posts.Where(p => p.Topic is not null).GroupBy(p => p.Topic!, StringComparer.CurrentCultureIgnoreCase).MaxBy(g => g.Count())?.Key
        ?? (2 * posts.Count(p => p.IsVideo) > posts.Count ? "Videos" : "Fotos");
}
