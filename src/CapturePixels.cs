using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Drawing=System.Drawing;

namespace Xiaoqi
{
    // Each capture gets a fresh physical desktop. WinForms caches screen rectangles
    // from the first caller, which may be the system-DPI floating timer.
    internal sealed class CapturePixels : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { internal int Left,Top,Right,Bottom; }
        delegate bool MonitorProc(IntPtr screen,IntPtr dc,ref NativeRect rect,IntPtr data);
        [DllImport("user32.dll")]
        static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")]
        static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorProc visit,IntPtr data);
        [DllImport("user32.dll")]
        static extern bool GetPhysicalCursorPos(out Drawing.Point point);
        [DllImport("user32.dll")]
        static extern bool GetClientRect(IntPtr hwnd,out NativeRect client);
        [DllImport("user32.dll")]
        static extern bool ClientToScreen(IntPtr hwnd,ref Drawing.Point point);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);

        IntPtr previous;
        // Only the capture read and the creation of its top-level window need
        // this override. Restore before any further timer / tray work can run.
        internal CapturePixels()
        {
            try
            {
                previous=SetThreadDpiAwarenessContext(new IntPtr(-4)); // per-monitor v2
                if(previous==IntPtr.Zero)previous=SetThreadDpiAwarenessContext(new IntPtr(-3));
            }
            catch(EntryPointNotFoundException){} // Older Windows has no thread-level override.
        }
        public void Dispose()
        {
            if(previous!=IntPtr.Zero)SetThreadDpiAwarenessContext(previous);
            previous=IntPtr.Zero;
        }
        // Keyboard shortcuts have no mouse message. Even GetPhysicalCursorPos can
        // return virtualized coordinates from a system-DPI dispatcher callback.
        internal static Point? PointerPosition()
        {
            using(new CapturePixels())
            {
                Drawing.Point point;
                if(!GetPhysicalCursorPos(out point))return null;
                return new Point(point.X,point.Y);
            }
        }
        internal Drawing.Rectangle[] Screens(out Drawing.Rectangle bounds)
        {
            Drawing.Point cursor;
            bool hasCursor=GetPhysicalCursorPos(out cursor);
            var screens=new List<Drawing.Rectangle>();
            MonitorProc visit=delegate(IntPtr monitor,IntPtr dc,ref NativeRect r,IntPtr data){
                var rect=Drawing.Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
                if(rect.Width>0 && rect.Height>0)
                {
                    if(hasCursor && rect.Contains(cursor))screens.Insert(0,rect);
                    else screens.Add(rect);
                }
                return true;
            };
            if(!EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,visit,IntPtr.Zero) || screens.Count==0)
                throw new InvalidOperationException("Cannot determine desktop bounds");
            bounds=screens[0];
            for(int i=1;i<screens.Count;i++)bounds=Drawing.Rectangle.Union(bounds,screens[i]);
            return screens.ToArray();
        }
        internal Drawing.Rectangle ClientBounds(IntPtr handle)
        {
            NativeRect client;
            var origin=Drawing.Point.Empty;
            if(!GetClientRect(handle,out client) || !ClientToScreen(handle,ref origin))
                throw new InvalidOperationException("Cannot measure screenshot window");
            return new Drawing.Rectangle(origin.X,origin.Y,client.Right-client.Left,client.Bottom-client.Top);
        }
        internal void Show(Window host,Drawing.Rectangle rect)
        {
            // Create the HWND inside this context so Windows delivers mouse input
            // in the same pixel space. Let the Viewbox transform the editor once.
            var handle=new WindowInteropHelper(host).EnsureHandle();
            var transform=HwndSource.FromHwnd(handle).CompositionTarget.TransformFromDevice;
            host.Left=rect.Left*transform.M11;
            host.Top=rect.Top*transform.M22;
            host.Width=rect.Width*transform.M11;
            host.Height=rect.Height*transform.M22;
            host.Show();
            if(!SetWindowPos(handle,new IntPtr(-1),rect.Left,rect.Top,rect.Width,rect.Height,0x0010|0x0200)
                || ClientBounds(handle)!=rect)
                throw new InvalidOperationException("Cannot cover the physical desktop");
        }
    }
}
