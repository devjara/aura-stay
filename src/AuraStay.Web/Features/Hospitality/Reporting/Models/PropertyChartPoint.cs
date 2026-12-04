namespace AuraStay.Web.Features.Hospitality.Reporting.Models;

public sealed record PropertyChartPoint(string Label, decimal Value, string Color);
public sealed record PropertyChartSeries(string Name, string Color, IReadOnlyList<PropertyChartPoint> Points);
public enum PropertyChartKind { Columns, Bars, Donut }
