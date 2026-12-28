using ImageMagick;
using ImageMagick.Drawing;

namespace Humans.DemoData.Issues;

/// <summary>Draws a phone with a page on it that went wrong, and a red ring around the spot.</summary>
internal static class PhonePicture
{
    public static byte[] Draw(int number)
    {
        var ink = new MagickColor("#4a3f35");
        var paper = new MagickColor("#fbf7ef");
        var line = new MagickColor("#d9cfbf");
        using var image = new MagickImage(new MagickColor("#2b2622"), 390, 720);
        var drawing = new Drawables().StrokeWidth(0)
            .FillColor(paper).RoundRectangle(14, 14, 376, 706, 28, 28)
            .FillColor(ink).RoundRectangle(34, 48, 190, 66, 6, 6)
            .FillColor(ink).Rectangle(330, 48, 354, 52).Rectangle(330, 56, 354, 60).Rectangle(330, 64, 354, 68);

        for (var row = 0; row < 6; row++)
        {
            var top = 110 + row * 78;
            drawing.FillColor(line).RoundRectangle(34, top, 356, top + 62, 10, 10)
                .FillColor(ink).RoundRectangle(50, top + 14, 110 + (row * 53 + number * 7) % 180, top + 26, 4, 4)
                .FillColor(paper).RoundRectangle(50, top + 38, 200 + (row * 31 + number) % 90, top + 48, 4, 4);
        }

        // One row slid over the next.
        var spot = 188 + number % 3 * 78;
        drawing.FillColor(new MagickColor("#c8553d")).RoundRectangle(176, spot + 34, 372, spot + 78, 10, 10)
            .FillColor(paper).RoundRectangle(214, spot + 50, 334, spot + 62, 4, 4)
            .FillColor(MagickColors.Transparent).StrokeColor(new MagickColor("#d81e1e")).StrokeWidth(7).Ellipse(274, spot + 56, 100, 50, 0, 360);

        drawing.Draw(image);
        image.Format = MagickFormat.Png;
        return image.ToByteArray();
    }
}
