using System;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media;
using System.Runtime.InteropServices;
using IO=System.IO;
using Forms=System.Windows.Forms;

namespace Xiaoqi
{
    public partial class Desk
    {
        readonly Engine state;
        readonly Guard guard;
        readonly bool testing;
        Window full, chip, toast, quick;
        DispatcherTimer beat;
        Forms.NotifyIcon tray;
        IntPtr hwnd;
        HwndSource source;
        bool keyJ=true,keyK=true,keyU=true,quitting,tipSent;
        int ticks;
        DateTime toastEnd, day;
        bool guardToast;
        string quickText="";
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool RegisterHotKey(IntPtr hWnd,int id,uint flags,uint vk);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hWnd,int id);

        [STAThread]
        public static void Main(string[] args)
        {
            LaunchMode launch=LoginStartup.Parse(args);
            bool quiet=launch!=LaunchMode.Main;
            bool first;
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\XiaoqiFocusPreview_Wake_81c42",out first))
            {
                if(!first){if(!quiet)signal.Set();return;}
                var data=IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XiaoqiFocusPreview");
                if(launch==LaunchMode.Morning)
                {
                    var existing=new Planner(data);
                    if(!existing.Configured || !existing.ShouldAsk(DateTime.Now))return;
                }
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var desk=new Desk(new Engine(data),false,quiet,true){loginStartup=LoginStartup.ForCurrentUser()};
                var wake=ThreadPool.RegisterWaitForSingleObject(signal,delegate{
                    app.Dispatcher.BeginInvoke(new Action(desk.ShowMain));
                },null,Timeout.Infinite,false);
                app.SessionEnding+=(s,e)=>desk.Cleanup();
                app.Exit+=(s,e)=>{wake.Unregister(null);desk.Cleanup();};
                app.Run();
            }
        }
        Desk(Engine e,bool test,bool quiet=false,bool checkFirstRun=false)
        {
            state=e; testing=test;guard=new Guard();style=new HomeStyle(e.DataDirectory);
            InitHotkeys();
            plans=new Planner(e.DataDirectory);
            day=planDate=e.LocalNow.Date;
            RestorePlanLink();
            if(state.UrgePending)page="urge";
            if(checkFirstRun && !plans.Configured && idle)
            {
                // Remember that setup is still pending even if a state file is saved on exit.
                if(!plans.SaveFailed)plans.Save();
                page="guide";
            }
            main=Frame(W,H);mini=Frame(348,96,"#FDFFFC",17);
            mini.MouseEnter+=(o,a)=>MiniActions();
            mini.MouseLeave+=(o,a)=>MiniActions();
            mini.IsKeyboardFocusWithinChanged+=(o,a)=>MiniActions();
            if(!test)
            {
                full=WindowFor(main,"小憩专注",false,true);chip=WindowFor(mini,"小满 · 悬浮窗",true,false);
                Application.Current.MainWindow=full;
                full.Deactivated+=(o,a)=>StopRecording();
                full.IsVisibleChanged+=(o,a)=>{if(!full.IsVisible&&!Capturing)StopScene();};
                full.Closing+=(o,a)=>{if(!quitting){a.Cancel=true;CloseMain();}};
                full.StateChanged+=(o,a)=>{
                    if(!quitting && full.WindowState==WindowState.Minimized && DockTimer)ShowMini();
                };
                full.PreviewKeyDown+=(o,a)=>{
                    if(TryRecordKey(a))return;
                    if(a.Key!=Key.Escape)return;
                    if(stopping){CancelFinish();a.Handled=true;}
                    else if(page=="plan" && durationId!=null){CloseDuration();a.Handled=true;}
                    else if(page!="home"||stopping){BackPage();a.Handled=true;}
                };
                chip.Closing+=(o,a)=>{if(!quitting){a.Cancel=true;ShowMain();}};
                SetupFloating();
                hwnd=new WindowInteropHelper(full).EnsureHandle();
                source=HwndSource.FromHwnd(hwnd);source.AddHook(Messages);
                BindKeys(); CreateTray();
            }
            Render();
            if(!test)
            {
                if(!quiet)full.Show();
                CheckPlanReminders(state.LocalNow);
                beat=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
                beat.Tick+=(s,a)=>OnTick();
                beat.Start();
            }
        }
        IntPtr Messages(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled)
        {
            if(msg==0x0312 && state.Hotkeys)
            {
                handled=true;
                int id=wp.ToInt32();
                full.Dispatcher.BeginInvoke(new Action(()=>{
                    if(quitting || Capturing || !state.Hotkeys || SnipOutput.IsSaving || TryRecordRegisteredKey(id))return;
                    if(id==1)QuickWait();
                    if(id==2)QuickNote();
                    if(id==3)OpenUrge();
                    if(id==4 && CaptureKeyActive)BeginCapture();
                }));
            }
            return IntPtr.Zero;
        }
        void CreateTray()
        {
            var menu=new Forms.ContextMenuStrip();
            menu.Opening+=(s,e)=>{if(Capturing)e.Cancel=true;};
            menu.Items.Add("打开小憩专注",null,(s,e)=>ShowMain());
            var capture=menu.Items.Add("立即截图",null,(s,e)=>BeginCapture());
            var retry=menu.Items.Add("重新注册截图快捷键",null,(s,e)=>RetryHotkeys());
            menu.Items.Add("快捷键与截图设置",null,(s,e)=>{Go("hotkeys");ShowMain();});
            menu.Opening+=(s,e)=>{
                capture.Text="立即截图"+(CaptureKeyActive?"     "+ShortcutText(4):"");
                retry.Visible=CaptureKeyEnabled&&!CaptureKeyActive;
            };
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("显示小猫浮窗",null,(s,e)=>ShowMini());
            menu.Items.Add("暂时隐藏浮窗",null,(s,e)=>HideFloating());
            menu.Items.Add("今日计划",null,(s,e)=>OpenPlan());
            menu.Items.Add("今日复盘",null,(s,e)=>OpenReview(state.LocalNow.Date));
            menu.Items.Add("早晚提醒设置",null,(s,e)=>OpenSchedule());
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("等 AI 5 分钟",null,(s,e)=>QuickWait());
            menu.Items.Add("想刷手机",null,(s,e)=>OpenUrge());
            menu.Items.Add("速记想法",null,(s,e)=>QuickNote());
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出",null,(s,e)=>Quit());
            tray=new Forms.NotifyIcon{Text="小憩专注",Icon=System.Drawing.Icon.ExtractAssociatedIcon(
                System.Reflection.Assembly.GetExecutingAssembly().Location),ContextMenuStrip=menu,Visible=true};
            tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)ShowMain();};
            tray.BalloonTipClicked+=(s,e)=>ShowMain();
        }
        bool temporarilyHidden;
        bool DockTimer {get{return state.KeepMini && (live || (done && !state.Settled));}}
        void Minimize()
        {
            if(DockTimer)ShowMini();
            else if(!testing)full.WindowState=WindowState.Minimized;
        }
        void CloseMain()
        {
            if(DockTimer)ShowMini();else ToTray();
        }
        void HideFloating()
        {
            temporarilyHidden=true;HideToast();ToTray();
        }
        void ToTray()
        {
            StopRecording();
            if(testing)return;
            CloseCompanion();
            chip.Hide();full.Hide();
            if(!tipSent && !temporarilyHidden)
            {
                tray.ShowBalloonTip(2800,"小憩专注","小满还在托盘里。点击图标打开，右键可退出。",Forms.ToolTipIcon.Info);
                tipSent=true;
            }
        }
        void Cleanup()
        {
            if(quitting)return;
            quitting=true;
            HideMorning();HideReview();
            tones.Stop();
            CancelCapture();
            StopScene();
            StopExercise();
            if(beat!=null)beat.Stop();
            if(state.Phase==Phase.Running)state.Pause();
            SyncFocus();
            state.Save();UnbindKeys();
            if(tray!=null){tray.Visible=false;tray.Dispose();}
        }
        void Quit()
        {
            if(testing)return;
            Cleanup();Application.Current.Shutdown();
        }
        static void Drag(Window window,MouseButtonEventArgs e)
        {
            if(window!=null && e.LeftButton==MouseButtonState.Pressed)
                try{window.DragMove();}catch(InvalidOperationException){}
        }
        void ShowMain()
        {
            if(Capturing){FocusCapture();return;}
            temporarilyHidden=false;
            if(choosing!=0 || (exercise!=null && !phoneBreath)){CloseCompanion();MiniView();UpdateTimer();}
            if(testing||quitting)return;
            HideToast();
            chip.Hide(); full.WindowState=WindowState.Normal;
            full.Show();full.Activate();
        }
        void ShowMini()
        {
            if(Capturing)return;
            StopRecording();
            temporarilyHidden=false;
            if(page=="urge"||stopping)Go("home");
            if(saveStepIn>0){state.Save();saveStepIn=0;}
            if(editingReview){editingReview=false;Render();}
            else if(mode==Mode.Wait){MiniView();UpdateTimer();}
            if(testing||quitting)return;
            HideToast();
            full.Hide();PositionFloating();chip.Show();
        }
        void StartSelected()
        {
            if(!idle)return;
            string task=String.IsNullOrWhiteSpace(draft[idx])?currentIdea:draft[idx].Trim();
            state.Begin(selection,minutes[idx]*60,task);
            if(selection==Mode.Wait)ApplyWaitDraft();
            Started();
        }
        void ApplyWaitDraft()
        {
            if(!String.IsNullOrWhiteSpace(waitDraft)){
                state.SetWaitStep(waitDraft);
                state.Save();
            }
            waitDraft="";
        }
        void BeginReview()
        {
            if(state.StartReview())Started();
        }
        void DismissWait()
        {
            if(done && mode==Mode.Wait && !state.HasParent)EndRound();
        }
        void OpenStep()
        {
            Go("home");ShowMain();
            if(stepField!=null){stepField.Focus();stepField.SelectAll();}
        }
        void Started()
        {
            CloseCompanion();
            if(mode==Mode.Wait)
            {
                bool step=state.WaitStep.Length>0||state.HasParent;
                waitLine=Age>=2700&&state.WaitStep.Length!=0?"信收好了，回来就交给你。":
                    Age>=300&&step?"这页我替你看着。":null;
                if(step)KeepMoment(Age>=2700?2700:300);
            }
            if(mode==Mode.Rest)KeepMoment(720);
            guard.Reset();
            HideToast();Go("home");
            if(state.MiniOnStart)ShowMini();else ShowMain();
        }
        void QuickWait()
        {
            if((live && (mode==Mode.Wait||mode==Mode.Reply||mode==Mode.Rest)) || (state.HasParent && !(done && mode==Mode.Wait)))
            {
                Go("home");ShowMain();return;
            }
            int n=(int)Mode.Wait; string action=ideas[n][suggestion[n]];
            suggestion[n]=(suggestion[n]+1)%ideas[n].Length;
            if(done && mode==Mode.Wait) state.WaitAgain(action);
            else if(live)
            {
                if(!state.Interrupt(Mode.Wait,300,action)){Go("home");ShowMain();return;}
            }
            else {
                if(!String.IsNullOrWhiteSpace(draft[n]))action=draft[n].Trim();
                state.Begin(Mode.Wait,300,action);
                ApplyWaitDraft();
            }
            Started();
        }
        void QuickReply()
        {
            if((live&&(mode==Mode.Reply||mode==Mode.Rest))||state.HasParent){Go("home");ShowMain();return;}
            if(live)
            {
                if(!state.Interrupt(Mode.Reply,180,ideas[3][0])){Go("home");ShowMain();return;}
            }
            else state.Begin(Mode.Reply,180,ideas[3][0]);
            Started();
        }
        void PausePlay()
        {
            if(!live)return;
            CloseCompanion();
            if(state.Phase==Phase.Running)state.Pause();else state.Resume();
            guard.Reset(); HideToast();
            if(done)FinishNotice();else Render();
        }
        void RequestEnd()
        {
            CloseCompanion();
            if(state.HasParent){ReturnToWork(true);return;}
            if(mode==Mode.Wait){
                if(state.FinishWaitEarly()){
                    if(Age>=2700 && state.WaitStep.Length>0)KeepMoment(2700);
                    else KeepMoment(1260);
                    guard.Reset();HideToast();Go("home");
                }
                return;
            }
            if(mode==Mode.Reply||mode==Mode.Rest){EndRound();ShowMini();return;}
            AskFinish(false);
        }
        void EndRound()
        {
            if(state.HasParent){ReturnToWork(true);return;}
            selection=mode==Mode.Focus?Mode.Focus:Mode.Start;
            state.Reset(); guard.Reset();Go("home");
        }
        void ReturnToWork(bool resume)
        {
            bool wasWaiting=mode==Mode.Wait;
            if(!(resume?state.Return():state.ReturnPaused()))return;
            KeepMoment(wasWaiting&&Age>=1260?1260:540);
            Started();
        }
        void Next()
        {
            if(!done)return;
            if(state.HasParent){ReturnToWork(true);return;}
            if(mode==Mode.Wait){BeginReview();return;}
            if(mode==Mode.Start||mode==Mode.Focus)
            {
                int duration=mode==Mode.Start?900:state.TotalSeconds;
                var item=LinkedItem;
                state.BeginPlan(Mode.Focus,duration,FocusTitle,item!=null&&!item.Done?item.Id:"");Started();
            }
            else{EndRound();ShowMini();}
        }
        void OnTick()
        {
            ticks=(ticks+1)%100000;
            // The existing 250 ms heartbeat also runs while minimized to the tray.
            if(ticks%8==0)RetryCaptureIfMissing();
            if(saveStepIn>0 && --saveStepIn==0)state.Save();
            bool pausedBefore=state.AutoPaused;
            if(state.Tick())FinishNotice();
            else if(!pausedBefore && state.AutoPaused){guard.Reset();Render();}
            if(testing)UpdateExercise();
            if(phoneGame && practiceBoard!=null)TickPractice();
            if(page=="urge")CalmLabel();
            DateTime local=state.LocalNow;
            if(day!=local.Date)NewPlanDay(local.Date);
            if(ticks%4==0)CheckPlanReminders(local);
            if(toast!=null && DateTime.UtcNow>=toastEnd)HideToast();
            if(!Capturing && ticks%4==0 && state.Phase==Phase.Running && state.Reminders && mode!=Mode.Reply && mode!=Mode.Rest && page!="urge")
            {
                string kind=guard.Poll();
                if(kind!=null)Alert(kind);
            }
            if((pet!=null || chipPet!=null) && (testing || chip.IsVisible || full.IsVisible))
            {
                ImageSource frame=Kitty.Draw(pose,state.Equipped,style.Motion&&ticks%24==0,style.Motion?ticks:0);
                if(pet!=null)pet.Source=frame;
                if(chipPet!=null)chipPet.Source=frame;
            }
            UpdateTimer();
        }
        void FinishNotice()
        {
            CloseCompanion();
            if(page=="urge"){LeaveUrge();page="home";}
            stopping=false; guard.Reset(); HideToast();Render();
            if(Capturing){finishAfterCapture=true;return;}
            AnnounceFinish();
        }
        void AnnounceFinish()
        {
            if(temporarilyHidden || quitting)return;
            TimerSound();
            if(testing)return;
            if(!chip.IsVisible)Notice(null);
        }
        Button moreWait;
        TextBlock miniTitle;
        void MiniActions()
        {
            if(moreWait==null || miniTitle==null)return;
            bool active=mini.IsMouseOver||mini.IsKeyboardFocusWithin;
            moreWait.Opacity=active?1:0;
            moreWait.IsHitTestVisible=active;
            miniTitle.Width=active?143:214;
        }
        void MiniView()
        {
            moreWait=null;miniTitle=null;
            ClearView(mini);
            var drag=Box(mini,1,1,346,94,Clear,15);
            drag.MouseLeftButtonDown+=(s,e)=>DragFloating(e);
            bool waiting=mode==Mode.Wait&&!idle;
            bool ready=done&&waiting&&!state.HasParent;
            bool paused=state.Phase==Phase.Paused;
            string tone=paused?"#90531E":Green;
            Box(mini,10,11,68,66,paused?"#FFF1DE":done?"#FFF3D2":Mint,19).IsHitTestVisible=false;
            chipPet=Cat(mini,12,10,64,pose,state.Equipped);
            Btn(mini,9,10,70,69,new Canvas(),()=>{Go("home");ShowMain();},"打开计时器",Clear,"#2674BD94",18);
            chipTime=Text(mini,"",ready?80:87,done?15:9,ready?44:done?65:86,ready?13:done?15:23,tone,true);
            chipTime.FontFamily=idle||done?Sans:Digits;
            chipTime.IsHitTestVisible=false;
            string task=idle?(keyJ?ShortcutText(1)+"   等 AI 5 分钟":"点小猫打开计时器"):
                (waiting||done)&&state.HasParent?(paused?"已暂停  ·  ":"接着做  ")+SavedTime+"  ·  "+(FocusBehind?FocusTitle:state.ParentTask):
                ready?(state.WaitStep.Length==0?"":"先做  ·  ")+BackToTask:
                done&&FocusTimer&&!state.Settled?"做完了吗  ·  "+FocusTitle:
                done?finishLine:waiting&&state.WaitStep.Length>0?(paused?"已暂停  ·  ":"回来先做  ·  ")+state.WaitStep:
                (paused?"已暂停  ·  ":waiting?"等 AI  ·  ":"")+(FocusTimer?FocusTitle:state.Task);
            miniTitle=Text(mini,task,88,52,214,14,Ink);
            miniTitle.IsHitTestVisible=false;
            drag.ToolTip=task+"    ·    拖动可移动浮窗";
            if(live)
            {
                if(waiting || mode==Mode.Reply || mode==Mode.Rest)
                    ActionBtn(mini,161,10,66,33,waiting?"AI 好了":mode==Mode.Rest?"歇好了":"回完了",RequestEnd,null,true,13);
                else
                {
                    ActionBtn(mini,161,10,66,33,"完成",RequestEnd,"check",true,13);
                    moreWait=ActionBtn(mini,235,47,68,30,"等 AI",QuickWait,"wait",false,13,Mint,Green);
                    MiniActions();
                }
                Small(mini,230,10,"phone","想刷手机",OpenUrge,32);
                Small(mini,267,10,paused?"play":"pause",paused?"继续":"暂停",PausePlay,32);
                if(waiting&&!state.HasParent)
                    Small(mini,307,47,"edit","编辑回来第一步",OpenStep,30,Green);
            }
            else if(ready)
            {
                ActionBtn(mini,125,10,88,33,"做 2 分钟",BeginReview,null,true,13);
                ActionBtn(mini,218,10,61,33,"再等 5 分",QuickWait,null,false,12,Mint,Green);
                Small(mini,279,10,"close","结束等待",DismissWait,28);
            }
            else if(done && FocusTimer)
            {
                if(!state.Settled)
                {
                    ActionBtn(mini,150,10,75,33,"任务完成",()=>Settle(true),null,true,13);
                    ActionBtn(mini,230,10,74,33,"再来一轮",Next,null,false,13,Mint,Green);
                }
                else ActionBtn(mini,160,10,139,33,"查看本轮记录",()=>{Go("home");ShowMain();},"chart",true,13);
            }
            else if(done)
            {
                if(waiting)ActionBtn(mini,147,10,69,33,"再等 5 分",QuickWait,null,false,13,Mint,Green);
                ActionBtn(mini,waiting?221:167,10,waiting?81:133,33,state.HasParent?"返回任务":mode==Mode.Start?"再做 15 分钟":
                    mode==Mode.Focus?"再来一轮":"回到工作",Next,null,true,13);
            }
            else
            {
                ActionBtn(mini,150,10,68,33,"2 分钟",()=>{selection=Mode.Start;StartSelected();},null,true,13);
                ActionBtn(mini,223,10,49,33,"等 AI",QuickWait,null,false,13,Mint,Green);
                Small(mini,273,10,"phone","想刷手机",OpenUrge);
            }
            Small(mini,306,10,"big","打开主窗口",ShowMain);
            if(!(live&&waiting&&!state.HasParent))
                Small(mini,307,47,"list","今日计划",OpenPlan,30,Green);
            Box(mini,14,83,320,4,Soft,2);
            chipProgress=Box(mini,14,83,0,4,tone,2);
            CompanionView(waiting && live && !paused);
        }

        void HideToast()
        {
            if(toast!=null){toast.Close();toast=null;}
        }
        void Alert(string kind)
        {
            Notice(kind);
        }
        Canvas ToastView(string kind)
        {
            bool alert=kind!=null;
            var pane=Frame(354,145,"#FDFFFC",15);
            Cat(pane,10,12,56,alert?0:3,state.Equipped);
            Text(pane,alert?"还需要看"+kind+"吗？":mode==Mode.Wait?"到时间看 AI 进度了":mode==Mode.Reply?"回完消息就回来吧":mode==Mode.Rest?"五分钟到了，歇好了吗？":"这一轮完成啦",74,16,240,16,Ink,true);
            var detail=Text(pane,alert?"可以先关掉，等这一轮结束再看。":finishLine,74,48,270,13,Muted);
            detail.ToolTip=detail.Text;
            Small(pane,313,7,"close","收起提醒",HideToast);
            ActionBtn(pane,16,87,155,41,alert?"回到任务":"打开计时器",()=>{
                HideToast();Go("home");ShowMain();
            },"check",true);
            if(alert)
            {
                bool allow=!state.HasParent && mode!=Mode.Wait;
                ActionBtn(pane,182,87,156,41,allow?"只回 3 分钟":"稍后提醒",()=>{
                    HideToast(); if(allow)QuickReply();else guard.Snooze(180);
                },null,false,14);
            }
            else ActionBtn(pane,182,87,156,41,"收起",HideToast);
            return pane;
        }
        void Notice(string kind)
        {
            if(testing || temporarilyHidden || Capturing)return;
            HideToast();
            guardToast=kind!=null;
            var area=SystemParameters.WorkArea;
            toast=WindowFor(ToastView(kind),"小满提醒",true,false);
            toast.Left=area.Right-toast.Width-12;
            toast.Top=Math.Max(area.Top,Math.Min(area.Bottom-toast.Height-12,chip.IsVisible?chip.Top-toast.Height:area.Bottom));
            toastEnd=DateTime.UtcNow.AddSeconds(guardToast?16:35);
            toast.Show();
        }
        void QuickNote()
        {
            QuickNote(false);
        }
        void QuickNote(bool writing)
        {
            if(testing)return;
            if(quick!=null){quick.Activate();return;}
            var pane=Frame(410,157);
            Cat(pane,12,6,42,Age>=1620?4:0,state.Equipped);
            Text(pane,writing?"这段最想说清楚哪件事？":"记下来，等会儿再说",61,15,295,16,Ink,true);
            var field=Entry(pane,20,56,370,42,writing?"写半句也行，先放进暂存箱…":"想法、待办或要回的消息…",quickText,300);
            field.TextChanged+=(s,e)=>quickText=field.Text;
            Text(pane,"Enter 保存，Esc 收起",20,115,221,13,Muted);
            Action save=()=>{
                if(String.IsNullOrWhiteSpace(quickText))return;
                state.AddNote(quickText);
                KeepMoment(1620);
                quickText="";quick.Close();Render();
            };
            ActionBtn(pane,275,107,115,37,"暂存",save,"check",true);
            Small(pane,362,9,"close","暂时收起",()=>quick.Close());
            quick=WindowFor(pane,"速记想法",true,false);
            quick.ShowActivated=true;
            quick.Closed+=(s,e)=>quick=null;
            quick.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)quick.Close();else if(e.Key==Key.Return){e.Handled=true;save();}};
            quick.Show();quick.Activate();field.Focus();
        }
    }
}
