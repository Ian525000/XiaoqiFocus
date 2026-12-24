using System;
using System.Windows;
using System.Windows.Controls;

namespace Xiaoqi
{
    public partial class Desk
    {
        TextBlock urgeLabel,urgeHint;
        string phoneLine;
        bool urgeFromMini,restChoices,afterBreath,resumeAfterBreak,phoneGame;
        bool OnTask {get{return live && (mode==Mode.Start || mode==Mode.Focus);}}
        bool OfferBreak {get{return !state.HasParent && (idle || OnTask || (live && mode==Mode.Wait));}}
        void OpenUrge()
        {
            if(page!="urge")
            {
                urgeFromMini=!testing && !full.IsVisible;
                state.Urge();
                guard.Reset();
                Go("urge");
            }
            ShowMain();
        }
        void LeaveUrge()
        {
            if(phoneBreath)StopExercise();
            if(phoneGame)
            {
                if(practiceBoard!=null)practiceBoard.Stop();
                practiceBoard=null;phoneGame=false;
            }
            state.ResolveUrge(UrgeChoice.Dismiss);
            phoneLine=null;
            afterBreath=restChoices=resumeAfterBreak=false;
            urgeHint=urgeLabel=null;
            guard.Reset();
        }
        void Calm()
        {
            state.Tick();
            bool resume=state.AutoPaused || resumeAfterBreak;
            state.ResolveUrge(UrgeChoice.Back);
            KeepMoment(540);
            if(resume)state.Resume();
            bool miniAgain=urgeFromMini;
            Go("home");
            if(miniAgain)ShowMini();
        }
        void TakeBreak(bool reply)
        {
            if(state.Tick()){FinishNotice();return;}
            if(!OfferBreak)return;
            state.ResolveUrge(reply?UrgeChoice.Reply:UrgeChoice.Break);
            if(reply){QuickReply();return;}
            const string rest="起身喝口水，看看窗外。";
            if(live)
            {
                if(!state.Interrupt(Mode.Rest,300,rest)){Go("home");return;}
            }
            else state.Begin(Mode.Rest,300,rest);
            Started();
        }
        void PhoneBreathing()
        {
            if(state.Tick()){FinishNotice();return;}
            resumeAfterBreak=OnTask && (state.Phase==Phase.Running || state.AutoPaused);
            if(OnTask)state.Pause();
            state.ResolveUrge(UrgeChoice.Breathe);
            restChoices=false;
            StartBreath(true);
        }
        void EndPhoneBreath(bool completed)
        {
            StopExercise();
            afterBreath=true;
            phoneLine=completed?"呼吸结束啦，按自己的节奏来。":"随时都可以停，歇好了再回来。";
            Render();
        }
        string NextStep()
        {
            if(done)return "这一轮结束啦，回去看看结果吧。";
            if(live && mode==Mode.Wait)return "等回复时，先把手机放到够不到的地方。";
            if(live && mode==Mode.Reply)return "只回刚才那条消息，回完就关掉。";
            if(live && mode==Mode.Rest)return "放下手机，去窗边看看远处吧。";
            string task=idle?draft[idx]:state.Task;
            if(task.Contains("阅读")||task.Contains("读")||task.Contains("记录"))return "先读完下一条记录，再决定要不要看手机。";
            if(task.Contains("写")||task.Contains("文案"))return "回到刚才那一行，先写完一句话。";
            if(task.Contains("视频")||task.Contains("剪辑"))return "回到时间轴，先看完下一个镜头。";
            if(task.Contains("测量")||task.Contains("数据"))return "回到刚才的位置，先核对一个数值。";
            return "打开刚才的页面，只做手头这一步。";
        }
        void FocusUrgePage()
        {
            Box(main,24,60,500,103,Mint,18);
            pet=Cat(main,33,67,88,5,state.Equipped);
            Text(main,"先把手机放一放",130,78,378,21,Ink,true);
            Text(main,phoneLine,130,116,384,14,Muted);
            urgeLabel=Text(main,"",24,179,500,20,Green,true,true);
            urgeHint=Text(main,"",24,213,500,14,Muted,false,true);
            CalmLabel();
            Box(main,48,249,452,72,Soft,14);
            Text(main,"刚才在做",62,258,424,13,Muted,false,true);
            Text(main,state.Task,64,282,420,16,Ink,true,true).ToolTip=state.Task;
            ActionBtn(main,48,333,452,49,"回到刚才的任务",Calm,"check",true,16);
            RefocusCard(397);
            ActionBtn(main,48,496,220,46,"呼吸放松 30 秒",PhoneBreathing,"start",false,14,Mint,Green);
            ActionBtn(main,280,496,220,46,"休息 5 分钟",()=>TakeBreak(false),"wait",false,14,Mint,Green);
            ActionBtn(main,126,553,296,45,"确实有事，只回 3 分钟",()=>TakeBreak(true),"reply",false,14,Clear,Muted);
        }

