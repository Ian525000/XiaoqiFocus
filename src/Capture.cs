using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing=System.Drawing;
using ImagingGdi=System.Drawing.Imaging;
using Forms=System.Windows.Forms;

namespace Xiaoqi
{
    // The editor always uses source pixels. Only the outer WPF window uses logical units.
    internal sealed class DesktopFrame
    {
        internal readonly Drawing.Rectangle Bounds;
        internal readonly Rect[] Screens;
        internal readonly BitmapSource Image;
        internal DesktopFrame(Drawing.Rectangle desktop,Drawing.Rectangle[] monitors,BitmapSource image)
        {
            Bounds=desktop;Image=image;
            if(image.PixelWidth!=desktop.Width || image.PixelHeight!=desktop.Height)
                throw new ArgumentException("Desktop dimensions changed");
            var regions=new List<Rect>();
            foreach(var screen in monitors)
            {
                var r=Drawing.Rectangle.Intersect(screen,desktop);
                if(r.Width>0 && r.Height>0)regions.Add(new Rect(r.Left-desktop.Left,r.Top-desktop.Top,r.Width,r.Height));
            }
            Screens=regions.ToArray();
        }
        internal static BitmapSource FreezeBitmap(Drawing.Bitmap bitmap)
        {
            var area=new Drawing.Rectangle(0,0,bitmap.Width,bitmap.Height);
            var data=bitmap.LockBits(area,ImagingGdi.ImageLockMode.ReadOnly,ImagingGdi.PixelFormat.Format32bppRgb);
            try
            {
                var frame=BitmapSource.Create(area.Width,area.Height,96,96,PixelFormats.Bgr32,
                    null,data.Scan0,checked(data.Stride*area.Height),data.Stride);
                frame.Freeze();
                return frame;
            }
            finally{bitmap.UnlockBits(data);}
        }
        // Called exactly once per explicit screenshot request. No polling or disk cache.
        internal static DesktopFrame Read()
        {
            return ReadPixels((g,bounds)=>g.CopyFromScreen(bounds.Location,Drawing.Point.Empty,
                bounds.Size,Drawing.CopyPixelOperation.SourceCopy));
        }
        internal static DesktopFrame ReadPixels(Action<Drawing.Graphics,Drawing.Rectangle> copy)
        {
            using(var pixels=new CapturePixels())
            {
                Drawing.Rectangle bounds;
                var monitors=pixels.Screens(out bounds);
                using(var surface=new Drawing.Bitmap(bounds.Width,bounds.Height,ImagingGdi.PixelFormat.Format32bppRgb))
                {
                    using(var g=Drawing.Graphics.FromImage(surface))copy(g,bounds);
                    return new DesktopFrame(bounds,monitors,FreezeBitmap(surface));
                }
            }
        }
    }

    public partial class Desk
    {
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);

        sealed class CaptureSession
        {
            internal Window Host;
            internal SnipEditor Editor;
            internal DispatcherTimer Delay;
            internal readonly List<Window> Hidden=new List<Window>();
            internal IntPtr Previous;
            internal Rect Desktop;
            internal bool Submitting;
            internal void Hide(Window window)
            {
                if(window==null || !window.IsVisible || window.WindowState==WindowState.Minimized)return;
                Hidden.Add(window);
                window.Hide();
            }
        }

        readonly List<Window> pins=new List<Window>();
        Func<DesktopFrame> readDesktop=DesktopFrame.Read;
        CaptureSession captureSession;
        bool finishAfterCapture;
        bool Capturing {get{return captureSession!=null;}}
        enum SnipAction { Copy, Save, Pin }

