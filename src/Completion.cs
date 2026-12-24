using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Xiaoqi
{
    public partial class Desk
    {
        bool finishRunning,finishFromPlan,finishFromMini;
        bool FocusTimer {get{return !idle && (mode==Mode.Start || mode==Mode.Focus);}}
        bool FocusBehind {get{return state.HasParent && (state.ParentMode==Mode.Start || state.ParentMode==Mode.Focus);}}
        PlanItem LinkedItem {get{return plans.ById(state.PlanId);}}
        string FocusTitle
        {
            get
            {
                var item=LinkedItem;
                return item!=null?item.Text:FocusBehind?state.ParentTask:state.Task;
            }
        }
        static string TimeSpent(long seconds)
        {
            long hours=seconds/3600,minutes=seconds/60%60,rest=seconds%60;
            return ((hours>0?hours+" 小时 ":"")+(minutes>0?minutes+" 分 ":"")+
                (rest>0||seconds==0?rest+" 秒":"")).TrimEnd();
        }
        void RestorePlanLink()
        {
            // Old timers had no plan ID. A natural expiry in the previous build may
            // already have credited today's minutes, but not the matching plan item.
            if(state.RoundId!="" || !(FocusBehind || FocusTimer))return;
            if(done && FocusTimer && (state.TodaySessions==0 || state.TodaySeconds<state.TotalSeconds))return;
            string task=FocusBehind?state.ParentTask:state.Task;
            var matches=plans.Items(day).Where(t=>!t.Done && t.Text==task &&
                (FocusBehind || t.Minutes*60==state.TotalSeconds)).ToList();
            if(matches.Count==1)state.LinkPlan(matches[0].Id);
        }
        void SyncFocus()
        {
            if(done && FocusTimer && state.PlanId!="" && state.RoundId!="")
                plans.Record(state.PlanId,state.RoundId,state.ElapsedSeconds,state.TaskDone);
        }
        void AskFinish(bool fromPlan)
        {
            if(!(FocusTimer||FocusBehind)||state.Settled||stopping)return;
            finishFromMini=!testing && chip.IsVisible;
            finishFromPlan=fromPlan;
            if(fromPlan && planList!=null)listOffset=planList.VerticalOffset;
            CloseCompanion();HideToast();guard.Reset();
            finishRunning=state.Phase==Phase.Running;
            if(finishRunning)state.Pause();
            if(done)SyncFocus();
            page="home";stopping=true;editingReview=false;
            Render();ShowMain();
        }
        void CancelFinish()
        {
            if(!stopping)return;
            if(finishRunning && state.Phase==Phase.Paused)state.Resume();
            Go(finishFromPlan?"plan":"home");
            if(finishFromMini)ShowMini();
        }
        void Settle(bool complete)
        {
            if(state.Settled || (!stopping && !(FocusTimer && done)))return;
            if(FocusBehind)
            {
                if(!state.ReturnPaused())return;
            }
            bool early=!done;
            if(!state.SettleFocus(complete))return;
            if(!complete)KeepMoment(2400);
            HideToast();guard.Reset();Go("home");ShowMain();
            if(complete)TaskSound(FinishedToday,true);
            else if(early && NewStory)Ring(Cue.Star,false);
        }
        void FinishQuestion()
        {
            bool linked=LinkedItem!=null;
            pet=Cat(main,224,72,100,0,state.Equipped);
            Text(main,"这件事做完了吗？",24,184,500,23,Ink,true,true);
            var task=Text(main,FocusTitle,50,231,448,16,Green,true,true);
            task.ToolTip=task.Text;
            task.TextWrapping=TextWrapping.Wrap;task.MaxHeight=48;
            Box(main,48,294,452,91,Mint,14);
            Text(main,"本轮专注  "+TimeSpent(state.ElapsedSeconds),57,308,434,20,Green,true,true);
            string hint=FocusBehind?"确认后一起结束"+modeNames[idx]+"，只记录原任务的专注时间。":
                done?"时间已记下，确认完成不会重复计时。":
                linked?"计时已暂停。两个选项都会保留本轮时间。":"计时已暂停。只记录实际专注的时间。";
            Text(main,hint,56,348,436,14,Muted,false,true);
            ActionBtn(main,48,411,452,51,linked?"完成任务并打勾":"完成任务",()=>Settle(true),"check",true,16);
            ActionBtn(main,48,475,452,49,linked?"暂时结束，保留待办":"暂时结束，只记时长",()=>Settle(false),"stop",false,15);
            string back=finishFromPlan?"取消，返回清单":finishRunning&&!done?"继续专注":"取消，返回计时器";
            ActionBtn(main,133,543,282,42,back,CancelFinish,"back",false,14,Clear,Muted);
        }
        string FinishGreeting
        {
            get
            {
                if(!state.Settled)return "时间到了，任务做完了吗？";
                if(!state.TaskDone)return "这段时间记下了，下次接着做。";
                if(FinishedToday)return DayPraise;
                if(state.ElapsedSeconds<state.TotalSeconds)
                    return new[]{"提前完成啦，剩下的时间归你了！","又解决了一件事，击个爪！",
                        "做完就可以歇一会儿啦。","提前收工，小满陪你伸个懒腰。"}[state.TodaySessions%4];
                return "做完啦，辛苦了！";
            }
        }
        void FinishOptions()
        {
            var item=LinkedItem;
            bool complete=state.TaskDone;
            Text(main,FinishGreeting,24,271,366,18,Ink,true);
            ActionBtn(main,394,267,130,35,"今天有点不顺",()=>Go("comfort"),null,false,13,Soft,Muted);
            var task=Text(main,FocusTitle,24,310,500,16,Green,true,true);
            task.ToolTip=task.Text;
            string timing="本轮 "+TimeSpent(state.ElapsedSeconds);
            if(item!=null && item.SpentSeconds>state.ElapsedSeconds)
                timing+="   ·   累计 "+TimeSpent(item.SpentSeconds);
            else if(complete && state.TotalSeconds>state.ElapsedSeconds)
                timing+="   ·   提前 "+TimeSpent(state.TotalSeconds-state.ElapsedSeconds);
            if(state.LastReward>0)timing+="   ·   +"+state.LastReward+" 金币";
            Text(main,timing,24,347,500,14,Muted,false,true).ToolTip=timing;
            if(!state.Settled)
            {
                Text(main,item==null?"本轮已计入专注记录。":"已记下专注时间，确认完成后才给清单打勾。",24,386,500,14,Muted,false,true);
                ActionBtn(main,24,438,188,49,item==null?"完成任务":"完成任务并打勾",()=>Settle(true),"check",true,15);
                ActionBtn(main,221,438,171,49,nextText,Next,"play",false,14);
                ActionBtn(main,401,438,123,49,"回到首页",EndRound,"back",false,14);
                return;
            }
            var next=plans.Items(state.LocalNow.Date).FirstOrDefault(p=>!p.Done);
            string note=complete?(next!=null?"下一项  ·  "+next.Text:"这一刻留给自己，想做什么都可以。"):
                item!=null?"这件事还在待办里，随时可以继续。":"准备好时，可以再开一轮。";
            Text(main,note,24,386,500,14,Muted,false,true).ToolTip=note;
            if(!complete)ActionBtn(main,24,438,172,49,nextText,Next,"play",true,14);
            else if(next!=null)ActionBtn(main,24,438,172,49,"开始下一项",()=>StartItem(next),"play",true,15).ToolTip=next.Text;
            else ActionBtn(main,24,438,172,49,"查看今日计划",OpenPlan,"list",true,15);
            ActionBtn(main,206,438,162,49,"休息 5 分钟",()=>{
                state.Begin(Mode.Rest,300,"起身喝口水，看看窗外。");Started();
            },"wait",false,15,Mint,Green);
            ActionBtn(main,378,438,146,49,complete?"自由活动":"回到首页",EndRound,"back",false,15);
        }
    }
}
