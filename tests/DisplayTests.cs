using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

namespace Xiaoqi
{
    // Manual integration check on a Windows desktop. It deliberately primes the
    // WinForms screen cache, then feeds the capture path a generated pattern.
    // Never read desktop pixels, move the pointer or touch the clipboard.
    class DisplayTests
    {
        [DllImport("user32.dll")]
        static extern IntPtr GetThreadDpiAwarenessContext();
        [DllImport("user32.dll")]
        static extern IntPtr GetWindowDpiAwarenessContext(IntPtr handle);
        [DllImport("user32.dll")]
        static extern int GetAwarenessFromDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")]
        static extern bool AreDpiAwarenessContextsEqual(IntPtr a,IntPtr b);
        [DllImport("user32.dll")]
        static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out Drawing.Point point);
        static void Check(bool ok,string label)
        {
            if(!ok)throw new Exception(label);
        }
        static void VerifyHardwarePoint()
        {
            // Sample only. Never set the pointer or record its coordinates.
            for(int i=0;i<8;i++)
            {
                var first=CapturePixels.PointerPosition();
                Drawing.Point raw;
                using(new CapturePixels())Check(GetCursorPos(out raw),"physical cursor unavailable");
                var last=CapturePixels.PointerPosition();
                if(first==null || first!=last)continue;
                Check(first.Value==new Point(raw.X,raw.Y),"normal and per-monitor cursor samples disagree");
                Console.WriteLine("Physical pointer agreed across DPI contexts.");
                return;
            }
            Console.WriteLine("Pointer in motion. Skipped stationary comparison.");
        }
        static void VerifyHost(DesktopFrame frame)
        {
            var editor=new SnipEditor(frame.Image,false,null,null,null,()=>{},1.75);
            editor.SetScreens(frame.Screens);
            var host=Desk.SelectionWindow(editor);
            host.Opacity=0;host.ShowActivated=false;
            try
            {
                using(var pixels=new CapturePixels())pixels.Show(host,frame.Bounds);
                host.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>host.UpdateLayout()));
                using(var pixels=new CapturePixels())
                {
                    var handle=new WindowInteropHelper(host).Handle;
                    var client=pixels.ClientBounds(handle);
                    Console.WriteLine("Physical client after layout: "+client);
                    Check(client==frame.Bounds,"client no longer spans all screens");
                    Check(GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(handle))==2,
                        "capture window needs per-monitor input");
                }
                foreach(var area in frame.Screens)
                {
                    // A new capture starts without the previous screen's resize handles.
                    if(!editor.Selection.IsEmpty)
                    {
                        editor=new SnipEditor(frame.Image,false,null,null,null,()=>{},1.75);
                        editor.SetScreens(frame.Screens);
                        ((System.Windows.Controls.Viewbox)host.Content).Child=editor;
                        host.UpdateLayout();
                    }
                    using(new CapturePixels())
                    foreach(double x in new[]{area.Left,area.Right-1})
                    foreach(double y in new[]{area.Top,area.Bottom-1})
                    {
                        var expected=new Point(x+frame.Bounds.Left,y+frame.Bounds.Top);
                        var local=editor.PointFromScreen(expected);
                        var view=editor.PointToScreen(new Point(x,y));
                        Check((local-new Point(x,y)).Length<.51 && (view-expected).Length<.51,
                            "pixel mismatch at "+expected+" local "+local+" rendered "+view);
                    }
                    // Reproduce a sequence of native pixel samples, alternating between
                    // window messages (per-monitor) and normal dispatcher callbacks.
                    Point? sample=null;
                    editor.SetDesktop(frame,()=>sample);
                    var origin=new Vector(frame.Bounds.Left,frame.Bounds.Top);
                    sample=new Point(area.Right-1,area.Bottom-1)+origin;
                    Check(editor.PointerDown(1),"start physical drag");
                    int count=(int)Math.Min(256,Math.Min(area.Width,area.Height)-2);
                    for(int i=1;i<=count;i++)
                    {
                        sample-=new Vector(1,1);
                        if(i%2==0)
                        {
                            using(new CapturePixels())editor.PointerMove();
                        }
                        else editor.PointerMove();
                        if(i%16==0)host.UpdateLayout();
                        Check(editor.Selection==new Rect(area.Right-i-1,area.Bottom-i-1,i+1,i+1),
                            "drag drift at step "+i);
                    }
                    sample=area.TopLeft+origin;
                    editor.PointerUp();
                    Check(editor.Selection==area,"full reverse drag "+area+" selected "+editor.Selection);
                    Console.WriteLine("Continuous drag + full screen + four corners: "+area);
                }
                editor.HandleKey(Key.Escape,ModifierKeys.None);
            }
            finally{host.Close();}
        }

        [STAThread]
        public static int Main()
        {
            try
            {
                var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var ordinary=new Window();
                new WindowInteropHelper(ordinary).EnsureHandle();
                var before=GetThreadDpiAwarenessContext();
                Console.WriteLine("App virtual desktop: "+Forms.SystemInformation.VirtualScreen);
                foreach(var s in Forms.Screen.AllScreens)Console.WriteLine("App monitor: "+s.Bounds);
                var frame=DesktopFrame.ReadPixels((g,bounds)=>{
                    var physical=new Drawing.Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),
                        GetSystemMetrics(78),GetSystemMetrics(79));
                    Console.WriteLine("Physical desktop: "+physical);
                    Check(bounds==physical,"monitor union vs physical desktop");
                    g.Clear(Drawing.Color.MintCream);
                    g.FillRectangle(Drawing.Brushes.Crimson,bounds.Width-1,bounds.Height-1,1,1);
                });
                int[] marker=new int[1];
                frame.Image.CopyPixels(new Int32Rect(frame.Bounds.Width-1,frame.Bounds.Height-1,1,1),marker,4,0);
                Check((marker[0]&0xffffff)==0xdc143c,"last pixel missing from bitmap");
                Check(AreDpiAwarenessContextsEqual(before,GetThreadDpiAwarenessContext()),"scope after capture");
                VerifyHardwarePoint();
                VerifyHost(frame);
                Check(AreDpiAwarenessContextsEqual(before,GetThreadDpiAwarenessContext()),"scope after window");
                try{using(new CapturePixels())throw new OperationCanceledException();}
                catch(OperationCanceledException){}
                Check(AreDpiAwarenessContextsEqual(before,GetThreadDpiAwarenessContext()),"scope after error");
                ordinary.Close();application.Shutdown();
                Console.WriteLine("DPI restored. Synthetic capture layout passed.");
                return 0;
            }
            catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
    }
}
