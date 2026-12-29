using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Xiaoqi
{
    public partial class Desk
    {
        void LeaveGuide(bool start)
        {
            if(page!="guide" || (start && !idle))return;
            // Starting or skipping is an opt-out for a new profile only. Never
            // rewrite a returning user's schedule, or an unreadable planner.
            if(!plans.Configured && !plans.SaveFailed)
                plans.Configure(false,plans.AllWeek,plans.PlanMinute,0,plans.ReviewMinute);
            if(!start){Go("home");return;}
            selection=Mode.Start;
            StartSelected();
        }

        // This illustration follows the task draft without creating a timer or
        // wiring up a second set of floating-window commands.
        TextBlock GuidePreview()
        {
            ArtPanel(main,Scene(),24,55,500,196,15);
            Text(main,"你好，我是小满",24,70,500,25,"#143E48",true,true);
            string location=!idle?"这是浮窗预览，当前计时不受影响。":
                !state.MiniOnStart?"开始后，点计时器右上角的浮窗图标。":
                state.MiniLeft.HasValue?"开始后，我会在上次的浮窗位置等你。":"开始后，我会变成桌面右下角的浮窗。";
            Text(main,location,24,109,500,14,"#143E48",false,true);
            var sample=Put(main,Frame(348,96,"#FDFFFC",17),100,139);
            sample.IsHitTestVisible=false;
            AutomationProperties.SetName(sample,"两分钟计时浮窗预览");
            Box(sample,10,11,68,66,Mint,19);
            Cat(sample,12,10,64,1,state.Equipped);
            Text(sample,"02:00",87,9,73,23,Green,true).FontFamily=Digits;
            Box(sample,161,10,66,33,Green,11);
            Put(sample,Row(Icon("check",16,Paper),Label("完成",13,Paper,true)),169,17);
            Put(sample,Icon("phone",18,Muted),237,17);
            Put(sample,Icon("pause",18,Muted),274,17);
            Put(sample,Icon("big",18,Muted),313,17);
            Put(sample,Icon("list",18,Green),313,53);
            Box(sample,14,83,320,4,Soft,2);
            return Text(sample,"",88,52,214,14,Ink);
        }
        void GuideTip(double y,string icon,string line)
        {
            Put(main,Icon(icon,18,Green),26,y+1);
            Text(main,line,56,y,468,14,Ink);
        }
        void GuidePage()
        {
            const int start=(int)Mode.Start;
            var preview=GuidePreview();
            if(idle)
            {
                Text(main,"想先做哪件小事？",24,268,266,18,Ink,true);
                var hint=Text(main,"",285,273,239,13,Muted);
                hint.TextAlignment=TextAlignment.Right;
                Action begin=()=>LeaveGuide(true);
                var field=TaskEntry(start,306,begin);
                AutomationProperties.SetName(field,"想先做的一件小事");
                Action sync=()=>{
                    bool empty=String.IsNullOrWhiteSpace(field.Text);
                    preview.Text=empty?ideas[start][suggestion[start]]:field.Text.Trim();
                    hint.Text=empty?"留空就用小满的建议":"按 Enter 也能开始";
                };
                field.TextChanged+=(s,e)=>sync();
                sync();
                ActionBtn(main,24,364,500,49,"开始 2 分钟",begin,"play",true,16);
                if(!testing)field.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
                    if(field.IsVisible && full.IsActive){field.Focus();field.CaretIndex=field.Text.Length;}
                }));
            }
            else
            {
                preview.Text=ideas[start][0];
                Text(main,"想试试两分钟？",24,274,500,18,Ink,true);
                Text(main,"这一轮结束后，回到首页选「先做两分钟」就能开始。",24,314,500,14,Muted);
                ActionBtn(main,24,364,500,49,"返回计时器",()=>Go("home"),"back",true,16);
            }
            GuideTip(437,"mini","点浮窗里的小满回到主窗口。按住时间可以拖动浮窗。");
            GuideTip(471,"check","到点自动记录用时。提前做完，点「完成」再选「完成任务」。");
            GuideTip(505,"exit","找不到窗口？点任务栏右下角的小猫可打开，右键可退出。");
            double footer=state.SaveFailed || plans.SaveFailed?531:559;
            if(footer==559)Box(main,24,545,500,1,LineColor);
            string schedule=!plans.Configured?"早晚提醒暂未开启，以后也能在偏好设置里打开。":
                plans.Enabled && plans.ReviewEnabled?"已开启计划和复盘提醒。":plans.Enabled?"已开启计划提醒。":
                plans.ReviewEnabled?"已开启复盘提醒。":"早晚提醒已关闭。";
            Text(main,schedule,24,footer+12,344,13,Muted);
            ActionBtn(main,374,footer,150,42,"设置早晚提醒",OpenSchedule,"bell",false,14,Mint,Green);
        }
    }
}
