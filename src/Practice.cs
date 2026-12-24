using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Xiaoqi
{
    public partial class Desk
    {
        // Unlike the floating wait exercise, this board belongs to the main window.
        Exercise practiceBoard;
        DateTime practiceTick;
        double practiceElapsed;

        void WarmupInvitation()
        {
            bool brief=mode==Mode.Focus;
            string line=state.TodaySessions==0?(brief?"先热个身吗？":"开始前，陪我找几个数字吗？"):
                (brief?"只做一件事":"只挑一件容易动手的小事");
            Text(main,line,24,339,brief?146:320,17,Ink,true);
            var button=ActionBtn(main,brief?177:378,334,brief?135:146,34,"舒尔特热身",OpenWarmup,"focus",false,14,Mint,Green);
            button.ToolTip="舒尔特方格 3 × 3，每天可热身一次。也可以直接开始。";
        }

        void OpenWarmup()
        {
            if(!idle || (mode!=Mode.Start && mode!=Mode.Focus) || !state.StartWarmup())return;
            practiceBoard=Exercise.Grid(3,PracticeDone,()=>Go("home"));
            Go("warmup");
        }

        static string GameTitle(RefocusGame game)
        {
            switch(game)
            {
                case RefocusGame.Classic:return "经典舒尔特";
                case RefocusGame.Paws:return "不规则舒尔特";
                case RefocusGame.Spot:return "找到不同的小满";
                case RefocusGame.Desk:return "谁动了书桌";
                case RefocusGame.Route:return "记住小满的路线";
                default:throw new ArgumentOutOfRangeException("game");
            }
        }

        static string GamePraise(RefocusGame game)
        {
            switch(game)
            {
                case RefocusGame.Paws:return "九枚脚印都找到了！";
                case RefocusGame.Spot:return "藏得这么好也被你发现啦！";
                case RefocusGame.Desk:return "桌上的变化被你发现啦！";
                case RefocusGame.Route:return "小满走过的路，你都记住了！";
                default:return "九个数字都找齐啦！";
            }
        }

        static Exercise NewPractice(RefocusGame game,Action done,Action close)
        {
            switch(game)
            {
                case RefocusGame.Classic:return Exercise.Grid(3,done,close);
                case RefocusGame.Paws:return Exercise.PawNumbers(done,close);
                case RefocusGame.Spot:return Exercise.SpotCat(done,close);
                case RefocusGame.Desk:return Exercise.ChangedDesk(done,close);
                case RefocusGame.Route:return Exercise.PawRoute(done,close);
                default:throw new ArgumentOutOfRangeException("game");
            }
        }

        void OpenRefocus()
        {
            if(page!="urge" || phoneGame || phoneBreath || afterBreath)return;
            if(!OnTask){if(done)FinishNotice();return;}
            bool resume=state.Phase==Phase.Running || state.AutoPaused;
            if(!state.StartRefocus())
            {
                if(done)FinishNotice();
                return;
            }
            resumeAfterBreak=resume;
            phoneGame=true;
            practiceBoard=NewPractice(state.SuggestedGame.Value,PracticeDone,Calm);
            practiceElapsed=0;practiceTick=state.LocalNow.ToUniversalTime();
            Render();
        }

        void TickPractice()
        {
            var now=state.LocalNow.ToUniversalTime();
            double delta=(now-practiceTick).TotalSeconds;
            practiceTick=now;
            if(!testing && (Capturing || !full.IsVisible || !full.IsActive ||
                full.WindowState==WindowState.Minimized))return;
            // A lesson shouldn't play through while the PC is asleep.
            practiceElapsed+=Math.Max(0,testing?delta:Math.Min(.5,delta));
            practiceBoard.Update(practiceElapsed);
        }

        void ChangePractice()
        {
            if(page!="urge" || phoneGame || phoneBreath || afterBreath)return;
            if(state.SwapRefocus())Render();
            else if(done)FinishNotice();
        }

        void RefocusCard(double y)
        {
            const double left=48, width=452;
            if(state.RefocusPlayed)
            {
                Box(main,left,y,width,86,Soft,15);
                var used=ActionBtn(main,62,y+22,126,42,"本轮已练",()=>{},"check",false,14,Mint,Green);
                used.IsEnabled=false;
                Text(main,"一轮只练一次，歇好了就接着做。",201,y+31,286,14,Muted);
                return;
            }
            var game=state.SuggestedGame.Value;
            string title=GameTitle(game);
            string length=game==RefocusGame.Spot?"10":game==RefocusGame.Route||game==RefocusGame.Desk?"20":"15";
            var content=new Canvas{Width=320,Height=78,IsHitTestVisible=false};
            Box(content,10,10,58,58,Paper,13);
            Exercise.Preview(content,game);
            Text(content,title,82,12,196,17,Ink,true);
            Text(content,"找回注意力  ·  约 "+length+" 秒",82,42,202,13,Muted);
            Put(content,Icon("play",23,Green),281,27);
            var start=Btn(main,left,y,326,86,content,OpenRefocus,null,"#FFF6E5","#FFEDC9",15,"#F5E5C8");
            start.ToolTip="暂停专注，玩一局「"+title+"」";
            AutomationProperties.SetName(start,"找回注意力");
            AutomationProperties.SetHelpText(start,(string)start.ToolTip);
            if(state.RefocusSwapped)
            {
                Box(main,384,y,116,86,Soft,15);
                Put(main,Icon("check",20,Muted),432,y+18);
                Text(main,"已更换",386,y+45,112,13,Muted,true,true);
            }
            else
            {
                var swap=ActionBtn(main,384,y,116,86,"换一个",ChangePractice,"rotate",false,14,Mint,Green);
                swap.ToolTip="开始前可换一次，不会重置倒计时";
            }
        }

        public sealed partial class Exercise
        {
            internal static void Preview(Canvas c,RefocusGame game)
            {
                switch(game)
                {
                    case RefocusGame.Spot:Cat(c,15,15,48,0,1);break;
                    case RefocusGame.Paws:Foot(c,18,17,42,"#EFAB55");break;
                    case RefocusGame.Desk:Put(c,DeskImage(DeskSprites[0],2),21,23);break;
                    case RefocusGame.Route:
                        Foot(c,16,36,23,"#85BAA0");Foot(c,36,17,23,"#329477");break;
                    default:
                        for(int n=0;n<4;n++)
                        {
                            double x=18+(n%2)*22,top=18+(n/2)*22;
                            Box(c,x,top,20,20,n==2?Green:Mint,5);
                            Text(c,"3412"[n].ToString(),x,top+1,20,12,n==2?Paper:Green,true,true);
                        }
                        break;
                }
            }
        }

        void PracticeDone()
        {
            practiceBoard=null;
            Render();
        }

        void PracticeView(bool warmup)
        {
            bool ready=practiceBoard==null;
            string task=warmup?(String.IsNullOrWhiteSpace(draft[idx])?currentIdea:draft[idx]):state.Task;
            if(ready)
            {
                pet=Cat(main,206,85,136,pose,state.Equipped);
                Text(main,warmup?"九个数字都找齐啦！":GamePraise(state.SuggestedGame.Value),24,238,500,24,Ink,true,true);
                Text(main,warmup?"现在，把注意力交给第一件事吧。":"我替你守着进度，准备好就接着做。",24,292,500,16,Muted,false,true);
            }
            else
            {
                Cat(main,71,58,57,0,state.Equipped);
                Text(main,warmup?"每天热身一局，随时可以开始工作。":"每轮只练一次，随时可以回到任务。",138,75,386,15,Muted);
                Put(main,practiceBoard.View,100,119);
            }
            double statusY=ready?351:433;
            Box(main,48,statusY,452,73,Soft,14);
            Text(main,warmup?"接下来  ·  "+minutes[idx]+" 分钟":"专注已暂停  ·  剩余 "+timerString,62,statusY+10,424,14,Green,true,true);
            Text(main,task,64,statusY+36,420,16,Ink,true,true).ToolTip=task;
            double primaryY=ready?447:518;
            if(warmup)
            {
                ActionBtn(main,48,primaryY,452,48,(ready?"开始 ":"直接开始 ")+minutes[idx]+" 分钟",StartSelected,"play",true,16);
                ActionBtn(main,136,primaryY+51,276,40,"返回修改任务",()=>Go("home"),"edit",false,14,Clear,Muted);
            }
            else
            {
                ActionBtn(main,48,primaryY,452,48,"回到刚才的任务",Calm,"back",true,16);
                if(resumeAfterBreak)ActionBtn(main,136,primaryY+51,276,40,"保持暂停",()=>Go("home"),"pause",false,14,Clear,Muted);
                else Text(main,"返回后仍保持暂停",24,primaryY+60,500,14,Muted,false,true);
            }
        }
    }
}
