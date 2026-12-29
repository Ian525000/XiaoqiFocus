using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Xiaoqi
{
    public partial class Desk
    {
        string newNote="";
        bool confirmGuard;
        void Notes()
        {
            Text(main,"先存下来，等这一轮结束再处理。",25,73,490,15,Muted);
            var note=Entry(main,24,112,396,45,"想到什么就记一句…",newNote,300);
            note.TextChanged+=(s,e)=>newNote=note.Text;
            Action save=()=>{if(String.IsNullOrWhiteSpace(newNote))return;state.AddNote(newNote);KeepMoment(1620);newNote="";Render();};
            note.KeyDown+=(s,e)=>{if(e.Key==Key.Return){e.Handled=true;save();}};
            ActionBtn(main,430,112,94,45,"暂存",save,"add",true);
            Text(main,"稍后处理  "+state.Notes.Count,25,187,180,16,Ink,true);
            Text(main,keyK?"随时按 "+ShortcutText(2)+" 速记":"快捷键可在设置中查看",215,190,308,13,Muted).TextAlignment=TextAlignment.Right;
            if(state.Notes.Count==0)
            {
                Cat(main,228,287,92,2,state.Equipped);
                Text(main,"暂存箱是空的",24,395,500,17,Ink,true,true);
                Text(main,"想查的资料、要回的消息，都可以先放这里。",24,431,500,14,Muted,false,true);
                return;
            }
            var stack=new StackPanel();
            var scroll=Put(main,new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},24,221,500,375);
            for(int i=0;i<state.Notes.Count;i++)
            {
                int index=i; string text=state.Notes[i];
                var row=new DockPanel{Margin=new Thickness(0,6,6,6)};
                var remove=Btn(null,0,0,0,0,Icon("check",16,Green),()=>{
                    state.Notes.RemoveAt(index);state.Save(); removedText=text;removedIndex=index;Render();
                },"标记已处理",Mint,"#CCE8D7",15);
                remove.Width=30;remove.Height=30;remove.HorizontalAlignment=HorizontalAlignment.Left;
                DockPanel.SetDock(remove,Dock.Left); row.Children.Add(remove);
                var body=new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalContentAlignment=VerticalAlignment.Center,
                    Foreground=B(Ink),Background=Brushes.Transparent,BorderThickness=new Thickness(0),FontFamily=Sans,
                    FontSize=15,Padding=new Thickness(8,6,4,6)};
                row.Children.Add(body);stack.Children.Add(row);
                stack.Children.Add(new Border{Height=1,Background=B(LineColor)});
            }
            if(removedText!=null)scroll.Height-=48;
        }
        string removedText;
        int removedIndex;
        void UndoBar()
        {
            if(removedText==null)return;
            Box(main,24,554,500,44,Soft,10);
            Text(main,"已处理   "+removedText,39,566,345,14,Muted);
            ActionBtn(main,415,560,97,32,"撤销",()=>{
                state.Notes.Insert(Math.Min(removedIndex,state.Notes.Count),removedText);
                removedText=null; state.Save(); Render();},"back",false,13,Mint,Green);
        }
        void Stats()
        {
            Text(main,"今天",25,74,200,18,Ink,true);
            ActionBtn(main,391,65,133,37,"自控记录",()=>Go("choices"),"phone",false,14,Mint,Green);
            string[] labels={"专注分钟","专注轮次","等 AI 次数","想刷手机"};
            int[] counts={state.TodayMinutes,state.TodaySessions,state.TodayWaits,state.TodayUrges};
            Box(main,24,111,500,95,Soft,13);
            for(int i=0;i<4;i++)
            {
                Text(main,counts[i].ToString(),24+125*i,121,125,26,Green,true,true).FontFamily=Digits;
                Text(main,labels[i],24+125*i,168,125,13,Muted,false,true);
            }
            Text(main,"近 7 天专注时长",25,236,265,17,Ink,true);
            int[] week=state.WeekMinutes;
            Text(main,"共 "+week.Sum()+" 分钟",293,238,230,14,Green,true).TextAlignment=TextAlignment.Right;
            int max=Math.Max(25,week.Max());
            double unit=139.0/max;
            for(int i=0;i<7;i++)
            {
                var d=state.LocalNow.Date.AddDays(i-6);
                double x=29+i*70,h=unit*week[i];
                Box(main,x+14,449-Math.Max(3,h),42,Math.Max(3,h),week[i]==0?LineColor:i==6?Green:"#88C6A7",5);
                Text(main,week[i].ToString(),x,418-h,70,14,i==6?Green:Muted,true,true);
                Text(main,i==6?"今天":d.ToString("M/d"),x,461,70,13,Muted,i==6,true);
            }
            Box(main,24,505,500,1,LineColor);
            Text(main,state.TodayMinutes>=25?"今天已达到 25 分钟，额外奖励已结算":"今天再专注 "+(25-state.TodayMinutes)+" 分钟，可多得 2 金币",25,525,500,15,Green,true);
            Text(main,"今天实际专注 "+TimeSpent(state.TodaySeconds)+"。暂停、等 AI、回复和休息不计入。",25,562,500,13,Muted);
        }
        void Setting(double y,string title,string info,bool on,Action<bool> set)
        {
            Text(main,title,25,y,426,15,Ink,true);
            Text(main,info,25,y+30,458,13,Muted);
            Toggle(main,481,y+4,on,title,set);
        }
        void Preference(Action change)
        {
            change();state.Save();Render();
        }
        void ToggleReminders(bool enabled)
        {
            if(enabled && page!="settings"){confirmGuard=true;Go("settings");return;}
            confirmGuard=false;
            Preference(()=>{state.Reminders=enabled;guard.Reset();});
            if(enabled)Go("home");
        }
        void Settings()
        {
            Box(main,17,64,514,136,confirmGuard&&!state.Reminders?"#FFF6E3":Soft,12);
            Setting(79,"电脑走神提醒","在微信、视频号或小红书停留约 12 秒时，小满会提醒你。",state.Reminders,ToggleReminders);
            Text(main,"仅在起步、等 AI 和专注计时中匹配前台应用名及常见浏览器标题。",25,138,496,13,Muted);
            Text(main,"不保存窗口信息，不读取聊天内容，也看不到手机上的操作。",25,164,494,13,Muted);
            Setting(211,"计时期间始终显示悬浮窗","最小化或关闭主窗口时保留小窗。右键可暂时隐藏。",state.KeepMini,v=>Preference(()=>state.KeepMini=v));
            Setting(274,"自动缩成悬浮窗","开始计时后自动显示小窗，拖动时间可以移动。",state.MiniOnStart,v=>Preference(()=>state.MiniOnStart=v));
            Text(main,"完成与到点提示音",25,337,310,15,Ink,true);
            Text(main,SoundSummary,25,367,323,13,Muted);
            ActionBtn(main,342,340,120,39,"声音与试听",()=>Go("sounds"),"bell",false,14,Mint,Green);
            Toggle(main,481,341,state.Sound,"到点提示音",v=>SetAudioPreference(()=>state.Sound=v));
            string shot=!state.Hotkeys?"全局快捷键已关闭，仍可从托盘截图。":!CaptureKeyEnabled?"等 AI、速记和手机提醒已开启，截图按键单独关闭。":
                ShortcutText(4)+(CaptureKeyActive?"    快速截图":"    截图键暂不可用，正在自动重试");
            Setting(400,"全局快捷键",shot,state.Hotkeys,ToggleAllKeys);
            ActionBtn(main,24,458,244,40,"快捷键与截图",()=>Go("hotkeys"),"keys",false,14,Mint,Green);
            ActionBtn(main,280,458,244,40,"早晚提醒",OpenSchedule,"bell",false,14,Mint,Green);
            Box(main,24,510,500,1,LineColor);
            Text(main,"右键托盘小猫可以退出。退出时保留进度并暂停。",25,522,499,13,Muted);
            ActionBtn(main,24,556,181,43,"退出小憩专注",Quit,"exit");
            ActionBtn(main,216,556,126,43,"新手指引",()=>Go("guide"),"start",false,14,Mint,Green);
            ActionBtn(main,353,556,171,43,"返回计时器",()=>{confirmGuard=false;Go("home");},"back",true);
        }
    }
}
