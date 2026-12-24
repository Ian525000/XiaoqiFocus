using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

namespace Xiaoqi
{
    public class JourneyTests
    {
        [STAThread] static int Main()
        {
            try{Desk.RehearseStory();return 0;}
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
    public partial class Desk
    {
        static int examined;
        static void VerifyStory(bool valid,string title)
        {
            if(!valid)throw new Exception(title);
            examined++;
        }
        Button BookButton(string name)
        {
            return main.Children.OfType<Button>().FirstOrDefault(b=>AutomationProperties.GetName(b)==name&&b.Visibility==Visibility.Visible);
        }
        void BookClick(string name)
        {
            Button button=BookButton(name);
            VerifyStory(button!=null && button.IsEnabled,"Expected button "+name+" on "+page);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void StoreArt(BitmapSource output,string name)
        {
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(output));
            using(var stream=File.Create("tests/"+name+".png"))png.Save(stream);
        }
        void InspectBook(string name=null)
        {
            TextOptions.SetTextFormattingMode(main,TextFormattingMode.Display);
            main.Measure(new Size(W,H));main.Arrange(new Rect(0,0,W,H));main.UpdateLayout();
            foreach(FrameworkElement element in main.Children)
            {
                if(element.Visibility!=Visibility.Visible)continue;
                double x=Canvas.GetLeft(element),y=Canvas.GetTop(element);
                VerifyStory(x>=0&&y>=0&&x+element.ActualWidth<=W+1 && y+element.ActualHeight<=H+1,
                    "bad bounds on "+page+" "+name+" "+element+" "+x+","+y+" "+element.RenderSize);
            }
            if(name==null)return;
            var pic=new RenderTargetBitmap(2*W,2*H,192,192,PixelFormats.Pbgra32);
            pic.Render(main);StoreArt(pic,name);
        }
        static int Fingerprint(ImageSource image)
        {
            var data=(BitmapSource)image;
            int[] pixels=new int[data.PixelWidth*data.PixelHeight];
            data.CopyPixels(pixels,data.PixelWidth*4,0);
            int hash=17;
            unchecked{foreach(int pixel in pixels)hash=hash*31+pixel;}
            return hash;
        }
        internal static void RehearseStory()
        {
            var root=Path.Combine(Environment.CurrentDirectory,"tests","journey-"+Guid.NewGuid().ToString("N"));
            var t=new DateTime(2026,12,16,1,0,0,DateTimeKind.Utc);
            try
            {
                var e=new Engine(root,()=>t){Sound=false};
                var d=new Desk(e,true);
                d.Go("shop");d.InspectBook("JourneyFirst");d.Go("ending");
                VerifyStory(d.page=="shop"&&d.LastStory==-1,"empty lock");
                d.BookClick("换装");
                VerifyStory(!d.BookButton("穿戴阅读眼镜").IsEnabled&&!d.BookButton("穿戴星花披肩").IsEnabled,"wardrobe locks");
                d.BookClick("布置");
                VerifyStory(!d.BookButton("星空").IsEnabled && !d.BookButton("代码编程").IsEnabled,"scene locks");
                d.BookClick("成长");d.BookClick("成长手册");
                d.InspectBook("JourneyLocked");
                int last=0;var shots=new HashSet<int>();
                for(int i=0;i<Story.All.Length;i++)
                {
                    var x=Story.All[i];
                    VerifyStory(Story.Last(x.At-1)==i-1&&Story.Last(x.At)==i,"threshold "+x.At);
                    VerifyStory(x.At>last && x.At-last<=300,"frequency "+x.At);
                    if(x.At==180)
                    {
                        e.Begin(Mode.Focus,15*60,"本地示例");t=t.AddMinutes(15);d.OnTick();
                        d.Go("shop");d.InspectBook("Journey135");
                        VerifyStory(d.Age==135&&e.FocusLevel==3&&d.UntilNext.Contains("45 分钟"),"old progress");
                        last=135;
                    }
                    if(x.At==6000)
                    {
                        e.Begin(Mode.Focus,52*60,"最后一轮前");t=t.AddMinutes(52);d.OnTick();last=5992;
                        d.Go("shop");VerifyStory(!d.FinishedStory && d.UntilNext.Contains("8 分钟"),"nearly finished");
                        d.InspectBook("JourneyLate");
                    }
                    int run=(x.At==6000?30:x.At-last)*60;
                    d.Go("home");e.Begin(Mode.Focus,run,"示例任务，不应写入卡片");d.Render();
                    t=t.AddSeconds(run-1);d.OnTick();
                    VerifyStory(d.LastStory==i-1&&d.page=="home","no interruption");
                    t=t.AddSeconds(1);d.OnTick();last=x.At;
                    VerifyStory(d.NewStory&&d.LastStory==i&&d.page=="home","reward after real settlement "+i);
                    if(x.At==180)
                    {
                        d.InspectBook("StorySettled");d.BookClick("今天有点不顺");d.InspectBook("Comfort");d.BookClick("回到本轮记录");
                    }
                    int before=e.Coins;
                    d.VisitReward();
                    if(x.At==6000)break;
                    VerifyStory(d.page=="moment"&&d.storyIndex==i,"correct story "+i);
                    d.updateFrame(1.6);
                    d.InspectBook(new[]{2,180,360,720,1440,3000,3600,4500,5700}.Contains(x.At)?"Story"+x.At:null);
                    int a=Fingerprint(d.Picture(x.At,x.Place,x.At,.2));
                    int b=Fingerprint(d.Picture(x.At,x.Place,x.At,.76));
                    VerifyStory(shots.Add(b),"unique reward "+i);
                    if(a==b)Console.WriteLine("Please review motion "+x.At);
                    d.updateFrame(2);
                    VerifyStory(d.updateFrame==null&&e.Coins==before,"no replay farming");
                    if(x.At==240)d.BookClick("金黄");
                    if(x.At==3900)d.BookClick("蜷成一团");
                    if(x.At==4200){d.BookClick("小灯");VerifyStory(d.storyIndex==12,"shelf replay");d.ShowStory(i);}
                    if(x.At==5700)d.BookClick("书房");
                    d.BookClick("成长手册");
                    d.InspectBook(x.At==360?"JourneyChapter":null);
                    d.BookClick("回看"+x.Title);d.BackPage();
                    VerifyStory(d.page=="journey"&&d.updateFrame==null,"return stops motion");
                    if(x.At==3300)
                    {
                        d.Go("shop");d.BookClick("换装");d.BookClick("消费 15 金币兑换小皇冠");
                        d.BookClick("布置");d.BookClick("代码编程");d.BookClick("兑换小地毯");d.BookClick("兑换花园茶桌");
                        int balance=e.Coins;
                        d.BookClick("收起小地毯");d.BookClick("摆放小地毯");
                        VerifyStory(d.Place==3&&d.Furniture==1&&e.Equipped==3&&e.Coins==balance,"room and clothes independent");
                        d.InspectBook("JourneyDesk");d.Go("home");d.InspectBook("RoomTimer");
                    }
                }
                VerifyStory(e.LifetimeSeconds==361320 && d.page=="ending","settle at 100h22");
                d.updateFrame(3);d.InspectBook("FilmStart");
                d.updateFrame(3);d.InspectBook("FilmGarden");
                d.updateFrame(6);d.InspectBook("FilmLetter");
                d.updateFrame(6);d.InspectBook("FilmEnd");
                VerifyStory(d.updateFrame==null,"film end");
                d.BookClick("重播结局");d.BookClick("跳过动画");d.BookClick("稍后再看");
                d.BookClick("和小满一起拆信");d.BookClick("拍一张吧");
                VerifyStory(d.page=="graduate" && d.style.ReadEnding,"graduation");
                if(d.updateFrame!=null)d.updateFrame(2);
                d.InspectBook("JourneyGraduation");
                var pic=d.MemoryCard(false);StoreArt(pic,"MemoryCard");
                VerifyStory(pic.PixelWidth==1080&&pic.PixelHeight==1440 && pic.IsFrozen,"printable card");
                VerifyStory(Fingerprint(pic)!=Fingerprint(d.MemoryCard(true)),"optional day count");
                e.AddNote("测试私密内容");VerifyStory(Fingerprint(pic)==Fingerprint(d.MemoryCard(false)),"no notes appear");
                d.BookClick("庭院");d.BookClick("重拍合影");d.BookClick("回到首页");
                d.Go("shop");d.BookClick("换装");d.BookClick("穿戴皇冠与披肩");d.InspectBook("JourneyWear");
                d.BookClick("相册");d.BookClick("交换照片位置");d.BookClick("查看合影从两分钟开始");d.InspectBook("JourneyAlbum");
                d.BookClick("布置");d.BookClick("雨天");d.InspectBook("JourneyDesign");
                d.BookClick("成长");d.BookClick("关闭家园动效");d.InspectBook("JourneyDone");
                int wallet=e.Coins;
                var offer=new CollectionOffer(e);
                string open="一键换齐 "+offer.Missing.Length+" 件";
                d.BookClick(open);d.InspectBook("ShopConfirm");
                VerifyStory(e.Coins==wallet && d.shelf==4,"checkout is opt-in");
                d.BookClick("稍后再换");
                VerifyStory(e.Coins==wallet && d.shelf==0 && d.page=="shop","cancel checkout");
                d.BookClick("换装");d.BookClick(open);d.BackPage();
                VerifyStory(e.Coins==wallet && d.shelf==3 && d.page=="shop","back cancels checkout");
                d.BookClick(open);d.BookClick("确认兑换  ·  支付 "+offer.Due+" 枚");
                VerifyStory(d.shelf==3 && e.Coins==wallet-offer.Due && d.BookButton(open)==null &&
                    new CollectionOffer(e).Missing.Length==0 && e.Equipped==7,"one click collection keeps outfit");
                d.InspectBook("ShopCollected");
                foreach(var item in ShopItem.All.Where(v=>!v.Furniture))
                {
                    d.BookClick("穿戴"+item.Name);
                    VerifyStory(e.Equipped==item.Id && e.Coins==wallet-offer.Due,"all wearables accessible "+item.Name);
                }
                d.BookClick("穿戴皇冠与披肩");
                var reload=new Desk(new Engine(root,()=>t),true);
                VerifyStory(reload.style.ReadEnding&&!reload.style.Motion&&reload.style.Leaf==1&&reload.style.Sleep==1&&reload.style.Photo==1&&
                    reload.state.Equipped==7&&reload.style.Tea&&reload.style.Rug&&reload.style.Order==1&&reload.style.Scene==4,"reopen");
                reload.Go("ending");VerifyStory(reload.updateFrame==null,"motion disabled");
                File.WriteAllText(Path.Combine(root,"journey.xml"),"bad");
                var recovery=new HomeStyle(root);VerifyStory(recovery.Failed&&recovery.Scene==-1,"bad prefs safe");
                recovery.Save();VerifyStory(!recovery.Failed&&Directory.GetFiles(root,"journey.xml.bad-*").Length==1,"bad prefs archived");
                Console.WriteLine("Journey milestones, chapter navigation, artwork, preferences, card and credits: "+examined+" checks passed.");
            }
            finally
            {
                if(Directory.Exists(root))
                {
                    foreach(string item in Directory.GetFiles(root))File.Delete(item);
                    Directory.Delete(root,false);
                }
            }
        }
    }
}
