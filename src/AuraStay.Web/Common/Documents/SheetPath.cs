namespace AuraStay.Web.Common.Documents;

/// <summary>Un trazo del contorno. <c>C</c> es una curva: dos puntos que la doblan y donde termina.</summary>
public sealed record SheetStep(char Kind, IReadOnlyList<double> Points);

/// <summary>El contorno de una forma.</summary>
public sealed class SheetPath
{
    /// <summary>Cuánto se alarga una curva para que parezca un cuarto de círculo.</summary>
    private const double Roundness = .5523;

    private readonly List<SheetStep> _steps = [];

    public IReadOnlyList<SheetStep> Steps => _steps;

    public static SheetPath Box(double x, double y, double width, double height, double radius = 0)
    {
        var (right, bottom) = (x + width, y + height);
        if (radius <= 0)
            return new SheetPath().Move(x, y).Line(right, y).Line(right, bottom).Line(x, bottom).Close();

        var bend = radius * (1 - Roundness);
        return new SheetPath().Move(x + radius, y)
            .Line(right - radius, y).Curve(right - bend, y, right, y + bend, right, y + radius)
            .Line(right, bottom - radius).Curve(right, bottom - bend, right - bend, bottom, right - radius, bottom)
            .Line(x + radius, bottom).Curve(x + bend, bottom, x, bottom - bend, x, bottom - radius)
            .Line(x, y + radius).Curve(x, y + bend, x + bend, y, x + radius, y).Close();
    }

    public static SheetPath Circle(double x, double y, double radius) => Box(x - radius, y - radius, radius * 2, radius * 2, radius);

    public SheetPath Move(double x, double y) => Add('M', x, y);

    public SheetPath Line(double x, double y) => Add('L', x, y);

    public SheetPath Curve(double x1, double y1, double x2, double y2, double x, double y) => Add('C', x1, y1, x2, y2, x, y);

    public SheetPath Close() => Add('Z');

    private SheetPath Add(char kind, params double[] points)
    {
        _steps.Add(new SheetStep(kind, points));
        return this;
    }
}
