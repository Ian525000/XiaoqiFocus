using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;

namespace Xiaoqi
{
    internal static class SnipEditorTests
    {
        static int checks;
        static void Check(bool result,string label)
        {
            if(!result)throw new Exception("Snip test failed: "+label);
            checks++;
        }
        static Brush Ink(string value){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));}
        static void Label(DrawingContext dc,string value,int x,int y,int size,bool strong=false,string color="#253F39")
        {
            var face=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,
                strong?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
            dc.DrawText(new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                face,size,Ink(color),1.0),new Point(x,y));
        }
        // Entirely synthetic document. No windows, real captures or clipboard operations.
        static BitmapSource Sample()
        {
            var doc=new DrawingVisual();
            using(var dc=doc.RenderOpen())
            {
                dc.DrawRectangle(Ink("#EEF3F5"),null,new Rect(0,0,1040,680));
                dc.DrawRoundedRectangle(Brushes.White,null,new Rect(94,28,852,660),15,15);
                Label(dc,"项目周报",150,68,27,true);
                Label(dc,"示例文档     /     本周进度",650,77,15,false,"#67817A");
                dc.DrawRectangle(Ink("#E3EBEA"),null,new Rect(148,124,740,1));
                Label(dc,"本周工作进度",192,176,24,true);
                Label(dc,"负责人    示例人员",673,186,16);
                Label(dc,"各项任务完成率    ·    单位  %",192,219,15,false,"#66827B");
                string[] names={"文献整理","资料归档","图表制作","撰写报告"};
                int[] scores={96,82,65,42};
                for(int i=0;i<4;i++)
                {
                    int top=275+i*55;
                    Label(dc,names[i],192,top,16);
                    dc.DrawRoundedRectangle(Ink("#EDF3F0"),null,new Rect(290,top,460,22),5,5);
                    dc.DrawRoundedRectangle(Ink(i==2?"#F4B047":"#5CB28C"),null,
                        new Rect(290,top,4.6*scores[i],22),5,5);
                    Label(dc,scores[i]+"%",780,top,16,true);
                }
                Label(dc,"下周计划",150,582,21,true);
                Label(dc,"完成剩余图表，整理反馈，更新项目记录。",150,624,16);
            }
            var bmp=new RenderTargetBitmap(1040,680,96,96,PixelFormats.Pbgra32);
            bmp.Render(doc);bmp.Freeze();return bmp;
        }

        static void Save(BitmapSource data,string name)
        {
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(data));
            using(var output=File.Create("tests/"+name+".png"))png.Save(output);
        }
        static void Layout(SnipEditor view)
        {
            view.Measure(new Size(view.Width,view.Height));
            view.Arrange(new Rect(0,0,view.Width,view.Height));
            view.UpdateLayout();
        }
        static BitmapSource Preview(SnipEditor view)
        {
            Layout(view);
            var bmp=new RenderTargetBitmap((int)view.Width,(int)view.Height,96,96,PixelFormats.Pbgra32);
            bmp.Render(view);
            return bmp;
        }
        static Button Find(SnipEditor image,string label)
        {
            Layout(image);
            var result=FindButton(image,label);
            Check(result!=null && result.IsEnabled,"headless command "+label);
            return result;
        }
        static Button FindButton(DependencyObject root,string name)
        {
            var button=root as Button;
            if(button!=null && AutomationProperties.GetName(button).StartsWith(name))return button;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            {
                var found=FindButton(VisualTreeHelper.GetChild(root,i),name);
                if(found!=null)return found;
            }
            return null;
        }
        static Point Center(SnipEditor view,FrameworkElement button)
        {
            return button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),view);
        }
        static bool MouseMessage(SnipEditor view,int message,Point p)
        {
            bool handled=false;
            var packed=new IntPtr(((int)Math.Round(p.Y)<<16)|((int)Math.Round(p.X)&0xffff));
            view.ObserveMouseMessage(IntPtr.Zero,message,IntPtr.Zero,packed,ref handled);
            return handled;
        }
        static void Click(SnipEditor view,string name)
        {
            // Simulate both messages at a rendered pixel. Raising Click directly
            // masks failures where WPF hit-tests the wrong mixed-DPI monitor.
            var button=Find(view,name);
            var p=Center(view,button);
            int count=0;
            RoutedEventHandler seen=(s,e)=>count++;
            button.Click+=seen;
            Check(MouseMessage(view,0x201,p) && count==0,"toolbar down "+name);
            Check(MouseMessage(view,0x202,p) && count==1,"one toolbar click "+name);
            button.Click-=seen;
        }
        static int Pixel(BitmapSource source,int x,int y)
        {
            int[] data=new int[1];
            source.CopyPixels(new Int32Rect(x,y,1,1),data,4,0);return data[0]&0xffffff;
        }
        static void Drag(SnipEditor image,int x,int y,int x2,int y2)
        {
            Check(image.Press(new Point(x,y),1),"begin drag");
            image.Track(new Point((x+x2)/2.0,(y+y2)/2.0));
            image.Release(new Point(x2,y2));
        }
        static void Run()
        {
            BitmapSource copied=null,saved=null,pinned=null;
            var sample=Sample();
            int canceled=0;
            var view=new SnipEditor(sample,false,b=>copied=b,b=>saved=b,b=>pinned=b,()=>canceled++);
            var monitor=new Rect(0,0,1040,680);
            view.SetScreens(new[]{monitor});
            view.ActivateEditor();
            Layout(view);
            Check(VisualTreeHelper.HitTest(view,new Point(330,224)).VisualHit==view,"surface hit test");
            Check(!view.HandleKey(Key.Enter,ModifierKeys.None),"no empty send");
            Drag(view,865,500,165,152);
            Check(view.Selection==new Rect(165,152,700,348),"reverse selection");
            Drag(view,862,331,890,335);
            Check(view.Selection.Width==728,"edge respects pointer offset");
            Drag(view,893,330,865,335);
            Drag(view,780,300,800,280);
            Check(view.Selection==new Rect(185,132,700,348),"move");
            Drag(view,780,300,760,320);
            view.HandleKey(Key.Up,ModifierKeys.Shift);
            view.HandleKey(Key.Down,ModifierKeys.Shift);
            Check(copied==null&&view.Selection.Y==152,"manual mode");
            view.HandleKey(Key.C,ModifierKeys.Control);
            Check(copied.PixelWidth==700 && copied.PixelHeight==348 && copied.IsFrozen,"copy exact dimensions");
            Check(Pixel(copied,300-165,289-152)==0x5CB28C,"original pixel");
            Check(!(copied is CroppedBitmap),"detached output");
            Click(view,"矩形");Drag(view,180,371,838,421);
            Click(view,"椭圆");Drag(view,767,262,831,309);
            view.HandleKey(Key.S,ModifierKeys.Control);
            Check(Pixel(saved,180-165,377-152)==0xE54032,"box rendered");
            Check(Pixel(saved,767-165,286-152)==0xE54032,"oval rendered");
            view.HandleKey(Key.Z,ModifierKeys.Control);
            Click(view,"另存");
            Check(Pixel(saved,767-165,286-152)!=0xE54032,"undo oval");
            Click(view,"画笔");Click(view,"蓝色");Drag(view,185,212,340,212);
            Click(view,"贴到桌面");
            Check(Pixel(pinned,216-165,212-152)==0x177AC3,"brush color and pin");
            Click(view,"撤销");
            Click(view,"红色");Click(view,"箭头");Drag(view,681,320,614,379);
            Click(view,"马赛克");Drag(view,731,181,812,213);
            Click(view,"文字");
            Check(!view.Press(new Point(686,302),1),"text editing");
            var text=view.Children.OfType<TextBox>().Single();
            text.Text="优先处理";
            Check(!view.HandleKey(Key.A,ModifierKeys.Control),"Ctrl+A edits text when annotating");
            Check(!view.HandleKey(Key.Enter,ModifierKeys.Shift),"native multiline");
            Check(view.HandleKey(Key.Enter,ModifierKeys.None),"commit text");
            Click(view,"调整选区");
            var screen=Preview(view);Save(screen,"SnipEditor");
            Click(view,"完成并复制");
            Check(copied.IsFrozen && copied.PixelWidth==700 && copied.PixelHeight==348,"annotated copy");
            Check(Pixel(copied,743-165,199-152)!=0xffffff,"mosaic");
            Check(Pixel(copied,743-165,199-152)==Pixel(copied,741-165,194-152),"mosaic uniform");
            Check(Pixel(copied,0,0)==Pixel(sample,165,152),"no selection border");
            Check(Pixel(copied,647-165,350-152)==0xE54032,"arrow");
            int textPixels=0;
            for(int y=302;y<329;y++)for(int x=686;x<769;x++)
                if(Pixel(copied,x-165,y-152)==0xE54032)textPixels++;
            Check(textPixels>5,"text pixels");
            Save(copied,"SnipResult");
            copied=null;view.ShowError("剪贴板忙，请重试");
            Check(!view.Press(new Point(675,400),2)&&copied!=null,"double click retries");
            copied=null;view.HandleKey(Key.Escape,ModifierKeys.None);
            Check(copied==null&&canceled==1,"cancel");
            var quick=new SnipEditor(sample,true,b=>copied=b,null,null,()=>canceled++,1.5);
            Drag(quick,123,93,123,93);
            Check(copied==null&&quick.Selection.IsEmpty,"tiny click skipped");
            Drag(quick,-12,-22,300,350);
            Check(copied.PixelWidth==300&&copied.PixelHeight==350,"quick clipped copy");
            var multi=new SnipEditor(sample,false,b=>copied=b,null,null,()=>canceled++,1.75);
            multi.SetScreens(new[]{new Rect(0,0,500,500),new Rect(500,180,540,500)});
            Drag(multi,528,203,1022,672);
            Click(multi,"矩形");Layout(multi);
            var bar=multi.Children.OfType<Border>().Single(x=>x.Child is StackPanel);
            var area=bar.TransformToVisual(multi).TransformBounds(new Rect(bar.RenderSize));
            Check(area.X>=500&&area.Right<=1040&&area.Y>=180&&area.Bottom<=680,"fit second monitor");
            var cancel=Center(multi,Find(multi,"取消截图"));
            var done=Center(multi,Find(multi,"完成并复制"));
            var before=multi.Selection;
            copied=null;
            Check(MouseMessage(multi,0x201,cancel) && MouseMessage(multi,0x202,done)
                && canceled==1 && copied==null,"release over different control cancels click");
            var gap=bar.TranslatePoint(new Point(4,20),multi);
            Check(MouseMessage(multi,0x201,gap) && MouseMessage(multi,0x202,gap)
                && multi.Selection==before,"toolbar padding does not select");
            Check(!MouseMessage(multi,0x201,before.TopLeft),"outside toolbar reaches canvas");
            Click(multi,"椭圆");
            Click(multi,"绿色");
            Drag(multi,630,303,831,489);
            Click(multi,"撤销");
            Click(multi,"取消截图");
            Check(canceled==2 && multi.Selection==before,"close once without changing crop");
            multi.HandleKey(Key.Enter,ModifierKeys.None);
            Check(copied.PixelWidth==494&&copied.PixelHeight==469,"DPI scales chrome only");
            var whole=new SnipEditor(sample,false,b=>copied=b,null,null,()=>canceled++,1.75);
            whole.SetScreens(new[]{new Rect(0,0,500,500),new Rect(500,180,540,500)});
            whole.Track(new Point(500,200));
            Check(whole.HandleKey(Key.A,ModifierKeys.Control)&&whole.Selection==new Rect(500,180,540,500),
                "select the exact monitor at its first column");
            whole.HandleKey(Key.Enter,ModifierKeys.None);
            Check(copied.PixelWidth==540&&copied.PixelHeight==500,"copy the entire chosen screen");
            var corner=new SnipEditor(sample,true,b=>copied=b,null,null,()=>canceled++,1.75);
            copied=null;
            Drag(corner,1039,679,1039,679);
            Check(copied==null&&corner.Selection.IsEmpty,"click on last pixel is not a drag");
            Console.WriteLine("Snip editor: "+checks+" checks passed.");
        }

        [STAThread]
        public static int Main()
        {
            try {Run();return 0;}
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
}
