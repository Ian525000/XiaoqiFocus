using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

namespace Xiaoqi
{
    public partial class Desk
    {
        bool draggingChip,positionQueued;

        void SetupFloating()
        {
            var menu=new ContextMenu{FontFamily=Sans,FontSize=14};
            var open=new MenuItem{Header="打开主窗口",Icon=Icon("big",16,Green)};
            var hide=new MenuItem{Header="暂时隐藏",Icon=Icon("minus",16,Green)};
            var reset=new MenuItem{Header="移回右下角",Icon=Icon("mini",16,Green)};
            open.Click+=(s,e)=>ShowMain();
            hide.Click+=(s,e)=>HideFloating();
            reset.Click+=(s,e)=>{
                state.MiniLeft=state.MiniBottom=null;
                PositionFloating();
                state.Save();
            };
            menu.Items.Add(open);menu.Items.Add(hide);menu.Items.Add(reset);
            menu.Items.Add(new Separator());
            var capture=new MenuItem{Header="立即截图",Icon=Icon("capture",16,Green)};
            capture.Click+=(s,e)=>BeginCapture();
            menu.Opened+=(s,e)=>capture.InputGestureText=CaptureKeyActive?ShortcutText(4):"";
            menu.Items.Add(capture);
            var shortcuts=new MenuItem{Header="快捷键与截图",Icon=Icon("keys",16,Green)};
            shortcuts.Click+=(s,e)=>{Go("hotkeys");ShowMain();};
            menu.Items.Add(shortcuts);
            chip.ContextMenu=menu;
            chip.PreviewKeyDown+=(s,e)=>{
                if(e.Key!=Key.Escape || menu.IsOpen || draggingChip)return;
                e.Handled=true;
                ShowMain();
            };
            chip.SourceInitialized+=(s,e)=>{
                var windowSource=PresentationSource.FromVisual(chip) as HwndSource;
                if(windowSource!=null)windowSource.AddHook(FloatingMessages);
            };
            PositionFloating();
        }

        IntPtr FloatingMessages(IntPtr window,int message,IntPtr wp,IntPtr lp,ref bool handled)
        {
            const int WM_DISPLAYCHANGE=0x7e,WM_SETTINGCHANGE=0x1a,WM_DPICHANGED=0x02e0;
            if(!quitting && !positionQueued &&
                (message==WM_DISPLAYCHANGE || message==WM_SETTINGCHANGE || message==WM_DPICHANGED))
            {
                positionQueued=true;
                chip.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                    positionQueued=false;
                    PositionFloating();
                }));
            }
            return IntPtr.Zero;
        }

        void DragFloating(MouseButtonEventArgs e)
        {
            if(chip==null || draggingChip || e.LeftButton!=MouseButtonState.Pressed)return;
            double x=chip.Left,y=chip.Top;
            draggingChip=true;
            try{chip.DragMove();}
            catch(InvalidOperationException){}
            finally{draggingChip=false;}
            if(quitting)return;
            bool moved=Math.Abs(chip.Left-x)>.5 || Math.Abs(chip.Top-y)>.5;
            if(moved)
            {
                state.MiniLeft=chip.Left;
                state.MiniBottom=chip.Top+chip.Height;
            }
            PositionFloating();
            if(moved)
            {
                state.MiniLeft=chip.Left;
                state.MiniBottom=chip.Top+chip.Height;
                state.Save();
            }
        }

        // Screen exposes device pixels. Window coordinates in this system-DPI-aware
        // app are logical units, including on displays left of or above the primary.
        static IEnumerable<Rect> SecondaryWorkAreas()
        {
            var primary=Screen.PrimaryScreen;
            if(primary==null)yield break;
            double sx=SystemParameters.PrimaryScreenWidth/primary.Bounds.Width;
            double sy=SystemParameters.PrimaryScreenHeight/primary.Bounds.Height;
            foreach(var screen in Screen.AllScreens)
            {
                if(screen.Primary)continue;
                var r=screen.WorkingArea;
                if(r.Width*sx>20 && r.Height*sy>20)yield return new Rect(r.Left*sx,r.Top*sy,r.Width*sx,r.Height*sy);
            }
        }

        // Select a display from the timer row, independent of the extra panel above it.
        // Temporary clamping must never overwrite a user's saved bottom edge.
        static Rect FloatingBounds(Size view,Rect primary,IEnumerable<Rect> others,double? left,double? bottom)
        {
            Rect area=primary;
            bool anchored=false;
            if(left.HasValue && bottom.HasValue && !Double.IsNaN(left.Value) && !Double.IsNaN(bottom.Value)
                && !Double.IsInfinity(left.Value) && !Double.IsInfinity(bottom.Value))
            {
                var timer=new Rect(left.Value,bottom.Value-116,view.Width+20,116);
                var overlap=Rect.Intersect(primary,timer);
                double best=overlap.IsEmpty?0:overlap.Width*overlap.Height;
                foreach(var candidate in others)
                {
                    overlap=Rect.Intersect(candidate,timer);
                    if(overlap.IsEmpty || overlap.Width*overlap.Height<=best)continue;
                    best=overlap.Width*overlap.Height;
                    area=candidate;
                }
                anchored=best>0;
            }
            double scale=Math.Min(1,Math.Min((area.Height-20)/view.Height,(area.Width-20)/view.Width));
            double width=Math.Min(area.Width,Math.Ceiling(view.Width*scale)+20);
            double height=Math.Min(area.Height,Math.Ceiling(view.Height*scale)+20);
            double x=anchored?left.Value:area.Right-width-13;
            double y=(anchored?bottom.Value:area.Bottom-10)-height;
            return new Rect(Math.Max(area.Left,Math.Min(x,area.Right-width)),
                Math.Max(area.Top,Math.Min(y,area.Bottom-height)),width,height);
        }

        void PositionFloating()
        {
            if(chip==null || quitting || draggingChip)return;
            var bounds=FloatingBounds(new Size(mini.Width,mini.Height),SystemParameters.WorkArea,
                SecondaryWorkAreas(),state.MiniLeft,state.MiniBottom);
            chip.Width=bounds.Width;chip.Height=bounds.Height;
            chip.Left=bounds.Left;chip.Top=bounds.Top;
        }
    }
}
