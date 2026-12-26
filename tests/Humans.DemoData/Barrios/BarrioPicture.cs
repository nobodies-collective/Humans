using ImageMagick;
using ImageMagick.Drawing;

namespace Humans.DemoData.Barrios;

/// <summary>Draws a barrio in a field: hills, tents, a big shade and a string of lights. No two look the same.</summary>
internal static class BarrioPicture
{
    private const int Width = 1200;
    private const int Height = 675;
    private const int Ground = 470;

    private static readonly (string Top, string Bottom, string Hills, string Grass, string Sun)[] Skies =
    [
        ("#2b2d5b", "#f4845f", "#5b3a5e", "#c98b4b", "#ffd27d"),
        ("#7ec8e3", "#fdf1d6", "#8fae8b", "#d9bf77", "#fff3b0"),
        ("#0b132b", "#3a506b", "#1c2541", "#4f4a3a", "#f1f1e6"),
        ("#f7b267", "#f4e3b2", "#b56b45", "#d7a86e", "#ffffff"),
        ("#51355a", "#e08dac", "#3d2645", "#9c6644", "#ffe5d4"),
    ];

    private static readonly string[] Cloths = ["#e63946", "#f1faee", "#a8dadc", "#457b9d", "#f4a261", "#2a9d8f", "#e9c46a", "#9d4edd", "#ff8fab"];

    public static byte[] Draw(int number)
    {
        var sky = Skies[number % Skies.Length];
        var isNight = number % Skies.Length == 2;
        using var image = new MagickImage($"gradient:{sky.Top}-{sky.Bottom}", new MagickReadSettings { Width = Width, Height = Ground + 40 });
        image.BackgroundColor = new MagickColor(sky.Grass);
        image.Extent(Width, Height, Gravity.North);

        var drawing = new Drawables().StrokeWidth(0).StrokeColor(MagickColors.Transparent);
        double sun = 180 + number * 173 % 840;
        drawing.FillColor(new MagickColor(sky.Sun)).Ellipse(sun, isNight ? 110 : 190, 46, 46, 0, 360);
        if (isNight)
        {
            for (var star = 0; star < 90; star++)
                drawing.Ellipse(Scatter(star * 2 + number, Width), Scatter(star * 2 + number + 1000, 330), 1 + star % 3 * 0.5, 1 + star % 3 * 0.5, 0, 360);
        }

        drawing.FillColor(new MagickColor(sky.Hills))
            .Ellipse(200, Ground + 60, 460, 150, 180, 360)
            .Ellipse(820, Ground + 70, 560, 210, 180, 360)
            .FillColor(new MagickColor(sky.Grass)).Rectangle(0, Ground, Width, Height);

        for (var i = 0; i < 5; i++)
            Tent(drawing, 130 + i * 235 + (number * 37 + i * 53) % 70, Ground + 22 + (number + i) % 3 * 12, 62 + (number * 3 + i * 17) % 34, Cloth(number + i * 4));
        if (number % 3 == 1)
            Dome(drawing, 420 + number * 67 % 330, Ground + 140, Cloth(number * 2 + 1));
        else
            Shade(drawing, 420 + number * 67 % 330, Ground + 130, Cloth(number * 2 + 1), Cloth(number * 2 + 6));
        Lights(drawing, number);

        drawing.Draw(image);
        image.Format = MagickFormat.Jpeg;
        image.Quality = 88;
        return image.ToByteArray();
    }

    private static void Tent(IDrawables<byte> drawing, double x, double y, double size, string cloth) => drawing
        .FillColor(new MagickColor(cloth)).Polygon(new PointD(x - size, y), new PointD(x, y - size * 1.25), new PointD(x + size, y))
        .FillColor(new MagickColor("#2a2230")).Polygon(new PointD(x - size * 0.24, y), new PointD(x, y - size * 0.72), new PointD(x + size * 0.24, y));

    /// <summary>The place where a barrio eats, sits and talks: striped cloth on poles, with cushions below.</summary>
    private static void Shade(IDrawables<byte> drawing, double x, double y, string light, string dark)
    {
        const int stripes = 8;
        const double wide = 300;
        drawing.StrokeColor(new MagickColor("#3b2f2f")).StrokeWidth(7)
            .Line(x - wide + 12, y - 150, x - wide + 12, y + 20).Line(x + wide - 12, y - 150, x + wide - 12, y + 20).Line(x, y - 215, x, y + 20)
            .StrokeColor(MagickColors.Transparent).StrokeWidth(0);
        for (var i = 0; i < stripes; i++)
        {
            var (left, right) = (x - wide + i * wide * 2 / stripes, x - wide + (i + 1) * wide * 2 / stripes);
            drawing.FillColor(new MagickColor(i % 2 == 0 ? light : dark)).Polygon(
                new PointD(left, y - 140), new PointD(x + (left - x) * 0.12, y - 225),
                new PointD(x + (right - x) * 0.12, y - 225), new PointD(right, y - 140));
        }

        for (var i = 0; i < 6; i++)
            drawing.FillColor(new MagickColor(Cloths[(i * 2 + stripes) % Cloths.Length])).Ellipse(x - 210 + i * 84, y + 18, 34, 13, 0, 360);
    }

    /// <summary>A frame of triangles, a third of them covered with cloth.</summary>
    private static void Dome(IDrawables<byte> drawing, double x, double y, string cloth)
    {
        const int sides = 8;
        PointD At(int ring, double step)
        {
            var (angle, up) = (Math.PI * step / sides, ring * Math.PI / 8);
            return new(x - Math.Cos(angle) * 230 * Math.Cos(up), y - Math.Sin(up) * 215 - Math.Sin(angle) * 26 * Math.Cos(up));
        }

        drawing.FillColor(new MagickColor("#2a223055")).Ellipse(x, y, 236, 215, 180, 360)
            .StrokeColor(new MagickColor("#f4efe6")).StrokeWidth(4);
        for (var ring = 0; ring < 4; ring++)
        {
            for (var step = 0; step < sides; step++)
            {
                drawing.FillColor((step + ring) % 3 == 0 ? new MagickColor(cloth) : MagickColors.Transparent)
                    .Polygon(At(ring, step), At(ring, step + 1), At(ring + 1, step + 0.5));
            }
        }

        drawing.StrokeColor(MagickColors.Transparent).StrokeWidth(0);
    }

    private static void Lights(IDrawables<byte> drawing, int number)
    {
        for (var i = 0; i <= 24; i++)
        {
            var x = i * 50d;
            var y = 330 + Math.Abs(Math.Sin(x / 200 * Math.PI)) * 46 + number % 4 * 6;
            drawing.FillColor(new MagickColor(i % 3 == 0 ? "#ffef9f" : i % 3 == 1 ? "#ffd166" : "#fff8e7")).Ellipse(x, y, 7, 7, 0, 360);
        }
    }

    /// <summary>Always the same for one number, and without a pattern anybody sees.</summary>
    private static double Scatter(int number, int below)
    {
        var x = Math.Sin(number * 12.9898) * 43758.5453;
        return (x - Math.Floor(x)) * below;
    }

    private static string Cloth(int number) => Cloths[number % Cloths.Length];
}
