using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

namespace Xiaoqi
{
    internal static class SnipOutput
    {
        internal static bool IsSaving { get; private set; }

        static void Encode(BitmapSource image,Stream destination)
        {
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(destination);
        }

        internal static void Copy(BitmapSource image)
        {
            // Use the overload with finite OLE retries. A busy clipboard leaves the editor intact.
            Transfer(image,data=>Forms.Clipboard.SetDataObject(data,true,4,55));
        }

        internal static void Transfer(BitmapSource image,Action<Forms.DataObject> send)
        {
            // PNG for modern clients, CF_BITMAP for applications that paste ordinary bitmaps.
            // Flush synchronously before disposing the streams so pasting also works after exit.
            using(var png=new MemoryStream())
            {
                Encode(image,png);
                using(var input=new MemoryStream(png.GetBuffer(),0,(int)png.Length,false,true))
                using(var bitmap=new Drawing.Bitmap(input))
                {
                    png.Position=0;
                    var data=new Forms.DataObject();
                    data.SetData("PNG",false,png);
                    data.SetImage(bitmap);
                    send(data);
                }
            }
        }

        internal static bool Save(Window owner,BitmapSource image,string title="另存截图",string prefix="截图")
        {
            if(IsSaving)return false;
            IsSaving=true;
            try
            {
                var dialog=new SaveFileDialog{
                    Title=title,Filter="PNG 图片 (*.png)|*.png",DefaultExt=".png",
                    FileName=prefix+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png",
                    AddExtension=true,OverwritePrompt=true,CheckPathExists=true
                };
                dialog.FileOk+=(s,e)=>{
                    if(String.Equals(Path.GetExtension(dialog.FileName),".png",StringComparison.OrdinalIgnoreCase))return;
                    e.Cancel=true;
                    const string warning="请将文件名的后缀改成 .png。";
                    if(owner==null)MessageBox.Show(warning,title,MessageBoxButton.OK,MessageBoxImage.Information);
                    else MessageBox.Show(owner,warning,title,MessageBoxButton.OK,MessageBoxImage.Information);
                };
                if((owner==null?dialog.ShowDialog():dialog.ShowDialog(owner))!=true)return false;
                WritePng(dialog.FileName,image);
                return true;
            }
            finally{IsSaving=false;}
        }

        internal static void WritePng(string file,BitmapSource image)
        {
            // Encode beside the destination first. A failed encode must not truncate the original.
            string target=Path.GetFullPath(file);
            bool replacing=File.Exists(target);
            string temp=Path.Combine(Path.GetDirectoryName(target),"xq-"+Guid.NewGuid().ToString("N")+".tmp");
            bool created=false;
            try
            {
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;
                    Encode(image,stream);
                    stream.Flush(true);
                }
                if(replacing)File.Replace(temp,target,null);else File.Move(temp,target);
                created=false;
            }
            finally
            {
                if(created)
                {
                    try{File.Delete(temp);}
                    catch(IOException){}
                    catch(UnauthorizedAccessException){}
                }
            }
        }

        internal static Window Pin(BitmapSource image,Rect screenBounds)
        {
            return new PinnedImage(image,screenBounds);
        }

        const double BarHeight=34;
        internal static Rect FitPin(Rect area,Point center,double width,double height)
        {
            // Keep window controls accessible even for a narrow or oversized clip.
            double w=Math.Min(area.Width,Math.Max(158,Math.Ceiling(width)+2));
            double h=Math.Min(area.Height,Math.Max(30,Math.Ceiling(height))+BarHeight+2);
            return new Rect(Math.Max(area.Left,Math.Min(area.Right-w,center.X-w/2)),
                Math.Max(area.Top,Math.Min(area.Bottom-h,center.Y-h/2)),w,h);
        }

