using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Automation;

namespace Xiaoqi
{
    public partial class Desk
    {
        HomeStyle style;
        int shelf,chapter,storyIndex,albumSlot=-1;
        int recentMoment;
        void KeepMoment(int minute)
        {
            if(Age>=minute)recentMoment=minute;
        }
        string storyFrom="shop";
        static readonly string[] views={"成长","相册","布置","换装"};
        static readonly string[] scenes={"随时间","白天","黄昏","星空","书房","雨天"};
        static readonly string[] desks={"文献阅读","代码编程","实验记录","论文写作"};
        static readonly string[] photoPlaces={"窗台","庭院","书房"};
        int Age {get{return Math.Min(state.LifetimeMinutes,6000);}}
        int LastStory {get{return Story.Last(Age);}}
        int Place {get{return style.Backdrop(Age,state.LocalNow.Hour);}}
        int Furniture {get{return Age>=3300?style.Desk:0;}}
        int Decorations {get{return style.Settings(state);}}
        ImageSource landscape;
        string landscapeKey;
        ImageSource TimerLandscape()
        {
            if(Age<60 && Decorations==0)return Scene();
            string key=Age+"/"+Place+"/"+Furniture+"/"+Decorations;
            if(key!=landscapeKey)
            {
                landscape=JourneyArt.Draw(Age,Place,Furniture,0,0,1,128|Decorations);
                landscapeKey=key;
            }
            return landscape;
        }
        void Comfort()
        {
            pet=Cat(main,200,104,148,5,state.Equipped);
            Text(main,"今天，辛苦啦。",24,266,500,23,Ink,true,true);
            Text(main,"今天知道了一个行不通的方法，也算有收获呀。",24,315,500,16,Muted,false,true);
            Box(main,52,379,444,67,Mint,13);
            Text(main,"一起专注的 "+TimeSpent(state.ElapsedSeconds)+" 已经记好。",62,401,424,15,Green,true,true);
            ActionBtn(main,52,486,444,49,"回到本轮记录",()=>Go("home"),"back",true,16);
        }
        bool FinishedStory {get{return Age==6000;}}
        static string SpanLabel(int m)
        {
            if(m<60)return m+" 分钟";
            return m/60+" 小时"+(m%60==0?"":" "+m%60+" 分");
        }
        string UntilNext
        {
            get
            {
                if(FinishedStory)return "小满和你一起攒满了 100 小时";
                var next=Story.All[LastStory+1];
                return "再专注 "+SpanLabel(next.At-Age)+"，解锁「"+next.Title+"」";
            }
        }
        bool NewStory
        {
            get{return done && FocusTimer && LastStory>=0 &&
                state.LifetimeSeconds-state.ElapsedSeconds<Story.All[LastStory].At*60L;}
        }
        string JourneyBack
        {
            get
            {
                if(page=="moment")return storyFrom;
                if(page=="shop" && shelf==4)return "shop";
                if(page=="journey" || page=="graduate")return "shop";
                if(page=="ending")return "graduate";
                return page=="choices"?"stats":page=="hotkeys"?"settings":"home";
            }
        }
        string JourneyTitle
        {
            get
            {
                if(page=="journey")return "成长手册";
                if(page=="moment")return Story.Names[Story.All[storyIndex].Chapter];
                if(page=="ending")return "小满的信";
                if(page=="graduate")return "通关纪念";
                if(page=="comfort")return "小满陪你";
                return "想看手机";
            }
        }
        void BackPage()
        {
            if(page=="guide"){if(plans.Configured)Go("settings");else LeaveGuide(false);return;}
            if(page=="schedule"){firstSchedule=false;Go(scheduleBack);return;}
            if(page=="review"){ReturnFromReview();return;}
            if(page=="sounds"){Go("settings");return;}
            if(page=="shop" && shelf==4){ChangeShelf(previousShelf);return;}
            if(page=="ending"){ChangeShelf(0);return;}
            Go(JourneyBack);
        }
        static void Foot(Panel surface,double x,double y,double size,string ink)
        {
            var mark=new Canvas{Width=24,Height=24};
            foreach(var pos in new[]{new[]{1,7},new[]{6,2},new[]{13,2},new[]{18,7}})
                Put(mark,new Ellipse{Fill=B(ink)},pos[0],pos[1],5,6);
            Put(mark,new System.Windows.Shapes.Path{Data=Geometry.Parse("M4 18 Q4 15 9 11 Q12 8 15 11 Q20 15 20 18 Q20 23 14 21 Q12 20 10 21 Q4 23 4 18 Z"),Fill=B(ink)},0,0);
            Put(surface,new Viewbox{Child=mark,IsHitTestVisible=false},x,y,size,size);
        }
        static ImageBrush ArtPanel(Panel target,ImageSource source,double x,double y,double width,double height,double radius=14)
        {
            var border=Box(target,x,y,width,height,Soft,radius);
            var brush=new ImageBrush(source){Stretch=Stretch.UniformToFill};
            border.Background=brush;
            RenderOptions.SetBitmapScalingMode(border,BitmapScalingMode.NearestNeighbor);
            return brush;
        }
        ImageSource Picture(int minute,int place,int moment=0,double p=1)
        {
            return JourneyArt.Draw(minute,place,Furniture,state.Equipped,moment,p,Decorations);
        }
        void StampBadge(string caption)
        {
            double w=caption.Length*12+41;
            Box(main,36,67,w,29,"#E51A413B",14);
            Foot(main,46,73,16,"#FFE3AC");
            Text(main,caption,68,72,w-36,12,Paper,true);
        }
        void ChangeShelf(int target)
        {
            shelf=target;albumSlot=-1;
            if(page!="shop")Go("shop");else Render();
        }
        void OpenBook()
        {
            chapter=Story.ChapterAt(Age);
            if(LastStory>=0 && Story.Ends.Contains(Age))chapter=Story.All[LastStory].Chapter;
            Go("journey");
        }
        void ShowStory(int index)
        {
            if(index<0||index>LastStory)return;
            if(page!="moment")storyFrom=page=="journey"?"journey":"shop";
            if(index==Story.All.Length-1){Go("ending");return;}
            storyIndex=index;Go("moment");
        }
        void VisitReward()
        {
            shelf=0;albumSlot=-1;
            if(FinishedStory && !style.ReadEnding){Go("ending");return;}
            if(NewStory){ShowStory(LastStory);return;}
            Go("shop");
        }

