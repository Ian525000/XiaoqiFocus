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
        static void CheckGuide(Func<string,Desk> open)
        {
            var d=open("start");
            VerifyPlan(d.page=="guide" && !d.plans.Configured && d.idle,"first open shows guide");
            d.SeePlan("WelcomeGuide");
            var field=d.main.Children.OfType<Border>().Select(b=>b.Child).OfType<Grid>()
                .SelectMany(g=>g.Children.OfType<TextBox>()).Single(t=>AutomationProperties.GetName(t)=="想先做的一件小事");
            field.Text="核对图 2 的单位";
            VerifyPlan(d.main.Children.OfType<Canvas>().SelectMany(v=>v.Children.OfType<TextBlock>())
                .Any(t=>t.Text==field.Text) && d.idle,"preview tracks draft without starting");
            d.ClickPlan("设置早晚提醒");d.BackPage();
            VerifyPlan(d.page=="guide" && !d.plans.Configured && d.draft[(int)Mode.Start]==field.Text,"back preserves draft");
            d.ClickPlan("开始 2 分钟");
            VerifyPlan(d.page=="home" && d.state.Phase==Phase.Running && d.mode==Mode.Start &&
                d.state.Remaining==120 && d.state.Task==field.Text,"start a real round from the guide");
            string round=d.state.RoundId;
            d.Go("settings");d.ClickPlan("新手指引");d.SeePlan("GuideDuringTimer");
            VerifyPlan(d.page=="guide" && !d.main.Children.OfType<Button>().Any(b=>b.IsEnabled &&
                AutomationProperties.GetName(b)=="开始 2 分钟"),"no second start during a round");
            d.ClickPlan("返回计时器");
            VerifyPlan(d.page=="home" && d.state.Phase==Phase.Running && d.state.RoundId==round,"return to same round");
            d=open("start");
            VerifyPlan(d.page=="home" && d.state.RoundId==round && d.plans.Configured &&
                !d.plans.Enabled && !d.plans.ReviewEnabled,"restart preserves round and quiet preferences");
            d=open("suggestion");string first=d.currentIdea;
            d.ClickPlan("换个建议");string idea=d.currentIdea;
            VerifyPlan(idea!=first && d.idle,"change suggestion before starting");
            d.ClickPlan("开始 2 分钟");
            VerifyPlan(d.state.Phase==Phase.Running && d.state.Task==idea,"blank input uses suggestion");
            d=open("skipGuide");d.ClickPlan("跳过指引");
            VerifyPlan(d.page=="home" && d.idle,"skip without starting");
            d=open("skipGuide");
            VerifyPlan(d.page=="home" && d.plans.Configured && !d.plans.Enabled && !d.plans.ReviewEnabled,"skip remembered");
            d=open("escape");d.BackPage();
            VerifyPlan(d.page=="home" && d.idle && d.plans.Configured && !d.plans.Enabled && !d.plans.ReviewEnabled,"escape skips guide");
            d=open("replay");
            VerifyPlan(d.plans.Configure(true,true,540,1,1200),"prepare custom reminders");
            d.state.MiniOnStart=false;
            d.selection=Mode.Focus;
            d.Go("settings");d.ClickPlan("新手指引");d.ClickPlan("开始 2 分钟");
            VerifyPlan(d.state.Mode==Mode.Start && d.state.Remaining==120 && !d.state.MiniOnStart &&
                d.plans.Enabled && d.plans.ReviewEnabled && d.plans.PlanMinute==540 && d.plans.ReviewMinute==1200,
                "starting on replay respects existing reminders and float preference");
        }
        // The one-page Windows handout uses the actual home and compact views,
        // rendered with the same example task on two isolated profiles.
        static void GuideSheet(Func<string,Desk> open)
        {
            var home=open("sheet-home");
            var timer=open("sheet-timer");
            home.draft[(int)Mode.Start]=timer.draft[(int)Mode.Start]="给图 2 补上单位";
            home.ClickPlan("跳过指引");
            timer.ClickPlan("开始 2 分钟");
            var sheet=new Canvas{Width=1200,Height=800,Background=B("#EFF7F2")};
            Put(sheet,home.main,42,40);
            const int x=640;
            Foot(sheet,x,41,24,Green);
            Text(sheet,"小憩专注   /   Windows 新手指引",x+35,40,460,17,Green,true);
            Text(sheet,"和小满一起，先做两分钟",x-2,80,532,36,Ink,true);
            Action<int,int,string> step=(num,y,title)=>{
                Box(sheet,x,y,30,30,Green,15);
                Text(sheet,num.ToString(),x,y+2,30,18,Paper,true,true).FontFamily=Digits;
                Text(sheet,title,x+44,y-1,480,22,Ink,true);
            };
            step(1,160,"解压后，双击「小憩专注.exe」");
            Text(sheet,"把 ZIP 里的文件全部解压到同一文件夹，无需安装。",x+44,203,480,17,Ink);
            Text(sheet,"想重看指引？打开「偏好设置」，点「新手指引」。",x+44,233,480,17,Muted);
            step(2,288,"写一件小事，点「开始 2 分钟」");
            Text(sheet,"在指引里直接开始，或在首页选「先做两分钟」。",x+44,331,488,17,Ink);
            Text(sheet,"试试写「给图 2 补上单位」，留空就用小满的建议。",x+44,361,488,17,Muted);
            step(3,417,"去桌面右下角找小满");
            Put(sheet,timer.mini,x+44,466);
            Text(sheet,"点小猫回主窗口",x+407,485,148,16,Green,true);
            Text(sheet,"按住时间拖动",x+407,519,148,16,Green,true);
            Text(sheet,"提前做完，点「完成」再选「完成任务」。到点自动记录。",x+44,581,492,17,Ink);
            Box(sheet,x,623,516,1,"#C5DDD1");
            Put(sheet,Icon("exit",19,Green),x,643);
            Text(sheet,"找不到窗口？点任务栏右下角的小猫，右键可选「退出」。",x+28,640,500,16,Muted);
            Box(sheet,0,704,1200,96,"#124F40");
            string[] icons={"wait","phone","notes","capture"};
            string[] names={"等 AI","想刷手机","暂存想法","截图"};
            int[] keys={1,3,2,4};
            Text(sheet,"默认快捷键",44,738,132,18,"#DDF4E6",true);
            for(int i=0;i<4;i++)
            {
                int left=203+i*256;
                Put(sheet,Icon(icons[i],22,"#BFEED6"),left,741);
                Text(sheet,names[i],left+31,741,78,16,Paper,true);
                Text(sheet,home.ShortcutText(keys[i]),left+112,741,115,16,Paper).FontFamily=Digits;
            }
            home.SeePlan("WindowsGuide",sheet);
        }
        internal static void RunScheduleChecks()
        {
            string root=Path.Combine(Environment.CurrentDirectory,"tests","schedule-"+Guid.NewGuid().ToString("N"));
            var now=new DateTime(2026,12,19,8,14,0,DateTimeKind.Local);
            Func<string,Desk> open=name=>new Desk(new Engine(Path.Combine(root,name),()=>now.ToUniversalTime()),true,false,true);
            try
            {
                CheckGuide(open);
                GuideSheet(open);
                var d=open("new");d.ClickPlan("设置早晚提醒");
                VerifyPlan(d.firstSchedule && d.page=="schedule" && !d.plans.Configured,"first confirmation");
                VerifyPlan(!d.allDays && d.planOn && d.ReviewOn && d.planClock=="09:30" && d.reviewClock=="21:00","defaults");
                d.SeePlan("WelcomeSchedule");
                d.state.Save();d=open("new");
                VerifyPlan(d.page=="guide" && !d.plans.Configured,"quitting before confirmation");
                d.ClickPlan("设置早晚提醒");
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
                    d.planField.Text=bad;d.ClickPlan("保存提醒");
                    VerifyPlan(d.page=="schedule" && !d.plans.Configured && d.scheduleProblem.Length>0,"bad time "+bad);
                }
                d.planField.Text="８：１５";d.reviewField.Text="8:15";d.ClickPlan("保存提醒");
                VerifyPlan(!d.plans.Configured && d.reviewClock=="8:15","same time invalid");
                d.reviewField.Text="19:78";d.ClickPlan("保存提醒");
                VerifyPlan(!d.plans.Configured && d.scheduleProblem.Length>0,"invalid evening");
                d.reviewField.Text="1925";d.ClickPlan("保存提醒");
                VerifyPlan(d.page=="home" && d.plans.PlanMinute==495 && d.plans.ReviewMinute==1165,"saved minute");
                d=open("new");
                VerifyPlan(d.page=="home" && d.plans.AllWeek && !d.plans.ShouldAsk(now) &&
                    d.plans.ShouldAsk(now.AddMinutes(1)),"remembered Saturday");
                d.Go("settings");d.ClickPlan("新手指引");d.BackPage();
                VerifyPlan(d.page=="settings" && d.plans.AllWeek && d.plans.Enabled && d.plans.ReviewEnabled &&
                    d.plans.PlanMinute==495 && d.plans.ReviewMinute==1165,"replay preserves custom reminders");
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
                d=open("skip");d.ClickPlan("设置早晚提醒");d.ClickPlan("暂不开启");
                d=open("skip");VerifyPlan(d.page=="home" && !d.plans.Enabled && !d.plans.ReviewEnabled,"skip both");
                d.Go("settings");d.ClickPlan("早晚提醒");d.ClickPlan("单独开启");d.ClickPlan("全周 · 每天");
                d.ClickPlan("保存设置");
                VerifyPlan(d.page=="settings" && !d.plans.Enabled && d.plans.ShouldReview(now),"evening only");
                d=open("newDue");d.ClickPlan("设置早晚提醒");d.ClickPlan("全周 · 每天");d.ClickPlan("保存提醒");
                VerifyPlan(d.page=="review" && !d.plans.ShouldReview(now),"evening first launch");
                now=now.Date.AddDays(1).AddHours(10);
                d=open("newMorning");d.ClickPlan("设置早晚提醒");d.ClickPlan("保存提醒");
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
