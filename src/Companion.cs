using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Xiaoqi
{
    public partial class Desk
    {
        string waitLine;
        int choosing; // 0 = message, 1 = activity, 2 = grid size
        Exercise exercise;
        DispatcherTimer breathing;
        DateTime breathStart;
        bool phoneBreath;

        int PlansDone {get{return plans.Items(state.LocalNow.Date).Count(item=>item.Done);}}
        bool CanPlay {get{return mode==Mode.Wait && state.Phase==Phase.Running;}}
        void WaitBubble(Canvas view,double x,double y,double width,Action open)
        {
            if(waitLine==null)waitLine=CatLines.Wait(state.TodayMinutes,PlansDone,state.TodayUrges);
            var body=new Canvas{Width=width-6,Height=36,IsHitTestVisible=false};
            Text(body,waitLine,10,7,width-(view==main?123:49),14,Green,true);
            if(view==main)Text(body,"陪我一会儿",width-110,8,74,13,Green);
            Put(body,Icon("arrow",16,Green),width-34,10);
            Btn(view,x,y,width,40,body,open,"小满的气泡 · 选择小游戏或呼吸放松",Mint,"#D2EBDD",14);
        }
        void RefreshChip(){MiniView();UpdateTimer();}
        void OpenCompanion()
        {
            if(!CanPlay)return;
            choosing=1;
            ShowMini();
        }
        void CloseCompanion()
        {
            choosing=0;
            if(!phoneBreath)StopExercise();
        }
        void StopExercise()
        {
            if(breathing!=null){breathing.Stop();breathing=null;}
            exercise=null;phoneBreath=false;
        }
        void FinishActivity(string feedback)
        {
            CloseCompanion();
            if(feedback!=null && CanPlay)waitLine=feedback;
            Render();
        }
        void StartGrid(int size)
        {
            if(!CanPlay || state.GridPlayed)return;
            state.MarkGridPlayed();
            choosing=0;
            exercise=Exercise.Grid(size,()=>FinishActivity("找齐啦，抬头看看远处吧。"),()=>FinishActivity(null));
            RefreshChip();
        }
        void StartBreath(bool fromPhone)
        {
            if(!fromPhone && !CanPlay)return;
            choosing=0;
            phoneBreath=fromPhone;
            breathStart=state.LocalNow.ToUniversalTime();
            if(fromPhone)
                exercise=Exercise.Breath(()=>EndPhoneBreath(true),()=>EndPhoneBreath(false),Age>=900&&style.Motion,state.Equipped);
            else
                exercise=Exercise.Breath(()=>FinishActivity("慢慢来，等准备好了再继续。"),()=>FinishActivity(null),Age>=900&&style.Motion,state.Equipped);
            Render();
            if(testing)return;
            breathing=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
            breathing.Tick+=(s,e)=>UpdateExercise();
            breathing.Start();
        }
        void UpdateExercise()
        {
            if(exercise!=null)exercise.Update((state.LocalNow.ToUniversalTime()-breathStart).TotalSeconds);
        }
        // Grow above the timer so the bottom row remains in place when the bubble opens.
        void CompanionView(bool waiting)
        {
            bool activity=exercise!=null && !phoneBreath;
            double extra=!waiting?0:activity?304:choosing!=0?98:48;
            double height=96+extra;
            if(mini.Height!=height)
            {
                mini.Height=height;
                ((FrameworkElement)mini.Children[0]).Height=height;
                PositionFloating();
            }
            if(!waiting)return;
            for(int i=1;i<mini.Children.Count;i++)
            {
                var item=mini.Children[i];
                Canvas.SetTop(item,Canvas.GetTop(item)+extra);
            }
            if(activity)Put(mini,exercise.View,0,0);
            else if(choosing==0)
            {
                var tail=Box(mini,38,39,13,13,Mint,2);
                tail.RenderTransform=new System.Windows.Media.RotateTransform(45,6.5,6.5);
                WaitBubble(mini,11,8,326,OpenCompanion);
                return;
            }
            else
            {
                bool sizes=choosing==2;
                Text(mini,sizes?"舒尔特方格  ·  每次等待玩一局":state.GridPlayed?"这次玩过啦，歇一会儿吧":"等 AI 的时候，想做什么？",16,12,286,15,Ink,true);
                Small(mini,306,6,"close","收起选择",()=>FinishActivity(null),30);
                if(sizes)
                {
                    ActionBtn(mini,13,44,156,41,"3 × 3   找到 9",()=>StartGrid(3),null,false,14,Mint,Green);
                    ActionBtn(mini,178,44,156,41,"4 × 4   找到 16",()=>StartGrid(4),null,false,14,Mint,Green);
                }
                else
                {
                    var game=ActionBtn(mini,13,44,156,41,state.GridPlayed?"本轮已玩":"舒尔特方格",()=>{choosing=2;RefreshChip();},null,false,14,Mint,Green);
                    game.IsEnabled=!state.GridPlayed;
                    ActionBtn(mini,178,44,156,41,"呼吸放松  30 秒",()=>StartBreath(false),null,false,14,Soft,Green);
                }
            }
            Box(mini,14,extra-1,320,1,LineColor);
        }
    }
}
