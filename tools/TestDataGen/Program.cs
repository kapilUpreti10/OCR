using System.Drawing;
using System.Drawing.Imaging;

/// <summary>
/// Generates the sample image used by the OCR integration tests.
/// Run from the repository root:
///   dotnet run --project tools/TestDataGen -- output.png
/// </summary>
if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: TestDataGen <output.png>");
    return 1;
}

var output = args[0];

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);

const int width = 640;
const int height = 160;

using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb);
using (var g = Graphics.FromImage(bitmap))
{
    g.Clear(Color.White);
    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

    // Draw a border so the preprocessing contrast-stretch has something to measure.
    using var pen = new Pen(Color.FromArgb(40, 40, 40), 2);
    g.DrawRectangle(pen, 2, 2, width - 5, height - 5);

    using var font = new Font("Segoe UI", 48f, FontStyle.Bold, GraphicsUnit.Pixel);
    var text = "Hello World";
    var size = g.MeasureString(text, font);

    g.DrawString(
        text,
        font,
        Brushes.Black,
        (width - size.Width) / 2f,
        (height - size.Height) / 2f);
}

bitmap.Save(output, ImageFormat.Png);
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");
return 0;