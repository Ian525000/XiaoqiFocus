using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace Xiaoqi
{
    public class GridTests
    {
        [STAThread] static int Main()
        {
            try{Desk.TestPractice();return 0;}
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }

    public partial class Desk
    {
        static int practiceChecks;

        static void GridCheck(bool ok,string test)
        {
            if(!ok)throw new Exception(test);
            practiceChecks++;
        }

        static Button GridButton(Canvas canvas,string name)
        {
            return canvas.Children.OfType<Button>().FirstOrDefault(b=>AutomationProperties.GetName(b)==name);
        }

        void GridClick(string name,Canvas canvas=null)
        {
            Button b=GridButton(canvas??main,name);
            GridCheck(b!=null && b.IsEnabled,"Cannot click "+name+" on "+page);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        void GridShot(string name)
        {
            TextOptions.SetTextFormattingMode(main,TextFormattingMode.Display);
            main.Measure(new Size(W,H));main.Arrange(new Rect(0,0,W,H));main.UpdateLayout();
            foreach(FrameworkElement e in main.Children)
            {
                double x=Canvas.GetLeft(e),y=Canvas.GetTop(e);
                GridCheck(x>=0 && y>=0 && x+e.ActualWidth<=W+1 && y+e.ActualHeight<=H+1,"Outside "+name+" "+e);
                var b=e as Button;
                if(b!=null && b.Content is FrameworkElement)
                    GridCheck(((FrameworkElement)b.Content).ActualWidth<=b.ActualWidth+1,"Overflow in "+AutomationProperties.GetName(b));
            }
            var image=new RenderTargetBitmap(W*2,H*2,192,192,PixelFormats.Pbgra32);
            image.Render(main);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using(var f=File.Create("tests/"+name+".png"))png.Save(f);
        }

        void SolveGrid()
        {
            var board=practiceBoard.View;
            GridCheck(GridButton(board,"数字 10")==null,"only 3x3 outside a wait");
            GridClick("数字 3",board);
            GridCheck(GridButton(board,"数字 3").IsEnabled,"out of sequence ignored");
            for(int i=1;i<=9;i++)GridClick("数字 "+i,board);
            GridCheck(practiceBoard==null && pose==3,"no auto replay, happy cat");
        }

        void SolvePractice(RefocusGame game,Action<double> advance,bool preview)
        {
            var board=practiceBoard.View;
            if(preview)GridShot("Refocus"+game);
            if(game==RefocusGame.Classic || game==RefocusGame.Paws)
            {
                var numbers=Enumerable.Range(1,9).Select(n=>GridButton(board,"数字 "+n)).ToArray();
                var tiles=numbers.Select(b=>new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height)).ToList();
                for(int i=0;i<tiles.Count;i++)
                {
                    GridCheck(new Rect(0,70,348,234).Contains(tiles[i]),"inside board");
                    GridCheck(!tiles.Take(i).Any(t=>t.IntersectsWith(tiles[i])),"no overlap");
                }
                if(game==RefocusGame.Paws)GridCheck(tiles.Select(t=>t.X).Distinct().Count()>3 ||
                    tiles.Select(t=>t.Y).Distinct().Count()>3,"scattered paw prints");
                SolveGrid();
            }
            else if(game==RefocusGame.Spot)
            {
                var cats=Enumerable.Range(1,12).Select(n=>GridButton(board,"小满 "+n)).ToArray();
                var groups=cats.GroupBy(c=>((Image)c.Content).Source).ToList();
                var kitten=groups.Single(g=>g.Count()==1).Single();
                var others=groups.Single(g=>g.Count()==11);
                GridClick(AutomationProperties.GetName(others.First()),board);
                GridCheck(practiceBoard!=null,"a wrong cat gives a hint");
                GridClick(AutomationProperties.GetName(kitten),board);
            }
            else if(game==RefocusGame.Desk)
            {
                string[] names={"咖啡杯","笔记本","盆栽","耳机","闹钟"};
                Func<string,Point> position=n=>new Point(Canvas.GetLeft(GridButton(board,n)),Canvas.GetTop(GridButton(board,n)));
                var places=names.ToDictionary(n=>n,position);
                GridCheck(places.Values.Distinct().Count()==5,"five locations");
                GridClick(names[0],board);
                GridCheck(practiceBoard!=null,"no guessing while observing");
                if(preview)
                {
                    advance(6.5);GridShot("RefocusTail");
                }
                else {GridClick("记好了",board);advance(.5);}
                GridCheck(names.All(n=>position(n)==places[n]),"tail covers unchanged objects");
                advance(.6);Render();
                var changed=names.Single(n=>position(n)!=places[n]);
                GridCheck(!places.Values.Contains(position(changed)),"moved to the empty place");
                if(preview)GridShot("RefocusMoved");
                GridClick(names.First(n=>n!=changed),board);
                GridCheck(practiceBoard!=null,"wrong item gives a clue");
                GridClick(changed,board);
            }
            else
            {
                var steps=Enumerable.Range(1,6).Select(n=>GridButton(board,"脚印 "+n)).ToArray();
                Func<int,string> step=i=>AutomationProperties.GetName(steps.Single(b=>AutomationProperties.GetItemStatus(b)=="第 "+i+" 步"));
                string[] order=new string[3];
                for(int i=0;i<3;i++)
                {
                    advance(i==0?.5:1);
                    GridCheck(steps.All(b=>!b.IsEnabled),"cannot answer until route shown");
                    order[i]=step(i+1);
                }
                GridCheck(order.Distinct().Count()==3,"three different steps");
                advance(.5);GridClick(order[2],board);GridClick(order[0],board);
                GridCheck(practiceBoard!=null && !GridButton(board,order[0]).IsEnabled,"wrong move keeps progress");
                GridClick("再看一遍",board);
                for(int i=0;i<3;i++){GridCheck(step(i+1)==order[i],"replay is identical");advance(1);}
                GridCheck(!GridButton(board,order[0]).IsEnabled,"replay keeps progress");
                GridClick(order[1],board);GridClick(order[2],board);
            }
            GridCheck(phoneGame && practiceBoard==null && pose==3,"end after one solved game");
        }

        static void TestRecommendations(string dir)
        {
            var now=new DateTime(2026,12,23,10,0,0,DateTimeKind.Local).ToUniversalTime();
            var e=new Engine(dir,()=>now);
            RefocusGame? previous=null;
            for(int i=0;i<15;i++)
            {
                e.Begin(Mode.Focus,600,"写好图注");e.Urge();
                var first=e.SuggestedGame;
                GridCheck(first.HasValue && first!=previous && !e.RefocusSwapped,"fresh recommendation");
                var d=new Desk(e,true);
                d.Render();d.OpenUrge();
                GridCheck(e.SuggestedGame==first && !e.RefocusPlayed,"redraw does not reroll");
                now=now.AddSeconds(3);
                d.GridClick("换一个");
                var second=e.SuggestedGame;
                GridCheck(second.HasValue && second!=first && second!=previous && !e.SwapRefocus(),"one swap, no repeat");
                GridCheck(e.Remaining==597 && e.UrgeSeconds==7 && e.TodayBreaks==i,"no timer reset or charge for browsing");
                if(i==0)d.GridShot("RefocusSwapped");
                d.GridClick("回到刚才的任务");d.OpenUrge();
                GridCheck(GridButton(d.main,"换一个")==null && e.SuggestedGame==second,"leave and reopen");
                e=new Engine(dir,()=>now);d=new Desk(e,true);
                GridCheck(e.RefocusSwapped && e.SuggestedGame==second && !e.SwapRefocus(),"restart cannot reset swap");
                d.GridClick("找回注意力");
                GridCheck(e.RefocusPlayed && e.Phase==Phase.Paused && e.Remaining==597,"pause on start");
                d.GridClick("收起练习",d.practiceBoard.View);
                d.OpenUrge();
                GridCheck(!e.StartRefocus() && !GridButton(d.main,"本轮已练").IsEnabled,"no second game after closing");
                d.Calm();previous=second;
            }
            e.Begin(Mode.Focus,2,"读一行");e.Urge();var last=new Desk(e,true);
            now=now.AddSeconds(2);last.GridClick("换一个");
            GridCheck(last.done && last.page=="home" && !e.RefocusPlayed,"timer wins swap race");
        }

        static void TestGames(string root)
        {
            foreach(RefocusGame game in Enum.GetValues(typeof(RefocusGame)))
            {
                var dir=Path.Combine(root,game.ToString());
                var now=new DateTime(2026,12,23,9,15,0,DateTimeKind.Local).ToUniversalTime();
                var e=new Engine(dir,()=>now);
                e.Begin(Mode.Focus,1800,"核对论文第二张图的单位");e.Urge();
                // Select each variant in an isolated fixture. No game picker in the real UI.
                var path=Path.Combine(dir,"state.xml");var fixture=XDocument.Load(path);
                var focus=fixture.Root.Element("focus");
                focus.SetAttributeValue("refocusGame",null);fixture.Save(path);
                GridCheck(new Engine(dir,()=>now).SuggestedGame.HasValue,"legacy pending phone prompt");
                focus.SetAttributeValue("refocusGame",game);fixture.Save(path);
                e=new Engine(dir,()=>now);var d=new Desk(e,true);
                Action<double> advance=s=>{now=now.AddSeconds(s);d.OnTick();};
                GridCheck(e.SuggestedGame==game,"saved suggestion restored");
                advance(2);
                d.GridShot("Recommend"+game);
                d.GridClick("找回注意力");d.Render();
                d.SolvePractice(game,advance,true);
                d.GridShot("Solved"+game);
                advance(60);
                GridCheck(e.Phase==Phase.Paused && e.Remaining==1798 && e.ElapsedSeconds==2 &&
                    e.TodayBreaks==1 && e.Coins==0 && e.LifetimeSeconds==0,"practice earns no time or coins");
                d.GridClick("回到刚才的任务");
                GridCheck(e.Phase==Phase.Running && e.Remaining==1798 && e.Task=="核对论文第二张图的单位","same task");
                d.OpenUrge();GridCheck(!e.StartRefocus() && !e.SwapRefocus(),"no replay or swap");
                if(game==RefocusGame.Route)d.GridShot("RefocusUsed");
            }
        }

        internal static void TestPractice()
        {
            string root=Path.Combine(Environment.CurrentDirectory,"tests","grid-"+Guid.NewGuid().ToString("N"));
            var now=new DateTime(2026,12,17,9,10,0,DateTimeKind.Local).ToUniversalTime();
            try
            {
                var e=new Engine(root,()=>now);
                var d=new Desk(e,true);
                Action<int> advance=seconds=>{now=now.AddSeconds(seconds);d.OnTick();};
                Action rest=()=>d.GridClick("想刷手机");
                d.GridShot("GridWarmupStart");
                d.GridClick("等 AI");
                GridCheck(GridButton(d.main,"舒尔特热身")==null,"wait already has its own activity");
                d.GridClick("专注");d.GridClick("45 分");
                d.draft[2]="核对论文第二张图的单位";
                d.Render();d.GridShot("GridWarmup");
                d.GridClick("舒尔特热身");
                d.GridShot("GridWarmupBoard");
                advance(45);
                GridCheck(d.idle && e.LifetimeSeconds==0 && e.Coins==0 && e.FocusDays==0 && !e.StartWarmup(),"free uncredited warmup");
                GridCheck(new Engine(root,()=>now).WarmupPlayed,"daily cap saved at start");
                d.SolveGrid();
                d.GridShot("GridWarmupReady");
                d.GridClick("开始 45 分钟");
                GridCheck(e.Phase==Phase.Running && e.Remaining==2700 && e.Task==d.draft[2],"start selected task and duration");
                advance(61);
                rest();advance(3);
                d.GridShot("GridChoice");
                GridCheck(e.Remaining==2636 && !e.RefocusPlayed && e.Phase==Phase.Running,"viewing options does not pause");
                d.GridClick("找回注意力");
                d.GridShot("GridReturn");
                GridCheck(e.Phase==Phase.Paused && e.RefocusPlayed && !e.UrgePending && e.TodayBreaks==1 && e.TodayBreaths==0,"paused and counted once");
                var saved=new Engine(root,()=>now);
                GridCheck(saved.RefocusPlayed && saved.Phase==Phase.Paused && saved.Remaining==2636,"pause and allowance persisted");
                d.Render();
                d.SolvePractice(e.SuggestedGame.Value,s=>{now=now.AddSeconds(s);d.OnTick();},false);
                advance(55);
                d.GridShot("GridReturnReady");
                advance(25);
                GridCheck(e.ElapsedSeconds==64 && e.Phase==Phase.Paused && e.Coins==0 && d.pose==3,"wait after board until explicit return");
                d.GridClick("回到刚才的任务");
                GridCheck(e.Phase==Phase.Running && e.Task==d.draft[2] && e.Remaining==2636 && e.TodayReturns==0,"resume without extra choice");
                rest();GridCheck(!GridButton(d.main,"本轮已练").IsEnabled,"no repeat");d.GridClick("回到刚才的任务");
                d.QuickWait();d.GridClick("小满的气泡 · 选择小游戏或呼吸放松",d.mini);
                d.GridClick("舒尔特方格",d.mini);d.GridClick("4 × 4   找到 16",d.mini);
                GridCheck(e.RefocusPlayed && e.GridPlayed && new Engine(root,()=>now).RefocusPlayed,"wait independent and does not reset phone allowance");
                advance(11);d.GridClick("AI 好了",d.mini);
                GridCheck(e.RefocusPlayed && !e.GridPlayed && e.Phase==Phase.Running && e.Remaining==2636,"parent preserved");
                d.GridClick("完成");d.GridClick("完成任务");d.GridClick("自由活动");
                GridCheck(e.LifetimeSeconds==64 && d.idle && GridButton(d.main,"舒尔特热身")==null,"no exercise seconds or warmup replay");
                advance(86400);
                GridCheck(!e.WarmupPlayed && GridButton(d.main,"舒尔特热身")!=null,"next day");
                d.GridClick("先做两分钟");d.GridClick("舒尔特热身");d.GridClick("直接开始 2 分钟");
                GridCheck(!e.RefocusPlayed && e.Remaining==120 && d.practiceBoard==null,"direct start during warmup");
                rest();advance(15);
                GridCheck(e.AutoPaused && e.Remaining==110,"ten-second rule retained");
                d.GridClick("找回注意力");advance(15);d.GridClick("收起练习",d.practiceBoard.View);
                GridCheck(e.Phase==Phase.Running && e.Remaining==110 && d.page=="home" && d.practiceBoard==null,"close board restores auto-paused focus");
                e.Begin(Mode.Focus,600,"读第二页");d.Started();
                d.GridClick("暂停");rest();d.GridClick("找回注意力");d.GridClick("回到刚才的任务");
                GridCheck(e.Phase==Phase.Paused && e.Remaining==600,"preserve manual pause");
                e.Begin(Mode.Focus,600,"记下一处修改");d.Started();rest();d.GridClick("找回注意力");
                d.GridClick("保持暂停");GridCheck(e.Phase==Phase.Paused && d.practiceBoard==null,"keep paused");
                e.Begin(Mode.Focus,600,"记下一处修改");d.Started();rest();d.GridClick("找回注意力");
                d.ShowMini();GridCheck(d.page=="home" && d.practiceBoard==null && e.Phase==Phase.Paused,"floating window cannot leave a stale board");
                e.Begin(Mode.Focus,3,"核对单位");d.Started();rest();now=now.AddSeconds(3);d.GridClick("找回注意力");
                GridCheck(d.page=="home" && e.Phase==Phase.Finished && e.LifetimeSeconds==67 && !e.RefocusPlayed,"deadline wins race");
                TestRecommendations(Path.Combine(root,"suggestions"));
                TestGames(Path.Combine(root,"games"));
                Console.WriteLine("Warm-up, recommendations and five refocus games passed "+practiceChecks+" checks.");
            }
            finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        }
    }
}
