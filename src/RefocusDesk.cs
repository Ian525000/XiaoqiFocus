using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xiaoqi
{
    public partial class Desk
    {
        public sealed partial class Exercise
        {
            static readonly string[] DeskNames={"咖啡杯","笔记本","盆栽","耳机","闹钟"};
            static readonly string[] DeskPlaces={"左上角","上排中间","右上角","左下角","下排中间","右下角"};

            // The sixth place stays empty. Only the chosen object moves to it.
            internal static Exercise ChangedDesk(Action done,Action close)
            {
                var game=new Exercise("谁动了书桌",close);
                var view=game.View;
                var hint=Text(view,"记住桌上五件物品的位置",0,42,348,15,Green,true,true);
                DrawTable(view);
                int[] slots={0,1,2,3,4,5};
                for(int i=5;i>0;i--)
                {
                    int j=shuffle.Next(i+1),tmp=slots[i];
                    slots[i]=slots[j];slots[j]=tmp;
                }
                int changed=shuffle.Next(5),mistakes=0;
                double elapsed=0,coverAt=6;
                bool asking=false;
                var answer=Put(view,new Canvas{Visibility=Visibility.Hidden},6,256,336,44);
                Box(answer,0,0,336,44,Mint,12);
                Cat(answer,7,1,40,3,0);
                var note=Text(answer,"想一想，空出来的位置原来放着什么？",53,11,280,13,Green);
                var objects=new Button[5];
                for(int i=0;i<objects.Length;i++)
                {
                    int index=i;
                    var content=new Canvas{Width=72,Height=70};
                    Box(content,11,59,50,8,"#2A8A3F26",4);
                    Box(content,18,60,36,5,"#278A3F26",2);
                    var art=DeskImage(DeskSprites[i],3);
                    Put(content,art,(72-art.Width)/2,62-art.Height);
                    var button=Btn(view,0,0,88,76,content,()=>{
                        if(game.finished || !asking)return;
                        if(index==changed){game.Finish(done);return;}
                        mistakes++;
                        note.Text=mistakes==1?DeskNames[index]+"没动。回想一下"+DeskPlaces[slots[changed]]+"。":
                            "小提示，去"+DeskPlaces[slots[5]]+"找找。";
                    },DeskNames[i],Clear,"#77FFF8DE",12);
                    SetDeskPlace(button,slots[i]);
                    button.IsHitTestVisible=button.Focusable=false;
                    objects[i]=button;
                }
                var remaining=Text(view,"",10,260,198,13,Muted);
                var track=Box(view,10,286,198,5,Soft,2);
                var progress=Box(view,10,286,198,5,"#62AF95",2);
                var ready=ActionBtn(view,225,258,117,40,"记好了",()=>{
                    if(game.finished || elapsed>=coverAt)return;
                    coverAt=elapsed;game.Update(elapsed);
                },"check",false,14,Mint,Green);

                var cover=Put(view,new Canvas{ClipToBounds=true,Visibility=Visibility.Hidden},6,72,336,177);
                Box(cover,0,0,336,177,"#FFF3D6",13);
                Cat(cover,106,-4,147,3,0);
                var tail=DeskImage(DeskTail,10);
                Put(cover,tail,0,48);
                game.drawStep=seconds=>{
                    if(asking || game.finished)return;
                    elapsed=seconds;
                    if(seconds<coverAt)
                    {
                        remaining.Text="小满要动爪啦  ·  "+(int)Math.Ceiling(coverAt-seconds)+" 秒";
                        progress.Width=198*(coverAt-seconds)/6;
                        return;
                    }
                    ready.Visibility=remaining.Visibility=progress.Visibility=track.Visibility=Visibility.Hidden;
                    double phase=seconds-coverAt;
                    if(phase<1)
                    {
                        hint.Text="小满的尾巴扫过来了！";
                        cover.Visibility=Visibility.Visible;
                        Canvas.SetLeft(tail,-62+phase*136);
                        return;
                    }
                    SetDeskPlace(objects[changed],slots[5]);
                    foreach(var button in objects)button.IsHitTestVisible=button.Focusable=true;
                    asking=true;
                    hint.Text="点一下换了位置的物品";
                    cover.Visibility=Visibility.Hidden;
                    answer.Visibility=Visibility.Visible;
                };
                game.Update(0);
                return game;
            }

            static void SetDeskPlace(Button item,int slot)
            {
                Canvas.SetLeft(item,23+(slot%3)*107);
                Canvas.SetTop(item,79+(slot/3)*77);
            }

            static void DrawTable(Canvas view)
            {
                Box(view,6,72,336,177,"#A76246",13);
                Box(view,8,74,332,171,"#D58F58",11);
                Box(view,8,74,332,165,"#FFE9B7",11);
                Box(view,9,77,330,160,"#FAD29C",10);
                for(int i=0;i<4;i++)
                {
                    int y=78+i*40;
                    if(i>0)
                    {
                        Box(view,10,y-1,328,1,"#ECB581");
                        Box(view,10,y,328,1,"#FFE3AF");
                    }
                    for(int k=0;k<5;k++)
                    {
                        int x=15+63*k+((i*17+k*7)%20),top=y+6+((i*13+k*17)%22);
                        Box(view,x,top,29,2,"#EEBE89",1);
                        Box(view,x+9,top+4,31,2,"#FFE1AB",1);
                    }
                }
                Box(view,20,241,308,2,"#EEAC6B");
            }

            // A tiny palette shared across the five objects and the striped tail.
            static Image DeskImage(string[] sprite,int scale)
            {
                const string keys="#WwcTthVSvRrPGlgYyoBba";
                uint[] ink={
                    0xFF50383C,0xFFFFFAEB,0xFFFFE2A6,0xFFBDF6E3,0xFF65CEBB,0xFF2B998E,
                    0xFF955238,0xFFA68BE8,0xFF7655AB,0xFFE3DEFF,0xFFFF6F63,0xFFC63D49,
                    0xFFFFC0A9,0xFF3B9A65,0xFFA9DA63,0xFF285D4C,0xFFFFD74E,0xFFFFAD54,
                    0xFFEB7D36,0xFF699BD9,0xFF3F5D96,0xFFBEE7FF};
                int w=0,h=sprite.Length;
                foreach(string row in sprite)w=Math.Max(w,row.Length);
                var data=new uint[w*h];
                for(int y=0;y<h;y++)
                for(int x=0;x<sprite[y].Length;x++)
                {
                    int k=keys.IndexOf(sprite[y][x]);
                    if(k>=0)data[y*w+x]=ink[k];
                }
                var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,data,4*w);
                bitmap.Freeze();
                var image=new Image{Width=w*scale,Height=h*scale,Source=bitmap};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
                return image;
            }

            static readonly string[][] DeskSprites={
                new[]{
                    ".....W...W....",
                    "....W...W.....",
                    ".....W...W....",
                    "..##########......",
                    ".#WWWWWWWWWW#.....",
                    "#WhhhwwhhhhWW#....",
                    "#W########hhW####.",
                    "#cWWWWWWWWWW#TTTT#",
                    "#TcTTTTTTTTt#t##T#",
                    "#TcTWWTWWTTt##.#T#",
                    "#TcTWWWWWTTt#..#T#",
                    "#TcTTWWWTTTt###Tt#",
                    "#TTTTTWTTTtt#Ttt#.",
                    ".#TTTTTTTtt#####..",
                    ".#ttttttttt#......",
                    "..#########......."},
                new[]{
                    "..#############..",
                    ".#vvvVVVVVVVYYV#.",
                    ".#VSVVVVVVVVyyV#.",
                    ".#VSVWWWWWWVyyV#.",
                    ".#VSVWSSSSWVyyV#.",
                    ".#VSVWWWWWWVyyV#.",
                    ".#VSVVVVVVVVyyV#.",
                    ".#VSVVVVVVVVyyV#.",
                    ".#VSVVVVVVVVyyV#.",
                    ".#SSSSSSSSSSyyS#.",
                    "..##############.",
                    ".#WWWWWWWWWWWWW#.",
                    ".#wwwwRRwwwwwww#.",
                    ".#WWWWRRWWWWWWW#.",
                    "..####Rr########.",
                    "......Rr........."},
                new[]{
                    ".......gggg.....",
                    ".......glllg....",
                    ".......gGllg....",
                    ".gggg...gGGg....",
                    ".glllg...gg.gggg",
                    ".gGlllg..g.glllg",
                    "..gGGGGgggglllGg",
                    "...gggggggGGGGg.",
                    "........gggggg..",
                    "...#####gg####..",
                    "..#wyyyyyyyyyo#.",
                    "..#ooooooooooo#.",
                    "...###########..",
                    "....#yywwwyo#...",
                    "....#yywYwyo#...",
                    "....#yywwwyo#...",
                    ".....#ooooo#....",
                    "......#####....."},
                new[]{
                    ".....#########.....",
                    "...##aaaaaaaaa##...",
                    "..#aaBBBBBBBBBaa#..",
                    ".#aBB#########BBa#.",
                    ".#aB#.........#Ba#.",
                    "#aB#...........#Ba#",
                    "#aB#...........#Ba#",
                    "#BB###.......###BB#",
                    "#B#aBB#.....#BBa#B#",
                    "#B#aBb#.....#bBa#B#",
                    ".##aBb#.....#bBa##.",
                    ".#BaBb#.....#bBaB#.",
                    ".#BaBb#.....#bBaB#.",
                    ".#bBBb#.....#bBBb#.",
                    "..#bb#.......#bb#..",
                    "...##.........##..."},
                new[]{
                    "...###.......###...",
                    "..#PPR#.....#RPP#..",
                    ".#PRRR#######RRRP#.",
                    ".#RR##RRRRRRR##RR#.",
                    "..##RRWWWWWWWRR##..",
                    "...#RWWWW#WWWWR#...",
                    "..#RWWWWWWWWWWWR#..",
                    "..#RWWW#WWWWWWWR#..",
                    "..#RWWWW#WW#WWWR#..",
                    "..#RW#WWWR#WW#WR#..",
                    "..#RWWWWWRWWWWWR#..",
                    "..#rWWWWWRWWWWWr#..",
                    "...#RWWWWWWWWWR#...",
                    "...#rRWWW#WWWRr#...",
                    "....#rRRRRRRRr#....",
                    "....#h#######h#....",
                    "...#hh#.....#hh#...",
                    "...###.......###..."}
            };
            static readonly string[] DeskTail={
                "............................#########",
                "..........................##wwWWWWWWW##",
                "........................##yyowwWWWWWWWW#",
                "......................##yyyyyowwWWWWWWWW#",
                "...................###ooyyyyyyowwWWWWWWW#",
                "..............#####yyyyoooyyyyyoowwwWWW#",
                ".......#######ooyyyyyyyyoooyyyyoooowww#",
                "...####yyyyyyyooyyyyyyyyooyooooo######",
                "###yyyyyyyyyyyyooyyyyyyyoooo####",
                "yyyyyyoooyyyyyyooyyyyyoo####",
                "yyyyyyyoooyyyyoooo######",
                "yyyyyyyyooooo#####",
                "yyyyoooo#####",
                "oooo####",
                "####"
            };
        }
    }
}