        void UrgePage()
        {
            urgeHint=urgeLabel=null;
            if(phoneGame){PracticeView(false);return;}
            if(phoneBreath)
            {
                Put(main,exercise.View,100,85);
                Text(main,OnTask?"专注已暂停  ·  剩余 "+timerString:
                    live && state.Phase==Phase.Running?modeNames[idx]+"仍在计时":"这 30 秒留给自己。",24,416,500,15,Green,true,true);
                if(live)Text(main,state.Task,42,455,464,15,Ink,false,true);
                ActionBtn(main,65,514,418,49,OnTask?"结束呼吸，回到任务":"结束呼吸，返回",Calm,"back",true,16);
                return;
            }
            if(phoneLine==null)phoneLine=CatLines.Phone(state.TodayUrges,state.TodayMinutes,PlansDone);
            if(OnTask && !afterBreath){FocusUrgePage();return;}
            pet=Cat(main,226,68,96,5,state.Equipped);
            Text(main,afterBreath?"现在感觉怎么样？":restChoices?"想怎么歇一会儿？":"先把手机放一放",24,175,500,23,Ink,true,true);
            Text(main,restChoices?"要是想离开屏幕，选 5 分钟，起来走一走。":phoneLine,22,219,504,16,Muted,false,true);
            urgeLabel=Text(main,"",24,267,500,20,Green,true,true);
            urgeHint=Text(main,"",24,307,500,14,Muted,false,true);
            CalmLabel();
            Box(main,48,351,452,73,Soft,14);
            Text(main,idle?"下一步":done?"刚才完成了":mode==Mode.Wait?"等 AI 时":OnTask?"刚才在做":"当前计时",62,362,424,13,Muted,false,true);
            var task=idle?(String.IsNullOrWhiteSpace(draft[idx])?currentIdea:draft[idx]):state.Task;
            Text(main,task,64,386,420,16,Ink,true,true).ToolTip=task;
            string back=idle&&!afterBreath?"开始这一步":idle || done?"返回计时器":mode==Mode.Wait?"回到等待":OnTask?"回到刚才的任务":"回到计时器";
            ActionBtn(main,48,447,452,49,back,()=>{
                if(idle&&!afterBreath)StartSelected();else Calm();
            },"check",true,16);
            if(afterBreath)
            {
                if(OnTask && resumeAfterBreak)
                    ActionBtn(main,48,511,452,46,"保持暂停",()=>Go("home"),"pause",false,14);
                return;
            }
            if(restChoices)
            {
                ActionBtn(main,48,510,220,46,"呼吸放松 30 秒",PhoneBreathing,"start",false,14,Mint,Green);
                ActionBtn(main,280,510,220,46,"休息 5 分钟",()=>TakeBreak(false),"wait",false,14,Mint,Green);
                ActionBtn(main,158,563,232,39,"返回其他选择",()=>{restChoices=false;Render();},"back",false,13,Clear,Muted);
            }
            else if(OfferBreak)
            {
                ActionBtn(main,48,510,185,48,"想歇一会儿",()=>{restChoices=true;Render();},"wait",false,14);
                ActionBtn(main,245,510,255,48,"确实有事，只回 3 分钟",()=>TakeBreak(true),"reply",false,14);
            }
            else if(!done)
            {
                ActionBtn(main,48,510,220,48,"呼吸放松 30 秒",PhoneBreathing,"start",false,14);
                ActionBtn(main,280,510,220,48,"先记到暂存箱",()=>Go("notes"),"notes",false,14);
            }
        }
        void CalmLabel()
        {
            if(urgeLabel==null)return;
            int seconds=state.UrgeSeconds;
            bool paused=state.Phase==Phase.Paused;
            if(OnTask && !paused)
            {
                urgeLabel.Text=state.Remaining<=seconds?"本轮还剩 "+state.Remaining+" 秒":seconds+" 秒后暂停专注";
                urgeHint.Text="这段时间计入专注，现在就可以选。";
            }
            else
            {
                string status=live?(paused?(OnTask?"专注已暂停":"已暂停"):modeNames[idx]+"仍在计时")+"  ·  "+timerString:
                    done?"这一轮已结束":"慢慢来，先放松一下。";
                urgeLabel.Text=seconds>0?"停一停  ·  "+seconds+" 秒":status;
                urgeHint.Text=seconds>0?(live?status:"可以随时选择，不用等倒计时结束。"):NextStep();
            }
        }
        void ChoiceStats()
        {
            Text(main,"今天想看手机时",26,80,380,18,Ink,true);
            string[] labels={"点开提醒","选择返回","限时回消息","主动休息"};
            int[] counts={state.TodayUrges,state.TodayReturns,state.TodayUrgeReplies,state.TodayBreaks};
            Box(main,24,128,500,113,Soft,14);
            for(int i=0;i<4;i++)
            {
                Text(main,counts[i].ToString(),24+i*125,146,125,28,Green,true,true).FontFamily=Digits;
                Text(main,labels[i],24+i*125,195,125,14,Muted,false,true);
            }
            Text(main,"主动休息中，选择呼吸放松 "+state.TodayBreaths+" 次。",26,264,496,14,Muted);
            Cat(main,28,322,83,0,state.Equipped);
            Box(main,122,315,402,97,Mint,15);
            string summary=CatLines.Summary(counts[0],counts[1],counts[2],counts[3]);
            int split=summary.IndexOf('。')+1;
            bool wrap=split>0 && split<summary.Length;
            if(wrap)summary=summary.Insert(split,"\n");
            var line=Text(main,summary,140,wrap?338:352,366,16,Green,true);
            line.TextWrapping=TextWrapping.Wrap;
            Text(main,"只记录你在「想刷手机」里点过的选项。",26,452,496,14,Muted);
            Text(main,"小满看不到你的手机，直接关闭也不会算作返回。",26,482,496,14,Muted);
            ActionBtn(main,24,539,500,49,"返回专注记录",()=>Go("stats"),"back",true,15);
        }
    }
}
