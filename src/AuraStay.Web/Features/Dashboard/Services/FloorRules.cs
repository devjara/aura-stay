using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Dashboard.Services;

/// <summary>
/// Las reglas del salón sin base de datos: los indicadores del restaurante,
/// cómo se acomodan las mesas y qué dice cada estado.
/// </summary>
public static class FloorRules
{
    /// <summary>Una métrica del restaurante con su meta de partida.</summary>
    public sealed record Metric(string Key, string Title, GoalRule Rule, decimal Target);

    /// <summary>
    /// Las metas de partida de la propuesta. Viven aquí hasta que el área
    /// Restaurante entre al catálogo de metas.
    /// </summary>
    public static readonly IReadOnlyList<Metric> Metrics =
    [
        new("restaurant_occupancy", "Ocupación del restaurante", GoalRule.Minimum, 60m),
        new("tables_confirmed", "Mesas confirmadas", GoalRule.Minimum, 90m),
        new("no_shows", "No-shows", GoalRule.Maximum, 5m),
        new("in_house_covers", "Cubiertos de huéspedes hospedados", GoalRule.Minimum, 50m)
    ];

    /// <summary>Los indicadores del día, calculados con las mesas que hay, no capturados a mano.</summary>
    public static IReadOnlyList<DashboardKpi> Kpis(RestaurantFloor floor)
    {
        var live = floor.Tables.Where(t => t.Live).ToList();
        var counted = floor.Tables.Count(t => t.Status != D.TableStatus.Cancelled);
        var confirmed = live.Count(t => t.Status is D.TableStatus.Confirmed or D.TableStatus.Seated or D.TableStatus.Released);
        var noShows = floor.Tables.Count(t => t.Status == D.TableStatus.NoShow);

        decimal Share(int part, int whole) => whole == 0 ? 0 : Math.Round(part * 100m / whole, 1);

        var values = new Dictionary<string, decimal>
        {
            ["restaurant_occupancy"] = Share(floor.Covers, floor.DayCapacity),
            ["tables_confirmed"] = Share(confirmed, live.Count),
            ["no_shows"] = Share(noShows, counted),
            ["in_house_covers"] = Share(floor.InHouseCovers, floor.Covers)
        };

        return Metrics.Select(m => new DashboardKpi(m.Key, m.Title, "%", m.Rule, values[m.Key], m.Target)).ToList();
    }

    /// <summary>Una mesa colocada en el salón: su centro y su forma.</summary>
    public sealed record Placed(FloorTable Table, double X, double Y, TableShape Shape);

    /// <summary>
    /// La forma de una mesa según cuántos vienen: redonda para dos, cuadrada
    /// hasta cuatro y larga desde cinco, con las sillas repartidas.
    /// </summary>
    public sealed record TableShape(double X, double Y, double W, double H, double R, IReadOnlyList<(double X, double Y)> Chairs, double LabelY);

    public const double Width = 800;
    private const double RowHeight = 132;
    private const double Margin = 30;

    public static TableShape Shape(int party)
    {
        var n = Math.Max(1, party);
        if (n >= 5)
        {
            var top = (n + 1) / 2;
            var w = Math.Max(96, top * 22);
            var chairs = new List<(double, double)>();
            for (var k = 0; k < top; k++) chairs.Add((-w / 2 + w * (k + .5) / top - 6, -40));
            for (var k = 0; k < n - top; k++) chairs.Add((-w / 2 + w * (k + .5) / (n - top) - 6, 28));
            return new(-w / 2, -22, w, 44, 10, chairs, 56);
        }
        if (n >= 3)
        {
            (double, double)[] all = [(-6, -40), (-6, 28), (-40, -6), (28, -6)];
            return new(-22, -22, 44, 44, 9, all.Take(n).ToList(), 56);
        }
        return new(-20, -20, 40, 40, 20, [(-38, -6), (26, -6)], 36);
    }

    /// <summary>
    /// Acomoda las mesas en filas: primero las largas, luego las chicas, de
    /// izquierda a derecha, y salta de fila cuando ya no caben.
    /// </summary>
    public static (IReadOnlyList<Placed> Tables, double Height) Layout(IEnumerable<FloorTable> tables)
    {
        var placed = new List<Placed>();
        double x = Margin, row = 0;
        foreach (var table in tables.OrderByDescending(t => t.Party >= 5).ThenBy(t => t.Guest))
        {
            var shape = Shape(table.Party);
            var cell = shape.W + 74;
            if (x + cell > Width - Margin && x > Margin)
            {
                row++;
                x = Margin;
            }
            placed.Add(new Placed(table, x + cell / 2, 40 + row * RowHeight + 50, shape));
            x += cell;
        }
        var height = placed.Count == 0 ? 160 : 40 + (row + 1) * RowHeight + 10;
        return (placed, height);
    }

    public static string Label(D.TableStatus status) => status switch
    {
        D.TableStatus.Confirmed => "Confirmada",
        D.TableStatus.Seated => "Sentada",
        D.TableStatus.Released => "Liberada",
        D.TableStatus.Pending => "Por confirmar",
        D.TableStatus.NoShow => "No llegó",
        _ => "Cancelada"
    };

    public static string Tone(D.TableStatus status) => status switch
    {
        D.TableStatus.Confirmed => "info",
        D.TableStatus.Seated => "success",
        D.TableStatus.Pending => "warning",
        D.TableStatus.NoShow => "danger",
        _ => "neutral"
    };

    /// <summary>Relleno, borde y tinta de una mesa en el salón.</summary>
    public static (string Fill, string Stroke, string Ink) Colors(D.TableStatus status) => status switch
    {
        D.TableStatus.Confirmed => ("#d6e6fb", "#3d74b8", "#1e4f8f"),
        D.TableStatus.Seated => ("#bfe8dc", "#1f8a78", "#0f5e57"),
        D.TableStatus.Pending => ("#fbe7b0", "#b7791f", "#7a4d00"),
        D.TableStatus.NoShow => ("#f7d4d4", "#c0504d", "#9b2c2c"),
        _ => ("#eef2f6", "#94a3b8", "#64748b")
    };

    public static string Time(TimeOnly time) => time.ToString("HH:mm");
}
