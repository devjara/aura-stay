using System.Globalization;
using AuraStay.Web.Features.Dashboard.Models;

namespace AuraStay.Web.Features.Dashboard;

/// <summary>Una figura de un dibujo SVG del panel: rectángulo, círculo, polígono, trazo o texto.</summary>
public sealed record SvgShape(char Kind, double X, double Y, double W = 0, double H = 0, double R = 0, string? Path = null, string Style = "", string? Text = null)
{
    public static SvgShape Rect(double x, double y, double w, double h, double r, string style) => new('r', x, y, w, h, r, Style: style);
    public static SvgShape Circle(double x, double y, double r, string style) => new('c', x, y, R: r, Style: style);
    public static SvgShape Poly(string points, string style) => new('p', 0, 0, Path: points, Style: style);
    public static SvgShape Line(string d, string style) => new('d', 0, 0, Path: d, Style: style);
    public static SvgShape Label(double x, double y, string text, string style) => new('t', x, y, Style: style, Text: text);
}

/// <summary>
/// Los dibujos del panel: la puerta de cada unidad según su forma y su estado,
/// y la unidad vista desde arriba con su gente.
/// </summary>
public static class DashboardArt
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private sealed record Palette(string Fill, string Stroke, string Led);

    private sealed record Trim(string Frame, string Line, string Handle);

    private static Palette Colors(DoorState state) => state switch
    {
        DoorState.Occupied => new("#d6e6fb", "#3d74b8", "#3d74b8"),
        DoorState.Arriving => new("#fbe7b0", "#b7791f", "#e3a008"),
        DoorState.Departing => new("#fde0cc", "#d97a3a", "#d97a3a"),
        DoorState.Turnover => new("#fde0cc", "#b7791f", "#d97a3a"),
        DoorState.Maintenance => new("#e5e7eb", "#6b7280", "#9ca3af"),
        DoorState.Blocked => new("#ede4fb", "#7c5cc4", "#7c5cc4"),
        _ => new("#ffffff", "#b8c2d0", "#22a06b")
    };

    private static Trim TrimOf(DoorStyle style) => style switch
    {
        DoorStyle.Suite => new("#b08a57", "#7d5c33", "#e2c47a"),
        DoorStyle.Premium => new("#e2c47a", "#b8913a", "#a3801f"),
        _ => new("#cbd5e1", "#94a3b8", "#64748b")
    };

    /// <summary>El color de la luz de la cerradura para la leyenda.</summary>
    public static string Led(DoorState state) => Colors(state).Led;

    /// <summary>El relleno y el borde de la hoja de la puerta para la leyenda.</summary>
    public static (string Fill, string Stroke) Leaf(DoorState state) => (Colors(state).Fill, Colors(state).Stroke);

    public const double DoorHeight = 92;

    /// <summary>Lo alto de la placa con el nombre sobre la puerta.</summary>
    public static double PlateY(DoorStyle style) => style == DoorStyle.Suite ? -DoorHeight - 30 : -DoorHeight - 20;

    public static double Width(DoorStyle style) => style == DoorStyle.Suite ? 72 : 52;

    /// <summary>
    /// La puerta con el piso en y = 0. Entreabierta y con luz cálida cuando
    /// alguien llega; con cinta si está en mantenimiento, con barra si está
    /// bloqueada y con maleta si alguien sale.
    /// </summary>
    public static IReadOnlyList<SvgShape> Door(DoorState state, DoorStyle style)
    {
        var c = Colors(state);
        var t = TrimOf(style);
        var suite = style == DoorStyle.Suite;
        var w = Width(style);
        var h = DoorHeight;
        var hw = w / 2;
        var leaf = $"fill:{c.Fill};stroke:{c.Stroke};stroke-width:1.5";
        var open = state is DoorState.Arriving or DoorState.Turnover;
        var panel = $"fill:none;stroke:{t.Line};stroke-width:1;opacity:.7";
        var parts = new List<SvgShape> { SvgShape.Rect(-hw - 5, -h - 5, w + 10, h + 5, 3, $"fill:{t.Frame}") };

        if (suite)
            parts.Add(SvgShape.Line($"M{N(-hw - 5)} {N(-h - 4)} Q 0 {N(-h - 30)} {N(hw + 5)} {N(-h - 4)} Z", $"fill:{t.Frame}"));

        if (open)
        {
            parts.Add(SvgShape.Rect(-hw, -h, w, h, 0, "fill:#fde9b8"));
            if (suite)
            {
                parts.Add(SvgShape.Poly($"{N(-hw)},{N(-h)} {N(-hw + 14)},{N(-h + 6)} {N(-hw + 14)},-6 {N(-hw)},0", leaf));
                parts.Add(SvgShape.Poly($"{N(hw)},{N(-h)} {N(hw - 14)},{N(-h + 6)} {N(hw - 14)},-6 {N(hw)},0", leaf));
            }
            else
            {
                parts.Add(SvgShape.Poly($"{N(-hw)},{N(-h)} {N(-hw + 22)},{N(-h + 7)} {N(-hw + 22)},-7 {N(-hw)},0", leaf));
            }
            parts.Add(SvgShape.Rect(-hw - 4, 2, w + 8, 5, 2, "fill:#d4a24c;opacity:.7"));
        }
        else if (suite)
        {
            parts.Add(SvgShape.Rect(-hw, -h, hw, h, 1, leaf));
            parts.Add(SvgShape.Rect(0, -h, hw, h, 1, leaf));
            parts.Add(SvgShape.Rect(-hw + 6, -h + 8, hw - 12, h - 16, 3, panel));
            parts.Add(SvgShape.Rect(6, -h + 8, hw - 12, h - 16, 3, panel));
            parts.Add(SvgShape.Circle(-5, -h * .48, 2.5, $"fill:{t.Handle}"));
            parts.Add(SvgShape.Circle(5, -h * .48, 2.5, $"fill:{t.Handle}"));
        }
        else
        {
            parts.Add(SvgShape.Rect(-hw, -h, w, h, 1, leaf));
            if (style == DoorStyle.Premium)
            {
                parts.Add(SvgShape.Rect(-hw + 7, -h + 8, w - 14, 32, 3, panel));
                parts.Add(SvgShape.Rect(-hw + 7, -h + 46, w - 14, 38, 3, panel));
            }
            parts.Add(SvgShape.Circle(hw - 8, -h * .48, 2.5, $"fill:{t.Handle}"));
        }

        parts.Add(SvgShape.Rect(hw + 6, -h * .62, 8, 16, 2, "fill:#475569"));
        parts.Add(SvgShape.Circle(hw + 10, -h * .62 + 5, 2.2, $"fill:{c.Led}"));

        if (state == DoorState.Maintenance)
            parts.Add(SvgShape.Poly($"{N(-hw - 6)},-34 {N(hw + 6)},-56 {N(hw + 6)},-48 {N(-hw - 6)},-26", "fill:#f4c542;opacity:.9"));
        if (state == DoorState.Blocked)
            parts.Add(SvgShape.Rect(-hw - 3, -54, w + 6, 8, 3, "fill:#c9b5ef;stroke:#7c5cc4;stroke-width:1"));
        if (state is DoorState.Departing or DoorState.Turnover)
        {
            parts.Add(SvgShape.Rect(hw + 4, -15, 15, 13, 2, "fill:#e9a06a;stroke:#b4642c;stroke-width:1"));
            parts.Add(SvgShape.Rect(hw + 8, -18, 7, 4, 1, "fill:none;stroke:#b4642c;stroke-width:1.2"));
        }

        parts.Add(SvgShape.Rect(-26, PlateY(style), 52, 13, 3, $"fill:#fff;stroke:{t.Line};stroke-width:1"));
        return parts;
    }

    /// <summary>Dónde se dibuja a cada persona dentro de la unidad, hasta seis.</summary>
    public static readonly (double X, double Y)[] Slots = [(150, 118), (188, 112), (150, 156), (104, 166), (194, 164), (62, 172)];

    /// <summary>
    /// La unidad vista desde arriba, en un lienzo de 300 × 214: cama según la
    /// forma, baño, mesa, puerta y la luz de la cerradura.
    /// </summary>
    public static IReadOnlyList<SvgShape> Room(DoorStyle style, bool occupied)
    {
        var parts = new List<SvgShape>
        {
            SvgShape.Rect(8, 8, 284, 198, 10, "fill:#fbf8f3;stroke:#c9bba1;stroke-width:3"),
            SvgShape.Rect(127, 202, 46, 8, 0, "fill:#fbf8f3"),
            SvgShape.Line("M128 206 L128 172", "fill:none;stroke:#8a7a5c;stroke-width:3;stroke-linecap:round"),
            SvgShape.Line("M128 172 A34 34 0 0 1 162 206", "fill:none;stroke:#b9ab90;stroke-width:1;stroke-dasharray:3 3"),
            SvgShape.Circle(236, 140, 19, "fill:#efe6d6;stroke:#c9b28c;stroke-width:1.2"),
            SvgShape.Rect(262, 133, 10, 14, 4, "fill:#e4d7bf"),
            SvgShape.Rect(200, 133, 10, 14, 4, "fill:#e4d7bf")
        };

        switch (style)
        {
            case DoorStyle.Suite:
                parts.AddRange(Bed(24, 24, 104, 112, "#f4e3c3"));
                parts.Add(SvgShape.Line("M140 8 V104", "fill:none;stroke:#c9bba1;stroke-width:3"));
                parts.AddRange(Bed(150, 24, 38, 72, "#d5f2ea"));
                parts.AddRange(Bed(194, 24, 38, 72, "#d5f2ea"));
                parts.AddRange(Bath(240, 52));
                parts.AddRange(Lounge());
                break;
            case DoorStyle.Premium:
                parts.AddRange(Bed(24, 24, 116, 118, "#f4e3c3"));
                parts.AddRange(Bath(212, 80));
                parts.AddRange(Lounge());
                break;
            default:
                parts.AddRange(Bed(24, 24, 92, 112, "#dbe7f6"));
                parts.AddRange(Bath(212, 80));
                break;
        }

        parts.Add(SvgShape.Rect(176, 194, 10, 12, 2, "fill:#fff;stroke:#8a7a5c;stroke-width:1"));
        parts.Add(SvgShape.Circle(181, 199, 2, occupied ? "fill:#14786e" : "fill:#cbd5e1"));
        return parts;
    }

    private static IEnumerable<SvgShape> Bed(double x, double y, double w, double h, string quilt) =>
    [
        SvgShape.Rect(x, y, w, h, 6, "fill:#fff;stroke:#c9b28c;stroke-width:1.2"),
        SvgShape.Rect(x, y, w, 11, 4, "fill:#c9b28c"),
        SvgShape.Rect(x + 6, y + 15, w / 2 - 9, 14, 4, "fill:#f4efe6;stroke:#e0d5c2;stroke-width:.8"),
        SvgShape.Rect(x + w / 2 + 3, y + 15, w / 2 - 9, 14, 4, "fill:#f4efe6;stroke:#e0d5c2;stroke-width:.8"),
        SvgShape.Rect(x + 2, y + 34, w - 4, h - 36, 4, $"fill:{quilt}"),
        SvgShape.Line($"M{N(x + 2)} {N(y + 46)} H{N(x + w - 2)}", "fill:none;stroke:rgba(255,255,255,.7);stroke-width:2")
    ];

    private static IEnumerable<SvgShape> Bath(double x, double w) =>
    [
        SvgShape.Rect(x, 8, w, 64, 6, "fill:#eef6f8;stroke:#c9bba1;stroke-width:1.5"),
        SvgShape.Line($"M{N(x + w / 3)} 8 V72 M{N(x + 2 * w / 3)} 8 V72 M{N(x)} 40 H{N(x + w)}", "fill:none;stroke:#dbe9ee;stroke-width:1"),
        SvgShape.Label(x + w / 2, 44, "Baño", "font-size:10px;font-weight:600;fill:#5b7a86;text-anchor:middle")
    ];

    private static IEnumerable<SvgShape> Lounge() =>
    [
        SvgShape.Rect(24, 160, 74, 32, 10, "fill:#e9e3fb;stroke:#c7b9ee;stroke-width:1.2"),
        SvgShape.Label(61, 202, "Sala", "font-size:9px;fill:#7a6aa8;text-anchor:middle")
    ];

    /// <summary>Fondo y tinta del avatar de una persona según su papel en la reserva.</summary>
    public static (string Bg, string Ink) Person(StayPersonRole role) => role switch
    {
        StayPersonRole.Holder => ("#dbeafe", "#1e4f8f"),
        StayPersonRole.Child => ("#fdf0c4", "#7a4d00"),
        StayPersonRole.Companion => ("#e9e3fb", "#5b3fa8"),
        _ => ("#eef2f6", "#64748b")
    };

    /// <summary>Un número para un atributo SVG, siempre con punto decimal.</summary>
    public static string N(double value) => value.ToString("0.##", Inv);
}
