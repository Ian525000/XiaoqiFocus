using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Xiaoqi
{
    // One drawing unit equals one source pixel. The host scales the whole editor to
    // the desktop and supplies each monitor's bounds relative to the bitmap origin.
    internal sealed class SnipEditor : Canvas
    {
        [Flags]
        enum Drag { None=0, Left=1, Right=2, Top=4, Bottom=8, New=16, Move=32, Ink=64 }

        readonly BitmapSource screen;
        readonly Action<BitmapSource> copy,save,pin;
        readonly Action cancel;
        readonly bool quick;
        readonly double scale;
        readonly SnipDrawing drawing;
        readonly Border toolbar=new Border(),hint=new Border(),size=new Border();
        readonly TextBlock instruction=Text(""),dimensions=Text(""),styleLabel=Text("");
        readonly List<Button> tools=new List<Button>(),colors=new List<Button>();
        readonly StackPanel styles=Row();
        readonly Button undo;
        readonly string[] toolNames={"调整选区","矩形","椭圆","箭头","画笔","文字","马赛克"};
        readonly string[] inks={"#E54032","#FFB000","#0E926D","#177AC3","#182C33","#FFFFFF"};
        static readonly FontFamily face=new FontFamily("Microsoft YaHei UI");
        static readonly Brush jade=Paint("#10684E"),dark=Paint("#183D37"),mint=Paint("#E1F4EB"),
            outline=Paint("#32DEA4"),veil=Paint("#80102020"),line=Paint("#D4E6DC");
        Rect[] monitors;
        Rect monitor,bounds,selection=Rect.Empty,original;
        Point anchor,letter;
        Point? lastDragPoint,messagePoint;
        FrameworkElement pressedControl;
        Button hoveredButton;
        Vector desktopOrigin;
        Func<Point?> screenPointer;
        TextBox entry;
        Drag drag;
        SnipTool tool;
        int color;
        bool sending,error;
        internal Rect Selection { get{return selection;} }

        internal SnipEditor(BitmapSource screen,bool quick,Action<BitmapSource> copy,
            Action<BitmapSource> save,Action<BitmapSource> pin,Action cancel,double uiScale=1)
        {
            this.screen=screen;
            this.quick=quick;
            this.copy=copy;this.save=save;this.pin=pin;this.cancel=cancel;
            scale=Double.IsNaN(uiScale)?1:Clamp(uiScale,.8,4);
            drawing=new SnipDrawing(screen,scale);
            Width=screen.PixelWidth;Height=screen.PixelHeight;ClipToBounds=true;
            bounds=new Rect(0,0,Width,Height);
            Focusable=true;Background=Brushes.Transparent;Cursor=Cursors.Cross;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.NearestNeighbor);
            var outer=new StackPanel();
            var bar=Row();
            outer.Children.Add(bar);outer.Children.Add(styles);
            toolbar.Child=outer;
            toolbar.CornerRadius=new CornerRadius(11);
            toolbar.Padding=new Thickness(5);
            toolbar.Background=Brushes.White;
            toolbar.BorderBrush=line;toolbar.BorderThickness=new Thickness(1);
            toolbar.Effect=new DropShadowEffect{ShadowDepth=3,BlurRadius=13,Opacity=.27,Color=Color.FromRgb(11,45,33)};
            toolbar.Cursor=Cursors.Arrow;
            toolbar.PreviewMouseLeftButtonDown+=(s,e)=>{
                // A real toolbar press was already handled at the HWND. If WPF
                // mapped a canvas press onto a button, do not invoke that button.
                if(messagePoint.HasValue && ToolbarTarget(messagePoint.Value)==null)
                    StartPointer(e);
            };
            toolbar.MouseLeftButtonDown+=(s,e)=>e.Handled=true;
            for(int i=0;i<toolNames.Length;i++)
            {
                var t=(SnipTool)i;
                tools.Add(Command(bar,toolNames[i],i,()=>Choose(t)));
            }
            Divider(bar);
            undo=Command(bar,"撤销  Ctrl + Z",7,Undo);
            Command(bar,"贴到桌面",8,()=>Send(pin));
            Command(bar,"另存为 PNG  Ctrl + S",9,()=>Send(save));
            Divider(bar);
            Command(bar,"取消截图  Esc",10,Cancel);
            Command(bar,"完成并复制  Enter",11,()=>Send(copy));
            styles.Margin=new Thickness(5,4,5,0);
            styleLabel.Foreground=jade;
            styleLabel.FontSize=13;
            styleLabel.Margin=new Thickness(4,0,18,0);
            styles.Children.Add(styleLabel);
            string[] labels={"红色","橙色","绿色","蓝色","黑色","白色"};
            for(int i=0;i<inks.Length;i++)
            {
                int index=i;
                var dot=new Ellipse{Width=15,Height=15,Fill=Paint(inks[i]),Stroke=Paint("#24000000"),StrokeThickness=1};
                var button=ControlButton(labels[i],dot,()=>{FinishText();color=index;Refresh();},28,28,14);
                styles.Children.Add(button);colors.Add(button);
            }
            Badge(hint,instruction);Badge(size,dimensions);
            Children.Add(size);Children.Add(toolbar);Children.Add(hint);
            SetScreens(null);
        }

        internal void SetDesktop(DesktopFrame frame,Func<Point?> readPointer)
        {
            messagePoint=null;
            desktopOrigin=new Vector(frame.Bounds.Left,frame.Bounds.Top);
            screenPointer=readPointer;
            SetScreens(frame.Screens);
        }
        internal void SetScreens(Rect[] screens)
        {
            var valid=new List<Rect>();
            if(screens!=null)
                foreach(Rect region in screens)
                {
                    Rect area=Rect.Intersect(bounds,region);
                    if(!area.IsEmpty && area.Width>=1 && area.Height>=1)valid.Add(area);
                }
            if(valid.Count==0)valid.Add(bounds);
            monitors=valid.ToArray();monitor=monitors[0];
            Refresh();
        }
        internal void ActivateEditor()
        {
            if(entry!=null)entry.Focus();else Focus();
        }
        internal void ShowError(string message)
        {
            error=true;instruction.Text=message;
            Refresh();ActivateEditor();
        }

        static double Clamp(double v,double min,double max){return Math.Max(min,Math.Min(max,v));}
        static Brush Paint(string color)
        {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();return brush;
        }
        static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal};}
        static TextBlock Text(string value)
        {
            return new TextBlock{Text=value,FontFamily=face,FontSize=14,Foreground=Brushes.White,
                VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold};
        }
        static void Badge(Border badge,TextBlock label)
        {
            badge.Child=label;badge.Background=dark;
            badge.Padding=new Thickness(12,6,12,6);badge.CornerRadius=new CornerRadius(7);
            badge.IsHitTestVisible=false;
        }
        static void Divider(Panel row)
        {
            row.Children.Add(new Border{Background=line,Width=1,Height=21,Margin=new Thickness(5,0,5,0)});
        }
        static ControlTemplate ButtonSkin(double radius)
        {
            var outer=new FrameworkElementFactory(typeof(Border));
            outer.SetValue(Border.CornerRadiusProperty,new CornerRadius(radius));
            foreach(var dp in new[]{Border.BackgroundProperty,Border.BorderBrushProperty,Border.BorderThicknessProperty})
                outer.SetValue(dp,new TemplateBindingExtension(dp));
            var child=new FrameworkElementFactory(typeof(ContentPresenter));
            child.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
            child.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
            outer.AppendChild(child);
            return new ControlTemplate(typeof(Button)){VisualTree=outer};
        }
        Button ControlButton(string name,FrameworkElement content,Action run,double w,double h,double radius)
        {
            var b=new Button{Template=ButtonSkin(radius),Content=content,ToolTip=name,
                Cursor=Cursors.Hand,Focusable=false,Width=w,Height=h,Margin=new Thickness(1,0,1,0),
                Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(1)};
            AutomationProperties.SetName(b,name);
            ToolTipService.SetInitialShowDelay(b,250);
            b.Click+=(s,e)=>run();
            return b;
        }
        static readonly string[] paths={
            "M4 4 L20 11 13 13 10 20 Z M13 13 L20 20",
            "M3 5 H21 V19 H3 Z",
            "M2 12 A10 8 0 1 1 22 12 A10 8 0 1 1 2 12",
            "M4 20 L20 4 M8 4 H20 V16",
            "M4 14 L16 2 22 8 10 20 2 22 Z M14 4 L20 10 M4 14 L10 20",
            "M4 7 V4 H20 V7 M12 4 V20 M8 20 H16",
            "M2 2 H8 V8 H2 Z M16 2 H22 V8 H16 Z M9 9 H15 V15 H9 Z M2 16 H8 V22 H2 Z M16 16 H22 V22 H16 Z",
            "M9 4 L3 10 9 16 M4 10 H14 Q21 10 21 17 V19",
            "M15 2 L22 9 M16 4 L10 10 5 11 13 19 14 14 20 8 M9 15 L2 22",
            "M12 2 V16 M6 10 L12 16 18 10 M3 15 V21 H21 V15",
            "M5 5 L19 19 M19 5 L5 19",
            "M3 12 L9 18 21 6"
        };
        Button Command(Panel row,string name,int index,Action action)
        {
            var art=new Canvas{Width=24,Height=24};
            var ink=index==11?Brushes.White:dark;
            art.Children.Add(new Path{Data=Geometry.Parse(paths[index]),Stroke=ink,
                StrokeThickness=index==6?.5:2,Fill=index==6?ink:null,StrokeLineJoin=PenLineJoin.Round,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
            var body=Row();
            body.Children.Add(new Viewbox{Width=20,Height=20,Child=art});
            if(index==11)
            {
                var caption=Text("完成");caption.Margin=new Thickness(4,0,0,0);body.Children.Add(caption);
            }
            var result=ControlButton(name,body,action,index==11?73:34,34,7);
            if(index==11){result.Tag="copy";result.Background=jade;}
            row.Children.Add(result);
            return result;
        }
        void UpdateButtons()
        {
            for(int i=0;i<tools.Count;i++)
            {
                tools[i].Background=(int)tool==i?mint:Brushes.Transparent;
                tools[i].BorderBrush=(int)tool==i?Paint("#B7E2D0"):Brushes.Transparent;
            }
            foreach(var child in ((Panel)tools[0].Parent).Children)
            {
                var b=child as Button;
                if(b!=null && !tools.Contains(b))b.Background=b.Tag==null?Brushes.Transparent:jade;
            }
            for(int i=0;i<colors.Count;i++)
            {
                colors[i].Background=Brushes.Transparent;
                colors[i].BorderBrush=i==color?jade:Brushes.Transparent;
            }
            undo.IsEnabled=drawing.Count!=0 || entry!=null;
            undo.Opacity=undo.IsEnabled?1:.34;
            if(hoveredButton!=null && hoveredButton.IsEnabled)
                hoveredButton.Background=hoveredButton.Tag==null?mint:Paint("#09543D");
        }

        void Choose(SnipTool next)
        {
            FinishText();
            tool=next==tool?SnipTool.Select:next;
            error=false;Refresh();ActivateEditor();
        }
        void Undo()
        {
            if(entry!=null)RemoveEntry();
            else drawing.Undo();
            error=false;Refresh();ActivateEditor();
        }
        Rect MonitorAt(Point center)
        {
            // Adjacent displays share an edge, not a column of pixels.
            foreach(var area in monitors)
                if(center.X>=area.Left && center.X<area.Right && center.Y>=area.Top && center.Y<area.Bottom)return area;
            return monitor;
        }
        Rect SelectionMonitor()
        {
            if(selection.IsEmpty)return monitor;
            // The centre may be in a monitor gap. Use the largest overlap in that case.
            var center=new Point(selection.Left+selection.Width/2,selection.Top+selection.Height/2);
            double best=0;
            Rect target=monitor;
            foreach(var area in monitors)
            {
                if(area.Contains(center))return area;
                var part=Rect.Intersect(area,selection);
                if(!part.IsEmpty && part.Width*part.Height>best){best=part.Width*part.Height;target=area;}
            }
            return target;
        }

        // Layout only the small controls in scaled units. Cropping and marks stay
        // in the original bitmap's coordinate space, even on a mixed-DPI desktop.
        Size MeasurePanel(FrameworkElement child,Rect area)
        {
            child.Visibility=Visibility.Visible;
            child.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            var desired=child.DesiredSize;
            double zoom=Math.Min(scale,Math.Min(Math.Max(1,area.Width-16)/Math.Max(1,desired.Width),
                                                 Math.Max(1,area.Height-16)/Math.Max(1,desired.Height)));
            var transform=child.RenderTransform as ScaleTransform;
            if(transform==null || transform.ScaleX!=zoom || transform.ScaleY!=zoom)
                child.RenderTransform=new ScaleTransform(zoom,zoom);
            return new Size(desired.Width*zoom,desired.Height*zoom);
        }
        static void Place(FrameworkElement what,Rect area,Size extent,double x,double y)
        {
            SetLeft(what,Clamp(Math.Round(x),area.Left+6,area.Right-extent.Width-6));
            SetTop(what,Clamp(Math.Round(y),area.Top+6,area.Bottom-extent.Height-6));
        }
        void Refresh()
        {
            InvalidateVisual();
            toolbar.Visibility=hint.Visibility=Visibility.Collapsed;
            if(selection.IsEmpty || drag==Drag.None)size.Visibility=Visibility.Collapsed;
            var area=SelectionMonitor();
            if(error || selection.IsEmpty)
            {
                hint.Background=error?Paint("#943926"):dark;
                if(!error)instruction.Text=(quick?"拖动框选，松开复制":"拖动框选，双击或 Enter 复制")+"     Ctrl + A 选整屏     Esc 取消";
                var span=MeasurePanel(hint,area);
                Place(hint,area,span,area.Left+(area.Width-span.Width)/2,area.Top+23*scale);
            }
            if(selection.IsEmpty)return;
            string extent=((int)selection.Width)+" × "+((int)selection.Height);
            if(extent!=dimensions.Text){dimensions.Text=extent;size.InvalidateMeasure();}
            var label=MeasurePanel(size,area);
            double y=selection.Top-label.Height-7*scale;
            Place(size,area,label,selection.Left,y<area.Top+6?selection.Top+8*scale:y);
            if(drag!=Drag.None)return;
            bool style=tool!=SnipTool.Select&&tool!=SnipTool.Mosaic;
            var styleVisibility=style?Visibility.Visible:Visibility.Collapsed;
            if(styles.Visibility!=styleVisibility)
            {
                styles.Visibility=styleVisibility;
                // The toolbar was collapsed above. Measure both rows now, before
                // choosing a side of the selection near a display edge.
                toolbar.Child.InvalidateMeasure();
                toolbar.InvalidateMeasure();
            }
            styleLabel.Text=tool==SnipTool.Text?"输入文字，Enter 确认，Shift + Enter 换行":
                toolNames[(int)tool]+"颜色";
            UpdateButtons();
            Size bar=MeasurePanel(toolbar,area);
            double gap=11*scale;
            y=selection.Bottom+gap;
            if(y+bar.Height>area.Bottom-6)
            {
                y=selection.Top-gap-bar.Height;
                if(y<area.Top+6)y=selection.Bottom-gap-bar.Height;
            }
            Place(toolbar,area,bar,selection.Right-bar.Width,y);
            if(GetTop(toolbar)<GetTop(size)+label.Height && GetTop(toolbar)+bar.Height>GetTop(size)
                && GetLeft(toolbar)<GetLeft(size)+label.Width && GetLeft(toolbar)+bar.Width>GetLeft(size))
                size.Visibility=Visibility.Collapsed;
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawImage(screen,bounds);
            if(selection.IsEmpty)
            {
                dc.DrawRectangle(veil,null,bounds);return;
            }
            var r=selection;
            dc.DrawRectangle(veil,null,new Rect(0,0,Width,r.Y));
            dc.DrawRectangle(veil,null,new Rect(0,r.Bottom,Width,Height-r.Bottom));
            dc.DrawRectangle(veil,null,new Rect(0,r.Y,r.X,r.Height));
            dc.DrawRectangle(veil,null,new Rect(r.Right,r.Y,Width-r.Right,r.Height));
            drawing.Paint(dc,r);
            double edge=Math.Max(1,Math.Round(2*scale));
            r.Inflate(edge/2,edge/2);
            dc.DrawRectangle(null,new Pen(outline,edge),r);
            if(drag!=Drag.None)return;
            var stroke=new Pen(jade,scale);
            for(int iy=0;iy<3;iy++)
                for(int ix=0;ix<3;ix++)
                {
                    if(ix==1 && iy==1)continue;
                    var center=new Point(r.X+r.Width*ix/2,r.Y+r.Height*iy/2);
                    dc.DrawEllipse(Brushes.White,stroke,center,3.4*scale,3.4*scale);
                }
        }

        Point Snap(Point p)
        {
            return new Point(Clamp(Math.Round(p.X),0,Width),Clamp(Math.Round(p.Y),0,Height));
        }
        Rect DragBounds(Point a,Point b)
        {
            var box=new Rect(a,b);
            if(box.Width==0 || box.Height==0)return box;
            // A pointer can reach the final pixel, but not the exclusive right/bottom
            // edge used by a bitmap crop. Include that pixel in either drag direction.
            var endX=a.X>b.X?a:b;
            var endY=a.Y>b.Y?a:b;
            if(box.Right==MonitorAt(endX).Right-1)box.Width++;
            if(box.Bottom==MonitorAt(endY).Bottom-1)box.Height++;
            return box;
        }
        Point Inside(Point p)
        {
            return new Point(Clamp(p.X,selection.Left,selection.Right),Clamp(p.Y,selection.Top,selection.Bottom));
        }
        Drag Hit(Point p)
        {
            if(selection.IsEmpty)return Drag.New;
            var r=selection;
            double tol=6*scale;
            var test=r;test.Inflate(tol,tol);
            if(!test.Contains(p))return Drag.New;
            Drag handle=Drag.None;
            if(Math.Abs(p.X-r.Left)<=tol && p.X<r.Left+r.Width*.5)handle|=Drag.Left;
            else if(Math.Abs(p.X-r.Right)<=tol && p.X>r.Left+r.Width*.5)handle|=Drag.Right;
            if(Math.Abs(p.Y-r.Top)<=tol && p.Y<r.Top+r.Height*.5)handle|=Drag.Top;
            else if(Math.Abs(p.Y-r.Bottom)<=tol && p.Y>r.Top+r.Height*.5)handle|=Drag.Bottom;
            if(handle!=Drag.None)return handle;
            return tool==SnipTool.Select?Drag.Move:Drag.Ink;
        }
        Cursor Pointer(Drag kind)
        {
            switch(kind)
            {
                case Drag.Move:return Cursors.SizeAll;
                case Drag.Left:case Drag.Right:return Cursors.SizeWE;
                case Drag.Top:case Drag.Bottom:return Cursors.SizeNS;
                case Drag.Top|Drag.Right:case Drag.Bottom|Drag.Left:return Cursors.SizeNESW;
                case Drag.Top|Drag.Left:case Drag.Bottom|Drag.Right:return Cursors.SizeNWSE;
                case Drag.Ink:return tool==SnipTool.Text?Cursors.IBeam:Cursors.Cross;
                default:return Cursors.Cross;
            }
        }

        internal bool Press(Point p,int clicks)
        {
            if(drag!=Drag.None || sending)return false;
            p=Snap(p);FinishText();error=false;
            monitor=MonitorAt(p);
            if(clicks==2 && selection.Contains(p))
            {
                Send(copy);return false;
            }
            anchor=p;original=selection;drag=Hit(p);
            lastDragPoint=null;
            if(drag==Drag.Ink)
            {
                if(tool==SnipTool.Text)
                {
                    drag=Drag.None;StartText(Inside(p));Refresh();
                    return false;
                }
                try{drawing.Begin(tool,Inside(p),Paint(inks[color]));}
                catch(Exception)
                {
                    AbortDrag();ShowError("这次没能生成标注，请重试或重新框选。");return false;
                }
            }
            else if(drag==Drag.New)selection=Rect.Empty;
            Cursor=Pointer(drag);
            Refresh();
            return true;
        }
        internal void Track(Point p)
        {
            p=Snap(p);
            if(drag==Drag.None)
            {
                var next=hoveredButton!=null?Cursors.Hand:Pointer(Hit(p));
                if(Cursor!=next)Cursor=next;
                if(selection.IsEmpty && monitor!=MonitorAt(p)){monitor=MonitorAt(p);Refresh();}
                return;
            }
            // Layout and capture can re-issue a move at the same hardware point.
            if(lastDragPoint==p)return;
            lastDragPoint=p;
            if(drag==Drag.Ink)
            {
                drawing.Move(Inside(p));InvalidateVisual();return;
            }
            if(drag==Drag.New)selection=DragBounds(anchor,p);
            else if(drag==Drag.Move)selection=Offset(original,p-anchor);
            else
            {
                // Do not change the selected edge when the pointer lands on the outer
                // half of a resize handle. Only apply its displacement since press.
                var delta=p-anchor;
                double x=original.Left,y=original.Top,right=original.Right,bottom=original.Bottom;
                if((drag&Drag.Left)!=0)x=Clamp(x+delta.X,0,right-1);
                if((drag&Drag.Right)!=0)right=Clamp(right+delta.X,x+1,Width);
                if((drag&Drag.Top)!=0)y=Clamp(y+delta.Y,0,bottom-1);
                if((drag&Drag.Bottom)!=0)bottom=Clamp(bottom+delta.Y,y+1,Height);
                selection=new Rect(x,y,right-x,bottom-y);
            }
            Refresh();
        }
        Rect Offset(Rect source,Vector delta)
        {
            return new Rect(Clamp(source.Left+delta.X,0,Width-source.Width),
                Clamp(source.Top+delta.Y,0,Height-source.Height),source.Width,source.Height);
        }
        internal void Release(Point p)
        {
            if(drag==Drag.None)return;
            Track(p);
            bool fresh=drag==Drag.New;
            if(drag==Drag.Ink)drawing.Complete(Inside(Snap(p)));
            if(fresh && (selection.Width<1 || selection.Height<1))
            {
                selection=original;fresh=false;
            }
            if(fresh)
            {
                tool=SnipTool.Select;
                drawing.Clear();
            }
            drag=Drag.None;
            if(IsMouseCaptured)ReleaseMouseCapture();
            Cursor=Pointer(Hit(Snap(p)));
            Refresh();
            if(fresh && quick)Send(copy);
        }
        void AbortDrag()
        {
            if(drag==Drag.None)return;
            drag=Drag.None;selection=original;
            drawing.CancelStroke();
            if(IsMouseCaptured)ReleaseMouseCapture();
            Refresh();
        }

        void StartText(Point p)
        {
            const double pad=4;
            double width=Math.Min(selection.Width,Math.Max(64*scale,selection.Right-p.X));
            double height=Math.Min(selection.Height,Math.Max(30*scale,selection.Bottom-p.Y));
            letter=new Point(Math.Min(p.X,selection.Right-width),Math.Min(p.Y,selection.Bottom-height));
            entry=new TextBox{FontFamily=face,FontSize=20*scale,FontWeight=FontWeights.SemiBold,
                Foreground=Paint(inks[color]),Background=Paint(color==5?"#CC142A28":"#DDFFFFFF"),BorderBrush=jade,
                CaretBrush=Paint(inks[color]),BorderThickness=new Thickness(1),Padding=new Thickness(pad),
                AcceptsReturn=true,TextWrapping=TextWrapping.NoWrap,Cursor=Cursors.IBeam,
                MinWidth=Math.Min(width,56*scale),MaxWidth=width+pad,MaxHeight=height+pad,
                MaxLength=4096,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden};
            AutomationProperties.SetName(entry,"输入标注文字");
            SetLeft(entry,letter.X-pad-1);SetTop(entry,letter.Y-pad-1);
            Children.Add(entry);entry.Focus();
        }
        void RemoveEntry()
        {
            Children.Remove(entry);entry=null;Focus();
        }
        void FinishText()
        {
            if(entry==null)return;
            drawing.AddText(letter,entry.Foreground,entry.Text);
            RemoveEntry();
        }
        void Cancel(){if(sending)return;AbortDrag();cancel();}
        void Send(Action<BitmapSource> action)
        {
            if(sending || drag!=Drag.None || selection.IsEmpty)return;
            sending=true;
            try
            {
                error=false;FinishText();Refresh();
                BitmapSource result;
                try{result=drawing.Finish(selection);}
                catch(Exception)
                {
                    ShowError("未能生成截图。请缩小选区后重试。");return;
                }
                action(result);
            }
            finally{sending=false;}
        }

        // WPF may route a mixed-DPI click to the canvas or drop it entirely.
        // Hit-test the rendered button (including its icon and label) at the
        // same client pixel as the selection. Gaps and disabled buttons absorb
        // a press without starting a new selection.
        FrameworkElement ToolbarTarget(Point p)
        {
            if(toolbar.Visibility!=Visibility.Visible || drag!=Drag.None)return null;
            var local=TranslatePoint(p,toolbar);
            if(!new Rect(toolbar.RenderSize).Contains(local))return null;
            var result=VisualTreeHelper.HitTest(toolbar,local);
            var hit=result==null?null:result.VisualHit;
            while(hit!=null && hit!=toolbar)
            {
                var button=hit as Button;
                if(button!=null && button.IsEnabled && button.IsHitTestVisible)return button;
                hit=VisualTreeHelper.GetParent(hit);
            }
            return toolbar;
        }
        bool RouteToolbar(int message,Point p)
        {
            var target=ToolbarTarget(p);
            var button=target as Button;
            if(hoveredButton!=button)
            {
                hoveredButton=button;
                UpdateButtons();
            }
            if(message==0x0201 || message==0x0203)
            {
                if(target==null)return false;
                pressedControl=target;
                if(IsLoaded && !CaptureMouse())pressedControl=null;
                return true;
            }
            if(message!=0x0202 || pressedControl==null)return false;
            bool click=button!=null && button==pressedControl;
            pressedControl=null;
            if(IsMouseCaptured)ReleaseMouseCapture();
            if(click)button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        }
        // This per-monitor HWND spans the original bitmap pixel for pixel. Keep
        // the event's own signed client coordinates, including the press point
        // when a fast drag has already reached the far end by dispatch time.
        // WPF can synthesize more moves after layout, in a different DPI context.
        // Until another native message arrives those moves refer to the same pixel.
        internal IntPtr ObserveMouseMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            const int move=0x0200,down=0x0201,up=0x0202,doubleClick=0x0203;
            if(message==move || message==down || message==up || message==doubleClick)
            {
                long xy=lParam.ToInt64();
                messagePoint=new Point(unchecked((short)xy),unchecked((short)(xy>>16)));
                if(RouteToolbar(message,messagePoint.Value))handled=true;
            }
            return IntPtr.Zero;
        }
        Point? PointerInImage()
        {
            var point=screenPointer==null?null:screenPointer();
            return point-desktopOrigin;
        }
        internal bool PointerDown(int clicks)
        {
            var point=messagePoint??PointerInImage();
            return point.HasValue && Press(point.Value,clicks);
        }
        internal void PointerMove()
        {
            var point=messagePoint??PointerInImage();
            if(point.HasValue)Track(point.Value);
        }
        internal void PointerUp()
        {
            var point=messagePoint??PointerInImage();
            if(point.HasValue)Release(point.Value);
            else AbortDrag();
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if(e.Handled || e.OriginalSource!=this)return;
            StartPointer(e);
        }
        void StartPointer(MouseButtonEventArgs e)
        {
            e.Handled=true;
            Focus();
            if(PointerDown(e.ClickCount) && !CaptureMouse())AbortDrag();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(e.OriginalSource==this || IsMouseCaptured)PointerMove();
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if(drag==Drag.None)return;
            e.Handled=true;PointerUp();
        }
        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if(e.OriginalSource==this){pressedControl=null;AbortDrag();}
        }
        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseRightButtonDown(e);
            if(e.Handled || e.OriginalSource!=this)return;
            e.Handled=true;
            if(drag!=Drag.None)AbortDrag();
            else if(tool!=SnipTool.Select)Choose(SnipTool.Select);
            else Cancel();
        }
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if(!e.Handled && HandleKey(e.Key,Keyboard.Modifiers))e.Handled=true;
        }
        internal bool HandleKey(Key key,ModifierKeys mods)
        {
            if(sending)return true;
            if(key==Key.Escape){Cancel();return true;}
            if(drag!=Drag.None)return false;
            if(key==Key.A && mods==ModifierKeys.Control && entry==null)
            {
                var point=PointerInImage();
                if(point.HasValue)monitor=MonitorAt(Snap(point.Value));
                selection=monitor;tool=SnipTool.Select;error=false;
                Refresh();ActivateEditor();return true;
            }
            if(selection.IsEmpty)return false;
            if(key==Key.S && mods==ModifierKeys.Control){Send(save);return true;}
            if(entry!=null)
            {
                if(key!=Key.Enter || mods!=ModifierKeys.None)return false;
                FinishText();Refresh();return true;
            }
            if(mods==ModifierKeys.Control)
            {
                if(key==Key.Z){Undo();return true;}
                if(key==Key.C){Send(copy);return true;}
            }
            if(key==Key.Enter){Send(copy);return true;}
            if(key==Key.Left || key==Key.Up || key==Key.Right || key==Key.Down)
            {
                int step=mods==ModifierKeys.Shift?10:1;
                selection=Offset(selection,new Vector(key==Key.Left?-step:key==Key.Right?step:0,
                    key==Key.Up?-step:key==Key.Down?step:0));
                Refresh();return true;
            }
            return false;
        }
    }
}
