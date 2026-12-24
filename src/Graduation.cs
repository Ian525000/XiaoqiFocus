using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Xiaoqi
{
    public partial class Desk
    {
        // The letter is opened on demand. A new round, a screenshot or a hidden
        // window must never be blocked by the last few seconds of the story.
        void Ending()
        {
            if(!FinishedStory){Go("shop");return;}
            var art=ArtPanel(main,null,24,55,500,210);
            var dim=Box(main,24,55,500,210,"#12342C",14);
            dim.IsHitTestVisible=false;
            Box(main,36,67,119,29,"#DE193D37",15);
            Foot(main,46,73,16,"#FFE3AC");
            var moment=Text(main,"",68,72,84,12,Paper,true);
            if(style.Motion)ActionBtn(main,415,67,97,30,"关闭动效",()=>{
                style.Motion=false;style.Save();Render();
            },"pause",false,12,"#F2FFFFFF",Ink);

            var edges=new[]{0,4,9,13,18};
            var bars=new Border[4];
            for(int i=0;i<bars.Length;i++)
            {
                double x=24+20*edges[i]+5*i,w=(edges[i+1]-edges[i])*20;
                Box(main,x,284,w,5,LineColor,3);
                bars[i]=Box(main,x,284,0,5,Green,3);
            }
            var elapsed=Text(main,"",402,275,121,14,Muted,true);
            elapsed.TextAlignment=TextAlignment.Right;

            // A single sheet of stationery. Keep all prior lines legible as the
            // letter unfolds, and leave the last frame up until the reader is done.
            Box(main,24,310,500,214,"#FFFAEC",15,"#ECDEC0");
            Put(main,Icon("letter",19,Gold),46,330);
            Text(main,"写给一直陪着我的你",74,326,260,16,Gold,true);
            Text(main,"小满的来信",382,329,120,13,Gold).TextAlignment=TextAlignment.Right;
            Box(main,46,359,456,1,"#EEE1C5");
            var lines=new[]{
                Text(main,"还记得吗？那天，我们只打算先做两分钟。",46,373,456,16,Ink),
                Text(main,"有时你会走神，可你一次次回来了。",46,400,456,16,Ink),
                Text(main,"你忙着写，我就悄悄地在信纸上盖爪印。",46,427,456,16,Ink),
                Text(main,"后来，我们一起攒下了 100 个小时。",46,454,456,17,Green,true),
                Text(main,"谢谢你，陪我长大。    小满",226,487,249,14,Gold,true)
            };
            lines[4].TextAlignment=TextAlignment.Right;
            var signature=new Canvas{Width=21,Height=21,RenderTransformOrigin=new Point(.5,.5),
                RenderTransform=new RotateTransform(-14)};
            Foot(signature,0,0,21,"#C89545");Put(main,signature,481,487);
            var reveal=new[]{0,4,9,13,15.3};
            int[] chapters={360,720,1080,1440,4500};
            int[] light={0,0,1,2,3};
            string[] captions={"窗台开花了","树下秋千","小屋亮灯了","星空庭院","并排坐"};
            Action<double> draw=p=>{
                double t=p*18,fade=0;
                if(t<4)
                {
                    art.ImageSource=JourneyArt.Draw(2,0,0,0,2,t/4,0);
                    moment.Text="最初两分钟";
                }
                else if(t<9)
                {
                    int i=(int)(t-4),at=chapters[i];
                    art.ImageSource=Picture(at,light[i],at,t-4-i);
                    moment.Text=captions[i];
                }
                else
                {
                    art.ImageSource=Picture(6000,3,6000,Math.Min(1,(t-9)/4));
                    moment.Text=t<13?"一百枚爪印":"从两分钟开始";
                }
                if(t<.65)fade=.45*(1-t/.65);
                for(int i=0;i<bars.Length;i++)
                {
                    double part=Math.Max(0,Math.Min(edges[i+1]-edges[i],t-edges[i]));
                    bars[i].Width=part*20;
                    if(i==1||i==2)fade=Math.Max(fade,.34*(1-Math.Abs(t-edges[i])/.23));
                }
                dim.Opacity=fade;
                for(int i=0;i<lines.Length;i++)
                    lines[i].Opacity=Math.Max(0,Math.Min(1,(t-reveal[i])/.75));
                signature.Opacity=lines[4].Opacity;
                elapsed.Text=t>=18?"读完了":Countdown((int)t)+"  /  00:18";
            };
            var skip=ActionBtn(main,24,549,142,48,"跳过动画",()=>{StopScene();draw(1);},
                "down",false,14,Soft,Muted);
            var later=ActionBtn(main,24,549,142,48,"稍后再看",()=>ChangeShelf(0),"back",false,14);
            Action finish=()=>{
                skip.Visibility=Visibility.Collapsed;
                later.Visibility=Visibility.Visible;
            };
            skip.Click+=(s,e)=>finish();
            Action play=()=>{
                skip.Visibility=Visibility.Visible;
                later.Visibility=Visibility.Collapsed;
                AnimateScene(18,draw,finish);
            };
            ActionBtn(main,176,549,146,48,style.Motion?"重播结局":"开启动效",()=>{
                if(!style.Motion){style.Motion=true;style.Save();Render();}else play();
            },"rotate",false,14,Mint,Green);
            ActionBtn(main,332,549,192,48,"拍一张吧",ShowGraduation,"album",true,15);
            play();
        }

        bool firstPhotograph;
        void ShowGraduation()
        {
            if(!FinishedStory){Go("shop");return;}
            style.ReadEnding=true;
            style.Save();
            firstPhotograph=true;
            try{Go("graduate");}finally{firstPhotograph=false;}
        }

        // Optional date and day count belong only to this preview. Reset on exit.
        // No profile write, camera access or clipboard operation is involved.
        void Graduation()
        {
            if(!FinishedStory){Go("shop");return;}
            bool includeDays=false,includeDate=false;
            var controls=new List<Button>();
            string date=state.HundredDate.HasValue?state.HundredDate.Value.ToString("yyyy.MM.dd",CultureInfo.InvariantCulture):"";
            Text(main,"从两分钟开始",24,59,273,21,Ink,true);
            Text(main,date.Length==0?"五章已完成":"通关于  "+date,300,66,224,14,Muted,true).TextAlignment=TextAlignment.Right;

            var preview=Put(main,new Image{Stretch=Stretch.Uniform},24,102,300,400);
            RenderOptions.SetBitmapScalingMode(preview,BitmapScalingMode.HighQuality);
            AutomationProperties.SetName(preview,"小满与你的 100 小时纪念卡预览");
            var stage=new Canvas{Width=1080,Height=1440};
            var livePhoto=CardPhotograph(stage,null);
            var overlay=Put(main,new Viewbox{Child=stage,IsHitTestVisible=false},24,102,300,400);
            var shutter=Box(main,24,102,300,400,"#FFFFFC",5);
            shutter.IsHitTestVisible=false;
            shutter.Opacity=0;
            Text(main,"选一个合影地点",346,105,177,16,Ink,true);
            Box(main,345,275,178,1,LineColor);
            Text(main,"纪念卡选项",346,291,178,15,Ink,true);
            Text(main,"专注天数",346,334,130,14,Muted);
            Text(main,"通关日期",346,375,130,14,Muted);
            Box(main,345,419,178,1,LineColor);
            Text(main,"合影已收入相册",346,429,178,13,Green,true);
            var tip=Text(main,"",24,515,500,13,Muted,false,true);
            Action<string> message=value=>{
                tip.Text=style.Failed?"家园偏好没有保存，请检查本机存储空间。":value;
                tip.Foreground=B(style.Failed?"#8B4E17":Muted);
            };
            Action snap=()=>{
                // Animate only the small illustration. The printable card below
                // always contains the completed pose, even if saved mid-shot.
                int scene=new[]{0,2,3}[style.Photo];
                AnimateScene(1.6,p=>{
                    if(p<.78)
                    {
                        overlay.Visibility=Visibility.Visible;
                        livePhoto.ImageSource=Picture(6000,scene,-1,p/.78);
                        shutter.Opacity=0;
                    }
                    else
                    {
                        overlay.Visibility=Visibility.Collapsed;
                        double remaining=(1-p)/.22;
                        shutter.Opacity=.64*remaining*remaining;
                    }
                },null);
            };
            Action refresh=null;
            refresh=()=>{
                StopScene();shutter.Opacity=0;overlay.Visibility=Visibility.Collapsed;
                foreach(var control in controls)main.Children.Remove(control);
                controls.Clear();
                for(int i=0;i<photoPlaces.Length;i++)
                {
                    int place=i;
                    bool selected=style.Photo==i;
                    controls.Add(ActionBtn(main,345,140+44*i,179,37,photoPlaces[i],()=>{
                        style.Photo=place;style.Save();refresh();snap();
                        message("已把"+photoPlaces[place]+"合影放进小满的相册。");
                    },selected?"check":null,selected,14));
                }
                controls.Add(Toggle(main,480,328,includeDays,"印上专注天数",v=>{
                    includeDays=v;refresh();
                }));
                var when=Toggle(main,480,369,includeDate,"印上通关日期",v=>{
                    includeDate=v;refresh();
                });
                when.IsEnabled=date.Length>0;
                controls.Add(when);
                preview.Source=includeDate?ComposeMemoryCard(includeDays,date):MemoryCard(includeDays);
                message("只在你选择保存时导出 PNG，卡片里没有任务和便签。");
            };
            ActionBtn(main,345,460,179,42,"重拍合影",()=>{
                snap();message("新合影已放进小满的相册。");
            },"album",false,14,Mint,Green);
            ActionBtn(main,24,550,143,48,"重看结局",()=>Go("ending"),"rotate",false,14);
            ActionBtn(main,177,550,143,48,"回到首页",()=>Go("home"),"back",false,14);
            ActionBtn(main,330,550,194,48,"保存纪念卡",()=>{
                if(testing || SnipOutput.IsSaving)return;
                var card=preview.Source as BitmapSource;
                if(card==null)return;
                bool saved;
                try{saved=SnipOutput.Save(full,card,"另存纪念卡","小满纪念卡");}
                catch(Exception)
                {
                    tip.Text="纪念卡没有保存，请换个位置再试。";
                    tip.Foreground=B("#98411D");
                    return;
                }
                message(saved?"已在本机保存 1080 × 1440 的 PNG 纪念卡。":"已取消保存，合影仍在相册中。");
            },"down",true,15);
            refresh();
            if(firstPhotograph)snap();
        }

        BitmapSource MemoryCard(bool includeDays)
        {
            return ComposeMemoryCard(includeDays,"");
        }

        static ImageBrush CardPhotograph(Canvas sheet,ImageSource picture)
        {
            var image=ArtPanel(sheet,picture,70,160,940,395,14);
            for(int i=0;i<2;i++)
            {
                var tape=Box(sheet,i==0?94:828,145,156,45,"#DEEAD69C",2);
                tape.RenderTransformOrigin=new Point(.5,.5);
                tape.RenderTransform=new RotateTransform(i==0?-12:12);
            }
            return image;
        }

        // Render at 3:4 directly to a new surface. The only image is the illustrated
        // room from the album; the desktop and on-screen UI are never sampled.
        BitmapSource ComposeMemoryCard(bool includeDays,string date)
        {
            if(!FinishedStory)throw new InvalidOperationException("还未完成 100 小时专注挑战。");
            const string pine="#105344",paper="#FFFAED",sun="#C28338",teal="#23735B";
            var c=new Canvas{Width=1080,Height=1440,Background=B(pine),ClipToBounds=true};
            Box(c,24,24,1032,1392,paper,39);
            Box(c,42,42,996,1356,Clear,26,"#D7C69A");
            Foot(c,78,77,48,teal);
            Text(c,"小憩专注",142,73,420,38,pine,true);
            Text(c,"五章通关纪念",659,81,345,30,"#816038",true).TextAlignment=TextAlignment.Right;
            CardPhotograph(c,AlbumImage(4));
            Text(c,"和小满一起专注了",86,624,568,48,pine,true);
            var hours=Text(c,"100",72,658,436,214,pine,true);
            hours.FontFamily=Digits;
            Text(c,"小时",464,840,153,59,pine,true);
            // A hundred prints, in rows of ten. The very first one is crooked.
            for(int i=0;i<100;i++)
            {
                Foot(c,667+i%10*33,611+i/10*33,25,i==0||i==99?sun:i%10==9?"#63A081":teal);
                if(i==0)
                {
                    var paw=(FrameworkElement)c.Children[c.Children.Count-1];
                    paw.RenderTransformOrigin=new Point(.5,.5);paw.RenderTransform=new RotateTransform(-23);
                }
            }
            Box(c,83,986,914,2,"#D6C79E");
            Text(c,"那天，我们只打算先做两分钟。",55,1030,970,53,pine,true,true);
            Text(c,"谢谢你，陪我长大。   —— 小满",55,1120,970,36,"#765839",false,true);
            for(int i=0;i<38;i++)Box(c,78+i*24.6,1224,12,3,"#C6B88E",1);
            foreach(double x in new[]{-6.0,1026.0})
                Put(c,new Ellipse{Width=60,Height=60,Fill=B(pine)},x,1196);
            Text(c,"从两分钟开始",85,1284,420,38,pine,true);
            string note=includeDays?"专注 "+state.FocusDays+" 天":"";
            if(date.Length>0)note+=(note.Length>0?"   ·   ":"")+date;
            if(note.Length==0)note="小满的相册    05 / 05";
            Text(c,note,451,1291,545,32,teal,true).TextAlignment=TextAlignment.Right;

            c.Measure(new Size(c.Width,c.Height));
            c.Arrange(new Rect(0,0,c.Width,c.Height));
            c.UpdateLayout();
            var output=new RenderTargetBitmap(1080,1440,96,96,PixelFormats.Pbgra32);
            output.Render(c);output.Freeze();
            return output;
        }
    }
}