        void BeginCapture(bool hideMain=false)
        {
            if(testing || quitting || Capturing || SnipOutput.IsSaving || draggingChip)return;
            BeginSelection(hideMain,readDesktop);
        }
        void BeginSelection(bool hideMain,Func<DesktopFrame> acquire)
        {
            if(Capturing || quitting)return;
            StopRecording();guard.Reset();
            var current=new CaptureSession{Previous=GetForegroundWindow()};
            captureSession=current;
            try
            {
                if(chip.ContextMenu!=null)chip.ContextMenu.IsOpen=false;
                if(tray!=null)tray.ContextMenuStrip.Close();
                current.Hide(chip);current.Hide(morning);current.Hide(reviewPrompt);current.Hide(quick);current.Hide(toast);
                if(hideMain)current.Hide(full);
                foreach(var pin in pins)current.Hide(pin);
                // Let WPF popups and the desktop compositor remove menus and the floating cat.
                current.Delay=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(85)};
                current.Delay.Tick+=delegate{
                    current.Delay.Stop();
                    if(current!=captureSession || quitting)return;
                    try{OpenSelection(current,acquire());}
                    catch(Exception){CaptureFailed(current);}
                };
                current.Delay.Start();
            }
            catch(Exception){CaptureFailed(current);}
        }

        internal static Window SelectionWindow(SnipEditor editor)
        {
            var host=new Window{
                Title="小满截图",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.Manual,ShowInTaskbar=false,Topmost=true,
                Background=Brushes.Black,Content=new Viewbox{Stretch=Stretch.Fill,Child=editor}};
            host.SourceInitialized+=delegate{
                var handle=new WindowInteropHelper(host).Handle;
                HwndSource.FromHwnd(handle).AddHook(editor.ObserveMouseMessage);
            };
            return host;
        }
        void OpenSelection(CaptureSession current,DesktopFrame frame)
        {
            var matrix=source.CompositionTarget.TransformToDevice;
            double sx=matrix.M11,sy=matrix.M22;
            var rect=frame.Bounds;
            // Pins are ordinary app windows. The screenshot itself uses its own HWND's DPI.
            current.Desktop=new Rect(rect.Left/sx,rect.Top/sy,rect.Width/sx,rect.Height/sy);
            var editor=current.Editor=new SnipEditor(frame.Image,CaptureQuick,
                image=>SubmitSelection(current,SnipAction.Copy,image),
                image=>SubmitSelection(current,SnipAction.Save,image),
                image=>SubmitSelection(current,SnipAction.Pin,image),
                ()=>EndSelection(current,false),sx);
            editor.SetDesktop(frame,CapturePixels.PointerPosition);
            var host=current.Host=SelectionWindow(editor);
            host.Closed+=delegate{EndSelection(current,true);};
            host.Deactivated+=delegate{
                if(current!=captureSession || current.Submitting || SnipOutput.IsSaving)return;
                // Do not cover another app with a frozen desktop after the user switches away.
                host.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                    if(current==captureSession && !host.IsActive && !current.Submitting && !SnipOutput.IsSaving)
                    {
                        // The user switched apps intentionally. Leave the new foreground window alone.
                        current.Previous=IntPtr.Zero;
                        CancelCapture();
                    }
                }));
            };
            using(var pixels=new CapturePixels())pixels.Show(host,rect);
            // EnsureHandle creates the source before the WPF visual is attached.
            HwndSource.FromHwnd(new WindowInteropHelper(host).Handle).AddHook(SelectionMessages);
            FocusCapture();
        }
        IntPtr SelectionMessages(IntPtr window,int message,IntPtr wp,IntPtr lp,ref bool handled)
        {
            if(message==0x007e && Capturing) // monitor configuration changed
            {
                var current=captureSession;
                full.Dispatcher.BeginInvoke(new Action(()=>{if(current==captureSession)CancelCapture();}));
            }
            return IntPtr.Zero;
        }
        void FocusCapture()
        {
            var current=captureSession;
            if(current==null || current.Host==null || SnipOutput.IsSaving)return;
            current.Host.Activate();
            current.Editor.ActivateEditor();
        }
        void SubmitSelection(CaptureSession current,SnipAction action,BitmapSource image)
        {
            if(current!=captureSession || current.Submitting || quitting)return;
            Window pinned=null;
            current.Submitting=true;
            try
            {
                if(action==SnipAction.Copy)SnipOutput.Copy(image);
                else if(action==SnipAction.Save)
                {
                    if(!SnipOutput.Save(current.Host,image)){FocusCapture();return;}
                }
                else
                {
                    pinned=SnipOutput.Pin(image,current.Desktop);
                    pinned.Closed+=delegate{pins.Remove(pinned);if(!quitting)KeepMoment(2100);};
                    pinned.Show();pins.Add(pinned);
                }
            }
            catch(Exception)
            {
                if(current==captureSession)
                    current.Editor.ShowError(action==SnipAction.Copy?"剪贴板正忙，请重试或按 Ctrl + S 另存。":
                        action==SnipAction.Save?"未能保存，请换一个位置重试。":"未能置顶，请重试或复制。");
                return;
            }
            finally{current.Submitting=false;}
            EndSelection(current,false);
            if(pinned!=null && pinned.IsVisible)
                SetWindowPos(new WindowInteropHelper(pinned).Handle,new IntPtr(-1),0,0,0,0,0x0001|0x0002|0x0010);
        }
        void CaptureFailed(CaptureSession current)
        {
            EndSelection(current,false);
            if(!quitting && tray!=null)
                tray.ShowBalloonTip(3200,"小满截图","这次没能截取屏幕。请检查显示器和桌面状态后重试。",Forms.ToolTipIcon.Warning);
        }
        void CancelCapture()
        {
            if(Capturing)EndSelection(captureSession,false);
        }
        void EndSelection(CaptureSession current,bool hostClosed)
        {
            if(current!=captureSession)return;
            captureSession=null;
            if(current.Delay!=null)current.Delay.Stop();
            if(current.Host!=null)
            {
                current.Host.Content=null;
                if(!hostClosed && !quitting)current.Host.Close();
                current.Host=null;current.Editor=null;
            }
            if(quitting)return;
            foreach(var w in current.Hidden)
            {
                if(w!=full && w!=chip && w!=morning && w!=reviewPrompt && w!=quick && w!=toast && !pins.Contains(w))continue;
                if(w==chip)PositionFloating();
                bool activate=w.ShowActivated;
                w.ShowActivated=false;
                w.Show();
                w.ShowActivated=activate;
            }
            if(current.Previous!=IntPtr.Zero)SetForegroundWindow(current.Previous);
            guard.Reset();
            if(finishAfterCapture){finishAfterCapture=false;AnnounceFinish();}
            CheckPlanReminders(state.LocalNow);
        }
    }
}
