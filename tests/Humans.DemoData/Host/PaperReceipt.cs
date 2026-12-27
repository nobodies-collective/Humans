using System.Globalization;
using System.Text;
using ImageMagick;
using ImageMagick.Drawing;
using NodaTime;

namespace Humans.DemoData.Host;

/// <summary>Receipts people attach to what they spent: a readable PDF, or a photo of one.</summary>
internal static class PaperReceipt
{
    private const int Width = 300;
    private const int Height = 420;

    public static byte[] Print(string shop, LocalDate date, IReadOnlyList<(string Text, decimal Amount)> rows, string title = "FACTURA SIMPLIFICADA")
    {
        var page = new StringBuilder();
        var y = Height - 40;
        void Write(string text, int x, int size, bool isBold = false) => page.Append(CultureInfo.InvariantCulture,
            $"BT /{(isBold ? "B" : "F")} {size} Tf {x} {y} Td ({Escape(text)}) Tj ET\n");
        void Row(string text, decimal amount, bool isBold = false)
        {
            Write(text.Length > 34 ? text[..33] + "…" : text, 24, 10, isBold);
            Write(Euro(amount), Width - 84, 10, isBold);
            y -= 18;
        }

        Write(shop, 24, 14, isBold: true);
        y -= 20;
        Write(title, 24, 8);
        y -= 14;
        Write(date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), 24, 8);
        y -= 30;
        foreach (var (text, amount) in rows)
            Row(text, amount);
        y -= 8;
        Row("TOTAL", rows.Sum(r => r.Amount), isBold: true);
        y -= 20;
        Write("Gracias por su compra", 24, 8);
        return Pdf(page.ToString());
    }

    /// <summary>Too blurred to read, as such photos are. No text, because not every machine has a font to draw it with.</summary>
    public static byte[] Photograph(int number)
    {
        using var image = new MagickImage(new MagickColor(number % 2 == 0 ? "#8a6f57" : "#5d6b73"), 480, 640);
        var drawing = new Drawables().StrokeWidth(0)
            .FillColor(new MagickColor("#f7f5ef")).Rectangle(110, 50, 370, 600)
            .FillColor(new MagickColor("#55534f")).Rectangle(160, 85, 320, 105);
        for (var row = 0; row < 6 + number % 5; row++)
        {
            var y = 160 + row * 34;
            drawing.FillColor(new MagickColor("#8d8a84"))
                .Rectangle(135, y, 215 + (number + row) * 37 % 70, y + 9)
                .Rectangle(312, y, 345, y + 9);
        }

        drawing.FillColor(new MagickColor("#3a3835")).Rectangle(135, 545, 200, 560).Rectangle(285, 545, 345, 560);
        drawing.Draw(image);
        image.Rotate(number % 7 - 3);
        image.Blur(0, 1.5);
        image.Format = MagickFormat.Jpeg;
        return image.ToByteArray();
    }

    private static string Euro(decimal amount) => $"{amount.ToString("0.00", CultureInfo.InvariantCulture)} €";

    private static string Escape(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal)
        .Replace("€", "\\200", StringComparison.Ordinal).Replace("…", "\\205", StringComparison.Ordinal);

    /// <summary>The smallest file every reader opens: one page in the two fonts each of them has.</summary>
    private static byte[] Pdf(string page)
    {
        const string font = "/Type /Font /Subtype /Type1 /Encoding /WinAnsiEncoding /BaseFont";
        string[] parts =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            string.Create(CultureInfo.InvariantCulture, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Width} {Height}] /Contents 4 0 R /Resources << /Font << /F 5 0 R /B 6 0 R >> >> >>"),
            string.Create(CultureInfo.InvariantCulture, $"<< /Length {page.Length} >>\nstream\n{page}endstream"),
            $"<< {font} /Helvetica >>",
            $"<< {font} /Helvetica-Bold >>",
        ];
        var file = new StringBuilder("%PDF-1.4\n");
        var starts = new List<int>();
        for (var i = 0; i < parts.Length; i++)
        {
            starts.Add(file.Length);
            file.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{parts[i]}\nendobj\n");
        }

        var index = file.Length;
        file.Append(CultureInfo.InvariantCulture, $"xref\n0 {parts.Length + 1}\n0000000000 65535 f \n");
        foreach (var start in starts)
            file.Append(CultureInfo.InvariantCulture, $"{start:0000000000} 00000 n \n");
        file.Append(CultureInfo.InvariantCulture, $"trailer << /Size {parts.Length + 1} /Root 1 0 R >>\nstartxref\n{index}\n%%EOF\n");
        // One byte a character, so the lengths above are right.
        return Encoding.Latin1.GetBytes(file.ToString());
    }
}
