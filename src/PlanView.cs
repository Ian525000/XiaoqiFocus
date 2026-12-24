using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Xiaoqi
{
    public partial class Desk
    {
        readonly Planner plans;
        LoginStartup loginStartup;
        string loginNotice="";
        DateTime planDate;
        Window morning;
        TextBox planInput;
        ScrollViewer planList;
        double listOffset;
        string planDraft="", editId, editDraft, planFeedback="";
        bool deleting;
        bool CanStartPlan { get { return idle || (done && !state.HasParent && state.Mode!=Mode.Wait); } }

        void PlanShortcut()
        {
            var items=plans.Items(day);
            string count=items.Count==0?"":" "+items.Count(x=>x.Done)+"/"+items.Count;
            var b=ActionBtn(main,210,565,143,37,"今日计划"+count,OpenPlan,"list",false,14,Mint,Green);
            AutomationProperties.SetName(b,"今日计划");
        }
        void ResetEditor()
        {
            durationId=null;
            editId=null; editDraft=null; deleting=false; planFeedback="";
        }
        void NewPlanDay(DateTime today)
        {
            HideMorning();HideReview();
            day=planDate=today; listOffset=0;
            planDraft=""; ResetEditor(); Render();
        }
        void OpenPlan()
        {
            if(day!=state.LocalNow.Date)NewPlanDay(state.LocalNow.Date);
            HideMorning();
            if(page!="plan" || planDate!=day)
            {
                ResetEditor(); planDate=day; listOffset=0;
            }
            Go("plan");ShowMain();FocusPlan();
        }
        void FocusPlan()
        {
            if(testing||planInput==null)return;
            var field=planInput;
            field.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
                if(field==planInput && field.IsVisible)
                {
                    field.Focus();field.CaretIndex=field.Text.Length;
                }
            }));
        }

        // Both prompts share the tray, wake and capture gates, but their daily markers are independent.
        void CheckPlanReminders(DateTime local)
        {
            if(testing || quitting || Capturing || !plans.Configured)return;
            if(morning!=null && (!plans.InPlanWindow(local) || local.Date!=day))HideMorning();
            if(reviewPrompt!=null && (!plans.InReviewWindow(local) || local.Date!=day))HideReview();
            if(local.Date!=day || morning!=null || reviewPrompt!=null)return;
            bool visible=full.IsVisible && full.WindowState!=WindowState.Minimized;
            if(page=="schedule" && visible)return;
            if(plans.ShouldReview(local))
            {
                if(!(page=="review" && reviewDate==day && visible))ShowReviewPrompt();
                plans.MarkReviewAsked(local);return;
            }
            if(!plans.ShouldAsk(local))return;
            if(page=="plan" && planDate==day && visible)
            {
                plans.MarkAsked(local);return;
            }
            var area=SystemParameters.WorkArea;
            var prompt=WindowFor(MorningPanel(),"小满 · 今日计划",true,false);
            prompt.Left=area.Right-prompt.Width-12;prompt.Top=area.Top+14;
            morning=prompt;
            prompt.Closed+=(s,e)=>{if(morning==prompt)morning=null;};
            prompt.Show();
            plans.MarkAsked(local);
        }
        void HideMorning(){ if(morning!=null)morning.Close(); }
        Canvas MorningPanel()
        {
            var pane=Frame(415,222,"#FCFFFD",17);
            Cat(pane,14,10,62,0,state.Equipped);
            Text(pane,state.LocalNow.Hour<12?"早呀，今天想完成哪几件事？":"今天想完成哪几件事？",86,17,285,17,Ink,true);
            Text(pane,"先写一件也行，多件用顿号隔开。",86,48,310,13,Muted);
            Small(pane,372,10,"close","今天不再提醒",HideMorning);
            var field=PlanEntry(pane,18,84,379,60,"比如，核对图表、改摘要、准备组会",planDraft);
            field.TextChanged+=(s,e)=>planDraft=field.Text;
            Action accept=()=>{
                if(String.IsNullOrWhiteSpace(field.Text)){OpenPlan();return;}
                if(!StillToday())return;
                ResetEditor();
                int count=plans.Add(day,field.Text);
                if(count>0)planDraft="";
                HideMorning();
                planDate=day;
                listOffset=0;
                planFeedback=count>0?"记下了 "+count+" 件事，想先做哪一件？":"这几件事已经记下了。";
                Go("plan");ShowMain();
            };
            HookEnter(field,accept);
            ActionBtn(pane,18,160,155,43,"今天先不排",HideMorning,null,false,14,Clear,Muted);
            ActionBtn(pane,183,160,214,43,"记到今日计划",accept,"list",true,15);
            pane.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;HideMorning();}};
            return pane;
        }

        static TextBox PlanEntry(Panel p,double x,double y,double w,double h,string placeholder,string text)
        {
            var field=Entry(p,x,y,w,h,placeholder,text,0);
            field.AcceptsReturn=true;field.TextWrapping=TextWrapping.Wrap;
            field.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            field.IsUndoEnabled=true;
            return field;
        }
        static void HookEnter(TextBox field, Action submit)
        {
            field.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Return && Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;submit();}
            };
        }
        bool StillToday()
        {
            DateTime today=state.LocalNow.Date;
            if(day==today)return true;
            NewPlanDay(today);return false;
        }
        void SelectPlanDay(DateTime date)
        {
            planDate=date;listOffset=0;ResetEditor();Render();
        }
        void RefreshList(string message)
        {
            listOffset=planList==null?0:planList.VerticalOffset;
            ResetEditor();planFeedback=message;
            Render();
        }
        void SubmitPlan()
        {
            if(!StillToday()||planDate!=day)return;
            if(editId!=null)
            {
                if(!plans.Edit(day,editId,editDraft))
                {
                    planFeedback="内容为空或和现有任务重复了。";Render();FocusPlan();return;
                }
                RefreshList("改好了，继续按你的节奏来。");
                return;
            }
            if(String.IsNullOrWhiteSpace(planDraft)){FocusPlan();return;}
            int n=plans.Add(day,planDraft);
            if(n>0)planDraft="";
            RefreshList(n==0?"没加新任务，检查一下是否重复。":"记下了 "+n+" 件事，想先做哪一件？");
            if(n>0)planList.ScrollToEnd();
            FocusPlan();
        }
        void StartItem(PlanItem item)
        {
            if(!StillToday() || !CanStartPlan || item.Done || !plans.Items(day).Contains(item))return;
            state.BeginPlan(item.Minutes==2?Mode.Start:Mode.Focus,item.Minutes*60,item.Text,item.Id);Started();
        }
        void PlanCalendar()
        {
            for(int i=0;i<7;i++)
            {
                var date=day.AddDays(i-6);
                var tasks=plans.Items(date);
                bool picked=date==planDate;
                var entry=new Canvas{Width=64,Height=61};
                string tone=picked?Paper:Ink;
                Text(entry,i==6?"今天":"周"+"日一二三四五六"[(int)date.DayOfWeek],0,5,64,12,picked?Paper:Muted,false,true);
                Text(entry,date.ToString("MM/dd",System.Globalization.CultureInfo.InvariantCulture),0,24,64,14,tone,true,true);
                if(tasks.Count>0)
                {
                    Box(entry,19,49,26,4,picked?"#70A68E":"#D6E8E0",2);
                    Box(entry,19,49,26.0*tasks.Count(x=>x.Done)/tasks.Count,4,picked?"#FCDF87":Green,2);
                }
                Btn(main,24+i*72,60,68,61,entry,()=>SelectPlanDay(date),
                    date.ToString("M月d日")+"，完成 "+tasks.Count(x=>x.Done)+" / "+tasks.Count,
                    picked?Green:Soft,picked?Green:Mint,11);
            }
        }
        void PlanView()
        {
            PlanCalendar();planInput=null;
            var entries=plans.Items(planDate);
            int count=entries.Count,completed=entries.Count(x=>x.Done);
            bool today=planDate==day;
            bool all=completed>0 && completed==count;
            bool weekend=day.DayOfWeek==DayOfWeek.Saturday||day.DayOfWeek==DayOfWeek.Sunday;
            bool editing=editId!=null;
            var hello=weekend?"周末好":state.LocalNow.Hour<12?"早呀":state.LocalNow.Hour<18?"下午好":"晚上好";
            string question=!today?"这一天，完成了 "+completed+" 件事。":
                deleting?"要删掉这件事吗？":editing?"这件事想怎么改？":
                planFeedback.Length>0?planFeedback:all?"今天的计划都完成啦，歇一会儿吧。":
                count>0?"今天还剩 "+(count-completed)+" 件事。要再补一件吗？":hello+"，今天想完成哪几件事？";
            pet=Cat(main,24,134,63,all?3:0,state.Equipped);
            Box(main,98,134,426,65,Mint,15);
            Text(main,question,112,142,404,16,Ink,true);
            string hint=!today?"想接着做的事，可以手动加到今天。":
                editing?"只修改这一条，其他任务不变。":
                count==0?"先说一件就好。也可以分行写，或用顿号隔开。":
                all?"打错勾可以再点一次。":
                CanStartPlan?"点分钟数设置时长，点「开始」计时。":"勾选计时中的任务可以提前完成，时长按实际记录。";
            Text(main,hint,112,171,404,13,Muted);
            if(today)
            {
                var input=PlanEntry(main,24,213,editing?306:385,59,
                    count==0?"比如，改摘要、核对图表、准备组会":"继续补充，Shift + Enter 换行",editing?editDraft:planDraft);
                planInput=input;
                input.TextChanged+=(s,e)=>{if(editing)editDraft=input.Text;else planDraft=input.Text;};
                if(editing)
                {
                    input.IsReadOnly=deleting;
                    if(!deleting)HookEnter(input,SubmitPlan);
                    ActionBtn(main,337,213,75,59,deleting?"确认删除":"保存",()=>{
                        if(!StillToday())return;
                        if(!deleting){SubmitPlan();return;}
                        plans.Remove(day,editId);RefreshList("已移除这件事。");
                    },null,!deleting,14,deleting?"#FFEEE7":Green,"#A6361B");
                    Small(main,422,226,"trash","删除这件事",()=>{deleting=true;Render();},34,"#A44A2F");
                    ActionBtn(main,462,213,62,59,"取消",()=>RefreshList(""));
                }
                else
                {
                    HookEnter(input,SubmitPlan);
                    ActionBtn(main,419,213,105,59,"记下来",SubmitPlan,"add",true,15);
                }
            }
            int start=today?292:226;
            Text(main,today?"今天的清单":planDate.ToString("M月d日")+"的清单",24,start,231,16,Ink,true);
            Text(main,"完成 "+completed+" / "+count,338,start+1,186,14,Green,true).TextAlignment=TextAlignment.Right;
            Box(main,24,start+34,500,5,Soft,3);
            if(count>0)Box(main,24,start+34,500.0*completed/count,5,Green,3);
            var list=new StackPanel();
            planList=Put(main,new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false},24,start+47,500,478-start);
            if(count==0)
            {
                Put(main,Icon("list",32,"#70A18B"),258,392);
                Text(main,today?"写下第一件事，小满帮你记着。":"这天没有安排。",24,441,500,15,Muted,false,true);
            }
            foreach(var item in entries)PlanRow(list,item,today);
            if(listOffset>0)planList.ScrollToVerticalOffset(listOffset);
            PlanPreferences();
            if(durationId!=null)
            {
                var target=entries.FirstOrDefault(x=>x.Id==durationId);
                if(today && target!=null && !target.Done)DurationPanel(target);
                else durationId=null;
            }
        }
        void PlanPreferences()
        {
            Box(main,24,529,500,1,LineColor);
            ScheduleShortcut();

            string current=null;
            var status=loginStartup==null?LoginState.Off:loginStartup.Inspect(out current);
            bool moved=status==LoginState.Moved;
            bool active=moved||status==LoginState.On;
            bool conflict=status==LoginState.Conflict||status==LoginState.Unavailable;
            bool alert=conflict||moved||loginNotice.Length>0;
            bool offerUpdate=moved && loginNotice.Length==0;
            string hint=loginNotice.Length>0?loginNotice:
                status==LoginState.Unavailable?"无法读取启动项，请检查权限":
                status==LoginState.Conflict?"同名启动项已被占用，未更改":
                moved?"启动路径已变化":active?"已设置，登录后静默进入托盘":"开启后静默进入托盘";
            loginNotice="";
            Put(main,Icon("mini",17,Muted),24,585);
            Text(main,"登录 Windows 时启动",49,582,165,14,Ink,true);
            Text(main,hint,216,583,offerUpdate?138:258,13,alert?"#975523":Muted).ToolTip=hint;
            Action<bool> set=value=>{
                if(loginStartup==null)return;
                listOffset=planList.VerticalOffset;
                loginNotice=loginStartup.Set(current,value);
                Render();
            };
            if(offerUpdate)
            {
                var update=ActionBtn(main,365,576,106,32,"更新路径",()=>set(true),"rotate",false,13,Mint,Green);
                update.ToolTip="登录时改为启动当前版本。原启动命令为\n"+current;
            }
            var toggle=Toggle(main,484,576,active,"登录后自动启动",set);
            toggle.IsEnabled=!conflict;
            toggle.ToolTip="只影响当前用户。开启后在托盘运行，登录时不弹出主窗口。\n若登录时未运行，请检查 Windows 的「启动应用」设置。";
        }
        void PlanRow(StackPanel list,PlanItem item,bool today)
        {
            var row=new DockPanel{Margin=new Thickness(0,7,3,7),MinHeight=46};
            var box=new Canvas{Width=24,Height=24};
            Box(box,1,1,22,22,item.Done?Green:Paper,7,item.Done?Green:"#8CAEA0");
            if(item.Done)Put(box,Icon("check",17,Paper),3.5,3.5);
            var check=Btn(null,0,0,0,0,box,()=>{
                if(!StillToday()||!today)return;
                if(!item.Done && item.Id==state.PlanId && !state.Settled && (FocusTimer||FocusBehind))
                {
                    AskFinish(true);return;
                }
                if(!plans.Toggle(day,item.Id))return;
                var tasks=plans.Items(day);
                bool last=tasks.All(x=>x.Done);
                RefreshList(last?DayPraise:item.Done?"又完成了一件，做得好。":"这件事放回待办了。");
                if(item.Done)TaskSound(last);
            },(item.Done?"取消完成 ":"完成 ")+item.Text,Clear,Mint,8);
            check.Width=34;check.Height=36;check.IsEnabled=today && editId==null;
            DockPanel.SetDock(check,Dock.Left);row.Children.Add(check);
            if(today)
            {
                var edit=Small(null,0,0,"edit","修改 "+item.Text,()=>{
                    editId=item.Id;editDraft=item.Text;deleting=false;planFeedback="";
                    listOffset=planList.VerticalOffset;Render();FocusPlan();
                },33);
                edit.Width=edit.Height=33;
                edit.IsEnabled=editId==null;
                DockPanel.SetDock(edit,Dock.Right);row.Children.Add(edit);
            }
            if(!today || (CanStartPlan && !item.Done && editId==null))
            {
                bool exists=!today && plans.Items(day).Any(x=>x.Text==item.Text);
                var doIt=ActionBtn(null,0,0,0,0,today?"开始":exists?"已添加":"加到今天",()=>{
                    if(!StillToday())return;
                    if(today){StartItem(item);return;}
                    plans.CopyTo(planDate,item.Id,day);SelectPlanDay(day);
                },today?"play":null,false,13,Mint,Green);
                doIt.Width=today?68:82;doIt.Height=34;
                doIt.Margin=new Thickness(6,0,3,0);doIt.IsEnabled=!exists;
                AutomationProperties.SetName(doIt,(today?"开始 ":"加到今天 ")+item.Text);
                DockPanel.SetDock(doIt,Dock.Right);row.Children.Add(doIt);
            }
            string length=(item.Done && item.SpentSeconds>0?"计划 ":"")+item.Minutes+" 分钟";
            if(today && !item.Done && editId==null)
            {
                var duration=Btn(null,0,0,0,0,Row(Label(length,13,Green,true),Icon("down",14,Green)),
                    ()=>EditDuration(item),"设置时长 "+item.Text,Paper,Mint,9,LineColor);
                duration.Width=item.Minutes>=1000?104:94;duration.Height=34;
                duration.ToolTip="设置这件事的专注时长";
                DockPanel.SetDock(duration,Dock.Right);row.Children.Add(duration);
            }
            else
            {
                var lengthText=Label(length,13,Muted);
                lengthText.Margin=new Thickness(6,0,8,0);
                DockPanel.SetDock(lengthText,Dock.Right);row.Children.Add(lengthText);
            }
            var title=Label(item.Text,15,item.Done?Muted:Ink);
            title.TextWrapping=TextWrapping.Wrap;title.Margin=new Thickness(7,0,4,0);
            if(item.Done)title.TextDecorations=TextDecorations.Strikethrough;
            var caption=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            caption.Children.Add(title);
            if(item.SpentSeconds>0 || (!state.Settled && item.Id==state.PlanId && (live||FocusBehind)))
            {
                bool active=!state.Settled && item.Id==state.PlanId && (live||FocusBehind);
                string detail=active?(FocusBehind||state.Phase==Phase.Paused?"已暂停":"计时中"):"";
                if(item.SpentSeconds>0)
                    detail+=(active?"  ·  ":"")+"累计 "+TimeSpent(item.SpentSeconds);
                long saved=item.Minutes*60L-item.SpentSeconds;
                if(item.Done && saved>0)detail+="  ·  提前 "+TimeSpent(saved);
                var sub=Label(detail,12,Green);
                sub.ToolTip=detail;sub.TextWrapping=TextWrapping.Wrap;sub.Margin=new Thickness(7,3,4,0);
                caption.Children.Add(sub);
            }
            if(list.Children.Count>0)list.Children.Add(new Border{Height=1,Background=B(LineColor)});
            row.Children.Add(caption);list.Children.Add(row);
        }
    }
}
