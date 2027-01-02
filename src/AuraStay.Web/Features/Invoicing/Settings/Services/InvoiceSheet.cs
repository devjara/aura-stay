using System.Globalization;
using AuraStay.Invoicing;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Documents;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;

namespace AuraStay.Web.Features.Invoicing.Settings.Services;

/// <summary>El diseño de la factura. De aquí salen el PDF y la vista en pantalla.</summary>
public static class InvoiceSheet
{
    private const double Left = 40;
    private const double Right = Sheet.Width - Left;
    private const double Wide = Right - Left;
    private const double MetaLeft = 330;
    private const double CodesLeft = 300;
    private const double SumsLeft = 340;
    private const double RowsEnd = 700;
    private const double FiscalTop = 592;
    private const double CloseEnd = FiscalTop - 8;

    private static readonly SheetColor Ink = new(27, 39, 51), Soft = new(81, 96, 109), Hair = new(225, 232, 234), Warn = new(255, 250, 240), WarnEdge = new(227, 199, 143), WarnInk = new(107, 74, 16);

    public static Sheet Draw(InvoicePrint print) => new Drawing(print).Finish();

    /// <summary>Las iniciales del negocio, mientras no suba su logo.</summary>
    public static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(word => char.ToUpper(word[0], CultureInfo.CurrentCulture)));

    public static string Labeled(string key, string value) => value.Length > 0 ? $"{InvoicingTexts.Get(key)} {value}" : "";

    public static string Join(params string[] parts) => string.Join(" · ", parts.Where(p => p.Length > 0));

    private sealed class Drawing(InvoicePrint print)
    {
        private readonly Sheet _sheet = new();
        private readonly SheetColor _brand = SheetColor.Parse(BrandRules.ReadableShade(print.Brand.Color ?? BrandRules.AuraStayColor));
        private double _y;

        private SheetPage Page => _sheet.Last;
        private InvoiceRecipient To => print.Document.Recipient;
        private string TestMark => InvoicingTexts.Get(print.IsSample ? "UiPreviewNoValue" : "UiFileTest");

        public Sheet Finish()
        {
            Heading();
            Parties();
            TableHead();
            foreach (var line in print.Document.Lines)
                Row(line);
            Sums();
            Extras();
            Fiscal();
            Feet();
            return _sheet;
        }

        private void Heading()
        {
            Page.Shape(new SheetPath().Move(282, 0).Curve(348, 20, 358, 112, 444, 123).Curve(506, 131, 566, 122, 612, 106).Line(612, 0).Close(), _brand.Tint(.2));
            Page.Shape(new SheetPath().Move(316, 0).Curve(374, 18, 382, 92, 454, 104).Curve(506, 112, 562, 106, 612, 92).Line(612, 0).Close(), _brand);
            Page.Text(Right, 52, print.Title, 22, SheetColor.White, true, SheetAlign.Right);
            Page.Text(Right, 68, Join(print.Document.Name, print.Rules?.TypeOf(print.Kind) ?? ""), 9, SheetColor.White, align: SheetAlign.Right);

            var x = Left + Logo() + 12;
            var width = 335 - x;
            var size = Helvetica.Measure(print.PropertyName, 19, true) <= width ? 19 : 14;
            _y = 58 - size * 1.1;
            Lines(x, width, print.PropertyName, size, Ink, true);
            _y += 3;
            Lines(x, width, print.Issuer.Name, 8.5, Soft);
            Lines(x, width, Join(print.Issuer.TaxId, Labeled("UiRegime", print.Issuer.Regime)), 8.5, Soft);
            Lines(x, width, Labeled("UiPdfPlace", print.Issuer.PostalCode), 8.5, Soft);
        }

        /// <summary>Pinta el logo y devuelve lo que ocupa a lo ancho.</summary>
        private double Logo()
        {
            const double radius = 24, top = 38, widest = 110;
            if (print.Logo is { IsWide: true } wide)
            {
                var width = Math.Min(widest, wide.Image.Width * radius * 2 / wide.Image.Height);
                Page.Picture(Left, top, width, radius * 2, wide.Image);
                return width;
            }
            if (print.Logo is { } square)
            {
                Page.Shape(SheetPath.Circle(Left + radius, top + radius, radius), SheetColor.White, _brand.Tint(.45));
                Page.Picture(Left + 7.5, top + 7.5, 33, 33, square.Image);
                return radius * 2;
            }
            Page.Shape(SheetPath.Circle(Left + radius, top + radius, radius), _brand);
            Page.Text(Left + radius, top + radius + 6.5, Initials(print.PropertyName), 18, SheetColor.White, true, SheetAlign.Center);
            return radius * 2;
        }

        private void Parties()
        {
            var top = Math.Max(160, _y + 32);
            Page.Text(Left, top, InvoicingTexts.Get("UiPdfTo"), 9, Soft);
            _y = top + 3;
            Lines(Left, MetaLeft - Left - 24, OrDash(To.Name), 14, Ink, true);
            _y += 3;
            Lines(Left, MetaLeft - Left - 24, OrDash(Join(To.TaxId, To.ForeignTaxId ?? "")), 9.5, Ink);
            _y += 2;
            Lines(Left, MetaLeft - Left - 24, Join(Labeled("UiRegime", To.Regime), Labeled("UiPostalCode", To.PostalCode)), 9, Soft);
            _y += 1;
            Lines(Left, MetaLeft - Left - 24, Join(Labeled("UiUse", To.Use), print.Rules is null ? "" : InvoicingTexts.Get("Use" + To.Use)), 9, Soft);
            var left = _y;

            List<(string Label, string Value)> facts = [(InvoicingTexts.Get("UiPdfIssued"), print.IssuedOn.ToString("d MMM yyyy, HH:mm", Money.Culture))];
            if (print.Document.Payment is { } payment)
            {
                facts.Add((InvoicingTexts.Get("UiPaymentForm"), InvoicingTexts.Get($"PaymentForm{payment.Form}_{print.Country}")));
                facts.Add((InvoicingTexts.Get("UiPaymentMethod"), InvoicingTexts.Get($"PaymentMethod{payment.Method}_{print.Country}")));
            }
            if (print.Account.Length > 0)
                facts.Add((InvoicingTexts.Get("UiPdfAccount"), print.Account));

            var y = top;
            foreach (var (label, value) in facts)
            {
                if (y > top)
                    Page.Shape(SheetPath.Box(MetaLeft, y - 13.3, Right - MetaLeft, .6), Hair);
                Page.Text(MetaLeft, y, label, 9, Soft);
                foreach (var part in Helvetica.Wrap(value, Right - MetaLeft - Helvetica.Measure(label, 9) - 14, 9.5))
                {
                    Page.Text(Right, y, part, 9.5, Ink, align: SheetAlign.Right);
                    y += 12;
                }
                y += 8.3;
            }
            _y = Math.Max(left, y - 20.3) + 31;
        }

        private void TableHead()
        {
            var y = _y + 14;
            Page.Text(Left, y, InvoicingTexts.Get("UiPdfConcept"), 9, _brand, true);
            if (print.Rules is not null)
                Page.Text(CodesLeft, y, InvoicingTexts.Get("UiPdfCodes"), 9, _brand, true);
            Page.Text(400, y, InvoicingTexts.Get("UiPdfQuantity"), 9, _brand, true, SheetAlign.Right);
            Page.Text(484, y, InvoicingTexts.Get("UiPdfPrice"), 9, _brand, true, SheetAlign.Right);
            Page.Text(Right, y, InvoicingTexts.Get("UiPdfAmount"), 9, _brand, true, SheetAlign.Right);
            Page.Shape(SheetPath.Box(Left, _y + 23, Wide, 1.4), _brand);
            _y += 25;
        }

        private void Row(InvoiceLine line)
        {
            var codes = print.Rules?.CodesOf(line.Kind, print.Kind);
            var isShort = codes is null || print.Kind == InvoiceFileKind.Global;
            var name = Helvetica.Wrap(line.Description, (codes is null ? 370 : CodesLeft - 12) - Left, 10.5, true);
            var height = Math.Max(isShort ? 26 : 38, 13 + name.Count * 13);
            if (_y + height > RowsEnd)
            {
                Continue();
                TableHead();
            }

            var y = _y + 17;
            for (var i = 0; i < name.Count; i++)
                Page.Text(Left, y + i * 13, name[i], 10.5, Ink, true);
            if (codes is not null)
                Page.Text(CodesLeft, y, isShort ? Join(codes.Product, codes.Unit) : codes.Product, 9.5, Ink);
            if (codes is not null && !isShort)
                Page.Text(CodesLeft, y + 12, Join(codes.Unit, codes.UnitName), 8.5, Soft);
            Page.Text(400, y, "1", 10, Ink, align: SheetAlign.Right);
            Page.Text(484, y, Amount(line.Net), 10, Ink, align: SheetAlign.Right);
            Page.Text(Right, y, Amount(line.Net), 10, Ink, align: SheetAlign.Right);
            _y += height;
            Page.Shape(SheetPath.Box(Left, _y, Wide, .6), Hair);
        }

        private void Sums()
        {
            var taxes = print.Document.Taxes;
            if (_y + 79 + taxes.Count * 19 > CloseEnd)
                Continue();

            _y += 16;
            var top = _y;
            Sum(InvoicingTexts.Get("UiNet"), print.Document.Net);
            foreach (var tax in taxes)
                Sum($"{InvoicingTexts.Get(tax.Kind == TaxKind.LodgingTax ? "UiLodgingTax" : "UiVat")} {tax.Rate.ToString("0.##", Money.Culture)} %", tax.Amount);
            _y += 6;
            Page.Shape(SheetPath.Box(SumsLeft, _y, Right - SumsLeft, 38, 19), _brand);
            Page.Text(SumsLeft + 18, _y + 24, InvoicingTexts.Get("UiTotal"), 12, SheetColor.White, true);
            Page.Text(Right - 16, _y + 25, Amount(print.Document.Total), 16, SheetColor.White, true, SheetAlign.Right);
            var bottom = _y + 38;

            if (print.Rules is { } rules)
            {
                Page.Text(Left, top + 11, InvoicingTexts.Get("UiPdfWords"), 9, Soft);
                _y = top + 12;
                Lines(Left, SumsLeft - Left - 20, rules.InWords(print.Document.Total, print.Currency), 10, Ink);
            }
            _y = Math.Max(_y, bottom);
        }

        private void Sum(string label, decimal amount)
        {
            Page.Text(SumsLeft + 18, _y + 11, label, 10, Soft);
            Page.Text(Right, _y + 11, Amount(amount), 10, Ink, align: SheetAlign.Right);
            _y += 19;
        }

        private void Extras()
        {
            const double column = 236, inset = 18;
            if (print.Extras.Count == 0)
                return;

            var rows = print.Extras.Select(ExtraText).Select(text => Helvetica.Wrap(text, column, 9.5, true)).Chunk(2).ToList();
            var height = 31 + rows.Sum(pair => pair.Max(cell => cell.Count) * 12 + 7);
            if (_y + 22 + height > CloseEnd)
                Continue();

            _y += 22;
            Page.Shape(SheetPath.Box(Left, _y, Wide, height, 16), _brand.Tint(.07));
            Page.Text(Left + inset, _y + 19, InvoicingTexts.Get("UiExtrasTitle"), 9, _brand, true);
            var y = _y + 36;
            foreach (var pair in rows)
            {
                for (var cell = 0; cell < pair.Length; cell++)
                    for (var i = 0; i < pair[cell].Count; i++)
                        Page.Text(Left + inset + cell * (column + 14), y + i * 12, pair[cell][i], 9.5, Ink);
                y += pair.Max(cell => cell.Count) * 12 + 7;
            }
            _y += height;
        }

        private string ExtraText(InvoiceExtra extra) =>
            $"{extra.Label}: {(!string.IsNullOrWhiteSpace(extra.Value) ? extra.Value : print.IsSample ? InvoicingTexts.Get("UiAddendaAskedLong") : "—")}";

        /// <summary>El lugar del QR y los sellos. Mientras no se timbre, dice que es de prueba.</summary>
        private void Fiscal()
        {
            const double side = 88, top = FiscalTop + 20, note = 146;
            if (print.Stamp is { } stamp)
            {
                Stamped(stamp);
                return;
            }
            Page.Shape(SheetPath.Box(Left, FiscalTop, Wide, .8), Hair);
            Page.Shape(SheetPath.Box(Left, top, side, side, 18), null, _brand.Tint(.45), dashed: true);
            Page.Text(Left + side / 2, top + 48, "QR", 10, Soft, align: SheetAlign.Center);
            Page.Shape(SheetPath.Box(note, top, Right - note, side, 18), Warn, WarnEdge);
            Page.Text(note + 20, top + 32, TestMark, 13, WarnInk, true);
            _y = top + 36;
            Lines(note + 20, Right - note - 40, InvoicingTexts.Get(print.Rules is null || print.IsSample ? "UiPreviewStamp" : $"UiPdfTestNote_{print.Country}"), 9.5, WarnInk);
        }

        /// <summary>El QR, el folio fiscal y los sellos.</summary>
        private void Stamped(StampFacts stamp)
        {
            const double side = 96, left = 142, size = 5.2, step = 6.1;
            Page.Shape(SheetPath.Box(Left, FiscalTop, Wide, .8), Hair);
            Page.Shape(QrPath(stamp.CheckUrl, Left - 4, FiscalTop + 10, side), Ink);
            Page.Text(left, FiscalTop + 16, $"{InvoicingTexts.Get("UiFiscalId")}: {stamp.FiscalId}", 8.5, Ink, true);
            if (print.IsTest)
                Page.Text(Right, FiscalTop + 16, TestMark, 7.5, WarnInk, true, SheetAlign.Right);
            Page.Text(left, FiscalTop + 26, Join($"{InvoicingTexts.Get("UiStampedOn")} {stamp.StampedAt.ToString("d MMM yyyy, HH:mm:ss", Money.Culture)}",
                $"{InvoicingTexts.Get("UiPdfIssuerSerial")} {stamp.IssuerSerial}", $"{InvoicingTexts.Get("UiPdfStampSerial")} {stamp.StampSerial}"), 6.5, Soft);

            var y = FiscalTop + 36;
            foreach (var (key, value) in new[] { ("UiPdfIssuerSeal", stamp.IssuerSeal), ("UiPdfStampSeal", stamp.StampSeal), ("UiPdfOriginal", stamp.Original) })
            {
                Page.Text(left, y, InvoicingTexts.Get(key), 6, _brand, true);
                foreach (var line in Helvetica.Wrap(value, Right - left, size))
                    Page.Text(left, y += step, line, size, Soft);
                y += 8;
            }
        }

        /// <summary>Los cuadros oscuros del QR, juntando los que van seguidos.</summary>
        private static SheetPath QrPath(string text, double x, double y, double side)
        {
            var layout = BrandQr.Layout(text, withLogo: false);
            var (cell, path) = (side / layout.Size, new SheetPath());
            for (var row = 0; row < layout.Size; row++)
                for (var column = 0; column < layout.Size; column++)
                {
                    var start = column;
                    while (column < layout.Size && layout.IsDark(column, row))
                        column++;
                    if (column > start)
                        path.Move(x + start * cell, y + row * cell).Line(x + column * cell, y + row * cell).Line(x + column * cell, y + (row + 1) * cell).Line(x + start * cell, y + (row + 1) * cell).Close();
                }
            return path;
        }

        /// <summary>El cierre de cada hoja, cuando ya se sabe cuántas son.</summary>
        private void Feet()
        {
            var thanks = Helvetica.Wrap(print.Brand.Settings.TicketFooter, 330, 9.5, true).Take(2).ToList();
            var contact = Helvetica.Wrap(print.Brand.Settings.TicketContact, 330, 8.5).Take(2).Where(line => line.Length > 0).ToList();
            for (var i = 0; i < _sheet.Pages.Count; i++)
            {
                var page = _sheet.Pages[i];
                var y = 752 - (thanks.Count + contact.Count - 1) * 11.5;
                foreach (var (text, isThanks) in thanks.Select(t => (t, true)).Concat(contact.Select(t => (t, false))))
                {
                    page.Text(Left, y, text, isThanks ? 9.5 : 8.5, isThanks ? Ink : Soft, isThanks);
                    y += 11.5;
                }
                if (i < _sheet.Pages.Count - 1 && print.IsTest)
                    page.Text(Right, 738, TestMark, 8.5, WarnInk, true, SheetAlign.Right);
                page.Text(Right, 752, InvoicingTexts.Get("UiPdfPage", i + 1, _sheet.Pages.Count), 8.5, Soft, align: SheetAlign.Right);
                page.Shape(new SheetPath().Move(0, 792).Line(0, 772).Curve(130, 756, 268, 790, 410, 780).Curve(480, 775, 566, 762, 612, 766).Line(612, 792).Close(), _brand.Tint(.2));
                page.Shape(new SheetPath().Move(0, 792).Line(0, 781).Curve(130, 767, 268, 798, 410, 788).Curve(480, 783, 566, 772, 612, 776).Line(612, 792).Close(), _brand);
            }
        }

        private void Continue()
        {
            Page.Text(Right, _y + 17, InvoicingTexts.Get("UiPdfContinues", _sheet.Pages.Count + 1), 9, Soft, align: SheetAlign.Right);
            _sheet.AddPage();
            Page.Shape(new SheetPath().Move(392, 0).Curve(440, 10, 452, 52, 508, 56).Curve(548, 59, 584, 54, 612, 47).Line(612, 0).Close(), _brand.Tint(.2));
            Page.Shape(new SheetPath().Move(420, 0).Curve(464, 9, 474, 42, 524, 45).Curve(558, 47, 588, 43, 612, 37).Line(612, 0).Close(), _brand);
            Page.Text(Left, 46, Helvetica.Wrap(print.PropertyName, 360, 13, true)[0], 13, Ink, true);
            Page.Text(Left, 61, Helvetica.Wrap(Join(print.Title, To.Name, print.IssuedOn.ToString("d MMM yyyy", Money.Culture)), 440, 9)[0], 9, Soft);
            _y = 84;
        }

        /// <summary>Un texto en los renglones que haga falta, hacia abajo.</summary>
        private void Lines(double x, double width, string text, double size, SheetColor color, bool bold = false)
        {
            if (text.Length == 0)
                return;
            foreach (var part in Helvetica.Wrap(text, width, size, bold))
                Page.Text(x, _y += size * (bold ? 1.1 : 1.4), part, size, color, bold);
        }

        private string Amount(decimal amount) => Money.FormatExact(amount, print.Currency);

        private static string OrDash(string text) => text.Length > 0 ? text : "—";
    }
}
