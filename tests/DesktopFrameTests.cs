using System;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using Drawing=System.Drawing;

namespace Xiaoqi
{
    class DesktopFrameTests
    {
        static int checkedCases;
        static void Check(bool success,string context)
        {
            if(!success)throw new Exception(context);
            checkedCases++;
        }
        static BitmapSource DragCrop(DesktopFrame frame,double scale,Point from,Point to,int width,int height)
        {
            BitmapSource output=null;
            var editor=new SnipEditor(frame.Image,true,image=>output=image,null,null,()=>{},scale);
            editor.SetScreens(frame.Screens);
            Check(editor.Press(from,1),"start selection");
            editor.Track(new Point((from.X+to.X)/2,(from.Y+to.Y)/2));
            editor.Release(to);
            Check(output!=null && output.PixelWidth==width && output.PixelHeight==height,
                "physical crop dimensions "+from+" to "+to);
            return output;
        }
        static void CheckPixel(BitmapSource image,int x,int y,Drawing.Color color,string where)
        {
            var pixel=new int[1];
            image.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);
            Check((pixel[0]&0xffffff)==(color.ToArgb()&0xffffff),where);
        }
        static void PointerPath(DesktopFrame frame,Point start,int dx,int steps)
        {
            Point? physical=null;
            int sent=0;
            var editor=new SnipEditor(frame.Image,false,image=>sent++,null,null,()=>{},1.75);
            editor.SetDesktop(frame,()=>physical);
            Check(!editor.PointerDown(1),"ignored unavailable pointer at press");
            physical=start;
            Check(editor.PointerDown(1),"pointer drag starts");
            double left=start.X-frame.Bounds.Left, top=start.Y-frame.Bounds.Top;
            for(int i=1;i<=steps;i++)
            {
                physical=new Point(start.X+dx*i,start.Y+i);
                editor.PointerMove();
                var expected=new Rect(Math.Min(left,left+dx*i),top,Math.Abs(dx*i),i);
                Check(editor.Selection==expected,"unexpected pointer displacement at "+i);
                // Repeated WPF moves after a layout pass must not invalidate it again.
                if(i==1)
                {
                    var size=new Size(editor.Width,editor.Height);
                    editor.Measure(size);editor.Arrange(new Rect(size));
                    editor.PointerMove();
                    Check(editor.IsArrangeValid,"duplicate sample caused another layout");
                }
                physical=null;
                editor.PointerMove();
                Check(editor.Selection==expected,"lost sample moved the drag");
            }
            physical=new Point(start.X+dx*(steps+1),start.Y+steps+1);
            editor.PointerUp();
            var last=editor.Selection;
            Check(last.Width==Math.Abs(dx)*(steps+1) && last.Height==steps+1,"release uses latest sample");
            physical=new Point(frame.Bounds.X+last.Left+(int)last.Width/2,frame.Bounds.Y+last.Top+(int)last.Height/2);
            Check(editor.PointerDown(1),"move selection");
            physical+=new Vector(5,8);
            editor.PointerMove();
            Check(editor.Selection==new Rect(last.X+5,last.Y+8,last.Width,last.Height),"move follows physical delta");
            physical=null;
            editor.PointerUp();
            Check(editor.Selection==last && sent==0,"invalid release restores selection without copying");
            physical=new Point(frame.Bounds.X+last.Right,frame.Bounds.Y+last.Top+(int)last.Height/2);
            Check(editor.PointerDown(1),"resize selection");
            physical+=new Vector(-3,0);
            editor.PointerUp();
            Check(editor.Selection.Width==last.Width-3,"resize tracks physical delta");
            foreach(var screen in frame.Screens)
            {
                physical=new Point(frame.Bounds.Left+screen.Left,frame.Bounds.Top+screen.Top);
                Check(editor.HandleKey(Key.A,ModifierKeys.Control) && editor.Selection==screen,
                    "whole monitor from hardware pointer without a preceding WPF move");
            }
        }
        static void NativePoint(SnipEditor editor,int message,int x,int y)
        {
            bool handled=false;
            var packed=new IntPtr((y<<16)|(x&0xffff));
            editor.ObserveMouseMessage(IntPtr.Zero,message,IntPtr.Zero,packed,ref handled);
            Check(!handled,"WPF should still receive mouse input");
        }
        static void NativeDrag(DesktopFrame frame,int x,int y,int endX,int endY,Rect expected,double scale)
        {
            // A quick drag may already be at the end when the press is dispatched.
            var physical=new Point(endX+frame.Bounds.Left,endY+frame.Bounds.Top);
            var sample=physical;
            int reads=0;
            var editor=new SnipEditor(frame.Image,false,null,null,null,()=>{},scale);
            editor.SetDesktop(frame,()=>{reads++;return sample;});
            NativePoint(editor,0x201,x,y);
            Check(editor.PointerDown(1),"start native drag");
            NativePoint(editor,0x200,endX,endY);
            editor.PointerMove();
            Check(editor.Selection==expected,"native move kept original anchor");
            // Layout reissued moves without new device input. On the second 4K
            // display the same endpoint was then reported as (6268,1370).
            for(int i=0;i<8;i++)
            {
                sample=i%2==0?new Point(6268,1370):physical;
                editor.PointerMove();
                Check(editor.Selection==expected,"preview drift during layout");
            }
            NativePoint(editor,0x202,endX,endY);
            editor.PointerUp();
            Check(editor.Selection==expected && reads==0,"release and preview must match without resampling");
            sample=new Point(frame.Bounds.Left+frame.Screens[0].Left+1,frame.Bounds.Top+frame.Screens[0].Top+1);
            Check(editor.HandleKey(Key.A,ModifierKeys.Control) && editor.Selection==frame.Screens[0] && reads==1,
                "keyboard selects current monitor, not last drag position");
        }
        static void Dual4K()
        {
            // A 175% primary and a 200% secondary must each keep all 3840x2160 pixels.
            // The final pointer position is the last addressable pixel, not one past it.
            BitmapSource image;
            using(var bitmap=new Drawing.Bitmap(7680,2160,Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                bitmap.SetPixel(0,0,Drawing.Color.Purple);
                bitmap.SetPixel(3839,1080,Drawing.Color.Red);
                bitmap.SetPixel(3840,1080,Drawing.Color.Blue);
                bitmap.SetPixel(3840,0,Drawing.Color.Green);
                bitmap.SetPixel(7679,0,Drawing.Color.Gold);
                bitmap.SetPixel(3840,2159,Drawing.Color.Cyan);
                bitmap.SetPixel(7679,2159,Drawing.Color.Magenta);
                image=DesktopFrame.FreezeBitmap(bitmap);
            }
            var primary=new Drawing.Rectangle(0,0,3840,2160);
            var secondary=new Drawing.Rectangle(3840,0,3840,2160);
            var frame=new DesktopFrame(Drawing.Rectangle.Union(primary,secondary),new[]{primary,secondary},image);
            NativeDrag(frame,4655,644,6615,1566,new Rect(4655,644,1960,922),1.75);
            NativeDrag(frame,6615,1566,4655,644,new Rect(4655,644,1960,922),1.75);
            NativeDrag(frame,1918,320,5758,1599,new Rect(1918,320,3840,1279),1.75);
            PointerPath(frame,new Point(5030,520),1,512);
            PointerPath(frame,new Point(6950,740),-2,320);
            PointerPath(frame,new Point(4020,150),-1,512);
            PointerPath(frame,new Point(3632,150),4,160);
            Check(frame.Screens.Length==2 && frame.Screens[1]==new Rect(3840,0,3840,2160),"entire secondary monitor");
            var right=DragCrop(frame,2,new Point(3840,0),new Point(7679,2159),3840,2160);
            CheckPixel(right,0,0,Drawing.Color.Green,"secondary top left");
            CheckPixel(right,3839,0,Drawing.Color.Gold,"secondary top right");
            CheckPixel(right,0,2159,Drawing.Color.Cyan,"secondary bottom left");
            CheckPixel(right,3839,2159,Drawing.Color.Magenta,"secondary last pixel");
            var both=DragCrop(frame,1.75,new Point(7679,2159),new Point(0,0),7680,2160);
            CheckPixel(both,0,0,Drawing.Color.Purple,"desktop first pixel");
            CheckPixel(both,3839,1080,Drawing.Color.Red,"left of seam");
            CheckPixel(both,3840,1080,Drawing.Color.Blue,"right of seam");
            CheckPixel(both,7679,2159,Drawing.Color.Magenta,"desktop last pixel");
            // Use the edit mode for the other directions so no extra 4K bitmaps are copied.
            foreach(int left in new[]{0,3840})
            foreach(bool reverse in new[]{false,true})
            {
                var editor=new SnipEditor(image,false,null,null,null,()=>{},1.75);
                editor.SetScreens(frame.Screens);
                var start=new Point(left,0);
                var last=new Point(left+3839,2159);
                Check(editor.Press(reverse?last:start,1),"press at monitor corner");
                editor.Track(new Point(left+1920,1080));
                editor.Release(reverse?start:last);
                Check(editor.Selection==new Rect(left,0,3840,2160),
                    "include final column and row, left="+left+", reverse="+reverse);
            }
        }
        [STAThread]
        public static int Main()
        {
            try
            {
                // Synthetic pixels exercise the production GDI -> WPF conversion without
                // taking a screenshot of the person building the application.
                BitmapSource raw;
                using(var test=new Drawing.Bitmap(1212,710,System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                {
                    using(var paint=Drawing.Graphics.FromImage(test))
                    {
                        paint.Clear(Drawing.Color.LightYellow);
                        paint.FillRectangle(Drawing.Brushes.Crimson,143,25,53,24);
                        paint.FillRectangle(Drawing.Brushes.RoyalBlue,905,26,34,91);
                    }
                    test.SetPixel(905,109,Drawing.Color.Orange);
                    raw=DesktopFrame.FreezeBitmap(test);
                }
                var frame=new DesktopFrame(new Drawing.Rectangle(-512,-32,1212,710),
                    new[]{new Drawing.Rectangle(0,0,700,678),new Drawing.Rectangle(-512,-32,512,500)},raw);
                PointerPath(frame,new Point(-450,-22),1,128);
                NativeDrag(frame,120,90,630,455,new Rect(120,90,510,365),1.5);
                var only=new Drawing.Rectangle(0,0,raw.PixelWidth,raw.PixelHeight);
                var single=new DesktopFrame(only,new[]{only},raw);
                NativeDrag(single,389,301,-2,-6,new Rect(0,0,389,301),1);
                Check(frame.Screens.Length==2 && frame.Screens[0]==new Rect(512,32,700,678) &&
                    frame.Screens[1]==new Rect(0,0,512,500),"negative monitor origin");
                Check(raw.IsFrozen&&raw.DpiX==96 && raw.DpiY==96,"physical source mapping");
                var stacked=new DesktopFrame(new Drawing.Rectangle(0,-110,1212,710),
                    new[]{new Drawing.Rectangle(0,0,1212,600),new Drawing.Rectangle(0,-110,1212,110)},raw);
                PointerPath(stacked,new Point(115,-100),3,75);
                Check(stacked.Screens[0]==new Rect(0,110,1212,600) &&
                    stacked.Screens[1]==new Rect(0,0,1212,110),"secondary above primary");
                var seam=DragCrop(stacked,2,new Point(905,109),new Point(939,117),34,8);
                CheckPixel(seam,0,0,Drawing.Color.Orange,"last row of upper display");
                CheckPixel(seam,0,1,Drawing.Color.RoyalBlue,"first row of lower display");
                foreach(double scale in new[]{1,1.25,1.5,1.75,2,2.5})
                {
                    NativeDrag(single,143,25,939,137,new Rect(143,25,796,112),scale);
                    BitmapSource result=null;
                    var editor=new SnipEditor(frame.Image,true,img=>result=img,null,null,()=>{},scale);
                    editor.SetScreens(frame.Screens);
                    editor.Press(new Point(939,137),1);
                    editor.Track(new Point(313,70));editor.Release(new Point(143,25));
                    Check(result!=null&&result.PixelWidth==796&&result.PixelHeight==112,"reverse drag across displays");
                    int[] rgb=new int[1];
                    result.CopyPixels(new Int32Rect(0,0,1,1),rgb,4,0);
                    Check((rgb[0]&0xffffff)==(Drawing.Color.Crimson.ToArgb()&0xffffff),"BGR left corner");
                    result.CopyPixels(new Int32Rect(795,91,1,1),rgb,4,0);
                    Check((rgb[0]&0xffffff)==(Drawing.Color.RoyalBlue.ToArgb()&0xffffff),"BGR lower right");
                    int attempts=0;
                    SnipEditor busy=null;
                    busy=new SnipEditor(frame.Image,true,bitmap=>{
                        if(++attempts==1)busy.ShowError("请重试");
                    },null,null,()=>{},scale);
                    busy.Press(new Point(51,60),1);busy.Release(new Point(90,110));
                    Check(!busy.Selection.IsEmpty&&attempts==1,"busy clipboard preserves crop");
                    busy.HandleKey(Key.Enter,ModifierKeys.None);
                    Check(attempts==2,"retry without re-capturing");
                }
                Dual4K();
                Console.WriteLine("Desktop pixels, dual 4K, stacked monitors, DPI and retry: "+checkedCases+" passed.");
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
