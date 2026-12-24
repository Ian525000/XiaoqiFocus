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
    public class UiTests
    {
        [STAThread]
        static int Main()
        {
            try { Desk.Validate(); return 0; }
            catch (Exception ex) {Console.Error.WriteLine(ex);return 1;}
        }
    }
    public partial class Desk
    {
        static DateTime simulated;
        static int assertions;
        static void Check(bool ok,string what)
        {
            if(!ok)throw new Exception(what);
            assertions++;
        }
        static void Click(Canvas root,string name)
        {
            var b=root.Children.OfType<Button>().FirstOrDefault(x=>AutomationProperties.GetName(x)==name);
            Check(b!=null && b.IsEnabled,"missing/disabled button "+name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Shot(Canvas view,string name)
        {
            TextOptions.SetTextFormattingMode(view,TextFormattingMode.Display);
            view.Measure(new Size(view.Width,view.Height));
            view.Arrange(new Rect(0,0,view.Width,view.Height));
            view.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)view.Width*2,(int)view.Height*2,192,192,PixelFormats.Pbgra32);
            bmp.Render(view);
            var enc=new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var s=File.Create("tests/"+name+".png"))enc.Save(s);
            foreach(FrameworkElement obj in view.Children)
            {
                Check(Canvas.GetLeft(obj)+obj.ActualWidth <= view.Width+1 && Canvas.GetTop(obj)+obj.ActualHeight<=view.Height+1,
                    "Bounds: "+name+" "+obj+" "+Canvas.GetLeft(obj)+","+Canvas.GetTop(obj)+" size "+obj.RenderSize);
            }
        }
        static void AdvanceClock(Desk desk, int s)
        {
            simulated=simulated.AddSeconds(s);desk.OnTick();
        }
        static void ExerciseMotion()
        {
            for(int p=0;p<4;p++)for(int a=0;a<4;a++)foreach(bool blink in new[]{true,false})
            {
                ImageSource rest=Kitty.Draw(p,a,blink);
                Check(Object.ReferenceEquals(rest,Kitty.Draw(p,a,blink,48)),"motion wraps");
                Check(!Object.ReferenceEquals(rest,Kitty.Draw(p,a,blink,6)),"tail motion");
                for(int i=0;i<24;i++)
                {
                    var frame=(BitmapSource)Kitty.Draw(p,a,blink,i);
                    Check(frame.IsFrozen && frame.PixelWidth==144 && frame.PixelHeight==144,"complete pixel frame");
                }
            }
        }
        static void ExerciseReview(Desk d)
        {
            var e=d.state;var c=d.main;
            int coins=e.Coins;
            Click(d.mini,"等 AI");Click(d.mini,"编辑回来第一步");
            d.stepField.Text="看第二段的结论";d.ShowMini();
            Check(d.mini.Children.OfType<TextBlock>().Any(t=>t.Text.Contains("第二段")),"updated mini step");
            Click(d.mini,"暂停");Click(c,"AI 好了");Click(c,"修改回来第一步");
            d.stepField.Text="改一个单位";Click(c,"确认第一步");
            Check(e.WaitStep=="改一个单位"&&e.Coins==coins,"paused early edit");
            Click(c,"再等 5 分钟");AdvanceClock(d,300);
            Check(e.Coins==coins && !e.WaitEndedEarly && d.finishLine=="改一个单位","due after extension");
            Click(d.mini,"做 2 分钟");
            Check(e.Task=="改一个单位"&&e.Remaining==120,"fresh plan after extension");
            Click(d.mini,"等 AI");AdvanceClock(d,300);
            Check(d.BackToTask=="改一个单位" && d.SavedTime=="02:00","parent clock and task");
            Click(c,"返回任务");Check(e.Mode==Mode.Start&&e.Remaining==120,"return to prior timer");
            Click(c,"完成");Click(c,"暂时结束，只记时长");Click(c,"回到首页");
            d.QuickWait();AdvanceClock(d,300);Click(c,"做 2 分钟");
            Check(e.Task=="先检查 AI 回答的第一点"&&e.Remaining==120,"default first step");
            Click(c,"完成");Click(c,"暂时结束，只记时长");Click(c,"回到首页");
            d.QuickWait();Click(c,"AI 好了");Click(c,"修改回来第一步");
            d.stepField.Text=String.Concat(Enumerable.Repeat("不要截掉步骤",20));
            Click(c,"确认第一步");Shot(c,"LongReview");Shot(d.mini,"LongReviewMini");
            Click(c,"结束等待");Check(e.WaitStep==""&&d.idle,"discard ready state");
        }
        static System.Collections.Generic.IEnumerable<T> Descendants<T>(DependencyObject obj) where T:DependencyObject
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++){
                var child=VisualTreeHelper.GetChild(obj,i);
                if(child is T)yield return (T)child;
                foreach(var sub in Descendants<T>(child))yield return sub;
            }
        }
        static void Pick(Canvas root,string name)
        {
            root.Measure(new Size(root.Width,root.Height));root.Arrange(new Rect(root.RenderSize));root.UpdateLayout();
            var button=Descendants<Button>(root).FirstOrDefault(b=>AutomationProperties.GetName(b)==name);
            Check(button!=null&&button.IsEnabled,"Planner button missing "+name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void ExercisePlans(string dir)
        {
            simulated=new DateTime(2026,12,16,9,30,0,DateTimeKind.Local).ToUniversalTime();
            var e=new Engine(dir,()=>simulated);var d=new Desk(e,true);
            var p=d.plans;var c=d.main;DateTime today=e.LocalNow.Date;
            Check(p.ShouldAsk(e.LocalNow),"initial morning due");
            var toast=d.MorningPanel();Shot(toast,"Morning");
            p.MarkAsked(today);Check(!new Planner(dir).ShouldAsk(e.LocalNow),"asked once even if restarted");
            d.OpenPlan();Shot(c,"PlanEmpty");
            p.Add(today.AddDays(-1),"核对数据来源");
            Descendants<TextBox>(toast).Single().Text="核对第二张图的单位、写完报告摘要\n整理组会要点";
            Click(toast,"记到今日计划");
            Check(p.Items(today).Count==3 && d.page=="plan","reply directly to popup");
            Pick(c,"完成 核对第二张图的单位");
            Check(new Planner(dir).Items(today)[0].Done,"completion saved immediately");
            Pick(c,"设置时长 整理组会要点");Pick(c,"选择 30 分钟");Pick(c,"保存时长");
            Pick(c,"设置时长 写完报告摘要");Pick(c,"选择 60 分钟");Shot(c,"Duration");
            Check(Descendants<Button>(c).Select(b=>AutomationProperties.GetName(b)).Where(n=>n.StartsWith("选择 ")).SequenceEqual(
                new[]{"选择 10 分钟","选择 30 分钟","选择 60 分钟"}),"exactly three plan presets");
            Pick(c,"保存时长");
            Check(new Planner(dir).Items(today).Select(x=>x.Minutes).SequenceEqual(new[]{10,60,30}),"independent plan lengths");
            Shot(c,"Plan");
            Pick(c,"设置时长 写完报告摘要");
            foreach(string value in new[]{"","0","-2","20.5","2abc","1441","99999999999999"}){
                d.durationField.Text=value;d.SaveDuration(true);
                Check(d.durationId!=null&&p.Items(today)[1].Minutes==60&&!d.live,"reject invalid inputs");
            }
            d.durationField.Text="80";Pick(c,"取消设置");
            Check(p.Items(today)[1].Minutes==60,"cancel does not save");
            Pick(c,"设置时长 写完报告摘要");d.durationField.Text="１２５";Pick(c,"保存并开始");
            Check(e.Phase==Phase.Running&&e.Mode==Mode.Focus&&e.Remaining==7500&&d.timerString=="2:05:00","start custom long focus");
            Shot(d.mini,"DurationMini");Shot(c,"DurationMain");
            AdvanceClock(d,70);d.QuickWait();
            Check(d.SavedTime=="2:03:50","hour format while waiting");
            Click(d.mini,"AI 好了");Check(e.Remaining==7430&&e.Mode==Mode.Focus,"long focus after interruption");
            Click(d.mini,"今日计划");Pick(c,"设置时长 写完报告摘要");Pick(c,"选择 10 分钟");Pick(c,"保存时长");
            Check(e.Remaining==7430&&p.Items(today)[1].Minutes==10,"changes apply to next run only");
            Click(c,"返回计时器");Click(c,"完成");Click(c,"暂时结束，保留待办");Click(c,"回到首页");Click(c,"今日计划");
            Check(p.Items(today)[1].SpentSeconds==70&&!p.Items(today)[1].Done,"preserve unfinished effort");
            Pick(c,"取消完成 核对第二张图的单位");
            Check(!new Planner(dir).Items(today)[0].Done,"undo");
            Pick(c,"修改 整理组会要点");
            d.planInput.Text="整理组会笔记";Click(c,"保存");
            Check(p.Items(today)[2].Text=="整理组会笔记","edit");
            Pick(c,"修改 整理组会笔记");Click(c,"删除这件事");Click(c,"确认删除");
            Check(p.Items(today).Count==2,"confirmed removal");
            d.SelectPlanDay(today.AddDays(-1));Shot(c,"PlanHistory");Pick(c,"加到今天 核对数据来源");
            Check(d.planDate==today&&p.Items(today).Count==3,"manual import previous plan");
            Click(c,"返回计时器");Shot(c,"HomePlans");
            Click(c,"今日计划");Pick(c,"开始 写完报告摘要");
            Check(e.Phase==Phase.Running&&e.Remaining==600&&e.Task=="写完报告摘要","one click timer");
            d.QuickWait();Click(d.mini,"AI 好了");
            Click(d.mini,"今日计划");Pick(c,"完成 写完报告摘要");
            Check(e.Phase==Phase.Paused && e.Task=="写完报告摘要" && !p.Items(today)[1].Done && d.stopping,"ask before completing current task");
            Click(c,"取消，返回清单");
            Check(e.Phase==Phase.Running&&d.page=="plan","cancel and resume");
            AdvanceClock(d,600);Check(e.Phase==Phase.Finished&&!p.Items(today)[0].Done&&!p.Items(today)[1].Done,"time alone never checks items");
            Check(p.Items(today)[1].SpentSeconds==670,"multi-round accumulation");
            Pick(c,"完成 写完报告摘要");Click(c,"完成任务并打勾");
            Check(p.Items(today)[1].Done&&p.Items(today)[1].SpentSeconds==670,"complete once after timeout");
            Click(c,"今日计划");
            d.planInput.Text="下班前给团队写一份周报，说明数据更新、下周计划\n补充实验记录\n提交出差报销\n预约讨论";
            Click(c,"记下来"); Shot(c,"PlanLong");
            Click(c,"早晚提醒");Click(c,"计划提醒，已开启");Click(c,"保存设置");
            Check(!new Planner(dir).Enabled,"toggle persisted");
            Click(c,"早晚提醒");Click(c,"计划提醒，已关闭");Click(c,"保存设置");
            AdvanceClock(d,86400);Check(d.planDate==today.AddDays(1)&&p.Items(d.day).Count==0&&d.planInput.Text=="","day rollover");
            d.planInput.Text="今天的第一件事";Click(c,"记下来");Check(!p.ShouldAsk(e.LocalNow),"manual submit skips");
            Pick(c,"设置时长 今天的第一件事");d.durationField.Text="1440";Pick(c,"保存时长");
            Pick(c,"开始 今天的第一件事");
            Check(e.Remaining==86400 && d.chipTime.Text=="24:00:00","largest value");
            Shot(d.mini,"DurationMax");Shot(c,"DurationMaxMain");
            AdvanceClock(d,82801);Check(d.chipTime.Text=="59:59" && d.clock.Text=="59:59","hour to minute boundary");
            AdvanceClock(d,3599);Check(e.Phase==Phase.Finished&&e.TodayMinutes==1440,"long duration credit");
        }
        static void ExerciseCompanion(string dir)
        {
            simulated=new DateTime(2026,12,15,12,0,0,DateTimeKind.Utc);
            var e=new Engine(dir,()=>simulated);
            var d=new Desk(e,true);
            var c=d.main;var m=d.mini;
            const string bubble="小满的气泡 · 选择小游戏或呼吸放松";
            e.Begin(Mode.Focus,1800,"阅读会议记录");d.Started();
            AdvanceClock(d,60);
            d.QuickWait();
            string line=d.waitLine;
            AdvanceClock(d,45);d.Render();
            Check(!String.IsNullOrEmpty(line)&&line==d.waitLine&&m.Height==144,"one consistent message");
            Shot(m,"CatMessage");Click(m,bubble);Shot(m,"Companion");
            Click(m,"舒尔特方格");Shot(m,"GridSize");Click(m,"3 × 3   找到 9");
            Check(e.GridPlayed&&new Engine(dir,()=>simulated).GridPlayed,"game use saved immediately");
            Pick(m,"数字 3");Pick(m,"数字 1");Pick(m,"数字 2");Shot(m,"Grid");
            AdvanceClock(d,20);
            Check(e.Remaining==235&&e.ParentRemaining==1740&&m.Height==400,"grid keeps waiting and parent intact");
            for(int i=3;i<=9;i++)Pick(m,"数字 "+i);
            Check(d.exercise==null&&m.Height==144&&e.Coins==0,"no auto replay or reward");
            Click(m,bubble);
            Check(m.Children.OfType<Button>().Any(b=>!b.IsEnabled&&AutomationProperties.GetName(b)=="本轮已玩"),"one round");
            Click(m,"呼吸放松  30 秒");AdvanceClock(d,5);Shot(m,"Breath");
            AdvanceClock(d,25);
            Check(d.exercise==null&&e.Remaining==205&&e.TodayBreaks==0,"waiting breath independent");
            Click(m,bubble);Click(m,"呼吸放松  30 秒");AdvanceClock(d,2);Click(m,"AI 好了");
            Check(e.Remaining==1740&&e.Mode==Mode.Focus&&d.exercise==null&&m.Height==96,"cancel breath, resume");
            d.QuickWait();Click(c,bubble);Click(m,"舒尔特方格");Click(m,"4 × 4   找到 16");
            Pick(m,"数字 1");Click(m,"AI 好了");
            Check(e.Remaining==1740&&d.exercise==null&&!e.GridPlayed,"immediate return from 4x4");
            d.QuickWait();Click(m,bubble);Click(m,"舒尔特方格");Click(m,"3 × 3   找到 9");
            AdvanceClock(d,300);
            Check(d.exercise==null&&d.done&&m.Height==96,"exercise disappears at wait deadline");
            Click(m,"再等 5 分");Check(e.GridPlayed,"no extra grid for extension");
            Click(m,"想刷手机");AdvanceClock(d,11);
            Check(e.Remaining==289&&e.ParentRemaining==1740&&e.UrgePending,"waiting handles phone");
            Click(c,"回到等待");Click(m,"AI 好了");
            Check(!e.UrgePending&&e.Remaining==1740,"resume correctly");
            Click(m,"想刷手机");d.OpenUrge();AdvanceClock(d,7);
            Check(e.Remaining==1733&&e.TodayUrges==2&&e.UrgeSeconds==3,"phone repeated does not restart");
            AdvanceClock(d,50);
            Check(e.Remaining==1730&&e.AutoPaused&&d.urgeHint.Text.Contains("读完"),"ten second cutoff and next step");
            Shot(c,"UrgePaused");
            Click(c,"回到刚才的任务");AdvanceClock(d,10);
            Check(e.Remaining==1720&&e.TodayReturns==2&&e.Phase==Phase.Running,"return restarts only automatic pause");
            Click(c,"想刷手机");AdvanceClock(d,3);Shot(c,"RestChoices");Click(c,"呼吸放松 30 秒");
            AdvanceClock(d,4);Shot(c,"PhoneBreath");
            Check(e.Remaining==1717&&e.Phase==Phase.Paused&&e.TodayBreaths==1,"paused immediately for breath");
            AdvanceClock(d,26);
            Check(e.Remaining==1717&&d.afterBreath&&d.exercise==null,"wait for manual return after breathing");
            Click(c,"回到刚才的任务");
            Check(e.Phase==Phase.Running&&e.TodayReturns==2,"only one choice per urge");
            Click(c,"想刷手机");Click(c,"休息 5 分钟");
            Shot(m,"RestMini");Shot(c,"Rest");
            AdvanceClock(d,360);Shot(c,"RestDone");
            Check(e.Mode==Mode.Rest&&d.done&&e.ParentRemaining==1717&&e.TodayMinutes==0&&e.Coins==0,"rest held until ready");
            Click(m,"返回任务");AdvanceClock(d,5);
            Check(e.Remaining==1712&&e.Mode==Mode.Focus,"restore after rest");
            Click(c,"想刷手机");Click(c,"确实有事，只回 3 分钟");AdvanceClock(d,190);Click(m,"返回任务");
            Check(e.Remaining==1712&&e.TodayUrgeReplies==1&&e.TodayBreaks==2&&e.TodayBreaths==1,"choice counts");
            Click(c,"记录");Click(c,"自控记录");Shot(c,"ChoiceStats");Click(c,"返回专注记录");Click(c,"返回计时器");
            Click(c,"暂停");Click(c,"想刷手机");AdvanceClock(d,15);Click(c,"回到刚才的任务");
            Check(e.Remaining==1712&&e.Phase==Phase.Paused,"manual pause preserved on back");
            Click(c,"继续");Click(c,"想刷手机");AdvanceClock(d,12);Click(c,"返回计时器");
            Check(e.Phase==Phase.Paused&&!e.UrgePending&&e.Remaining==1702,"leaving via header keeps pause");
            Click(c,"继续");AdvanceClock(d,1698);Click(c,"想刷手机");AdvanceClock(d,6);
            Check(d.page=="home"&&d.done&&!e.UrgePending&&e.TodayMinutes==30,"focus due before prompt ends");
            Click(c,"回到首页");Click(c,"想刷手机");Click(c,"想歇一会儿");Shot(c,"IdleRest");Click(c,"休息 5 分钟");Click(m,"歇好了");
            Check(d.idle&&e.TodayMinutes==30,"standalone rest");
            d.QuickWait();Click(m,bubble);Click(m,"呼吸放松  30 秒");Pick(m,"收起练习");
            Check(d.exercise==null&&d.CanPlay,"manual close");
            Click(m,bubble);Click(m,"呼吸放松  30 秒");Click(m,"暂停");AdvanceClock(d,40);
            Check(e.Remaining==300&&d.exercise==null&&m.Height==96,"pause cancels exercise");
            Click(m,"继续");Click(m,bubble);Click(m,"舒尔特方格");Click(m,"4 × 4   找到 16");
            Click(m,"想刷手机");AdvanceClock(d,2);Click(c,"确实有事，只回 3 分钟");Click(m,"回完了");
            Check(d.exercise==null&&e.GridPlayed&&e.Remaining==298,"interrupted standalone wait protected");
            Click(m,"AI 好了");Click(m,"结束等待");
            Click(c,"想刷手机");Click(c,"开始这一步");
            Check(e.Mode==Mode.Start&&e.Remaining==120&&!e.UrgePending,"start directly from idle urge");
            Click(c,"想刷手机");AdvanceClock(d,2);Click(c,"呼吸放松 30 秒");
            AdvanceClock(d,10);Pick(c,"收起练习");Click(c,"保持暂停");
            Check(e.Phase==Phase.Paused&&e.Remaining==118&&d.exercise==null,"keep paused after early breath close");
            Click(c,"继续");Click(c,"想刷手机");AdvanceClock(d,50);
            var reopened=new Desk(new Engine(dir,()=>simulated),true);
            Check(reopened.page=="urge"&&reopened.state.AutoPaused&&reopened.state.Remaining==108,"restore paused prompt");
            Click(reopened.main,"回到刚才的任务");AdvanceClock(reopened,1);
            Check(reopened.state.Remaining==107&&reopened.state.Phase==Phase.Running,"explicit resume after restart");
        }
        static void ExerciseEarlyCompletion(string dir)
        {
            simulated=new DateTime(2026,12,21,10,0,0,DateTimeKind.Local).ToUniversalTime();
            var e=new Engine(dir,()=>simulated);
            var d=new Desk(e,true);
            var c=d.main;var m=d.mini;
            var date=e.LocalNow.Date;
            d.plans.Add(date,"整理会议记录、核对图表、写报告摘要");
            var a=d.plans.Items(date);
            d.plans.SetMinutes(date,a[1].Id,30);
            d.OpenPlan();Pick(c,"开始 整理会议记录");
            AdvanceClock(d,445);Click(m,"暂停");AdvanceClock(d,120);
            Click(m,"继续");AdvanceClock(d,23);
            Check(e.Remaining==132&&d.chipTime.Text=="02:12","two minutes twelve remaining");
            Shot(m,"FinishMini");Shot(c,"BeforeFinish");Click(m,"完成");Shot(c,"FinishQuestion");
            AdvanceClock(d,95);
            Check(d.stopping && e.ElapsedSeconds==468&&!a[0].Done,"no credit during decision");
            Click(c,"完成任务并打勾");Shot(c,"EarlyDone");
            Check(d.done && e.TaskDone && a[0].Done && a[0].SpentSeconds==468 && e.TodaySeconds==468 && e.Coins==0,"early and exact");
            d.Settle(true);d.Render();Check(e.Coins==0&&a[0].SpentSeconds==468,"repeat ignored");
            Click(c,"今日计划");Shot(c,"PlanSpent");Pick(c,"取消完成 整理会议记录");d.Render();
            Check(!a[0].Done,"undo remains undone after render");
            var fresh=new Desk(new Engine(dir,()=>simulated),true);
            Check(!fresh.plans.Items(date)[0].Done && fresh.plans.Items(date)[0].SpentSeconds==468,"undo survives replay");
            Pick(c,"完成 整理会议记录");Click(c,"返回计时器");Click(c,"开始下一项");
            Check(e.PlanId==a[1].Id&&e.TotalSeconds==1800,"begin next item");
            AdvanceClock(d,186);Click(c,"完成");Click(c,"继续专注");AdvanceClock(d,4);
            Click(c,"完成");Click(c,"暂时结束，保留待办");
            Check(!a[1].Done&&a[1].SpentSeconds==190,"stop unfinished");
            Shot(c,"HoldDone");Click(c,"再来一轮");
            AdvanceClock(d,79);d.OpenPlan();Pick(c,"修改 核对图表");
            d.planInput.Text="核对报告图表";Click(c,"保存");
            Pick(c,"完成 写报告摘要");Check(e.Phase==Phase.Running&&a[2].Done&&!a[1].Done,"different task independent");
            Click(c,"返回计时器");Check(d.FocusTitle=="核对报告图表","renamed by id");
            d.QuickWait();AdvanceClock(d,45);d.OpenPlan();Pick(c,"完成 核对报告图表");
            Check(d.stopping&&e.HasParent&&e.ElapsedSeconds==79,"verify suspended work");
            Click(c,"取消，返回清单");Check(e.Remaining==255&&e.Mode==Mode.Wait,"wait restored on cancel");
            AdvanceClock(d,39);Pick(c,"完成 核对报告图表");Click(c,"完成任务并打勾");
            Check(a[1].Done&&a[1].SpentSeconds==269&&!e.HasParent&&e.TodaySeconds==737,"keep actual time through wait");
            Click(c,"休息 5 分钟");AdvanceClock(d,300);Click(c,"回到首页");
            Check(e.TodaySeconds==737,"free rest");
            d.plans.Add(date,"检查数据");d.OpenPlan();Pick(c,"开始 检查数据");
            AdvanceClock(d,600);Shot(m,"DueMini");Shot(c,"DuePlan");
            Check(!d.plans.Items(date)[3].Done,"no automatic check at expiry");
            Click(m,"任务完成");
            Check(d.plans.Items(date)[3].Done&&d.plans.Items(date)[3].SpentSeconds==600&&e.TodaySeconds==1337,"expiry settled once");
            Click(c,"自由活动");Check(d.idle,"return to idle");
            Click(c,"偏好设置与快捷键");Click(c,"计时期间始终显示悬浮窗，已开启");
            Check(!new Engine(dir,()=>simulated).KeepMini,"opt out saved");
            Click(c,"计时期间始终显示悬浮窗，已关闭");Click(c,"返回计时器");
            d.plans.Add(date,"下一阶段");d.OpenPlan();Pick(c,"开始 下一阶段");AdvanceClock(d,69);
            Click(c,"暂停");Click(c,"完成");Click(c,"取消，返回计时器");
            Check(e.Phase==Phase.Paused&&e.ElapsedSeconds==69,"preserve manual pause");
            Click(c,"完成");Click(c,"完成任务并打勾");
            Check(d.plans.Items(date)[4].Done,"manual pause and early completion");
            Click(c,"自由活动");d.plans.Add(date,"跨日记录");
            simulated=date.AddDays(1).AddSeconds(-30).ToUniversalTime();d.OpenPlan();Pick(c,"开始 跨日记录");
            AdvanceClock(d,88);d.plans.Add(date.AddDays(1),"跨日记录");
            Click(c,"完成");Click(c,"完成任务并打勾");
            Check(d.plans.Items(date).Last().Done&&!d.plans.Items(date.AddDays(1))[0].Done&&e.TodaySeconds==88,"cross date stable id");
            Click(c,"开始下一项");
            AdvanceClock(d,600);
            var legacy=System.Xml.Linq.XDocument.Load(Path.Combine(dir,"state.xml"));
            legacy.Root.Element("focus").Remove();
            legacy.Save(Path.Combine(dir,"state.xml"));
            var previousPlan=System.Xml.Linq.XDocument.Load(Path.Combine(dir,"planner.xml"));
            var entry=previousPlan.Root.Elements("day").Last().Elements("item").First();
            foreach(var attribute in entry.Attributes().Where(x=>!new[]{"id","minutes","done"}.Contains(x.Name.LocalName)).ToList())attribute.Remove();
            previousPlan.Save(Path.Combine(dir,"planner.xml"));
            var restored=new Desk(new Engine(dir,()=>simulated),true);
            var restoredItem=restored.plans.Items(restored.day).Single();
            Check(restoredItem.SpentSeconds==600&&!restoredItem.Done&&restored.state.TodaySeconds==688,"migrate a just-expired legacy plan");
            Click(restored.mini,"任务完成");
            Check(restoredItem.Done&&restoredItem.SpentSeconds==600&&restored.state.TodaySeconds==688,"legacy completion does not re-credit");
        }
        public static void Validate()
        {
            ExerciseMotion();
            simulated=DateTime.UtcNow;
            string dir=Path.Combine(Environment.CurrentDirectory,"tests","ui-"+Guid.NewGuid().ToString("N"));
            try
            {
                Engine e=new Engine(dir,()=>simulated);
                Desk d=new Desk(e,true);
                var c=d.main;
                Shot(c,"Home");
                Shot(d.mini,"Mini");
                Click(c,"等 AI"); Shot(c,"Wait");
                d.stepField.Text="核对第二张图的单位";
                Shot(c,"WaitPlan");Click(c,"等 AI   5 分钟");
                AdvanceClock(d,43);
                Shot(d.mini,"SoloWaiting");Shot(c,"WaitLive");
                Click(d.mini,"AI 好了");
                Check(e.WaitEndedEarly && e.WaitStep=="核对第二张图的单位" && e.Coins==0,"ready with custom step");
                Shot(d.mini,"ReviewMini"); Shot(c,"Review");
                Click(d.mini,"做 2 分钟");
                Check(e.Task=="核对第二张图的单位"&&e.Mode==Mode.Start&&e.Remaining==120,"custom review start");
                Shot(c,"ReviewStart"); AdvanceClock(d,1);Shot(c,"Review119"); AdvanceClock(d,1);Shot(c,"Review118");
                Click(c,"完成");Click(c,"暂时结束，只记时长");Click(c,"回到首页");
                Click(c,"等 AI");Click(c,"10 分"); Click(c,"等 AI   10 分钟");
                Check(e.Mode==Mode.Wait&&e.Remaining==600,"10 min");
                Click(d.mini,"AI 好了");
                Check(e.WaitEndedEarly&&e.Coins==0,"AI early");
                Click(d.mini,"结束等待");
                Check(e.Phase==Phase.Idle&&e.Coins==0,"dismiss");
                Click(c,"开始 2 分钟");AdvanceClock(d,28);
                Check(e.Remaining==92,"start timer");
                Click(d.mini,"暂停");AdvanceClock(d,1000);
                Check(e.Phase==Phase.Paused&&e.Remaining==92,"pause");
                Click(c,"继续");AdvanceClock(d,92);
                Check(e.Phase==Phase.Finished && e.TodayMinutes==2 && e.Coins==0,"complete warmup");
                Shot(c,"Completed"); Click(c,"接着专注 15 分钟"); AdvanceClock(d,100);
                Click(c,"等 AI  5 分钟");AdvanceClock(d,110);
                Check(e.Remaining==190&&e.HasParent,"AI break");
                Shot(d.mini,"Waiting"); Shot(c,"DuringWait"); Click(d.mini,"AI 好了");
                Check(e.Remaining==800&&!e.HasParent&&e.Mode==Mode.Focus,"returned from AI");
                Click(d.mini,"想刷手机");
                Check(e.TodayUrges==1,"urge count");
                Shot(c,"Urge"); Click(c,"确实有事，只回 3 分钟");
                Check(e.HasParent&&e.Mode==Mode.Reply,"reply interruption");
                AdvanceClock(d,180);Check(e.Phase==Phase.Finished,"reply timer"); d.Next();
                Check(e.Remaining==800&&!e.HasParent,"returned from reply");
                Shot(d.mini,"Working");Shot(c,"WorkingMain");
                AdvanceClock(d,800);
                Check(e.Coins==1&&e.TodayMinutes==17,"only completed minutes");
                Click(c,"回到首页");
                Click(c,"专注");Shot(c,"Focus");Click(c,"开始 25 分钟");
                AdvanceClock(d,1500);Check(e.TodayMinutes==42&&e.Coins==6,"daily and base");
                Click(c,"回到首页");d.QuickWait();AdvanceClock(d,300);
                Check(e.TodayWaits==1&&e.TodayMinutes==42&&e.Coins==6,"separate waits");
                Shot(c,"WaitDue");Shot(d.mini,"WaitDueMini");Click(c,"结束等待");
                d.Go("shop");Click(c,"换装");Click(c,"消费 3 金币兑换嫩芽");Shot(c,"Shop");
                Check(e.Equipped==1&&e.Coins==3,"shop");
                d.Go("stats");Shot(c,"Stats");
                d.Go("settings");Shot(c,"Settings");Click(c,"快捷键与截图");
                Check(d.page=="hotkeys" && d.CaptureKeyActive&&d.ShortcutText(4)=="Alt + A","snip settings available");
                Click(c,"返回偏好设置");Click(c,"返回计时器");Click(c,"查看全局快捷键");
                Check(d.page=="hotkeys","home to hotkeys");
                d.Go("home");Click(c,"立即截图");Check(!d.Capturing,"testing mode never captures desktop");
                d.ToggleReminders(true); Check(!e.Reminders&&d.page=="settings","consent needed");
                d.ToggleReminders(true); Check(e.Reminders,"consent given");d.ToggleReminders(false);
                Shot(d.ToastView("微信"),"WeChat");
                d.Go("notes");d.newNote="记得把未完成的图表发给同事。";d.Render();Click(c,"暂存");
                e.AddNote(String.Concat(Enumerable.Repeat("这是长一点的备忘。",8)));
                d.Render();Shot(c,"Notes");d.Go("home");
                d.selection=Mode.Focus;d.StartSelected();AdvanceClock(d,200);
                d.QuickWait();AdvanceClock(d,300);Shot(d.mini,"Extend");Click(d.mini,"再等 5 分");
                Check(e.HasParent&&e.Remaining==300&&e.Mode==Mode.Wait&&e.TodayWaits==2,"extend wait");
                AdvanceClock(d,50);Click(d.mini,"AI 好了");
                Check(!e.HasParent&&e.Mode==Mode.Focus&&e.Remaining==1300,"resume after extended wait");
                Click(c,"完成");Click(c,"暂时结束，只记时长");Click(c,"回到首页");
                Check(d.idle&&e.TodayMinutes==45&&e.TodaySeconds==2722,"keep 3m20 and earlier 2s");
                d.Go("home");Shot(c,"Grown");
                var reopened=new Engine(dir,()=>simulated);
                Check(!e.SaveFailed&&reopened.Notes.Count==2&&reopened.Equipped==1&&reopened.Coins==3,"restore");
                ExerciseReview(d);
                ExerciseCompanion(Path.Combine(dir,"companion"));
                ExercisePlans(dir);
                ExerciseEarlyCompletion(Path.Combine(dir,"finish"));
                Console.WriteLine("UI flows passed including "+assertions+" assertions and bounds checks.");
            }
            finally
            {
                string file=Path.Combine(dir,"state.xml");
                if(File.Exists(file))File.Delete(file);
                File.Delete(Path.Combine(dir,"planner.xml"));
                string companion=Path.Combine(dir,"companion");
                string finish=Path.Combine(dir,"finish");
                if(Directory.Exists(finish)){
                    File.Delete(Path.Combine(finish,"state.xml"));File.Delete(Path.Combine(finish,"planner.xml"));
                    Directory.Delete(finish,false);
                }
                if(Directory.Exists(companion)){
                    File.Delete(Path.Combine(companion,"state.xml"));
                    Directory.Delete(companion,false);
                }
                if(Directory.Exists(dir))Directory.Delete(dir,false);
            }
        }
    }
}
