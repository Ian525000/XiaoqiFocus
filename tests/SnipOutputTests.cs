using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xiaoqi
{
    // Only in-memory synthetic pixels and one temporary test file.
    // Never call the system clipboard, the desktop capture API or a visible window.
    public static class SnipOutputTests
    {
        static int checks;
        static void Check(bool ok,string where)
        {
            if(!ok)throw new InvalidOperationException(where);
            checks++;
        }

        static BitmapSource Picture(int w,int h,PixelFormat format)
        {
            byte[] raw=new byte[w*h*4];
            for(int i=0;i<w*h;i++)
            {
                raw[i*4+0]=(byte)(i%251);
                raw[i*4+1]=(byte)(255-i%101);
                raw[i*4+2]=(byte)(i%201);
                raw[i*4+3]=format==PixelFormats.Bgr32?(byte)0:(byte)255;
            }
            var source=BitmapSource.Create(w,h,96,96,format,null,raw,w*4);
            source.Freeze();
            return source;
        }

        static void CheckPng(Stream data,BitmapSource original)
        {
            var decoded=new PngBitmapDecoder(data,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
            Check(decoded.PixelWidth==original.PixelWidth&&decoded.PixelHeight==original.PixelHeight,"PNG dimensions");
            var pixels=new FormatConvertedBitmap(decoded,PixelFormats.Bgra32,null,0);
            byte[] bytes=new byte[decoded.PixelWidth*decoded.PixelHeight*4];
            pixels.CopyPixels(bytes,decoded.PixelWidth*4,0);
            for(int i=0;i<bytes.Length/4;i++)
                Check(bytes[4*i]==i%251&&bytes[4*i+1]==255-i%101&&bytes[4*i+2]==i%201&&bytes[4*i+3]==255,"PNG color and opacity");
        }

        static void TransferTest(BitmapSource image)
        {
            bool sent=false;
            SnipOutput.Transfer(image,package=>{
                Check(package.GetDataPresent("PNG",false)&&package.ContainsImage(),"PNG and standard bitmap formats");
                var png=package.GetData("PNG",false) as MemoryStream;
                Check(png!=null&&png.Position==0,"readable PNG at start");
                CheckPng(png,image);
                var bitmap=(System.Drawing.Bitmap)package.GetImage();
                Check(bitmap.Width==image.PixelWidth&&bitmap.Height==image.PixelHeight,"standard bitmap dimensions");
                for(int y=0;y<bitmap.Height;y++)
                    for(int x=0;x<bitmap.Width;x++)
                    {
                        int i=y*bitmap.Width+x;
                        var c=bitmap.GetPixel(x,y);
                        Check(c.A==255&&c.R==i%201&&c.G==255-i%101&&c.B==i%251,"standard bitmap color and opacity");
                    }
                sent=true;
            });
            Check(sent,"delivery invoked");
            try { SnipOutput.Transfer(image,package=>{throw new IOException("simulated clipboard contention");}); }
            catch(IOException) {sent=false;}
            Check(!sent,"clipboard failure propagates");
        }

        static void SaveTest(string folder,BitmapSource first,BitmapSource second)
        {
            string path=Path.Combine(folder,"截图测试.png");
            try
            {
                SnipOutput.WritePng(path,first);
                using(var input=File.OpenRead(path))CheckPng(input,first);
                byte[] before=File.ReadAllBytes(path);
                bool failed=false;
                using(var locked=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                {
                    try{SnipOutput.WritePng(path,second);}
                    catch(IOException){failed=true;}
                    catch(UnauthorizedAccessException){failed=true;}
                }
                Check(failed&&before.SequenceEqual(File.ReadAllBytes(path)),"blocked overwrite protects original");
                Check(Directory.GetFiles(folder).Length==1,"clean up on failure");
                SnipOutput.WritePng(path,second);
                using(var input=File.OpenRead(path))CheckPng(input,second);
                Check(Directory.GetFiles(folder).Length==1,"clean up on success");
            }
            finally {File.Delete(path);}
        }

        static void BoundsTest()
        {
            foreach(var area in new[]{new Rect(0,0,1920,1040),new Rect(-1536,-300,1536,864),new Rect(0,0,150,90)})
            foreach(var center in new[]{new Point(-4000,-500),new Point(4500,5000),new Point(600,400)})
            foreach(var size in new[]{new Size(1,1),new Size(432,225),new Size(15000,9000),new Size(1,1800)})
            {
                var bounds=SnipOutput.FitPin(area,center,size.Width,size.Height);
                Check(area.Contains(bounds)&&bounds.Width>=Math.Min(158,area.Width)&&bounds.Height>=Math.Min(66,area.Height),"pin frame inside work area");
            }
        }

        [STAThread]
        public static int Main()
        {
            string folder=Path.Combine(Path.GetTempPath(),"xqo-"+Guid.NewGuid().ToString("N").Substring(0,12));
            Directory.CreateDirectory(folder);
            try
            {
                var first=Picture(17,13,PixelFormats.Bgr32);
                var second=Picture(14,9,PixelFormats.Pbgra32);
                TransferTest(first);
                TransferTest(second);
                SaveTest(folder,first,second);
                BoundsTest();
                Console.WriteLine("SnipOutput: "+checks+" checks passed (synthetic PNG, bitmap, receipt, overwrite protection, pin layout).");
                return 0;
            }
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            finally {Directory.Delete(folder,false);}
        }
    }
}
