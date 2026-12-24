using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xiaoqi;

class KittyPreview
{
    [STAThread]
    static void Main()
    {
        DrawingVisual canvas = new DrawingVisual();
        int width = 900, height = 668;
        using (DrawingContext c = canvas.RenderOpen())
        {
            c.DrawRectangle(new SolidColorBrush(Color.FromRgb(241, 247, 235)), null, new Rect(0, 0, width, height));
            c.DrawRectangle(new SolidColorBrush(Color.FromRgb(61, 91, 81)), null, new Rect(632, 0, 268, height));
            for (int a = 0; a < 4; a++)
                for (int p = 0; p < 4; p++)
                {
                    ImageSource source = Kitty.Draw(p, a, false);
                    if (!source.IsFrozen || source.Width != 48 || source.Height != 48 ||
                        source != Kitty.Draw(p, a, false))
                        throw new Exception("Invalid source");
                    c.DrawImage(source, new Rect(6 + 156 * p, 8 + 164 * a, 144, 144));
                    c.DrawImage(source, new Rect(642 + p * 64, 28 + a * 64, 48, 48));
                    c.DrawImage(Kitty.Draw(p, a, true), new Rect(642 + p * 64, 300 + a * 64, 48, 48));
                }
            for (int i = 0; i < 3; i++)
                c.DrawImage(Kitty.Draw(i, i, false), new Rect(636 + i * 88, 560, 88, 88));
        }
        RenderTargetBitmap output = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        output.Render(canvas);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(output));
        using (FileStream f = File.Create("KittyPreview.png")) encoder.Save(f);
        Console.WriteLine("Rendered all 32 sprite variations.");
    }
}
