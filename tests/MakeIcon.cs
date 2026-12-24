using System;
using System.Windows.Media.Imaging;
using System.IO;
using Xiaoqi;

class MakeIcon
{
    [STAThread]
    public static void Main()
    {
        using(var writer=new BinaryWriter(File.Create("art/Kitty.ico")))
        using(var png=new MemoryStream())
        {
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create((BitmapSource)Kitty.Draw(0,0,false)));
            encoder.Save(png);
            writer.Write(new byte[]{0,0,1,0,1,0,144,144,0,0,1,0,32,0});
            writer.Write((int)png.Length);
            writer.Write(22);
            writer.Write(png.ToArray());
        }
    }
}
