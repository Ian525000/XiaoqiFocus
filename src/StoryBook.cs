using System;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace Xiaoqi
{
    // All milestones follow the settled lifetime counter. No separate XP or per-click claims.
    internal sealed class Story
    {
        internal readonly int At;
        internal readonly string Title,Line,Description;
        Story(int minute,string title,string line,string description)
        {
            At=minute;Title=title;Line=line;Description=description;
        }
        internal string When {get{return At<60?At+" 分钟":At/60+" 小时";}}
        internal int Chapter {get{return ChapterAt(At-1);}}
        internal int Place {get{return At>=3000?At==3600?4:3:At>=1440?2:At>=1080?1:0;}}
        internal static readonly int[] Ends={360,1440,3000,4500,6000};
        internal static readonly string[] Names={"初次相遇","我们的小院","科研搭子","我们的书房","小满的秘密"};
        internal static readonly string[] Photos={"窗台开花了","一起看过的夜空","书桌的一半","并排坐","从两分钟开始"};
        internal static int ChapterAt(int minutes)
        {
            int i=0;
            while(i<4 && minutes>=Ends[i])i++;
            return i;
        }
        internal static int Last(int minutes)
        {
            int i=All.Length-1;
            while(i>=0 && All[i].At>minutes)i--;
            return i;
        }
        internal static readonly Story[] All={
            new Story(2,"两分钟的纸条","这张先借我用用。","小满把写着「02:00」的纸条对折，藏进了爪子下面。"),
            new Story(25,"歪歪的爪印","盖歪了一点。","相册扉页有一枚歪爪印。从第一个小时起，每小时再留一枚。"),
            new Story(60,"第一盆花","嗯，这下稳了。","花盆总是晃，小满把那张纸条垫了进去。仔细看，纸角还露在外面。"),
            new Story(120,"窗边的坐垫","你写你的，我在这儿。","第二盆花旁边刚好能放一张小坐垫。小满挑了个最暖和的位置。"),
            new Story(180,"第一次浇花","……鼻子也浇到了。","第三盆花开了。小满第一次拎起水壶，先给自己的鼻尖浇了点水。"),
            new Story(240,"叶片书签","先读到这里也行。","从第四盆花旁捡起一片叶子。选一种颜色，往后也会留在相框里。"),
            new Story(300,"守着便签打盹","这页我替你看着。","等 AI 时，写下「回来先做」的第一步，小满会抱着便签等你。"),
            new Story(360,"窗台开花了","小声点，它停下来了。","六盆花都开了。蝴蝶停在小满耳朵上，第一张照片收入相册。"),
            new Story(540,"回家的小路","走吧，接着刚才那一句。","沿着石子路，小满留下了一串回到书桌的脚印。"),
            new Story(720,"树下秋千","这边还坐得下。","秋千停在树荫下。歇一会儿，小满给你让出半边座位。"),
            new Story(900,"一阵风","肩膀也放个小假吧。","风铃摆动，小满伸展前爪。等 AI 的时候也可以点气泡，一起呼吸。"),
            new Story(1080,"小屋亮灯了","回来就看得见家了。","小满够到了灯绳。现在可以在「布置」里选黄昏，也可以随时间换景。"),
            new Story(1260,"萤火虫小灯","该放它回院子啦。","小满打开盖子，小灯里的星星飞出去了。"),
            new Story(1440,"一起看过的夜空","你看，像不像我？","星星连成一对猫耳朵。解锁星空庭院和第二张合影。"),
            new Story(1620,"黄铜便签夹","夹好了，先写这一段。","临时想起的事可以先放进暂存箱，小满会替你夹好纸条。"),
            new Story(1800,"小满的眼镜","刚才那页……我再看看。","小满读起了论文。书好像拿倒了？眼镜已放进衣柜。"),
            new Story(2100,"图纸筒","两张摆一起，好找多了。","小满在核对两张示意图。你也可以把截图贴在桌边对照。"),
            new Story(2400,"纸飞机","这一页还在，明天接着改。","小满压住待改的那一页，把旁边的废纸折成了一架飞机。"),
            new Story(2700,"桌边信箱","这是刚才的你留的。","等 AI 前记下想核对的细节，回来时小满把原话递给你。"),
            new Story(3000,"书桌的一半","这半边光好，给你。","小满把书挪到自己那一边。解锁窗边书房，第三张照片收入相册。"),
            new Story(3300,"你的科研桌","最近，桌上常放什么？","到「布置」里试试四种书桌。阅读、编程、实验和写作都能随时换。"),
            new Story(3600,"窗外有雨","等雨停，还是先看一会儿？","小满在窗上画了一朵花。现在可以给书房换上雨景了。"),
            new Story(3900,"三种睡姿","你敲键盘的声音，挺好睡的。","猫饼、蜷成一团、露出一只脚。选个喜欢的姿势吧。"),
            new Story(4200,"旧物架","这个壶，我现在用得可熟了。","水壶、书签和小灯都在这里。点一件旧物，看看它第一次出现的样子。"),
            new Story(4500,"并排坐","椅子归你，箱子归我。","第二把椅子到了，小满却钻进了纸箱。第四张合影收入相册。"),
            new Story(4800,"照片墙","还差一张我们俩的。","四张照片，五个夹子。去相册换个排列顺序，最后一格先空着。"),
            new Story(5100,"压花相框","你还记得它原来在哪儿吗？","第 4 小时夹进书里的那片叶子，今天装进了相框。"),
            new Story(5400,"旧花盆的新托盘","这张纸还在呀。","小满摸了摸第一盆花下面露出来的纸角。你能看清那两个数字吗？"),
            new Story(5700,"合影试拍","等一下，我还没坐好！","第一张只拍到了尾巴。挑一个喜欢的背景，等最后一张合影。"),
            new Story(5940,"一封信","下次回来再拆也行。","信封上的爪印有点歪。小满把它放在第一盆花旁边。"),
            new Story(6000,"从两分钟开始","这回，纸条还给你。","星花披肩已收入衣柜。信、合影和走过的每一段路，都能回来再看。")
        };
    }

    // Never duplicate task text, rewards, totals or private screenshots in this profile.
    internal sealed class HomeStyle
    {
        internal int Scene=-1,Desk,Leaf,Sleep,Photo=1,Order;
        internal bool Motion=true,Rug,Tea,ReadEnding,Failed;
        readonly string file;
        bool preserve;
        internal HomeStyle(string directory)
        {
            file=Path.Combine(directory,"journey.xml");
            if(!File.Exists(file))return;
            try
            {
                XElement data;
                using(var reader=XmlReader.Create(file,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4096}))
                    data=XElement.Load(reader);
                if(data.Name!="Home" || (int)data.Attribute("version")!=1)throw new InvalidDataException();
                Scene=Number(data,"scene",-1,4);Desk=Number(data,"desk",0,3);
                Leaf=Number(data,"leaf",0,2);Sleep=Number(data,"sleep",0,2);
                Photo=Number(data,"photo",0,2);Order=Number(data,"order",0,3);
                Motion=(bool)data.Attribute("motion");Rug=(bool)data.Attribute("rug");
                Tea=(bool)data.Attribute("tea");ReadEnding=(bool)data.Attribute("read");
            }
            catch(Exception)
            {
                Scene=-1;Desk=Leaf=Sleep=Order=0;Photo=1;Motion=true;
                Rug=Tea=ReadEnding=false;Failed=preserve=true;
            }
        }
        static int Number(XElement data,string key,int lo,int hi)
        {
            int value=(int)data.Attribute(key);
            if(value<lo || value>hi)throw new InvalidDataException();
            return value;
        }
        internal void Save()
        {
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var xml=new XElement("Home",new XAttribute("version",1),new XAttribute("scene",Scene),
                    new XAttribute("desk",Desk),new XAttribute("leaf",Leaf),new XAttribute("sleep",Sleep),
                    new XAttribute("photo",Photo),new XAttribute("order",Order),new XAttribute("motion",Motion),
                    new XAttribute("rug",Rug),new XAttribute("tea",Tea),new XAttribute("read",ReadEnding));
                using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {xml.Save(output);output.Flush(true);}
                if(File.Exists(file))File.Replace(tmp,file,preserve?file+".bad-"+Guid.NewGuid().ToString("N"):null);
                else File.Move(tmp,file);
                Failed=preserve=false;
            }
            catch(Exception){Failed=true;}
            finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        internal static readonly int[] SceneAt={0,1080,1440,3000,3600};
        internal int Backdrop(int minutes,int hour)
        {
            if(Scene>=0 && Scene<=4 && minutes>=SceneAt[Scene])return Scene;
            if((hour>=20||hour<6)&&minutes>=1440)return 2;
            if(hour>=17&&minutes>=1080)return 1;
            return 0;
        }
        internal int Settings(Engine e)
        {
            int m=e.LifetimeMinutes;
            return (m>=240?Leaf:0)|(m>=3900?Sleep<<2:0)|(Rug && e.Owned.Contains(10)?16:0)|(Tea && e.Owned.Contains(11)?32:0)|(m>=4800?Order<<8:0);
        }
    }
}
