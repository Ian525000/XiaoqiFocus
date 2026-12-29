using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Xiaoqi
{
    public partial class Desk
    {
        Window reviewPrompt;
        DateTime reviewDate;
        bool firstSchedule,planOn,allDays;
        int reviewChoice;
        string scheduleBack="plan",planClock,reviewClock,scheduleProblem="";
        TextBox planField,reviewField;
        string ReviewTitle {get{return reviewDate==day?"今日复盘":reviewDate.ToString("M月d日")+"复盘";}}
        bool ReviewOn {get{return reviewChoice==0?planOn:reviewChoice==1;}}
        string ScheduleBackLabel {get{return scheduleBack=="guide"?"返回新手指引":scheduleBack=="plan"?"返回计划清单":scheduleBack=="settings"?"返回偏好设置":"返回计时器";}}

        static string AtTime(int minute)
        {
            return (minute/60).ToString("00",CultureInfo.InvariantCulture)+":"+(minute%60).ToString("00",CultureInfo.InvariantCulture);
        }
        static bool ReadTime(string text,out int minute)
        {
            minute=0;
            string s=text.Trim().Replace('：',':');
            for(int k=0;k<=9;k++)s=s.Replace((char)('０'+k),(char)('0'+k));
            if(!s.Contains(":") && (s.Length==3||s.Length==4))s=s.Insert(s.Length-2,":");
            string[] fields=s.Split(':');
            int hour,mins;
            if(fields.Length!=2 || fields[0].Length>2 || fields[1].Length!=2 ||
                !Int32.TryParse(fields[0],NumberStyles.None,CultureInfo.InvariantCulture,out hour) ||
                !Int32.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out mins) ||
                hour>23 || mins>59)return false;
            minute=hour*60+mins;return true;
        }
        void PrepareSchedule(bool first)
        {
            firstSchedule=first;
            scheduleBack=page=="plan" || page=="settings" || page=="guide"?page:"home";
            planOn=plans.Enabled;allDays=plans.AllWeek;reviewChoice=plans.ReviewMode;
            planClock=AtTime(plans.PlanMinute);reviewClock=AtTime(plans.ReviewMinute);
            scheduleProblem="";
        }
        void OpenSchedule()
        {
            if(page!="schedule")
            {
                HideMorning();HideReview();
                if(page=="plan" && planList!=null)listOffset=planList.VerticalOffset;
                PrepareSchedule(page=="guide" && !plans.Configured);Go("schedule");
            }
            ShowMain();
        }
        void ScheduleShortcut()
        {
            string summary=plans.AllWeek?"全周":"工作日";
            if(plans.Enabled)summary+="  "+AtTime(plans.PlanMinute);
            if(plans.ReviewEnabled)summary+=(plans.Enabled?" / ":"  仅复盘 ")+AtTime(plans.ReviewMinute);
            else summary=plans.Enabled?summary+"  仅计划":"均已关闭";
            if(!plans.Configured)summary="待设置";
            var entry=Row(Icon("bell",17,Green),Label("早晚提醒",14,Green,true),Label(summary,13,Muted),Icon("arrow",15,Muted));
            var settings=Btn(main,24,535,334,36,entry,OpenSchedule,"早晚提醒",Soft,Mint,10);
            settings.ToolTip="设置计划和复盘的日期与时间";
            string label=planDate==day?"今日复盘":"当天复盘";
            if(plans.Reviewed(planDate))label="查看复盘";
            ActionBtn(main,368,535,156,36,label,()=>OpenReview(planDate),"notes",false,14,Mint,Green);
        }
        void SaveSchedule(bool skip)
        {
            int start=plans.PlanMinute,end=plans.ReviewMinute;
            if(skip)
            {
                planOn=false;reviewChoice=0;
            }
            if(!ReadTime(planClock,out start))
            {
                if(planOn){InvalidTime("计划时间请用 24 小时制，例如 09:30。",planField);return;}
                start=plans.PlanMinute;
            }
            if(!ReadTime(reviewClock,out end))
            {
                if(ReviewOn){InvalidTime("复盘时间请用 24 小时制，例如 21:00。",reviewField);return;}
                end=plans.ReviewMinute;
            }
            if(planOn && ReviewOn && end<=start)
            {
                InvalidTime("复盘时间需要晚于当天的计划时间。",reviewField);return;
            }
            if(!plans.Configure(planOn,allDays,start,reviewChoice,end))
            {
                scheduleProblem="设置未保存，请检查存储空间和文件夹权限后重试。";
                Render();return;
            }
            bool welcome=firstSchedule;
            firstSchedule=false;HideMorning();HideReview();
            var now=state.LocalNow;
            if(welcome && plans.ShouldAsk(now))
            {
                OpenPlan();plans.MarkAsked(now);return;
            }
            if(welcome && plans.ShouldReview(now))
            {
                OpenReview(now.Date);return;
            }
            Go(welcome?"home":scheduleBack);
            CheckPlanReminders(now);
        }
        void InvalidTime(string problem,TextBox field)
        {
            bool plan=field==planField;
            scheduleProblem=problem;Render();
            var target=plan?planField:reviewField;
            target.Focus();target.SelectAll();
        }
        void ChangedSchedule()
        {
            scheduleProblem="";Render();
        }
        TextBox TimeEntry(double y,bool plan)
        {
            bool active=plan?planOn:ReviewOn;
            var field=Entry(main,42,y,123,42,"HH:mm",plan?planClock:reviewClock,8);
            field.IsEnabled=active;
            field.FontFamily=Digits;field.FontSize=21;field.FontWeight=FontWeights.SemiBold;
            field.HorizontalContentAlignment=HorizontalAlignment.Center;
            field.Foreground=B(active?Ink:Muted);
            field.ToolTip="输入 24 小时时间，如 09:30 或 0930";
            AutomationProperties.SetName(field,plan?"计划时间":"复盘时间");
            field.TextChanged+=(s,e)=>{if(plan)planClock=field.Text;else reviewClock=field.Text;};
            field.GotKeyboardFocus+=(s,e)=>field.SelectAll();
            field.PreviewMouseLeftButtonDown+=(s,e)=>{
                if(!field.IsKeyboardFocusWithin){field.Focus();field.SelectAll();e.Handled=true;}
            };
            field.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Return){e.Handled=true;SaveSchedule(false);}};
            int[] presets=plan?new[]{510,570,600}:new[]{1080,1260,1320};
            for(int i=0;i<presets.Length;i++)
            {
                string value=AtTime(presets[i]);
                var b=ActionBtn(main,180+i*111,y,102,42,value,()=>{
                    if(plan)planClock=value;else reviewClock=value;
                    ChangedSchedule();
                },null,false,15,Paper,Green);
                b.IsEnabled=active;
                AutomationProperties.SetName(b,(plan?"计划 ":"复盘 ")+value);
            }
            return field;
        }
        void SchedulePage()
        {
            Box(main,24,57,500,84,Mint,15);
            Cat(main,35,63,69,0,state.Equipped);
            Text(main,firstSchedule?"我是小满，几点来找你？":"我们几点聊聊今天的事？",112,71,397,18,Ink,true);
            Text(main,"直接输入时间，或选右边的常用时间。",112,105,399,14,Muted);
            Text(main,"提醒日期",25,164,106,16,Ink,true);
            ActionBtn(main,146,153,203,44,"工作日 · 周一至周五",()=>{allDays=false;ChangedSchedule();},null,!allDays,14);
            ActionBtn(main,359,153,165,44,"全周 · 每天",()=>{allDays=true;ChangedSchedule();},null,allDays,14);
            Box(main,24,211,500,122,Soft,14);
            Put(main,Icon("list",20,Green),41,230);
            Text(main,"今日计划",69,228,100,16,Ink,true);
            Text(main,planOn?"已填好清单就不再问":"不主动询问，随时可以手动列计划",171,231,284,13,Muted);
            Toggle(main,465,223,planOn,"计划提醒",v=>{planOn=v;ChangedSchedule();});
            planField=TimeEntry(269,true);
            Box(main,24,346,500,148,"#F1F4FA",14);
            Put(main,Icon("notes",20,"#405D83"),41,365);
            Text(main,"晚间复盘",69,363,91,16,Ink,true);
            string[] choices={"跟随计划","单独开启","关闭"};
            for(int i=0;i<choices.Length;i++)
            {
                int n=i;
                ActionBtn(main,180+i*111,356,102,37,choices[i],()=>{reviewChoice=n;ChangedSchedule();},
                    null,reviewChoice==n,14,Paper,"#355072");
            }
            Text(main,reviewChoice==0?(planOn?"跟随计划一起开启，晚上回顾完成情况和专注时间。":"计划提醒已关闭，晚间复盘也会关闭。"):
                reviewChoice==1?"按上方日期提醒，即使早上不列计划也能复盘。":"关闭复盘提醒后，仍可在「今日计划」里手动复盘。",42,400,462,13,Muted);
            reviewField=TimeEntry(433,false);
            bool issue=scheduleProblem.Length>0;
            Text(main,issue?scheduleProblem:"按本机时间提醒。收进托盘也有效，退出软件后暂停提醒。",24,509,500,13,issue?"#A44422":Muted,issue,true);
            ActionBtn(main,24,550,169,47,firstSchedule?"暂不开启":"取消",()=>{
                if(firstSchedule)SaveSchedule(true);else BackPage();
            },null,false,15);
            ActionBtn(main,207,550,317,47,firstSchedule?"保存提醒":"保存设置",()=>SaveSchedule(false),"check",true,16);
        }

        void ShowReviewPrompt()
        {
            var area=SystemParameters.WorkArea;
            var prompt=WindowFor(ReviewPrompt(),"小满 · 今日复盘",true,false);
            prompt.Left=area.Right-prompt.Width-12;prompt.Top=area.Top+14;
            reviewPrompt=prompt;
            prompt.Closed+=(s,e)=>{
                if(reviewPrompt==prompt){reviewPrompt=null;promptLine=promptCount=promptTime=null;}
            };
            prompt.Show();
        }
        void HideReview(){if(reviewPrompt!=null)reviewPrompt.Close();}
        void OpenReview(DateTime date)
        {
            DateTime local=state.LocalNow;
            if(day!=local.Date)NewPlanDay(local.Date);
            if(page=="plan" && planList!=null)listOffset=planList.VerticalOffset;
            HideReview();HideMorning();
            reviewDate=date.Date;
            if(reviewDate==day && plans.ShouldReview(local))plans.MarkReviewAsked(local);
            Go("review");ShowMain();
        }
        void ReturnFromReview()
        {
            if(day!=state.LocalNow.Date)NewPlanDay(state.LocalNow.Date);
            DateTime target=reviewDate>=day.AddDays(-6) && reviewDate<=day?reviewDate:day;
            if(target!=planDate){listOffset=0;ResetEditor();planDate=target;}
            Go("plan");
        }
    }
}
