using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Xiaoqi
{
    public partial class Desk
    {
        string waitDraft="";
        bool editingReview;
        TextBox stepField;
        int saveStepIn;
        const string ExampleStep="选填，例如核对第二张图的单位";
        string BackToTask
        {
            get
            {
                if(state.HasParent)return state.ParentTask;
                return state.WaitStep.Length>0?state.WaitStep:"先检查 AI 回答的第一点";
            }
        }
        string SavedTime
        {
            get
            {
                return Countdown(state.ParentRemaining);
            }
        }
        void StepInput(bool beforeStart)
        {
            Text(main,"回来先做",24,391,68,14,Green,true);
            var field=Entry(main,94,380,430,42,ExampleStep,beforeStart?waitDraft:state.WaitStep,120);
            stepField=field;
            field.TextChanged+=(s,e)=>{
                if(beforeStart)waitDraft=field.Text;
                else {state.SetWaitStep(field.Text);saveStepIn=3;}
            };
            field.KeyDown+=(s,e)=>{
                if(e.Key!=Key.Return)return;
                e.Handled=true;
                if(beforeStart){StartSelected();return;}
                state.Save();saveStepIn=0;Render();
                if(state.MiniOnStart)ShowMini();
            };
        }
        void WaitSetup()
        {
            Text(main,"等候时做",24,340,68,14,Ink,true);
            const int n=(int)Mode.Wait;
            var field=Entry(main,94,329,244,41,currentIdea,draft[n],120);
            var change=Btn(main,343,329,39,41,Icon("rotate",17,Green),()=>{
                suggestion[n]=(suggestion[n]+1)%ideas[n].Length;
                Render();
            },"换个建议",Soft,Mint,11);
            change.IsEnabled=String.IsNullOrWhiteSpace(field.Text);
            field.TextChanged+=(s,e)=>{
                draft[n]=field.Text;change.IsEnabled=String.IsNullOrWhiteSpace(field.Text);
            };
            field.KeyDown+=(s,e)=>{if(e.Key==Key.Return){e.Handled=true;StartSelected();}};
            foreach(int duration in new[]{5,10})
            {
                bool chosen=minutes[n]==duration;
                ActionBtn(main,duration==5?390:458,329,66,41,duration+" 分",
                    ()=>{minutes[n]=duration;Render();},null,false,14,chosen?Mint:Soft,chosen?Green:Muted);
            }
            StepInput(true);
            ActionBtn(main,24,438,352,49,"等 AI   "+minutes[n]+" 分钟",StartSelected,"play",true,16);
            PhoneButton(389,438,135);
        }
        void WaitControls()
        {
            if(done){WaitComplete();return;}
            bool paused=state.Phase==Phase.Paused;
            if(paused)Text(main,"等待已暂停",24,271,307,18,Ink,true);
            else WaitBubble(main,24,262,500,OpenCompanion);
            var task=Text(main,state.Task,24,316,500,15,Green,true);
            task.TextWrapping=TextWrapping.Wrap;task.MaxHeight=50;task.ToolTip=state.Task;
            if(state.HasParent)
            {
                Box(main,24,374,500,48,Soft,11);
                Put(main,Icon("back",17,Green),39,389);
                Text(main,"回来继续",65,387,72,14,Muted);
                Text(main,BackToTask,142,386,369,15,Ink,true).ToolTip=BackToTask;
            }
            else StepInput(false);
            ActionBtn(main,24,438,213,49,state.HasParent?"AI 好了，继续任务":"AI 好了",RequestEnd,"check",true,15);
            ActionBtn(main,248,438,130,49,paused?"继续":"暂停",PausePlay,paused?"play":"pause");
            PhoneButton(389,438,135);
        }
        void WaitComplete()
        {
            string title=state.WaitEndedEarly?"回来啦，先做这一件事":"到时间了，看看 AI 的进度";
            if(Age>=2700 && state.WaitStep.Length>0)title="你的信到了，看看刚才留的那一句";
            Text(main,title,24,272,475,19,Ink,true);
            if(state.LastReward>0)Put(main,Row(Coin(18),Label("+1",14,Gold,true)),456,276,68);
            Box(main,24,319,500,103,Mint,14);
            Put(main,Icon(state.HasParent?"back":"start",18,Green),42,336);
            Text(main,state.HasParent?"接着做  ·  还剩 "+SavedTime:"回来先做  ·  2 分钟",69,334,360,14,Green,true);
            if(!state.HasParent)
                Small(main,479,327,editingReview?"check":"edit",editingReview?"确认第一步":"修改回来第一步",EditReview,32,Green);
            if(editingReview&&!state.HasParent)
            {
                stepField=Entry(main,36,362,474,47,"先检查 AI 回答的第一点",state.WaitStep,120);
                var field=stepField;
                field.TextChanged+=(s,e)=>{state.SetWaitStep(field.Text);saveStepIn=3;};
                field.KeyDown+=(s,e)=>{if(e.Key==Key.Return){e.Handled=true;EditReview();}};
            }
            else
            {
                var line=Text(main,BackToTask,42,361,457,17,Ink,true);
                line.TextWrapping=TextWrapping.Wrap;line.MaxHeight=53;line.ToolTip=BackToTask;
            }
            if(state.HasParent)
            {
                ActionBtn(main,24,438,312,49,"返回任务",Next,"play",true,16);
                ActionBtn(main,348,438,176,49,"再等 5 分钟",QuickWait,"wait");
                return;
            }
            ActionBtn(main,24,438,220,49,"做 2 分钟",BeginReview,"play",true,16);
            ActionBtn(main,254,438,150,49,"再等 5 分钟",QuickWait,"wait");
            ActionBtn(main,414,438,110,49,"结束等待",DismissWait);
        }
        void EditReview()
        {
            editingReview=!editingReview;
            if(!editingReview){state.Save();saveStepIn=0;}
            Render();
            if(stepField!=null){stepField.Focus();stepField.SelectAll();}
        }
    }
}
