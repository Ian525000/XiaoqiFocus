using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Xiaoqi
{
    public partial class Desk
    {
        const int W=548, H=624;
        Canvas main, mini;
        TextBlock clock, chipTime;
        Button captureButton;
        TextBlock homeKeyHint;
        Border progress, chipProgress;
        Image pet, chipPet;
        string page="home";
        Mode selection=Mode.Start;
        readonly string[] modeNames={"先做两分钟","等 AI","专注","回消息","休息"};
        readonly string[] modeIcons={"start","wait","focus","reply"};
        readonly int[] minutes={2,5,25,3};
        readonly string[] draft={"","","",""};
        readonly int[] suggestion={0,0,0,0};
        readonly string[][] ideas={
            new []{"打开手头的文档，先写一句话","打开要改的文件，只标出一处问题","把接下来要做的事写成一行","先读一段，不用马上写完","只把要用的两个窗口摆好"},
            new []{"把手机放远，起身倒杯水","起身伸个懒腰，去窗边看看","写下核对 AI 结果的第一步","把桌上暂时用不到的东西收好","在纸上列一个待确认的问题"},
            new []{"写下这段时间想完成的一件事","检查一张图表和对应的说明","写完当前小节的第一段","读完一页资料，记下关键结论"},
            new []{"只回要紧的消息，回完就退出","只回刚才那条，先不看视频号"}
        };
        bool stopping;
        bool live { get { return state.Phase==Phase.Paused || state.Phase==Phase.Running; } }
        bool idle { get { return state.Phase==Phase.Idle; } }
        bool done { get { return state.Phase==Phase.Finished; } }
        Mode mode { get { return idle?selection:state.Mode; } }
        int idx { get { return (int)mode; } }
        string currentIdea {get{return ideas[idx][suggestion[idx]];}}
        int pose { get {
            if((page=="warmup" || phoneGame) && practiceBoard==null)return 3;
            if(page=="comfort" || page=="urge")return 5;
            if(stopping)return 0;
            if(!idle && mode==Mode.Wait && Age>=300 && (state.WaitStep.Length>0 || state.HasParent))return done?5:4;
            return done?3:idle?0:(state.Phase==Phase.Paused||mode==Mode.Wait||mode==Mode.Rest?2:1);
        } }
        string nextText {get{return state.HasParent?"继续"+modeNames[(int)state.ParentMode]:
            mode==Mode.Start?"接着专注 15 分钟":mode==Mode.Focus?"再来一轮":mode==Mode.Wait?"收起，去看进度":"收起，回到工作";}}
        string finishLine {get{return mode==Mode.Wait?BackToTask:FocusTimer?FinishGreeting:mode==Mode.Reply?"回完就关掉微信，先把手机放远":"歇好了吗？想继续时再回来。";}}
        static string Countdown(int seconds)
        {
            return (seconds>=3600?(seconds/3600)+":":"")+
                ((seconds/60)%60).ToString("00")+":"+(seconds%60).ToString("00");
        }
        string timerString {get{return Countdown(idle?minutes[idx]*60:state.Remaining);}}
        static void ClearView(Canvas c){while(c.Children.Count>1)c.Children.RemoveAt(c.Children.Count-1);}

        void Render()
        {
            StopScene();
            SyncFocus();
            if(reviewPrompt!=null)RefreshReviewStats();
            ClearView(main); pet=null; clock=null; progress=null; stepField=null;
            captureButton=null;homeKeyHint=null;
            Header();
            switch(page)
            {
                case "guide": GuidePage(); break;
                case "warmup": PracticeView(true); break;
                case "plan": PlanView(); break;
                case "schedule": SchedulePage(); break;
                case "review": ReviewPage(); break;
                case "notes": Notes(); UndoBar(); break;
                case "settings": Settings(); break;
                case "sounds": SoundSettings(); break;
                case "hotkeys": HotkeySettings(); break;
                case "stats": Stats(); break;
                case "choices": ChoiceStats(); break;
                case "shop": Shop(); break;
                case "journey": ChapterList(); break;
                case "moment": StoryScreen(); break;
                case "ending": Ending(); break;
                case "graduate": Graduation(); break;
                case "comfort": Comfort(); break;
                case "urge": UrgePage(); break;
                default: Home(); break;
            }
            if(state.SaveFailed || plans.SaveFailed)
            {
                Box(main,12,H-48,W-24,38,"#FFF0D7",10);
                Text(main,"没能保存，请检查本机存储空间和文件夹权限。",12,H-39,W-24,14,"#873A04",true,true);
            }
            MiniView(); UpdateTimer();
        }
        void Go(string target)
        {
            if(target=="shop" && page!="moment" && page!="journey" && page!="graduate" && page!="ending" && page!="shop")
            {shelf=0;albumSlot=-1;}
            if(page=="hotkeys" && target!="hotkeys")StopRecording();
            if(target!="sounds")audioMessage="";
            if(page=="warmup" && target!="warmup")practiceBoard=null;
            if(target!="urge" && page=="urge")LeaveUrge();
            if(target!="home")CloseCompanion();
            if(target!="plan")durationId=null;
            if(target!="settings")confirmGuard=false;
            if(target!="notes")removedText=null;
            page=target; stopping=false;editingReview=false; Render();
        }
        void Header()
        {
            var drag=Box(main,4,2,W-8,51,Clear,12);
            drag.MouseLeftButtonDown+=(s,e)=>Drag(full,e);
            if(page=="guide" || (page=="schedule" && firstSchedule))
            {
                bool guide=page=="guide";
                if(guide && !plans.Configured)
                {
                    Cat(main,21,6,40,0,state.Equipped).IsHitTestVisible=false;
                    ActionBtn(main,351,11,93,32,"跳过指引",BackPage,null,false,14,Clear,Muted);
                }
                else Small(main,18,11,"back",guide?"返回偏好设置":"返回新手指引",BackPage,34,Ink);
                Text(main,guide?"小憩专注 · 新手指引":"早晚提醒",65,15,278,17,Ink,true).IsHitTestVisible=false;
                Small(main,457,11,"minus","最小化",Minimize);
                Small(main,494,11,"close",DockTimer?"收起并保留计时浮窗":"收到系统托盘",CloseMain);
                return;
            }
            if(page=="home")
            {
                var mark=Cat(main,21,6,40,0,state.Equipped); mark.IsHitTestVisible=false;
                Text(main,"小憩专注",68,15,77,17,Ink,true).IsHitTestVisible=false;
                Box(main,147,17,53,23,Mint,8).IsHitTestVisible=false;
                Text(main,"v"+Release.Version,147,19,53,12,Green,true,true).IsHitTestVisible=false;
            }
            else
            {
                Small(main,18,11,"back",page=="review"?"返回计划清单":page=="schedule"?ScheduleBackLabel:page=="choices"?"返回专注记录":page=="hotkeys"||page=="sounds"?"返回偏好设置":page=="ending"?"稍后再看":JourneyBack=="shop"?"返回小满的家":JourneyBack=="journey"?"返回成长手册":"返回计时器",
                    BackPage,34,Ink);
                Text(main,page=="schedule"?"早晚提醒":page=="review"?ReviewTitle:page=="sounds"?"小满的提示音":page=="hotkeys"?"快捷键与截图":page=="settings"?"偏好设置":page=="notes"?"灵感暂存箱":page=="stats"?"专注记录":
                    page=="shop"?"小满的家":page=="plan"?"今日计划":page=="choices"?"自控记录":page=="warmup"?"开工前热身":JourneyTitle,61,15,180,17,Ink,true).IsHitTestVisible=false;
            }
            captureButton=Small(main,248,11,"capture","立即截图",()=>BeginCapture(true),32,Green);
            RefreshCaptureLabels();
            Btn(main,295,12,69,31,Row(Coin(19),Label(state.Coins.ToString(),14,Gold,true)),()=>Go("shop"),
                "用金币给小满换装","#FFF6DE","#FFEAB8",16);
            Small(main,378,11,"mini","切换为桌面浮窗",ShowMini);
            Small(main,415,11,"settings","偏好设置与快捷键",()=>Go("settings"));
            Small(main,457,11,"minus","最小化",Minimize);
            Small(main,494,11,"close",DockTimer?"收起并保留计时浮窗":"收到系统托盘，右键托盘图标可退出",CloseMain);
        }
        // Refresh in place so a background retry cannot disturb text entry or the timer.
        void RefreshCaptureLabels()
        {
            if(captureButton!=null)
                captureButton.ToolTip="立即截图"+(CaptureKeyActive?"   "+ShortcutText(4):"")+"   ·   临时隐藏主窗口";
            if(homeKeyHint==null)return;
            bool busy=CaptureKeyEnabled&&!CaptureKeyActive;
            homeKeyHint.Text=busy?"截图键暂不可用，自动重试中":CaptureKeyActive?"截图    "+ShortcutText(4):
                keyJ?"等 AI    "+ShortcutText(1):"快捷键与截图";
            homeKeyHint.Foreground=B(busy?"#975523":Muted);
        }
        void Home()
        {
            if(stopping){FinishQuestion();return;}
            var sceneBox=Box(main,24,55,500,196,Clear,15);
            sceneBox.Background=new ImageBrush(TimerLandscape()){Stretch=Stretch.UniformToFill};
            RenderOptions.SetBitmapScalingMode(sceneBox,BitmapScalingMode.NearestNeighbor);
            clock=Text(main,"",124,57,300,64,"#143E48",true,true);
            clock.FontFamily=Digits; clock.FontWeight=FontWeights.Bold;
            TextOptions.SetTextFormattingMode(clock,TextFormattingMode.Ideal);
            string phase=idle?new[]{"准备开始","等候时长","专注时长","回消息时长"}[idx]:
                done?"已完成":state.Phase==Phase.Paused?"已暂停":new[]{"起步中","等待 AI","专注中","回复中","休息中"}[idx];
            if(done && mode==Mode.Wait)phase=state.WaitEndedEarly?"准备起步":"等待时间到";
            if(done && FocusTimer)phase=state.Settled?"实际专注时长":"本轮时间到";
            Text(main,phase,180,140,188,13,"#1A5459",true,true);
            pet=Cat(main,231,158,86,pose,state.Equipped);
            Btn(main,228,158,92,88,new Canvas(),()=>Go("shop"),"小满的家 · Lv."+state.FocusLevel,Clear,"#25FFFFFF",40);
            if(!idle && !state.WaitEndedEarly)
            {
                Box(main,28,247,492,4,"#BFE0EFDF",2);
                progress=Box(main,28,247,0,4,Green,2);
            }
            if(idle) IdleControls();
            else if(mode==Mode.Wait) WaitControls();
            else if(done) Completed();
            else ActiveControls();
            if(mode!=Mode.Reply && mode!=Mode.Rest)
            {
                Put(main,Icon("bell",17,Muted),24,508);
                Text(main,"电脑走神提醒",48,506,104,14,Muted);
                Toggle(main,141,501,state.Reminders,"识别微信、视频号和小红书",ToggleReminders);
            }
            else Text(main,modeNames[idx]+"期间暂停走神提醒",24,506,222,14,Muted);
            if(done && FocusTimer)
            {
                string reward=FinishedStory?style.ReadEnding?"查看通关纪念":"和小满一起拆信":
                    NewStory?"新故事 · "+Story.All[LastStory].Title:
                    "再过 "+SpanLabel(Story.All[LastStory+1].At-Age)+" 解锁新故事";
                ActionBtn(main,259,500,265,33,reward,VisitReward,FinishedStory?"letter":"start",false,13,Mint,Green);
            }
            else
            {
                homeKeyHint=Label("",13,Muted);
                homeKeyHint.MaxWidth=224;
                RefreshCaptureLabels();
                var keys=Row(Icon("keys",17,Muted),homeKeyHint);
                Btn(main,259,500,265,33,keys,()=>Go("hotkeys"),"查看全局快捷键");
            }
            Box(main,24,546,500,1,LineColor);
            var t=Row(Label("今日专注",14,Ink,true),Label(state.TodayMinutes+" / 25 分钟",13,Green,true));
            Put(main,t,26,563);
            Box(main,26,593,172,6,"#D9EAE1",3);
            Box(main,26,593,172*Math.Min(1,state.TodayMinutes/25.0),6,Green,3);
            Btn(main,19,552,201,59,new Canvas(),()=>Go("stats"),"今日满 25 分钟额外获得 2 金币",Clear,"#142DA277");
            PlanShortcut();
            ActionBtn(main,355,565,69,37,"记录",()=>Go("stats"),"chart",false,13,Clear,Green);
            ActionBtn(main,425,565,99,37,"暂存箱"+(state.Notes.Count==0?"":" "+state.Notes.Count),()=>Go("notes"),"notes",false,13,Clear,Green);
        }
        void IdleControls()
        {
            Box(main,24,269,500,46,Soft,12);
            double[] pos={28,170,284,392,520};
            for(int i=0;i<4;i++)
            {
                int k=i; bool selected=idx==i; string ink=selected?Paper:Muted;
                var b=Btn(main,pos[i],273,pos[i+1]-pos[i],38,Row(Icon(modeIcons[i],18,ink),Label(modeNames[i],14,ink,selected)),
                    ()=>{ selection=(Mode)k; Go("home"); },null,selected?Green:Clear,selected?Green:"#E5EFE9",9);
                System.Windows.Automation.AutomationProperties.SetName(b,modeNames[k]);
            }
            if(mode==Mode.Wait){WaitSetup();return;}
            bool offer=mode!=Mode.Reply && !state.WarmupPlayed;
            if(offer)WarmupInvitation();
            else Text(main,new[]{"只挑一件容易动手的小事","手机放远，给自己一点空档","这段时间，只做一件事","留 3 分钟，只回必要消息"}[idx],
                24,339,314,17,Ink,true);
            if(mode==Mode.Focus)
            {
                int[] choices=new[]{15,25,45};
                for(int i=0;i<choices.Length;i++)
                {
                    int m=choices[i]; bool chosen=minutes[idx]==m;
                    ActionBtn(main,524-65*(choices.Length-i)+3,335,62,32,m+" 分",()=>{minutes[idx]=m; Render();},null,
                        false,13,chosen?Mint:Clear,chosen?Green:Muted);
                }
            }
            else if(!offer)Text(main,mode==Mode.Start?"做完就可以停":"回完随时可结束",362,343,160,13,Muted).TextAlignment=TextAlignment.Right;
            TaskEntry(idx,379,StartSelected);
            ActionBtn(main,24,438,352,49,mode==Mode.Reply?
                "回消息   3 分钟":"开始 "+minutes[idx]+" 分钟",StartSelected,"play",true,16);
            PhoneButton(389,438,135);
        }
        TextBox TaskEntry(int source,double y,Action start)
        {
            var options=ideas[source];
            var input=Entry(main,24,y,451,43,options[suggestion[source]],draft[source],120);
            input.TextChanged+=(s,e)=>draft[source]=input.Text;
            input.KeyDown+=(s,e)=>{if(e.Key==Key.Return){e.Handled=true;start();}};
            var swap=Btn(main,482,y,42,43,Icon("rotate",18,Green),()=>{
                suggestion[source]=(suggestion[source]+1)%options.Length;
                if(draft[source].Length>0){input.Text=options[suggestion[source]];input.SelectAll();input.Focus();}
                else Render();
            },"换个建议",Soft,Mint,10);
            swap.IsEnabled=String.IsNullOrWhiteSpace(input.Text);
            input.TextChanged+=(s,e)=>swap.IsEnabled=String.IsNullOrWhiteSpace(input.Text);
            return input;
        }
        void PhoneButton(double x,double y,double width)
        {
            ActionBtn(main,x,y,width,49,"想刷手机",OpenUrge,"phone",false,14,"#FFF3E4","#855021");
        }
        void ActiveControls()
        {
            bool paused=state.Phase==Phase.Paused;
            Text(main,modeNames[idx]+(paused?" · 已暂停":""),24,278,230,18,Ink,true);
            if(state.HasParent)Text(main,"已保留上一轮进度",305,281,216,13,Muted).TextAlignment=TextAlignment.Right;
            else if(mode==Mode.Start || mode==Mode.Focus)
                ActionBtn(main,386,272,138,34,"等 AI  5 分钟",QuickWait,"wait",false,13,Mint,Green);
            var task=Text(main,FocusTimer?FocusTitle:state.Task,24,322,500,16,Green,true);
            task.TextWrapping=TextWrapping.Wrap; task.MaxHeight=52; task.ToolTip=task.Text;
            Text(main,paused?"进度已保留。准备好了，就从这里继续。":new[]{"先做到铃响就好，别急着想着后面的事。","提前有结果就回来。到点提醒你查看进度。","脑中冒出的其他事可以先记在暂存箱里。","回完就退出，别顺手点开视频号。","这段时间不计入专注，休息结束后等你自己回来。"}[idx],24,388,FocusTimer?366:499,14,Muted);
            if(FocusTimer)ActionBtn(main,398,381,126,34,"写不下去？",()=>QuickNote(true),"notes",false,13,Soft,Green);
            ActionBtn(main,24,438,207,49,paused?"继续":"暂停",PausePlay,paused?"play":"pause",true,16);
            string end=state.HasParent?"返回上一轮":mode==Mode.Wait?"AI 好了":mode==Mode.Reply?"回完了":mode==Mode.Rest?"休息好了":"完成";
            ActionBtn(main,242,438,135,49,end,RequestEnd,"check",false,15,Mint,Green);
            PhoneButton(389,438,135);
        }
        void Completed()
        {
            if(FocusTimer){FinishOptions();return;}
            Text(main,finishLine,24,286,500,20,Ink,true,true);
            string previous=state.HasParent?state.ParentTask:state.Task;
            Text(main,previous,24,335,500,14,Muted,false,true).ToolTip=previous;
            if(state.LastReward>0)
            {
                var reward=Row(Coin(20),Label("获得 "+state.LastReward+" 金币",15,Gold,true));
                Put(main,reward,149,377,250);
            }
            else Text(main,state.HasParent?"原计时还剩 "+SavedTime+"，点继续后再计时。":mode==Mode.Rest?"准备好了再开始下一轮。":"现在回到刚才的事吧。",24,378,500,14,Green,false,true);
            ActionBtn(main,24,438,320,49,nextText,Next,"check",true,15);
            if(state.HasParent)ActionBtn(main,356,438,168,49,"返回并暂停",()=>{ReturnToWork(false);});
            else ActionBtn(main,356,438,168,49,"回到首页",EndRound,"back");
        }
        void UpdateTimer()
        {
            string time=state.WaitEndedEarly?"02:00":done && FocusTimer && state.Settled?Countdown(state.ElapsedSeconds):timerString;
            if(clock!=null)
            {
                clock.Text=time;
                clock.FontSize=time.Length>5?52:64;
                Canvas.SetTop(clock,time.Length>5?66:57);
            }
            if(chipTime!=null)
            {
                chipTime.Text=done?(mode==Mode.Wait?(state.WaitEndedEarly?"回来啦":"到点啦"):
                    FocusTimer?(state.Settled?(state.TaskDone?"完成":"已记下"):"到点啦"):"完成"):idle?"小满":time;
                if(live)
                {
                    chipTime.FontSize=time.Length>7?15:time.Length>5?17:23;
                    chipTime.Width=73;
                    Canvas.SetTop(chipTime,mini.Height-96+(time.Length>5?14:9));
                }
            }
            double fraction=state.TotalSeconds==0?0:1.0-(double)state.Remaining/state.TotalSeconds;
            if(state.Settled && state.TotalSeconds>0)fraction=(double)state.ElapsedSeconds/state.TotalSeconds;
            if(progress!=null)progress.Width=492*fraction;
            if(chipProgress!=null)chipProgress.Width=(mini.Width-28)*fraction;
        }
    }
}