        void Shop()
        {
            if(shelf==4){Checkout();return;}
            int picture=shelf==1 && albumSlot>=0?albumSlot:-1;
            var art=picture<0?Picture(Age,Place):AlbumImage(picture);
            var brush=ArtPanel(main,art,24,55,500,210);
            if(shelf==0 && recentMoment>0 && recentMoment<=Age)
            {
                int eventMinute=recentMoment;
                recentMoment=0;
                if(style.Motion)
                {
                    var s=Story.All[Story.Last(eventMinute)];
                    AnimateScene(3,p=>brush.ImageSource=Picture(Age,s.Place,eventMinute,p),()=>brush.ImageSource=art);
                }
            }
            StampBadge(picture<0?"Lv."+state.FocusLevel:"合影 "+(picture+1));
            if(picture<0)
            {
                Btn(main,24,55,500,210,new Canvas(),PlayAtHome,"点小满，看一段互动",Clear,Clear,14);
                var icon=style.Motion?"pause":"play";
                Btn(main,475,67,36,30,Icon(icon,15,Paper),()=>{style.Motion=!style.Motion;style.Save();Render();},
                    style.Motion?"关闭家园动效":"开启家园动效","#C71B403A","#F21B403A",14);
            }
            Box(main,24,279,500,42,Soft,12);
            for(int i=0;i<views.Length;i++)
            {
                int j=i;bool selected=i==shelf;
                string fg=selected?Paper:Muted;
                var b=Btn(main,28+123*i,283,123,34,Row(Icon(new[]{"start","album","settings","shirt"}[i],16,fg),Label(views[i],14,fg,true)),
                    ()=>ChangeShelf(j),views[i],selected?Green:Clear,selected?Green:"#E0EDE5",9);
                AutomationProperties.SetName(b,views[i]);
            }
            if(shelf==0)JourneySummary();
            else if(shelf==1)Album();
            else if(shelf==2)Furnish();
            else Wardrobe();
            if(style.Failed)
            {
                Box(main,24,559,500,44,"#FFF0DA",10);
                Text(main,"家园偏好未能保存，请检查本地文件权限。",33,570,478,14,"#834015",true,true);
            }
        }
        void JourneySummary()
        {
            int ch=Story.ChapterAt(Age),stamps=Age/60;
            Text(main,"小满与你的100小时",25,338,300,20,Ink,true);
            Text(main,"累计 "+SpanLabel(state.LifetimeMinutes),308,344,214,14,Green,true).TextAlignment=TextAlignment.Right;
            Box(main,24,378,500,7,"#E7EEE8",4);
            Box(main,24,378,Math.Max(2,500*Age/6000.0),7,Green,4);
            for(int i=0;i<4;i++)
            {
                double x=24+Story.Ends[i]/12.0;
                Box(main,x-5,376,11,11,Age>=Story.Ends[i]?Green:Paper,6,Age>=Story.Ends[i]?Green:"#AEC6B9");
            }
            Text(main,FinishedStory?"五章完成  ·  一起走过的路":"第"+"一二三四五"[ch]+"章  ·  "+Story.Names[ch],25,399,260,15,Ink,true);
            Text(main,"爪印  "+stamps+" / 100",378,400,145,13,Muted,true).TextAlignment=TextAlignment.Right;
            var latest=LastStory<0?null:Story.All[LastStory];
            var box=Box(main,24,438,500,90,Mint,14);
            box.IsHitTestVisible=false;
            for(int i=0;i<10;i++)Foot(main,40+i*22,453,16,i<(stamps==100?10:stamps%10)?Green:"#B5D6C7");
            Text(main,FinishedStory?"最后的合影已收藏":"下一枚还差 "+SpanLabel(60-Age%60),258,451,249,13,Muted).TextAlignment=TextAlignment.Right;
            if(FinishedStory)
            {
                var offer=new CollectionOffer(state);
                Text(main,CollectionProgress(offer),39,485,308,15,Green,true);
                if(offer.Missing.Length>0)CollectionButton(offer,474);
            }
            else Text(main,UntilNext,39,485,470,15,Green,true);
            ActionBtn(main,24,550,206,48,"成长手册",OpenBook,"list",false,15);
            if(latest==null)
                ActionBtn(main,244,550,280,48,"去计时器",()=>Go("home"),"play",true,15);
            else if(FinishedStory)
                ActionBtn(main,244,550,280,48,style.ReadEnding?"通关纪念":"和小满一起拆信",()=>Go(style.ReadEnding?"graduate":"ending"),"letter",true,15);
            else
                ActionBtn(main,244,550,280,48,"看看"+latest.Title,()=>ShowStory(LastStory),"play",true,15);
        }
        void ChapterList()
        {
            Text(main,"小满与你的100小时",24,61,298,20,Ink,true);
            Text(main,"故事  "+(LastStory+1)+" / "+Story.All.Length,342,68,180,13,Green,true).TextAlignment=TextAlignment.Right;
            for(int i=0;i<5;i++)
            {
                int n=i;bool chosen=chapter==i;
                string title="第"+"一二三四五"[i]+"章";
                var key=Btn(main,24+i*101,107,96,34,Label(title,14,chosen?Paper:Green,true),()=>{chapter=n;Render();},title,
                    chosen?Green:Soft,chosen?Green:Mint,9);
                key.ToolTip=Story.Names[n];
            }
            int start=chapter==0?0:Story.Ends[chapter-1];
            Text(main,Story.Names[chapter],24,158,248,17,Ink,true);
            Text(main,start/60+" – "+Story.Ends[chapter]/60+" 小时",307,160,215,14,Muted).TextAlignment=TextAlignment.Right;
            int[] ids=Enumerable.Range(0,Story.All.Length).Where(i=>Story.All[i].Chapter==chapter).ToArray();
            double step=Math.Min(69,416.0/ids.Length);
            for(int i=0;i<ids.Length;i++)
            {
                int index=ids[i];var s=Story.All[index];bool unlocked=index<=LastStory;
                bool next=index==LastStory+1;
                double y=191+i*step;
                var row=new Canvas{Width=496,Height=step-4,IsHitTestVisible=false};
                double mid=(step-4)/2;
                if(unlocked)Foot(row,13,mid-9,18,Green);else Put(row,Icon(next?"clock":"lock",16,next?Gold:Muted),14,mid-8);
                Text(row,s.When,41,mid-10,81,13,unlocked?Green:Muted,true);
                Text(row,s.Title,132,mid-11,191,15,unlocked?Ink:Muted,true);
                Text(row,unlocked?(s.At==6000?"拆信":"回看"):next?"还差 "+SpanLabel(s.At-Age):"待解锁",299,mid-10,162,13,
                    unlocked?Green:next?Gold:Muted,unlocked).TextAlignment=TextAlignment.Right;
                if(unlocked)Put(row,Icon("arrow",15,Green),468,mid-7);
                if(unlocked)Btn(main,24,y,500,step-4,row,()=>ShowStory(index),"回看"+s.Title,i%2==0?Soft:Paper,Mint,10);
                else {Box(main,24,y,500,step-4,next?"#FFF5E3":Soft,10);Put(main,row,26,y);}
            }
        }

