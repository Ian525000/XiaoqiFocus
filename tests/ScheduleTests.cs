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
    internal class ScheduleTests
    {
        [STAThread] static int Main()
        {
            try { Desk.RunScheduleChecks(); return 0; }
            catch(Exception e){ Console.Error.WriteLine(e); return 1; }
        }
    }

    public partial class Desk
    {
        static int scheduleChecks;
        static void VerifyPlan(bool result,string message)
        {
            if(!result)throw new Exception("Schedule: "+message);
            scheduleChecks++;
        }
        void ClickPlan(string name,Canvas view=null)
        {
            var b=(view??main).Children.OfType<Button>().FirstOrDefault(t=>AutomationProperties.GetName(t)==name);
            VerifyPlan(b!=null && b.IsEnabled,"no button "+name+" on "+page);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void SeePlan(string name,Canvas view=null)
        {
            view=view??main;
            TextOptions.SetTextFormattingMode(view,TextFormattingMode.Display);
            view.Measure(new Size(view.Width,view.Height));
            view.Arrange(new Rect(0,0,view.Width,view.Height));view.UpdateLayout();
            foreach(FrameworkElement e in view.Children)
            {
                double x=Canvas.GetLeft(e),y=Canvas.GetTop(e);
                VerifyPlan(x>=0 && y>=0 && x+e.ActualWidth<=view.Width+1 && y+e.ActualHeight<=view.Height+1,"bounds "+name+" "+e);
                var bt=e as Button;
                if(bt!=null && bt.Content is FrameworkElement)
                    VerifyPlan(((FrameworkElement)bt.Content).ActualWidth<=bt.ActualWidth+1,"cropped "+AutomationProperties.GetName(bt));
            }
            if(name==null)return;
            var pic=new RenderTargetBitmap((int)view.Width*2,(int)view.Height*2,192,192,PixelFormats.Pbgra32);
            pic.Render(view);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(pic));
            using(var stream=File.Create("tests/"+name+".png"))png.Save(stream);
        }
        internal static void RunScheduleChecks()
        {
            string root=Path.Combine(Environment.CurrentDirectory,"tests","schedule-"+Guid.NewGuid().ToString("N"));
            var now=new DateTime(2026,12,19,8,14,0,DateTimeKind.Local);
            Func<string,Desk> open=name=>new Desk(new Engine(Path.Combine(root,name),()=>now.ToUniversalTime()),true,false,true);
            try
            {
                var d=open("new");
                VerifyPlan(d.firstSchedule && d.page=="schedule" && !d.plans.Configured,"first confirmation");
                VerifyPlan(!d.allDays && d.planOn && d.ReviewOn && d.planClock=="09:30" && d.reviewClock=="21:00","defaults");
                d.SeePlan("WelcomeSchedule");
                d.state.Save();d=open("new");
                VerifyPlan(d.page=="schedule","quitting before confirmation");
                d.ClickPlan("全周 · 每天");
                d.ClickPlan("计划提醒，已开启");
                VerifyPlan(!d.ReviewOn && !d.planField.IsEnabled && !d.reviewField.IsEnabled,"linked opt-out");
                d.ClickPlan("单独开启");d.SeePlan(null);
                VerifyPlan(d.ReviewOn && d.reviewField.IsEnabled,"evening alone");
                d.ClickPlan("关闭");d.ClickPlan("计划提醒，已关闭");
                VerifyPlan(!d.ReviewOn && d.planOn,"morning alone");
                d.ClickPlan("跟随计划");
                foreach(var bad in new[]{"","24:00","-1:12","12:60","3:7","八点","1:2:3","10.2"})
                {
                    d.planField.Text=bad;d.ClickPlan("保存并开始");
                    VerifyPlan(d.page=="schedule" && !d.plans.Configured && d.scheduleProblem.Length>0,"bad time "+bad);
                }
                d.planField.Text="８：１５";d.reviewField.Text="8:15";d.ClickPlan("保存并开始");
                VerifyPlan(!d.plans.Configured && d.reviewClock=="8:15","same time invalid");
                d.reviewField.Text="19:78";d.ClickPlan("保存并开始");
                VerifyPlan(!d.plans.Configured && d.scheduleProblem.Length>0,"invalid evening");
                d.reviewField.Text="1925";d.ClickPlan("保存并开始");
                VerifyPlan(d.page=="home" && d.plans.PlanMinute==495 && d.plans.ReviewMinute==1165,"saved minute");
                d=open("new");
                VerifyPlan(d.page=="home" && d.plans.AllWeek && !d.plans.ShouldAsk(now) &&
                    d.plans.ShouldAsk(now.AddMinutes(1)),"remembered Saturday");
                d.OpenPlan();d.planInput.Text="未提交的草稿";d.ClickPlan("早晚提醒");
                d.SeePlan("ScheduleCustom");
                d.ClickPlan("计划 10:00");d.ClickPlan("复盘 18:00");d.ClickPlan("取消");
                VerifyPlan(d.plans.PlanMinute==495 && d.planInput.Text=="未提交的草稿","cancel preserves preferences and plan");
                d.ClickPlan("早晚提醒");d.ClickPlan("计划 08:30");d.ClickPlan("复盘 21:00");d.ClickPlan("保存设置");
                VerifyPlan(d.plans.PlanMinute==510 && d.plans.ReviewMinute==1260 && d.page=="plan","preset");
                d.plans.Add(now,"核对第二张图的单位、整理组会笔记、补写讨论部分");
                d.plans.Toggle(now,d.plans.Items(now)[0].Id);d.plans.Toggle(now,d.plans.Items(now)[1].Id);
                d.state.Begin(Mode.Focus,4500,"测试专注");now=now.AddMinutes(75);d.OnTick();d.Settle(true);
                now=now.Date.AddHours(21);
                VerifyPlan(!d.plans.ShouldAsk(now.Date.AddHours(9)) && d.plans.ShouldReview(now),"filled plans still reviewed");
                var prompt=d.ReviewPrompt();d.SeePlan("EveningPrompt",prompt);
                VerifyPlan(d.promptTime.Text==TimeSpent(4500) && d.promptCount.Text=="2 / 3 件","correct daily summary");
                d.ClickPlan("开始复盘",prompt);
                VerifyPlan(d.page=="review" && !d.plans.ShouldReview(now) && !d.plans.Reviewed(now),"no implicit save");
                d.reviewInput.Text="两张图都核对好了。明天先写讨论的第一段。";
                d.SeePlan("EveningReview");d.ClickPlan("返回清单");d.ClickPlan("今日复盘");
                VerifyPlan(d.reviewInput.Text.Contains("两张图"),"draft restored");
                d.ClickPlan("保存复盘");d.SeePlan("ReviewSaved");
                VerifyPlan(d.plans.Reviewed(now) && d.reviewInput.IsReadOnly && d.state.LifetimeSeconds==4500,"saved review without time change");
                d=open("new");d.OpenPlan();d.ClickPlan("查看复盘");d.ClickPlan("编辑小结");
                d.reviewInput.Text="新的记录\n明天继续";d.ClickPlan("保存复盘");
                DateTime yesterday=now.Date;
                now=now.AddDays(1);d.OnTick();d.BackPage();
                VerifyPlan(d.planDate==yesterday && d.plans.ReviewNote(yesterday).Contains("明天继续") &&
                    d.state.FocusSecondsOn(now)==0 && d.state.FocusSecondsOn(yesterday)==4500,"past date and actual time");
                d.SelectPlanDay(now.Date);d.ClickPlan("今日复盘");d.SeePlan("ReviewEmpty");
                VerifyPlan(d.reviewInput.Text=="" && d.plans.Items(now).Count==0,"empty day");
                d.ClickPlan("保存复盘");
                VerifyPlan(open("new").plans.Reviewed(now),"empty note completion");
                d=open("skip");d.ClickPlan("暂不开启");
                d=open("skip");VerifyPlan(d.page=="home" && !d.plans.Enabled && !d.plans.ReviewEnabled,"skip both");
                d.Go("settings");d.ClickPlan("早晚提醒");d.ClickPlan("单独开启");d.ClickPlan("全周 · 每天");
                d.ClickPlan("保存设置");
                VerifyPlan(d.page=="settings" && !d.plans.Enabled && d.plans.ShouldReview(now),"evening only");
                d=open("newDue");d.ClickPlan("全周 · 每天");d.ClickPlan("保存并开始");
                VerifyPlan(d.page=="review" && !d.plans.ShouldReview(now),"evening first launch");
                now=now.Date.AddDays(1).AddHours(10);
                d=open("newMorning");d.ClickPlan("保存并开始");
                VerifyPlan(d.page=="plan" && !d.plans.ShouldAsk(now),"first-run morning opens checklist once");
                var legacy=new Engine(Path.Combine(root,"legacy"),()=>now.ToUniversalTime());
                legacy.Save();d=open("legacy");
                VerifyPlan(d.page=="home" && d.plans.Configured && d.plans.ShouldAsk(now),"existing timer-only install");
                Console.WriteLine("Schedule and evening review: "+scheduleChecks+" checks passed.");
            }
            finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        }
    }
}