        sealed class PinnedImage : Window
        {
            readonly BitmapSource original;
            readonly Rect desktop;
            readonly Image picture;
            readonly ScrollViewer viewer;
            readonly TextBlock level,hint;
            readonly DispatcherTimer note=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1500)};
            readonly Brush green=new SolidColorBrush(Color.FromRgb(16,104,78));
            readonly Brush mint=new SolidColorBrush(Color.FromRgb(230,244,236));
            readonly double naturalWidth,naturalHeight,minimumScale;
            double scale;

            Rect WorkArea()
            {
                var primary=Forms.Screen.PrimaryScreen;
                if(primary==null)return desktop;
                var bounds=Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
                double x=SystemParameters.PrimaryScreenWidth/primary.Bounds.Width;
                double y=SystemParameters.PrimaryScreenHeight/primary.Bounds.Height;
                Rect rect=new Rect(bounds.Left*x,bounds.Top*y,bounds.Width*x,bounds.Height*y);
                return rect.IsEmpty||rect.Width<158||rect.Height<66?desktop:rect;
            }

            internal PinnedImage(BitmapSource source,Rect screenBounds)
            {
                original=source;
                desktop=screenBounds;
                Title="小满 · 贴图";
                WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
                WindowStartupLocation=WindowStartupLocation.Manual;
                ShowActivated=false;ShowInTaskbar=false;Topmost=true;
                FontFamily=new FontFamily("Microsoft YaHei UI");UseLayoutRounding=true;
                var body=new DockPanel{Background=Brushes.White};
                Content=new Border{BorderBrush=green,BorderThickness=new Thickness(1),Child=body};
                var bar=new DockPanel{Height=BarHeight,Background=mint,Cursor=Cursors.SizeAll,
                    ToolTip="拖动移动贴图，滚轮缩放，双击关闭。右键可复制或另存。"};
                DockPanel.SetDock(bar,Dock.Top);body.Children.Add(bar);
                var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(actions,Dock.Right);bar.Children.Add(actions);
                actions.Children.Add(IconButton("M8 8 H20 V21 H8 Z M15 5 V3 H3 V16 H5","复制  Ctrl+C",CopyPin));
                actions.Children.Add(IconButton("M12 3 V15 M7 10 L12 15 L17 10 M4 15 V20 H20 V15","另存为  Ctrl+S",SavePin));
                actions.Children.Add(IconButton("M5 5 L19 19 M19 5 L5 19","关闭贴图  Esc",Close));
                level=new TextBlock{Foreground=green,FontSize=13,FontWeight=FontWeights.SemiBold,
                    Margin=new Thickness(8,0,3,0),VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(level,Dock.Left);bar.Children.Add(level);
                hint=new TextBlock{Text="滚轮缩放  ·  右键更多",FontSize=12,Foreground=green,
                    VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                bar.Children.Add(hint);
                picture=new Image{Source=original,Stretch=Stretch.Fill,Cursor=Cursors.SizeAll};
                RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
                viewer=new ScrollViewer{Content=picture,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false,
                    HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
                body.Children.Add(viewer);
                var menu=new ContextMenu{FontFamily=FontFamily,FontSize=14};
                menu.Items.Add(Command("复制","Ctrl+C",CopyPin));
                menu.Items.Add(Command("另存为 PNG","Ctrl+S",SavePin));
                menu.Items.Add(Command("还原至 100%","Ctrl+0",()=>Zoom(1)));
                menu.Items.Add(new Separator());
                menu.Items.Add(Command("关闭贴图","Esc",Close));
                ContextMenu=menu;

                // Source pixels map to device pixels at 100%, independent of PNG DPI tags.
                var primary=Forms.Screen.PrimaryScreen;
                double unit=primary==null?1:SystemParameters.PrimaryScreenWidth/primary.Bounds.Width;
                naturalWidth=original.PixelWidth*unit;naturalHeight=original.PixelHeight*unit;
                var area=WorkArea();
                scale=Math.Min(1,Math.Min(area.Width*.85/naturalWidth,(area.Height-BarHeight-2)*.85/naturalHeight));
                minimumScale=Math.Min(.05,scale);
                int previous=0;
                if(Application.Current!=null)
                    foreach(Window pin in Application.Current.Windows)
                        if(pin!=this && pin is PinnedImage)previous++;
                // Stagger the title bars so an earlier pin stays reachable.
                double shift=((previous+2)%5-2)*36;
                ResizePin(area,new Point(area.Left+area.Width/2+shift,area.Top+area.Height/2+shift));
                note.Tick+=(s,e)=>{note.Stop();UpdateLevel();};
                Closed+=(s,e)=>note.Stop();
                MouseButtonEventHandler move=(s,e)=>{
                    if(e.Handled || e.LeftButton!=MouseButtonState.Pressed)return;
                    e.Handled=true;
                    if(e.ClickCount>=2){Close();return;}
                    try{DragMove();}catch(InvalidOperationException){}
                    if(IsVisible)ResizePin(WorkArea(),new Point(Left+Width/2,Top+Height/2));
                };
                // A ScrollViewer can consume the bubbling mouse event before the Window sees it.
                picture.MouseLeftButtonDown+=move;
                bar.MouseLeftButtonDown+=move;
                PreviewMouseWheel+=(s,e)=>{e.Handled=true;Zoom(scale*Math.Pow(1.15,e.Delta/120.0));};
                PreviewKeyDown+=(s,e)=>{
                    if(menu.IsOpen)return;
                    if(e.Key==Key.Escape){e.Handled=true;Close();return;}
                    if(Keyboard.Modifiers!=ModifierKeys.Control)return;
                    if(e.Key==Key.C){e.Handled=true;CopyPin();}
                    else if(e.Key==Key.S){e.Handled=true;SavePin();}
                    else if(e.Key==Key.D0||e.Key==Key.NumPad0){e.Handled=true;Zoom(1);}
                };
            }

            static MenuItem Command(string title,string shortcut,Action action)
            {
                var item=new MenuItem{Header=title,InputGestureText=shortcut};
                item.Click+=(s,e)=>action();
                return item;
            }

            Button IconButton(string path,string tip,Action action)
            {
                var content=new System.Windows.Shapes.Path{
                    Data=Geometry.Parse(path),Stroke=green,StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,
                    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Stretch=Stretch.Uniform,
                    Width=16,Height=16,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center
                };
                var button=new Button{Content=content,Width=30,Height=30,ToolTip=tip,Cursor=Cursors.Hand,
                    Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0)};
                AutomationProperties.SetName(button,tip);
                button.Click+=(s,e)=>action();
                return button;
            }

            void UpdateLevel(){level.Text=String.Format("{0:0}%",scale*100);}
            void Notify(string text){note.Stop();level.Text=text;note.Start();}

            void ResizePin(Rect area,Point center)
            {
                picture.Width=naturalWidth*scale;picture.Height=naturalHeight*scale;
                var bounds=FitPin(area,center,picture.Width,picture.Height);
                Width=bounds.Width;Height=bounds.Height;Left=bounds.Left;Top=bounds.Top;
                hint.Visibility=Width>=306?Visibility.Visible:Visibility.Collapsed;
                note.Stop();UpdateLevel();
            }

            void Zoom(double target)
            {
                target=Math.Max(minimumScale,Math.Min(8,target));
                if(Math.Abs(target-scale)<.00001)return;
                var pos=Mouse.GetPosition(picture);
                double x=pos.X/picture.Width,y=pos.Y/picture.Height;
                if(x<0||x>1||y<0||y>1)x=y=.5;
                scale=target;
                ResizePin(WorkArea(),new Point(Left+Width/2,Top+Height/2));
                viewer.UpdateLayout();
                viewer.ScrollToHorizontalOffset(Math.Max(0,viewer.ScrollableWidth*x));
                viewer.ScrollToVerticalOffset(Math.Max(0,viewer.ScrollableHeight*y));
            }

            void CopyPin()
            {
                try{SnipOutput.Copy(original);Notify("已复制");}
                catch(Exception){MessageBox.Show(this,"没有复制成功。请稍后重试，或另存为 PNG。","小满 · 贴图",MessageBoxButton.OK,MessageBoxImage.Warning);}
            }

            void SavePin()
            {
                try{if(SnipOutput.Save(this,original))Notify("已保存");}
                catch(Exception){MessageBox.Show(this,"没有保存成功。请检查保存位置和文件权限。","小满 · 贴图",MessageBoxButton.OK,MessageBoxImage.Warning);}
            }
        }
    }
}
