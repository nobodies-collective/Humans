using ImageMagick;
using ImageMagick.Drawing;

namespace Humans.DemoData.People;

/// <summary>Draws a simple face, so profile pictures look like people without being anybody.</summary>
internal static class Portrait
{
    private const int Size = 400;

    private static readonly string[] Backgrounds = ["#f4c95d", "#7fb7be", "#e4959e", "#9bc53d", "#b8a1d9", "#f2a65a", "#5c80bc", "#d8d2e1"];
    private static readonly string[] Skins = ["#f6d5b8", "#e8b48c", "#c98a5e", "#8d5a3a", "#5c3a26"];
    private static readonly string[] Hairs = ["#2b1d14", "#6b4226", "#d9a441", "#a63c2c", "#e85d9e", "#3aa6a0", "#e6e6e6"];
    private static readonly string[] Shirts = ["#22333b", "#c8553d", "#588b8b", "#ffd5c2", "#4f5d75", "#8a5a83"];

    public static byte[] Draw(int number)
    {
        var skin = new MagickColor(Pick(Skins, number * 3));
        var hair = new MagickColor(Pick(Hairs, number * 5 + 1));
        using var image = new MagickImage(new MagickColor(Pick(Backgrounds, number)), Size, Size);
        var drawing = new Drawables().StrokeWidth(0);

        if (number % 3 == 0)
            drawing.FillColor(hair).RoundRectangle(105, 110, 295, 330, 80, 80);
        drawing
            .FillColor(new MagickColor(Pick(Shirts, number * 7))).Ellipse(200, 420, 150, 120, 0, 360)
            .FillColor(skin).Rectangle(172, 250, 228, 320)
            .FillColor(skin).Ellipse(200, 195, 78, 92, 0, 360)
            .FillColor(hair).Ellipse(200, 150, 84, 60, 180, 360);
        if (number % 4 == 1)
            drawing.FillColor(hair).Ellipse(200, 82, 34, 30, 0, 360);
        if (number % 5 == 2)
            drawing.FillColor(hair).Ellipse(200, 262, 48, 34, 0, 360);
        drawing
            .FillColor(new MagickColor("#22222a")).Circle(170, 195, 178, 195).Circle(230, 195, 238, 195)
            .FillColor(new MagickColor("#a8443f")).Ellipse(200, 238, 24, 12, 0, 180);
        if (number % 6 == 3)
        {
            drawing.FillColor(MagickColors.Transparent).StrokeColor(new MagickColor("#22222a")).StrokeWidth(6)
                .Circle(168, 195, 192, 195).Circle(232, 195, 256, 195).Line(192, 195, 208, 195);
        }

        drawing.Draw(image);
        image.Format = MagickFormat.Png;
        return image.ToByteArray();
    }

    private static string Pick(string[] from, int number) => from[number % from.Length];
}
