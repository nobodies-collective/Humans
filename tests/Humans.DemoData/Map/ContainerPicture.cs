using ImageMagick;
using ImageMagick.Drawing;

namespace Humans.DemoData.Map;

/// <summary>Draws a shipping container in a field: closed, open with boxes in it, or the empty spot it goes on.</summary>
internal static class ContainerPicture
{
    private const int Width = 1200;
    private const int Height = 800;
    private const int Ground = 600;

    private static readonly (string Body, string Rib, string Door)[] Paints =
    [
        ("#b5482f", "#93361f", "#a03f28"),
        ("#2f6690", "#234f71", "#295a80"),
        ("#3a7d44", "#2b6033", "#336f3c"),
        ("#d9a441", "#b98528", "#c89335"),
        ("#8d99ae", "#6f7b90", "#7e8aa0"),
    ];

    private static readonly string[] Boxes = ["#c9a26b", "#b98b50", "#e0c090", "#5c7c8a", "#d66853", "#7a9e7e"];

    /// <summary>Every third picture of a container shows it open.</summary>
    public static byte[] Draw(int container, int picture)
    {
        var paint = Paints[container % Paints.Length];
        return Save(drawing =>
        {
            const double left = 170, right = 1030, top = 250;
            drawing.FillColor(new MagickColor("#00000033")).Ellipse(600, Ground + 14, 470, 22, 0, 360)
                .FillColor(new MagickColor(paint.Body)).Rectangle(left, top, right, Ground);
            if (picture % 3 == 1)
            {
                Inside(drawing, container * 5 + picture, left + 40, top + 40, right - 40);
                return;
            }

            for (var x = left + 18; x < right - 210; x += 36)
                drawing.FillColor(new MagickColor(paint.Rib)).Rectangle(x, top + 26, x + 14, Ground - 26);
            drawing.FillColor(new MagickColor(paint.Door)).Rectangle(right - 200, top + 14, right - 12, Ground - 14)
                .FillColor(new MagickColor(paint.Rib)).Rectangle(right - 108, top + 14, right - 104, Ground - 14);
            foreach (var bar in new[] { 170, 130, 82, 42 })
                drawing.FillColor(new MagickColor("#e8e8e8")).Rectangle(right - bar, top + 24, right - bar + 7, Ground - 24);
        }, container * 3 + picture);
    }

    /// <summary>Four stakes and a rope where the container will stand.</summary>
    public static byte[] DrawSpot(int container) => Save(drawing =>
    {
        PointD[] stakes = [new(330, 640), new(860, 620), new(980, 720), new(280, 745)];
        drawing.FillColor(new MagickColor("#ffffff22")).Polygon(stakes)
            .FillColor(MagickColors.Transparent).StrokeColor(new MagickColor("#f7f3e3")).StrokeWidth(5).Polygon(stakes)
            .StrokeWidth(0).StrokeColor(MagickColors.Transparent);
        foreach (var stake in stakes)
            drawing.FillColor(new MagickColor("#e4572e")).Rectangle(stake.X - 6, stake.Y - 74, stake.X + 6, stake.Y);
    }, container * 3 + 2);

    private static void Inside(IDrawables<byte> drawing, int number, double left, double top, double right)
    {
        drawing.FillColor(new MagickColor("#241d1a")).Rectangle(left, top, right, Ground - 16)
            .FillColor(new MagickColor("#4a3a30")).Rectangle(left, Ground - 40, right, Ground - 16);
        var i = number;
        for (var x = left + 14; x < right - 90; i++)
        {
            double wide = 74 + i * 29 % 62;
            var floor = Ground - 40d;
            for (var high = 0; high < 1 + (i * 7 + number) % 3; high++)
            {
                double tall = 56 + (i * 13 + high * 31) % 34;
                drawing.FillColor(new MagickColor(Boxes[(i * 5 + high * 2) % Boxes.Length])).Rectangle(x, floor - tall, Math.Min(x + wide, right - 12), floor)
                    .FillColor(new MagickColor("#00000022")).Rectangle(x, floor - tall / 2 - 4, Math.Min(x + wide, right - 12), floor - tall / 2 + 4);
                floor -= tall + 3;
            }

            x += wide + 9;
        }
    }

    private static byte[] Save(Action<IDrawables<byte>> draw, int number)
    {
        using var image = new MagickImage("gradient:#8fc7de-#f3ead2", new MagickReadSettings { Width = Width, Height = Ground - 60 });
        image.BackgroundColor = new MagickColor("#d8c389");
        image.Extent(Width, Height, Gravity.North);
        var drawing = new Drawables().StrokeWidth(0).StrokeColor(MagickColors.Transparent);
        drawing.FillColor(new MagickColor("#9db48c"))
            .Ellipse(180 + number * 97 % 400, Ground - 50, 420, 70 + number * 23 % 50, 180, 360)
            .Ellipse(780 + number * 61 % 300, Ground - 50, 520, 90 + number * 41 % 60, 180, 360);
        draw(drawing);
        drawing.Draw(image);
        image.Format = MagickFormat.Jpeg;
        image.Quality = 86;
        return image.ToByteArray();
    }
}
