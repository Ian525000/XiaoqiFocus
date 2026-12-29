using System;
using System.Windows;
using System.Windows.Media;
using System.IO;
using System.Windows.Interop;
using System.Windows.Threading;
namespace Xiaoqi
{
    class ShellTests
    {
        [STAThread]
        public static int Main()
        {
            try {Desk.NativeTest();return 0;}
            catch (Exception ex) {Console.Error.WriteLine(ex);return 1;}
        }
    }
    public partial class Desk
    {
        static void Expect(bool ok, string where){if(!ok) throw new Exception(where);}
        static DesktopFrame TestFrame()
        {
            var area=new System.Drawing.Rectangle(36,36,564,284);
            using(var bmp=new System.Drawing.Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                using(var g=System.Drawing.Graphics.FromImage(bmp))g.Clear(System.Drawing.Color.MintCream);
                return new DesktopFrame(area,new[]{area},DesktopFrame.FreezeBitmap(bmp));
            }
        }
        static void CaptureWindows(Desk d,ref DateTime now)
        {
            // Deliberately substitute a drawing. No desktop pixels, real clipboard or global key presses.
            DesktopFrame frame=TestFrame();
            var state=d.state;
            var timer=state.Remaining;
            Expect(d.chip.IsVisible && d.chip.ContextMenu.Items.Count>=6,"capture from mini");
            var claim=d.claimKey;
            var release=d.releaseKey;
            var read=d.readDesktop;
            int reads=0;
            d.claimKey=(id,chord)=>id==4 && chord==0x0141;
            d.releaseKey=id=>{};
            d.readDesktop=()=>{reads++;return frame;};
            state.Hotkeys=true;
            d.BindKeys();
            bool handled=false;
            d.Messages(d.hwnd,0x0312,new IntPtr(4),new IntPtr(0x00410001),ref handled);
            d.full.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            var first=d.captureSession;
            Expect(handled&&d.Capturing&&!d.chip.IsVisible&&first.Hidden.Contains(d.chip),"Alt+A hides cat before capture");
            d.BeginSelection(true,()=>{throw new Exception("duplicate call");});
            Expect(first==d.captureSession,"coalesce repeated request");
            var limit=DateTime.UtcNow.AddSeconds(3);
            while(d.Capturing && first.Host==null && DateTime.UtcNow<limit)
            {
                d.full.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                System.Threading.Thread.Sleep(8);
            }
            Expect(reads==1 && first.Host!=null && first.Host.IsVisible && first.Host.Topmost && first.Editor!=null,"open synthetic overlay once");
            state.Hotkeys=false;d.UnbindKeys();
            d.claimKey=claim;d.releaseKey=release;d.readDesktop=read;
            now=now.AddSeconds(2);d.OnTick();
            Expect(state.Remaining==timer-2,"timer still running");
            first.Editor.HandleKey(System.Windows.Input.Key.Escape,System.Windows.Input.ModifierKeys.None);
            Expect(!d.Capturing && d.chip.IsVisible && !d.full.IsVisible,"Esc restores mini");
            d.PausePlay();
            d.BeginSelection(false,()=>frame);
            var second=d.captureSession;second.Delay.Stop();d.OpenSelection(second,frame);
            second.Editor.Press(new Point(10,15),1);second.Editor.Release(new Point(246,115));
            second.Host.UpdateLayout();
            var button=FindButton(second.Editor,"贴到桌面");
            Expect(button!=null&&button.IsVisible,"real pin button");
            button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Expect(!d.Capturing && d.pins.Count==1 && d.pins[0].IsVisible && d.pins[0].Topmost,"pin on desktop");
            d.ShowMain();
            d.BeginSelection(true,()=>frame);
            var third=d.captureSession;third.Delay.Stop();d.OpenSelection(third,frame);
            Expect(!d.pins[0].IsVisible && !d.full.IsVisible,"hide pin and main together");
            now=now.AddSeconds(6);d.OnTick();
            third.Host.Close();
            Expect(!d.Capturing && d.pins[0].IsVisible && d.full.IsVisible &&
                state.Phase==Phase.Paused && state.Remaining==timer-2,"restore on window close");
            d.pins[0].Close();Expect(d.pins.Count==0,"release closed pin");
            d.PausePlay();d.ShowMini();
            d.BeginSelection(false,()=>frame);
            var fourth=d.captureSession;fourth.Delay.Stop();d.OpenSelection(fourth,frame);
            now=now.AddSeconds(state.Remaining);d.OnTick();
            Expect(d.done && d.finishAfterCapture && d.Capturing && !d.chip.IsVisible && d.toast==null,"hold notification until done");
            d.CancelCapture();
            Expect(!d.Capturing && !d.finishAfterCapture && d.chip.IsVisible && d.done,"restore completion");
            d.HideFloating();
            d.BeginSelection(false,()=>frame);
            d.CancelCapture();
            Expect(!d.chip.IsVisible&&!d.full.IsVisible&&d.temporarilyHidden,"keep manual hide");
            d.ShowMini();
            Console.WriteLine("Synthetic capture window, pin, cancel and timer paths passed.");
        }
        static System.Windows.Controls.Button FindButton(DependencyObject root,string name)
        {
            var button=root as System.Windows.Controls.Button;
            if(button!=null && System.Windows.Automation.AutomationProperties.GetName(button)==name)return button;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            {
                var match=FindButton(VisualTreeHelper.GetChild(root,i),name);
                if(match!=null)return match;
            }
            return null;
        }
        static void ClickShell(DependencyObject view,string name)
        {
            var b=FindButton(view,name);
            Expect(b!=null && b.IsVisible && b.IsEnabled,"Missing shell button "+name);
            b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        }
        static void GuideWindows(string path,DateTime now)
        {
            var data=new Engine(path,()=>now.ToUniversalTime()){Sound=false,Reminders=false,Hotkeys=false};
            var d=new Desk(data,false,true,true);
            try
            {
                d.full.Opacity=d.chip.Opacity=0;
                d.ShowMain();ClickShell(d.main,"开始 2 分钟");
                Expect(!d.full.IsVisible && d.chip.IsVisible && d.chipTime.Text=="02:00" &&
                    d.morning==null && d.reviewPrompt==null,"First start opens floating timer without prompts");
                now=now.AddSeconds(5);d.OnTick();
                ClickShell(d.mini,"打开计时器");
                Expect(d.full.IsVisible && !d.chip.IsVisible && d.page=="home" &&
                    data.Phase==Phase.Running && data.Remaining==115,"Click cat to return to running timer");
            }
            finally
            {
                d.Cleanup();d.chip.Close();d.full.Close();
                File.Delete(Path.Combine(path,"state.xml"));
                File.Delete(Path.Combine(path,"planner.xml"));
                Directory.Delete(path,false);
            }
        }
        internal static void NativeTest()
        {
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"shell-"+Guid.NewGuid().ToString("N"));
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            try
            {
                var now=new DateTime(2026,12,11,9,30,0,DateTimeKind.Local);
                GuideWindows(Path.Combine(path,"guide"),now);
                var data=new Engine(path,()=>now.ToUniversalTime()){Sound=false,Reminders=false,Hotkeys=false};
                // The tray only sends prompts once the initial setup has been accepted.
                var d=new Desk(data,false,true,true);
                Expect(!d.plans.Configured && d.page=="guide" && !d.full.IsVisible && d.morning==null && d.reviewPrompt==null,
                    "Unconfirmed preferences stay quiet");
                d.full.Opacity=0;d.tipSent=true;
                d.ShowMain();
                Expect(d.full.IsVisible && d.page=="guide","First regular open presents guide");
                ClickShell(d.main,"设置早晚提醒");
                ClickShell(d.main,"保存提醒");
                Expect(d.plans.Configured && d.page=="plan" && d.morning==null && !d.plans.ShouldAsk(now),"One in-app check-in on setup");
                d.ToTray();
                now=now.AddDays(4);d.OnTick();
                d.CheckPlanReminders(now);
                Expect(!d.full.IsVisible && d.morning!=null && d.morning.IsVisible && !d.morning.ShowActivated,"Quiet morning invitation from tray");
                d.morning.Opacity=0;d.HideMorning();d.CheckPlanReminders(now);
                Expect(d.morning==null && !new Planner(path).ShouldAsk(now),"No second invite");
                now=now.Date.AddHours(21).AddSeconds(-1);d.CheckPlanReminders(now);
                Expect(d.reviewPrompt==null,"No early review");
                now=now.AddSeconds(1);d.CheckPlanReminders(now);
                Expect(d.reviewPrompt!=null && d.reviewPrompt.IsVisible && !d.reviewPrompt.ShowActivated &&
                    !d.full.IsVisible && !d.plans.Reviewed(now),"Evening prompt is separate, quiet and optional");
                d.reviewPrompt.Opacity=0;d.HideReview();d.CheckPlanReminders(now);
                Expect(d.reviewPrompt==null && !new Planner(path).ShouldReview(now),"Do not repeat a skipped review");
                now=now.Date.AddDays(1).AddHours(9).AddMinutes(30).AddSeconds(-1);d.OnTick();
                Expect(d.morning==null && d.reviewPrompt==null,"Yesterday's review closed");
                d.plans.Add(now,"提前写下计划");
                now=now.AddSeconds(1);d.CheckPlanReminders(now);
                Expect(d.morning==null,"Planned ahead");
                now=now.AddDays(1).AddSeconds(-1);d.OnTick();d.CheckPlanReminders(now);
                Expect(d.morning==null,"Wait until 09:30");
                now=now.AddSeconds(1);d.CheckPlanReminders(now);
                Expect(d.morning!=null&&d.morning.IsVisible,"Weekday invitation");
                d.morning.Opacity=0;d.OpenPlan();
                Expect(d.morning==null&&d.page=="plan"&&d.full.IsVisible,"Go to plan");
                d.full.Opacity=0;d.chip.Opacity=0;d.tipSent=true;
                d.plans.Add(now,"长任务模拟");
                d.EditDuration(d.plans.Items(now)[0]);
                d.full.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                Expect(d.durationField.IsVisible && d.durationField.SelectedText=="10","Duration entry is ready");
                d.durationField.Text="105";d.SaveDuration(true);
                Expect(data.Remaining==6300 && d.chip.IsVisible && d.chipTime.Text=="1:45:00","Custom plan to mini");
                var area=SystemParameters.WorkArea;
                Expect(d.chip.Topmost && Math.Abs(d.chip.Top+d.chip.Height-area.Bottom+10)<1 &&
                    Math.Abs(d.chip.Left+d.chip.Width-area.Right+13)<1,"Pinned at work area bottom right");
                d.ShowMain();d.Minimize();
                Expect(!d.full.IsVisible&&d.chip.IsVisible,"Minimize goes to mini");
                d.ShowMain();d.full.WindowState=WindowState.Minimized;
                d.full.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                Expect(!d.full.IsVisible&&d.chip.IsVisible,"Native minimize goes to mini");
                d.ShowMain();d.full.Close();
                Expect(!d.full.IsVisible&&d.chip.IsVisible&&data.Phase==Phase.Running,"Alt F4 goes to mini");
                now=now.AddSeconds(468);d.OnTick();
                d.ShowMain();d.PausePlay();d.CloseMain();
                Expect(!d.full.IsVisible&&d.chip.IsVisible&&data.Remaining==5832&&data.Phase==Phase.Paused,"Close keeps pause");
                data.MiniLeft=area.Left+60;data.MiniBottom=area.Top+190;d.PositionFloating();
                Expect(Math.Abs(d.chip.Top+d.chip.Height-area.Top-190)<1,"Remember custom corner");
                ((System.Windows.Controls.MenuItem)d.chip.ContextMenu.Items[2]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                Expect(!data.MiniLeft.HasValue&&!data.MiniBottom.HasValue&&Math.Abs(d.chip.Top+d.chip.Height-area.Bottom+10)<1,"Reset corner");
                ((System.Windows.Controls.MenuItem)d.chip.ContextMenu.Items[1]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                Expect(!d.chip.IsVisible && !d.full.IsVisible&&d.temporarilyHidden,"Manual hide");
                d.ShowMini();d.RequestEnd();
                Expect(d.full.IsVisible&&!d.chip.IsVisible && d.stopping,"Confirm from mini");
                d.CancelFinish();Expect(d.chip.IsVisible&&data.Phase==Phase.Paused,"Go back to paused mini");
                d.PausePlay();d.RequestEnd();now=now.AddSeconds(20);d.Settle(true);
                Expect(data.TaskDone&&data.ElapsedSeconds==468&&d.plans.Items(now)[0].Done,"Early completion sync");
                d.CloseMain();Expect(!d.chip.IsVisible&&!d.full.IsVisible,"Settled close to tray");
                d.EndRound();d.ShowMain();d.CloseMain();
                Expect(!d.chip.IsVisible&&!d.full.IsVisible,"Idle close to tray");
                data.MiniOnStart=false;d.StartSelected();
                Expect(d.full.IsVisible&&!d.chip.IsVisible,"Manual main still available");
                data.KeepMini=false;d.CloseMain();Expect(!d.chip.IsVisible&&!d.full.IsVisible,"Opt out");
                data.KeepMini=true;data.MiniOnStart=true;d.ShowMain();d.CloseMain();
                CaptureWindows(d,ref now);
                Expect(d.chip.IsVisible&&d.done&&d.chipTime.Text=="到点啦","Time up stays visible");
                d.EndRound();d.ShowMain();
                d.Go("home");
                now=now.AddDays(2);d.OnTick();d.CheckPlanReminders(now);
                Expect(d.morning==null,"Weekend");
                d.full.Opacity=0; d.chip.Opacity=0;
                d.full.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                Expect(d.full.IsVisible && !d.chip.IsVisible && d.tray.Visible && d.tray.Icon!=null,"Startup or icon");
                Expect(!d.keyJ && !d.keyK && !d.keyU,"Native test must not take real global shortcuts");
                d.tipSent=true;d.ToTray();
                Expect(!d.full.IsVisible,"Hide to tray");
                bool handled=false;
                // Exercise routing without claiming shortcuts from a running copy.
                data.Hotkeys=true;
                d.Messages(d.hwnd,0x0312,new IntPtr(1),IntPtr.Zero,ref handled);
                d.full.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                Expect(handled && d.chip.IsVisible && data.Mode==Mode.Wait,"Wait hotkey");
                d.ShowMain();d.CloseMain();Expect(d.chip.IsVisible&&d.CanPlay,"Waiting also stays visible");
                double bottom=d.chip.Top+d.chip.Height;
                d.OpenCompanion();
                Expect(d.chip.IsVisible && d.mini.Height==194,"Show selector");
                d.StartBreath(false);
                Expect(d.breathing.IsEnabled&&d.mini.Height==400 && Math.Abs(d.chip.Top+d.chip.Height-bottom)<1,"Grow up above timer");
                now=now.AddSeconds(30);d.UpdateExercise();
                Expect(d.exercise==null&&d.breathing==null&&d.mini.Height==144,"Stop animation and collapse");
                d.StartGrid(3);d.OpenUrge();
                Expect(d.exercise==null&&d.page=="urge"&&d.full.IsVisible,"Phone interrupts grid");
                d.Calm();
                Expect(d.chip.IsVisible&&data.GridPlayed&&!data.UrgePending,"Return to waiting mini");
                d.OpenStep();
                Expect(d.full.IsVisible && d.stepField!=null,"Edit a step from the floating window");
                d.stepField.Text="检查单位";d.ShowMini();
                Expect(d.chip.IsVisible && data.WaitStep=="检查单位","Show updated step");
                d.QuickNote();d.quick.Opacity=0;
                Expect(d.quick.IsVisible,"Quick note");
                d.quick.Close();d.ShowMain();
                Expect(!d.chip.IsVisible && d.full.IsVisible && d.quick==null,"Main window");
                d.Notice("微信");d.toast.Opacity=0;
                Expect(d.toast.IsVisible&&!d.toast.ShowActivated,"Notification");
                d.HideToast();
                d.OpenUrge();d.Calm();
                d.Quit();
                var reopened=new Engine(path);
                Expect(reopened.Phase==Phase.Paused && !reopened.SaveFailed, "Clean shutdown");
                Console.WriteLine("Native prompt, weekend, custom & native minimize/close, timer, position, tray, completion and shutdown passed");
            }
            finally
            {
                string file=Path.Combine(path,"state.xml");
                if(File.Exists(file))File.Delete(file);
                File.Delete(Path.Combine(path,"planner.xml"));
                if(Directory.Exists(path))Directory.Delete(path,false);
            }
        }
    }
}