        // Story motion lives only on the requested screen. Never autoplay over the timer.
        DispatcherTimer storyboard;
        Func<double,bool> updateFrame;
        void StopScene()
        {
            if(storyboard!=null){storyboard.Stop();storyboard=null;}
            updateFrame=null;
        }
        void AnimateScene(double seconds,Action<double> draw,Action complete)
        {
            StopScene();
            if(!style.Motion){draw(1);if(complete!=null)complete();return;}
            double time=0;
            updateFrame=delta=>{
                time+=delta;
                draw(Math.Min(1,time/seconds));
                if(time<seconds)return true;
                StopScene();if(complete!=null)complete();return false;
            };
            draw(0);
            if(testing)return;
            var running=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(84)};
            storyboard=running;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            running.Tick+=(s,e)=>{
                if(storyboard!=running){running.Stop();return;}
                double delta=clock.Elapsed.TotalSeconds;clock.Restart();
                if(!full.IsVisible || full.WindowState==WindowState.Minimized || Capturing || SnipOutput.IsSaving)return;
                if(updateFrame!=null)updateFrame(Math.Min(.25,delta));
            };
            running.Start();
        }
        void PlayAtHome()
        {
            int id=LastStory;
            if(id<0){OpenBook();return;}
            if(FinishedStory){Go(style.ReadEnding?"graduate":"ending");return;}
            ShowStory(id);
        }
        void StoryScreen()
        {
            var s=Story.All[storyIndex];
            var art=ArtPanel(main,Picture(s.At,s.Place,s.At),24,55,500,210);
            StampBadge(s.When);
            Action replay=()=>AnimateScene(3,p=>art.ImageSource=Picture(s.At,s.Place,s.At,p),null);
            Btn(main,24,55,500,210,new Canvas(),replay,"重看小满的动作",Clear,Clear);
            Text(main,s.Title,24,286,325,21,Ink,true);
            ActionBtn(main,391,282,133,37,style.Motion?"再看一次":"开启动效",()=>{
                if(!style.Motion){style.Motion=true;style.Save();Render();} else replay();
            },"rotate",false,14,Mint,Green);
            Box(main,24,338,500,59,Mint,14);
            Text(main,"「"+s.Line+"」",35,355,478,16,Green,true,true);
            var info=Text(main,s.Description,26,416,496,15,Muted);
            info.TextWrapping=TextWrapping.Wrap;info.MaxHeight=54;
            int t=s.At;
            if(t==240 || t==3900 || t==5700)
            {
                int pick=t==240?style.Leaf:t==3900?style.Sleep:style.Photo;
                ChoiceBar(482,t==240?new[]{"嫩绿","金黄","珊瑚红"}:t==3900?new[]{"趴成猫饼","蜷成一团","露出小脚"}:photoPlaces,pick,n=>{
                    if(t==240)style.Leaf=n;else if(t==3900)style.Sleep=n;else style.Photo=n;
                    style.Save();Render();
                });
            }
            else if(t==4200)
                ChoiceBar(482,new[]{"水壶","叶片书签","小灯"},-1,n=>ShowStory(Story.Last(new[]{180,240,1260}[n])));
            else if(t==1800)ActionBtn(main,24,482,500,39,"去衣柜戴眼镜",()=>ChangeShelf(3),"shirt",false,14,Mint,Green);
            else if(t==3300 || t==1080 || t==3000 || t==3600 || t==1440)
                ActionBtn(main,24,482,500,39,"去布置家园",()=>ChangeShelf(2),"settings",false,14,Mint,Green);
            else if(Story.Ends.Contains(t)||t==4800)
                ActionBtn(main,24,482,500,39,"打开相册",()=>ChangeShelf(1),"album",false,14,Mint,Green);
            else Text(main,storyIndex<LastStory?"下一段  ·  "+Story.All[storyIndex+1].Title:UntilNext,24,493,500,14,Green,true);
            ActionBtn(main,24,550,219,48,"成长手册",()=>{chapter=s.Chapter;Go("journey");},"list");
            if(storyIndex<LastStory)
                ActionBtn(main,257,550,267,48,"下一段故事",()=>ShowStory(storyIndex+1),"arrow",true,15);
            else ActionBtn(main,257,550,267,48,"回到小满的家",()=>ChangeShelf(0),"back",true,15);
            replay();
        }
        void ChoiceBar(double y,string[] labels,int current,Action<int> pick)
        {
            double w=(500.0-7*(labels.Length-1))/labels.Length;
            for(int i=0;i<labels.Length;i++)
            {
                int n=i;
                ActionBtn(main,24+i*(w+7),y,w,38,labels[i],()=>pick(n),i==current?"check":null,i==current,14);
            }
        }
    }
}
