using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Xiaoqi
{
    public partial class Desk
    {
        string durationId, durationDraft;
        TextBox durationField;

        void EditDuration(PlanItem item)
        {
            if(!StillToday() || planDate!=day || item.Done || editId!=null)return;
            listOffset=planList.VerticalOffset;
            durationId=item.Id;
            durationDraft=item.Minutes.ToString(CultureInfo.InvariantCulture);
            Render();
        }

        void CloseDuration()
        {
            durationId=null;
            durationField=null;
            Render();
        }

        static bool ReadMinutes(string raw,out int minutes)
        {
            minutes=0;
            if(String.IsNullOrWhiteSpace(raw))return false;
            // Chinese input methods may produce full-width digits.
            string s=raw.Trim().Normalize(NormalizationForm.FormKC);
            return Int32.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out minutes)
                && minutes>=Planner.MinMinutes && minutes<=Planner.MaxMinutes;
        }

        void SaveDuration(bool start)
        {
            int value;
            if(!StillToday() || planDate!=day || !ReadMinutes(durationDraft,out value) || (start && !CanStartPlan))return;
            var task=plans.Items(day).FirstOrDefault(p=>p.Id==durationId);
            if(task==null || task.Done){CloseDuration();return;}
            if(!plans.SetMinutes(day,task.Id,value))return;
            if(plans.SaveFailed){Render();return;}
            durationField=null;durationId=null;
            planFeedback="这件事已设为 "+HumanDuration(value)+"。";
            if(start)StartItem(task);else Render();
        }

        static string HumanDuration(int minutes)
        {
            if(minutes<60)return minutes+" 分钟";
            int rest=minutes%60;
            return (minutes/60)+" 小时"+(rest==0?"":" "+rest+" 分钟");
        }

        void DurationPanel(PlanItem task)
        {
            var scrim=Box(main,1,1,W-2,H-2,"#66152F29",17);
            scrim.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;CloseDuration();};
            var panel=Put(main,Frame(438,342,Paper,18),55,141);
            KeyboardNavigation.SetTabNavigation(panel,KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetControlTabNavigation(panel,KeyboardNavigationMode.Cycle);
            Put(panel,Icon("clock",22,Green),24,23);
            Text(panel,"设置专注时长",54,20,320,18,Ink,true);
            Small(panel,386,16,"close","取消设置",CloseDuration);
            Text(panel,task.Text,24,59,390,15,Muted).ToolTip=task.Text;
            int[] presets={10,30,60};
            var field=Entry(panel,122,169,112,45,"分钟数",durationDraft,0);
            field.TextAlignment=TextAlignment.Center;
            field.FontSize=18;field.FontWeight=FontWeights.Bold;
            durationField=field;
            Text(panel,"自定义",24,181,95,15,Ink,true);
            Text(panel,"分钟",246,182,46,14,Muted);
            var preview=Text(panel,"",284,181,130,14,Green,true);
            preview.TextAlignment=TextAlignment.Right;
            var hint=Text(panel,"",24,228,390,13,Muted);
            var save=ActionBtn(panel,24,276,CanStartPlan?154:390,44,"保存时长",()=>SaveDuration(false),null,!CanStartPlan,15,Soft,Green);
            var play=CanStartPlan?ActionBtn(panel,188,276,226,44,"保存并开始",()=>SaveDuration(true),"play",true,15):null;
            for(int i=0;i<presets.Length;i++)
            {
                int value=presets[i];
                var caption=Label(value+" 分钟",15,Ink,true);
                var button=Btn(panel,24+i*134,98,122,46,caption,
                    ()=>{
                        field.Text=value.ToString(CultureInfo.InvariantCulture);
                        if(!testing){field.Focus();field.SelectAll();}
                    },null,Soft,Mint,10,LineColor);
                System.Windows.Automation.AutomationProperties.SetName(button,"选择 "+value+" 分钟");
                Action paint=()=>{
                    int parsed;
                    bool picked=ReadMinutes(field.Text,out parsed) && parsed==value;
                    button.Background=B(picked?Green:button.IsMouseOver?Mint:Soft);
                    button.BorderBrush=B(picked?Green:button.IsKeyboardFocused?"#30A18C":LineColor);
                    caption.Foreground=B(picked?Paper:Ink);
                };
                button.MouseLeave+=(s,e)=>paint();
                button.MouseEnter+=(s,e)=>paint();
                button.IsKeyboardFocusedChanged+=(s,e)=>paint();
                field.TextChanged+=(s,e)=>paint();
                paint();
            }
            Action validate=()=>{
                durationDraft=field.Text;
                int value;
                bool valid=ReadMinutes(durationDraft,out value);
                save.IsEnabled=valid;
                if(play!=null)play.IsEnabled=valid;
                preview.Text=valid && value>=60?HumanDuration(value):"";
                hint.Foreground=B(valid?Muted:"#A53B1B");
                hint.Text=!valid?"请输入 1 到 1440 之间的整数分钟数。":!CanStartPlan?
                    "当前计时保持不变。新时长将在下次开始时生效。":"可设 1–1440 分钟，只对这件事生效。";
            };
            field.TextChanged+=(s,e)=>validate();
            validate();
            HookEnter(field,()=>SaveDuration(false));
            if(!testing)field.Loaded+=(s,e)=>{if(durationField==field){field.Focus();field.SelectAll();}};
        }
    }
}
