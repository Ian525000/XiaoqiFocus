using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xiaoqi
{
    public class StartupTests
    {
        [STAThread]
        public static int Main()
        {
            try {Desk.TestLoginOption();return 0;}
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }

    public partial class Desk
    {
        static int loginCount;
        static void LoginCheck(bool ok,string subject)
        {
            if(!ok)throw new Exception(subject);
            loginCount++;
        }

        Button LoginControl(string caption)
        {
            var item=main.Children.OfType<Button>().SingleOrDefault(b=>AutomationProperties.GetName(b)==caption);
            LoginCheck(item!=null,"missing "+caption);
            return item;
        }

        void LoginClick(string caption)
        {
            var button=LoginControl(caption);
            LoginCheck(button.IsEnabled,"disabled "+caption);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        void LoginPreview(string name)
        {
            TextOptions.SetTextFormattingMode(main,TextFormattingMode.Display);
            main.Measure(new Size(main.Width,main.Height));
            main.Arrange(new Rect(0,0,main.Width,main.Height));
            main.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)main.Width*2,(int)main.Height*2,192,192,PixelFormats.Pbgra32);
            bmp.Render(main);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create("tests/"+name+".png"))png.Save(stream);
            foreach(var label in main.Children.OfType<TextBlock>().Where(t=>Canvas.GetTop(t)>530))
            {
                var copy=Label(label.Text,label.FontSize,Ink,label.FontWeight==FontWeights.Bold);
                copy.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                LoginCheck(copy.DesiredSize.Width<=label.Width && Canvas.GetTop(label)+label.ActualHeight<=H,
                    "login caption clipped: "+label.Text);
            }
        }

        internal static void TestLoginOption()
        {
            LoginCheck(LoginStartup.Parse(new string[0])==LaunchMode.Main,"manual open");
            LoginCheck(LoginStartup.Parse(new[]{"--tray"})==LaunchMode.Tray,"silent startup");
            LoginCheck(LoginStartup.Parse(new[]{"--morning"})==LaunchMode.Morning,"reminder check");
            LoginCheck(LoginStartup.Parse(new[]{"--tray","--morning"})==LaunchMode.Main,"no ambiguous switches");

            // The fake command slot is the only startup storage touched in this test.
            string dir=Path.Combine(Environment.CurrentDirectory,"tests","ui-login-"+Guid.NewGuid().ToString("N"));
            const string path=@"C:\测试 文件夹\小憩专注-试用版.exe";
            const string expected="\""+path+"\" --tray";
            const string moved="\"D:\\旧版\\小憩专注-试用版.exe\" --tray";
            const string toggle="登录后自动启动，已";
            string slot=null,observed;
            int writes=0;
            var option=new LoginStartup(path,()=>slot,(before,after)=>{
                LoginCheck(before==slot,"changed command");
                writes++;slot=after;
            });
            try
            {
                DateTime now=new DateTime(2026,12,16,9,30,0,DateTimeKind.Local);
                var d=new Desk(new Engine(dir,()=>now.ToUniversalTime()),true,true){loginStartup=option};
                d.plans.Add(now.AddDays(-1),"整理汇报提纲");
                d.OpenPlan();
                LoginCheck(d.plans.ShouldAsk(now) && writes==0 && slot==null,"off by default, morning independently enabled");
                d.planInput.Text="保留未提交的计划";
                d.LoginClick(toggle+"关闭");
                LoginCheck(writes==1 && slot==expected && d.planInput.Text=="保留未提交的计划","quoted path and unsaved draft");
                LoginCheck(d.plans.ShouldAsk(now),"login change does not mark as asked");
                d.LoginClick("早晚提醒");d.LoginClick("计划提醒，已开启");d.LoginClick("保存设置");
                LoginCheck(!new Planner(dir).ShouldAsk(now) && slot==expected && writes==1,"independent morning toggle");
                d.LoginClick(toggle+"开启");
                LoginCheck(!d.plans.Enabled && slot==null && writes==2,"manual opt out");
                d.LoginClick("早晚提醒");d.LoginClick("计划提醒，已关闭");d.LoginClick("保存设置");
                LoginCheck(new Planner(dir).ShouldAsk(now) && slot==null && writes==2,"re-enable morning only");
                d.planInput.Text="核对图 2 的单位、改完讨论部分、准备组会";
                d.SubmitPlan();
                d.LoginClick(toggle+"关闭");
                d.LoginPreview("PlanLogin");
                LoginCheck(d.planList.ScrollableHeight<1 && writes==3,"three visible tasks");
                LoginCheck(!new Planner(dir).ShouldAsk(now) && !new Planner(dir).ShouldAsk(now.AddDays(3)) &&
                    new Planner(dir).ShouldAsk(now.AddDays(1)),"planned day, weekend and next workday");
                slot=moved;
                d.Render();d.LoginPreview("PlanLoginMoved");
                LoginCheck(slot==moved && writes==3,"no silent path takeover");
                d.LoginClick("更新路径");
                LoginCheck(slot==expected && writes==4,"manual path repair");
                LoginCheck(option.Inspect(out observed)==LoginState.On && option.Set(observed,true)=="" && writes==4,"idempotent");
                slot=moved;
                d.LoginClick(toggle+"开启");
                LoginCheck(slot==moved && writes==4,"protect stale selection");
                d.Render();d.LoginClick(toggle+"开启");
                LoginCheck(slot==null && writes==5,"explicit removal of previous location");
                foreach(var unknown in new[]{"",path,expected+" --other",moved+" ",moved.Replace("旧版","..\\旧版"),
                    moved.Replace(" --tray"," --morning"),moved.Replace("小憩专注-试用版","其他软件")})
                {
                    slot=unknown;
                    LoginCheck(option.Inspect(out observed)==LoginState.Conflict && option.Set(observed,true)!="" &&
                        option.Set(observed,false)!="" && slot==unknown && writes==5,"do not override unrelated launchers");
                }
                d.Render();
                LoginCheck(!d.LoginControl(toggle+"关闭").IsEnabled,"occupied name protected");
                var denied=new LoginStartup(path,()=>{throw new UnauthorizedAccessException();},(a,b)=>writes++);
                LoginCheck(denied.Inspect(out observed)==LoginState.Unavailable && denied.Set(null,true)!="" && writes==5,
                    "unavailable startup settings");
                var tooLong=new LoginStartup(@"C:\"+new String('a',245)+@"\file.exe",()=>null,(a,b)=>writes++);
                LoginCheck(tooLong.Set(null,true)!="" && writes==5,"reject truncated startup command");
                d.loginStartup=new LoginStartup(path,()=>null,(a,b)=>{throw new UnauthorizedAccessException();});
                d.Render();d.LoginClick(toggle+"关闭");
                LoginCheck(d.LoginControl(toggle+"关闭").IsEnabled &&
                    d.main.Children.OfType<TextBlock>().Any(t=>t.Text.Contains("权限")),"error feedback and retry");
                Console.WriteLine("Tray startup, independent reminders and command ownership: "+loginCount+" checks passed.");
            }
            finally
            {
                if(Directory.Exists(dir))
                {
                    File.Delete(Path.Combine(dir,"planner.xml"));
                    File.Delete(Path.Combine(dir,"state.xml"));
                    Directory.Delete(dir,false);
                }
            }
        }
    }
}
