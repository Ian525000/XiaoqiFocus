using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xiaoqi
{
    // A 500x210 pixel stage. The meadow is sampled once. Props, furniture, light,
    // particles and character poses are pixel art drawn directly on this stage.
    internal static class JourneyArt
    {
        internal static ImageSource Draw(int minutes,int scene,int desk,int outfit,int moment,double progress,int options)
        {
            return new Stage(minutes,scene,desk,outfit,moment,progress,options).Draw();
        }

        const int W=500,H=210;
        static readonly int[][] scenery=new int[4][];
        static readonly object mutex=new object();
        static int[] meadow;
        static int Mix(int a,int b,int amt)
        {
            if(amt<=0)return a;
            if(amt>=256)return b;
            int k=256-amt;
            return ((((a&0xff00ff)*k+(b&0xff00ff)*amt)>>8)&0xff00ff)|
                ((((a&0xff00)*k+(b&0xff00)*amt)>>8)&0xff00);
        }
        static int[] GetSky(int sky)
        {
            lock(mutex)
            {
                if(scenery[sky]!=null)return scenery[sky];
                if(meadow==null)
                {
                    var image=new BitmapImage();
                    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Meadow.png"))
                    {
                        image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;
                        image.DecodePixelWidth=W*2;image.EndInit();
                    }
                    var vis=new DrawingVisual();
                    using(var dc=vis.RenderOpen())dc.DrawImage(image,new Rect(0,0,W,H));
                    var bitmap=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
                    RenderOptions.SetBitmapScalingMode(vis,BitmapScalingMode.HighQuality);
                    bitmap.Render(vis);meadow=new int[W*H];bitmap.CopyPixels(meadow,W*4,0);
                }
                var colors=new int[W*H];
                for(int y=0;y<H;y++) for(int x=0;x<W;x++)
                {
                    int n=y*W+x, pixel=meadow[n]&0xffffff;
                    int r=pixel>>16,g=(pixel>>8)&255,b=pixel&255;
                    if(sky==0) {colors[n]=pixel;continue;}
                    bool air=y<141 && (b>224 && b>r+25 && g>165 || r>198 && g>208 && b>198);
                    if(sky==1)
                    {
                        if(air)
                        {
                            int band=Mix(0x8b73b1,0xff9485,y*4);
                            band=Mix(band,0xffdb88,(y-64)*5);
                            pixel=Mix(band,0xffdec3,(r-143)*2);
                            pixel=Mix(pixel,0xf3a787,(y-120)*9);
                        }
                        else pixel=Mix(Mix(pixel,0xe7803f,(r+g)/6),0x49274f,112-(r+g)/6);
                    }
                    else if(sky==2)
                    {
                        if(air)
                        {
                            pixel=Mix(Mix(0x172458,0x4b78be,2*y),0x858bcb,r-150);
                            pixel=Mix(pixel,0x384d85,(y-106)*7);
                        }
                        else pixel=Mix(((r/4+16)<<16)|((g*3/8+10)<<8)|(b/3+32),0x222767,69);
                    }
                    else
                    {
                        if(air)pixel=Mix(Mix(0x597994,0xa3c7d1,2*y),0xeef1e7,r-160);
                        else pixel=Mix(pixel,0x486a84,126);
                    }
                    colors[n]=pixel;
                }
                return scenery[sky]=colors;
            }
        }

        sealed class Stage
        {
            const int Ink=0x493138,Shade=0x784339,Clay=0xbf6942,Peach=0xfb9c5a,Light=0xffe395,
                Sun=0xffbe49,Cream=0xfff4d9,White=0xfffef8,Green=0x427053,Pine=0x175451,Mint=0x68b692,
                Leaf=0x9cd25a,Ice=0xc6f0db,Rose=0xe95450,Blush=0xffac99,Blue=0x5176ac,Deep=0x2a3d60;
            readonly int[] px=new int[W*H];
            readonly int m,world,desk,wear,act,opt;
            readonly bool quiet,indoor,rain;
            readonly double p,sway;
            int seed=37001;
            internal Stage(int minutes,int scene,int furniture,int outfit,int moment,double progress,int options)
            {
                m=Math.Max(0,minutes);world=Math.Min(4,Math.Max(0,scene));desk=furniture;opt=moment==-1?options&~32:options;
                wear=(options&64)!=0 && (outfit==3 || outfit==6)?7:outfit;
                quiet=(options&128)!=0;indoor=world>=3;rain=world==4;
                act=quiet?0:moment;
                p=double.IsNaN(progress)?0:Math.Max(0,Math.Min(1,progress));
                sway=Math.Sin(p*Math.PI*2);
            }
            int Rand(int n){seed=unchecked(seed*1664525+1013904223);return ((seed>>8)&0x7fffff)%n;}
            static int R(double x){return (int)Math.Round(x);}
            static double Ease(double v){return v<=0?0:v>=1?1:v*v*(3-2*v);}
            int Move(int a,int b,double start=0,double end=1){return R(a+(b-a)*Ease((p-start)/(end-start)));}
            int Hop(int h,double repeats=1){return R(h*Math.Abs(Math.Sin(Math.PI*repeats*p)));}
            void Dot(int x,int y,int c){if(x>=0 && x<W && y>=0 && y<H)px[y*W+x]=c;}
            void Rect(int x,int y,int w,int h,int c)
            {
                int b=Math.Min(H,y+h),r=Math.Min(W,x+w);x=Math.Max(x,0);
                for(int j=Math.Max(y,0);j<b;j++)for(int i=x+j*W,end=r+j*W;i<end;i++)px[i]=c;
            }
            void Box(int x,int y,int w,int h,int c,int border=Ink,int edge=2)
            {
                Rect(x,y,w,h,border);Rect(x+edge,y+edge,w-2*edge,h-2*edge,c);
            }
            void Oval(int x,int y,int w,int h,int c)
            {
                if(h==0){Rect(x-w,y,2*w+1,1,c);return;}
                for(int j=-h;j<=h;j++){
                    int v=R(w*Math.Sqrt(1-j*j/(double)(h*h)));Rect(x-v,y+j,v*2+1,1,c);}
            }
            void Halo(int x,int y,int r,int hue,int power)
            {
                for(int j=Math.Max(0,y-r);j<Math.Min(H,y+r+1);j++)
                    for(int i=Math.Max(0,x-r);i<Math.Min(W,x+r+1);i++)
                    {
                        int dist=(i-x)*(i-x)+(j-y)*(j-y);
                        if(dist>=r*r)continue;
                        int t=256-dist*256/(r*r),k=j*W+i;
                        px[k]=Mix(px[k],hue,power*t*t/65536);
                    }
            }
            void Line(int x,int y,int u,int v,int color,int width=1)
            {
                int n=Math.Max(1,Math.Max(Math.Abs(u-x),Math.Abs(v-y)));
                for(int i=0;i<=n;i++)
                {
                    int a=x+(u-x)*i/n,b=y+(v-y)*i/n;
                    if(width==1)Dot(a,b,color);else Rect(a,b,width,width,color);
                }
            }
            void Star(int x,int y,int r,int c=Light)
            {
                Rect(x-r,y,r*2+1,1,c);Rect(x,y-r,1,r*2+1,c);
                if(r>3){Rect(x-1,y-2,3,5,c);Rect(x-2,y-1,5,3,c);}
                Dot(x,y,White);
            }
            void Paw(int x,int y,int k,int c)
            {
                if(k>1)
                {
                    int r=(k+1)/2;
                    Oval(x+4*k,y+4*k,2*k,2*k,c);
                    Oval(x+2*k,y+5*k,k,k,c);Oval(x+6*k,y+5*k,k,k,c);
                    Oval(x,y+2*k,r+1,k,c);Oval(x+7*k,y+2*k-2,r+1,k,c);
                    Oval(x+2*k,y,r,k,c);Oval(x+5*k,y-1,r,k,c);
                }
                else
                {
                    Rect(x+1,y+4,6,2,c);Rect(x+2,y+3,4,1,c);
                    Rect(x,y+2,1,1,c);Rect(x+7,y+2,1,1,c);
                    Rect(x+2,y,1,2,c);Rect(x+5,y,1,2,c);
                }
            }
            int Foliage {get{return (opt&3)==2?0xd9765e:(opt&3)==1?0xe8ab43:0x7ab451;}}
            void Leaflet(int x,int y,int size,int color)
            {
                int s=size>0?1:-1,k=Math.Abs(size);
                for(int i=0;i<=k;i++){
                    int width=R(k*.29*Math.Sin(Math.PI*i/k));
                    Rect(x+s*i,y-i/2-width,1,1+2*width,Green);
                    if(width>0)Rect(x+s*i,y-i/2-width,1,width+1,color);
                }
                Line(x,y,x+size*3/4,y-k/3,0xdbe282);
            }
            void Petals(int x,int y,int h,int color)
            {
                for(int i=0;i<5;i++)
                {
                    double a=i*Math.PI*.4;
                    int u=x+R(Math.Sin(a)*h),v=y-R(Math.Cos(a)*h);
                    Oval(u,v+1,h,h,0xad6251);Oval(u,v,h,h,color);Dot(u,v-1,White);
                }
                Oval(x,y,h,h,Sun);Dot(x,y-1,Light);
            }

            // Time-of-day colours apply to the scenery, keeping furniture readable.
            void GardenSky()
            {
                Array.Copy(GetSky(world),px,W*H);
                // The reference art has a tiny V-shaped flock. Two more birds cross
                // the far skyline in daylight; at dusk their silhouettes settle.
                if(world!=2)
                {
                    int color=world==0?0x5289c9:0x76596f;
                    for(int i=0;i<2;i++)
                    {
                        int fx=world==1?349+i*14:356+i*15;
                        int fy=(world==1?61:69)+i*5;
                        int lift=act>0?R(2*sway)+3:2;
                        Line(fx-5,fy-lift,fx,fy,color,2);Line(fx,fy,fx+4,fy-lift,color,2);
                    }
                }
                if(world==1)
                {
                    Halo(317,94,115,0xffcb74,142);
                    Oval(317,94,22,22,0xffe999);Oval(317,94,21,21,0xfff4b8);
                    for(int i=0;i<8;i++)Rect(256+Rand(56),91+Rand(14),18+Rand(45),1,0xffcc94);
                }
                else if(world==2)
                {
                    for(int i=0;i<100;i++)
                    {
                        int x=80+Rand(363),y=Rand(106);
                        if(i%8==0)Star(x,y,2+(i%3));else Dot(x,y,i%3==0?Ice:White);
                    }
                    Halo(365,41,59,0xa6bbef,107);
                    Oval(365,41,20,20,0xffedb3);Oval(367,39,18,18,0xfff4d4);
                    Oval(357,32,3,3,0xf5dfb4);Oval(352,39,2,2,0xf5dfb4);Oval(370,52,4,3,0xffedb3);
                    if(act==1440)
                    {
                        int[] stars={134,61,139,27,164,42,193,40,211,23,224,57};
                        double draw=Ease((p-.04)/.74)*5;
                        for(int j=0;j<6;j++)
                        {
                            int x=stars[j*2],y=stars[j*2+1];
                            if(j<5 && draw>j){
                                double f=Math.Min(1,draw-j);
                                Line(x,y,x+R((stars[j*2+2]-x)*f),y+R((stars[j*2+3]-y)*f),0xaad8ff);
                            }
                            Star(x,y,j<=draw?5:1);
                        }
                    }
                }
                if(world!=0)
                {
                    foreach(int a in new[]{418,428,464,473,428+1})
                    {
                        int y=a==429?110:133;
                        Halo(a,y,22,0xffaa50,100);
                        for(int j=0;j<2;j++)for(int k=0;k<2;k++)
                            Rect(a-2+j*3,y-3+k*4,2,3,k==0?Light:Sun);
                    }
                }
                if(m>=720)
                {
                    int dx=act==720?R(sway*25):0,dy=dx*dx/232;
                    int u=29+dx,v=49+dx;
                    if(act==720)
                    {
                        u+=75;v+=75;
                        Line(64,35,151,25,Ink,8);Line(64,36,151,26,Clay,4);
                        for(int i=0;i<11;i++)
                        {
                            int bx=125+Rand(35),by=17+Rand(12);
                            Leaflet(bx,by,7+Rand(7),Leaf);Leaflet(bx,by,-7-Rand(7),0x8cba37);
                        }
                        Petals(153,17,3,Cream);
                    }
                    int y=141-dy;
                    for(int i=0;i<2;i++)
                    {
                        int x=i==0?u:v+23;
                        Line(x-dx,28,x,y,Ink,3);Line(x+1-dx,28,x+1,y,0xfad58b);
                        Rect(x-2,y-4,7,4,Shade);
                    }
                    Box(u-4,y,v-u+34,9,Clay);
                    Rect(u-2,y+1,v-u+30,3,Light);
                    for(int i=0;i<6;i++)Leaflet(u-1,y-6-i*4,(i%2==0?7:-7),Leaf);
                }
                if(m>=900)
                {
                    int x=115+(act==900?R(sway*9):0);
                    Line(114,19,x,45,Shade,2);
                    Oval(x,46,8,7,Ink);Oval(x,46,6,6,Ice);Rect(x-9,47,19,4,Green);
                    Rect(x-7,47,15,2,Leaf);Rect(x,50,1,11,Ink);
                    Rect(x-3,60,7,15,Rose);Rect(x-2,61,5,12,Blush);
                    if(act==900)for(int i=0;i<3;i++){int r=6+i*6+Hop(6);Line(x+r,54-r/2,x+r+5,55-r/2,Pine,2);}
                }
                if(m>=540)for(int i=0;i<4;i++)
                {
                    int x=421-i*10;
                    Oval(x,152+i*4,4+i,2,Shade);Oval(x,151+i*4,4+i,2,0xe7c6a0);
                }
            }

            // Warm cedar framing around a view of the same garden.
            void Studio()
            {
                Array.Copy(GetSky(rain?3:0),px,W*H);
                if(rain)
                {
                    for(int i=0;i<128;i++){
                        int x=87+Rand(330),y=(Rand(173)+R(p*175))%173;
                        Line(x,y,x-2,y+5+Rand(8),i%3==0?0xf2fdfc:0xc2dbea);
                        Dot(x-3,y+8,0xf2fdfc);
                    }
                }
                else
                {
                    Halo(338,42,93,Light,155);
                    Oval(340,52,14,14,0xffecb3);Oval(339,51,13,13,0xfff3cd);
                    for(int i=0;i<7;i++)Rect(316+Rand(45),55+Rand(12),10+Rand(19),2,0xffebcb);
                }
                if(act==3600)
                {
                    Halo(327,68,50,White,103);
                    for(int i=0;i<100*Ease(p/.8);i++)
                    {
                        double v=i*Math.PI*.02,r=16+Math.Cos(v*5)*6;
                        Rect(326+R(Math.Sin(v)*r),67-R(Math.Cos(v)*r),3,3,White);
                    }
                    Line(327,84,327,99,White,2);Line(327,92,335,87,White,2);
                }
                for(int side=0;side<2;side++)
                {
                    int x=side==0?0:399;
                    Rect(x,0,101,185,0xd59a65);
                    for(int i=0;i<5;i++){
                        int u=x+i*21;
                        Rect(u,0,20,185,0xefbd7d);Rect(u+1,0,1,183,0xfad892);
                        for(int j=0;j<10;j++)Rect(u+Rand(18),Rand(172),1,Rand(14),0xde9c64);
                    }
                    int a=side==0?96:392,b=side==0?121:373;
                    Rect(a,0,13,178,Ink);Rect(a+2,0,9,178,Clay);
                    Rect(a+4,0,4,178,Light);Rect(b,0,6,165,Shade);Rect(b+2,0,3,165,Peach);
                }
                Rect(108,22,285,6,Shade);Rect(108,24,285,2,Light);
                Rect(108,122,285,6,Shade);Rect(108,124,285,2,Peach);
                Box(87,153,324,13,0xb55f42,Ink);Rect(90,155,318,4,Light);
                // Ruched mint curtains with stitched borders.
                for(int y=0;y<143;y++)
                {
                    int w=R(12+39*Math.Pow((y-93)/94d,2)+(y>92?(y-92)*.41:0));
                    for(int i=0;i<w;i++)
                    {
                        int a=i*28/w;
                        int c=i<2||i>=w-2?Pine:a%9<2?0x458770:a%9<5?Mint:a%9<7?0x9ad2a0:0x60a78c;
                        if(y>=87 && y<=95)c=y==87||y==95?Shade:Sun;
                        if(y>=138)c=y==142?Pine:Ice;
                        Dot(90+i,y,c);Dot(410-i,y,c);
                    }
                }
                for(int i=0;i<2;i++)
                {
                    int x=i==0?99:401;
                    Oval(x,91,5,5,Shade);Oval(x,91,4,4,Sun);Rect(x-2,89,3,2,Light);
                }
                // Built-in bookcase.
                Box(-4,38,95,117,Shade);Rect(0,44,87,109,0x7f4433);
                for(int shelf=0;shelf<2;shelf++)
                {
                    int y=85+shelf*55;
                    if(shelf==0)Books(3,y,79);
                    else if(m>=4200){Jug(8,y,0);Book(51,y-3);Leaflet(65,y-15,11,Foliage);}
                    else {Books(3,y,38);Plant(68,y,3,0);}
                    Box(-3,y,99,9,Clay);Rect(0,y+1,94,3,Light);
                }
                // Trailing philodendron.
                for(int k=0;k<4;k++)
                {
                    int x=67+k*10,h=25+Rand(34);
                    Rect(x,0,2,h,Green);
                    for(int i=3;i<h;i+=6)Leaflet(x,i,(i%4==1?-9:9),i%4==1?Leaf:0x72a147);
                }
                if(m>=4800 && act!=4800)
                {
                    for(int i=0;i<5;i++)
                    {
                        int x=(quiet?318:294)+34*i,y=32-(i-2)*(i-2)*3,photo=i<4?(i+((opt>>8)&3))%4:4;
                        Line(x,y,x+34,y+9-6*i,Ink,2);
                        if(i<4||m>=6000)
                        {
                            Box(x+5,y+6,27,29,Cream,Shade,1);
                            int a=x+8,b=y+9;
                            Rect(a,b,21,19,photo==1?Deep:photo==3?Blush:0x95dcd3);
                            Rect(a,b+12,21,7,photo==1?Mint:Leaf);
                            if(photo==0){Petals(a+7,b+9,2,Rose);Petals(a+15,b+11,2,White);}
                            else if(photo==1){Star(a+5,b+6,2);Star(a+14,b+5,3);}
                            else if(photo==2) {Box(a+3,b+4,16,11,Cream,Ink,1);Rect(a+3,b+6,16,2,Rose);Rect(a+5,b+10,10,1,Shade);}
                            else {Rect(a+5,b+4,11,10,Ink);Rect(a+6,b+5,9,8,Cream);Rect(a+5,b+3,3,3,Ink);Rect(a+13,b+3,3,3,Ink);Dot(a+8,b+8,Ink);Dot(a+12,b+8,Ink);}
                        }
                        Box(x+16,y-1,5,10,Sun,Shade,1);
                    }
                }
                if(desk==1)
                {
                    for(int i=0;i<2;i++)
                    {
                        int x=354+69*i,y=92-i*5;
                        Box(x+26,y+47,13,18,0x6892a7);Box(x+14,y+61,39,6,0xabc4bf);
                        Box(x,y,68,51,0x394a60);Rect(x+4,y+4,60,41,Deep);Rect(x+9,y+8,3,3,Rose);
                        Rect(x+14,y+8,3,3,Sun);Rect(x+19,y+8,3,3,Mint);
                        for(int j=0;j<6;j++)
                        {
                            int sx=x+9+Rand(3)*6,v=y+14+j*5;
                            Rect(sx,v,9+Rand(12),2,j%2==1?Mint:0xdbb6ea);Rect(sx+23,v,Rand(15),2,Light);
                        }
                        Rect(x+31,y+47,7,1,Leaf);
                    }
                }
                else if(desk==2)
                {
                    Box(397,79,94,72,Cream);Rect(402,83,84,3,Blue);
                    for(int j=0;j<4;j++)
                    {
                        for(int i=0;i<5;i++){Rect(406+i*6,104+j*10,3,2,Blush);}
                        Rect(450+j*8,135-j*7,6,5+j*7,j%2==0?Mint:Blue);
                    }
                    for(int i=0;i<28;i++)Dot(406+i,127-R(Math.Sin(i*.4)*10),Blue);
                    for(int i=0;i<3;i++) {Oval(380+i*14,150,11,10,Pine);Oval(380+i*14,150,9,8,Ice);}
                }
                else if(desk==3)
                {
                    Lamp(438,160);
                    Rect(371,151,43,8,Cream);Rect(372,154,42,2,Peach);
                }
                else
                {
                    Box(418,69,69,55,0xc57549,Shade);
                    Rect(423,74,59,45,0xd1905c);
                    for(int i=0;i<3;i++){
                        int x=427+i*18,y=77+Rand(18);
                        Rect(x,y,17,21,i==0?Ice:i==1?Light:Cream);Dot(x+8,y+2,Rose);
                        for(int j=0;j<3;j++)Rect(x+3,y+6+j*4,8+Rand(4),1,Shade);
                    }
                    Books(384,164,104);
                }
            }

            void Books(int start,int y,int width)
            {
                for(int x=start;x<start+width-4;)
                {
                    int h=19+Rand(21),w=7+Rand(6);
                    int a=x%4==0?Rose:x%4==1?Mint:x%4==2?Blue:Peach;
                    Box(x,y-h,w,h,a,Ink,1);Rect(x+1,y-h+1,2,h-3,Mix(a,White,80));
                    Rect(x+1,y-h+5,w-2,2,Cream);Rect(x+1,y-6,w-2,1,Light);x+=w;
                }
            }
            void Lamp(int x,int y)
            {
                Halo(x-23,y-38,63,Light,142);
                Box(x-3,y-72,7,70,Peach);
                Line(x-1,y-68,x-29,y-64,Ink,6);Line(x,y-67,x-27,y-63,Light,3);
                Oval(x-28,y-45,9,10,Light);
                for(int i=0;i<24;i++){
                    Rect(x-38-i/2,y-67+i,21+i,1,Ink);
                    if(i>1 && i<22)Rect(x-36-i/2,y-67+i,17+i,1,Mint);
                }
                Box(x-14,y-6,28,7,Mint);
            }

            void Platform()
            {
                if(indoor || m>=60 || act>0)
                {
                    int y=indoor?160:168;
                    Rect(0,y,W,H-y,Ink);
                    for(int i=0;i<4;i++)
                    {
                        int v=y+i*13+2;
                        Rect(0,v,W,12,i%2==0?0xe3995c:0xefaa65);Rect(0,v,W,2,0xffcb7b);
                        Rect(0,v+11,W,2,0x964a33);
                        for(int j=0;j<45;j++)Rect(Rand(W),v+2+Rand(9),4+Rand(20),1,j%3==0?0xffc984:0xd88852);
                    }
                    for(int i=0;i<4;i++)Rect(72+i*143,y+3+i%3*13,2,11,Shade);
                }
                if((opt&16)!=0)
                {
                    for(int i=0;i<25;i++)
                    {
                        int x=132-i,y=175+i;
                        Rect(x,y,W-2*x,1,i<2||i>22?Shade:i%20==3||i%20==4?Cream:0xb5484a);
                    }
                    for(int i=0;i<37;i++)Rect(110+i*8,200,5,3,Cream);
                    for(int i=0;i<32;i++)Star(125+i*8,188,2,Blush);
                }
                if(m>=120)
                {
                    Oval(249,180,77,14,Ink);Oval(249,179,75,13,Pine);
                    Oval(249,175,75,12,Mint);Oval(249,173,70,10,Ice);
                    if(act==120) {Rect(206,173,86,5,Ice);for(int i=0;i<7;i++)Rect(199+i*16,185,4,2,Cream);}
                }
                if((opt&32)!=0)
                {
                    Box(402,175,8,29,Clay);Box(467,175,8,29,Clay);
                    Box(386,168,100,12,Shade);Rect(387,169,98,4,Peach);Rect(387,170,98,1,Light);
                    Cup(414,169);Cup(445,169);
                }
            }
            void Cup(int x,int y)
            {
                Box(x+12,y-14,12,10,Cream,Shade);Box(x+14,y-11,7,4,Peach,Shade,1);
                Box(x,y-19,19,18,Ice);Rect(x+2,y-17,15,3,Shade);Rect(x+3,y-11,4,6,Cream);
                Line(x+7,y-22,x+4,y-28,Cream,2);Line(x+5,y-28,x+8,y-33,Cream,2);
            }
            void Plant(int x,int y,int type,int lift)
            {
                int depth=20+type%3*5;
                int hue=type==1?White:type==2?Blush:type==3?Sun:type==4?0xcaa4ff:type==5?Rose:Cream;
                Oval(x,y+2,16,3,Shade);y-=lift;
                Line(x,y-12,x+2,y-12-depth,Green,3);
                Leaflet(x,y-23,-13,Leaf);Leaflet(x,y-27,12,0x92d45a);
                Petals(x+2,y-12-depth,4,hue);
                Box(x-10,y-15,21,16,Clay);Rect(x-7,y-10,4,7,Peach);Rect(x+5,y-10,4,9,Shade);
                Box(x-13,y-19,27,8,Peach);Rect(x-11,y-17,6,2,Light);Rect(x-11,y-14,21,1,Clay);
            }
            void Pots()
            {
                int n=Math.Min(6,m/60);
                for(int i=n-1;i>=0;i--)
                {
                    int x=(i%2==0?145:355)+(i/2)*(i%2==0?-31:31),y=184-i/2*4;
                    if(indoor && i%2!=0)continue;
                    if((opt&32)!=0 && i%2==1)x-=14;
                    if(act==-1 && i>=3 && i%2==1)continue;
                    int lift=0;
                    if(i==0)
                    {
                        if(m>=5400){
                            Box(x-18,y-1,37,7,Mint);Rect(x-15,y,31,2,Ice);y-=2;
                        }
                        if(act==60)x+=R(5*Math.Sin(Math.PI*6*p)*(1-p));
                        if(act==6000){lift=Hop(21);x-=Move(0,21,.05,.55);}
                        if(m<6000 || act==6000&&p<.2){
                            int q=act==60?Move(33,0,.2,.7):0;
                            for(int z=0;z<9;z++)
                            {
                                int l=x-9+z+q,r=x+17+z+q;
                                Rect(l,y-2+z,r-l+2,1,Shade);
                                if(z>0&&z<8)Rect(l+1,y-2+z,r-l,1,z<4?Cream:White);
                            }
                            Line(x+15+q,y+4,x+20+q,y,Peach);
                            Rect(x+5+q,y+2,6,1,0xb6cfc2);
                        }
                    }
                    Plant(x,y,i+1,lift);
                }
            }
            void Jug(int x,int y,int tilt)
            {
                Box(x+23,y-23,15,17,Ice,Pine);Box(x+25,y-20,9,11,Mint,Pine);
                Box(x,y-25,29,25,Mint);Rect(x+3,y-20,6,16,Ice);Rect(x+7,y-25,13,4,Green);
                Line(x,y-13,x-14,y-28+tilt,Ink,7);
                Line(x+1,y-12,x-13,y-27+tilt,Ice,4);
                Box(x-20,y-32+tilt,10,10,Mint,Ink);
                Petals(x+16,y-12,2,Cream);
            }
            void Book(int x,int y)
            {
                Box(x,y-15,38,17,Rose);Rect(x+3,y-11,31,8,Cream);Rect(x+6,y-15,2,16,Shade);
                Rect(x+12,y-8,18,1,Light);Rect(x+25,y-5,4,8,Mint);
            }
            void Stars(int x,int y)
            {
                for(int i=0;i<6;i++){
                    double r=Math.PI*i/3+.25*p;
                    Star(x+R((36+Hop(21))*Math.Sin(r)),y+R((17+Hop(12))*Math.Cos(r)),2+Hop(3,3),Light);
                }
            }
            void Butterfly(int x,int y,int h)
            {
                for(int s=-1;s<2;s+=2){
                    Oval(x+s*h,y-3,h,6,Ink);Oval(x+s*h,y-3,h-1,5,0xfaca53);
                    Oval(x+s*h,y+4,h-1,4,Ink);Oval(x+s*h,y+4,h-2,3,0xff924c);
                    Dot(x+s*h,y-4,White);Line(x,y,x+s*4,y-8,Ink);
                }
                Rect(x-1,y-3,3,8,Shade);
            }

            static readonly string[] digits={"111101101101111","010110010010111","111001111100111", "000010000010000"};
            void TimeSlip(int x,int y,int k)
            {
                Box(x-5,y-6,k*19+11,5*k+13,Cream,Shade);
                Rect(x-3,y+5*k+3,k*19+7,2,0xe5c494);
                Rect(x+5*k,y-9,k*8,5,0xf9c469);
                int[] order={0,2,3,0,0};
                for(int i=0;i<5;i++)
                    for(int cell=0;cell<15;cell++)
                        if(digits[order[i]][cell]=='1')
                            Rect(x+(i*4+cell%3)*k,y+cell/3*k,k,k,Pine);
            }
            void Envelope(int x,int y,int w)
            {
                int h=w*2/3;
                Box(x,y,w,h,Cream);
                Line(x+2,y+2,x+w/2,y+2*h/3,Peach,2);
                Line(x+w-4,y+2,x+w/2,y+2*h/3,Peach,2);
                Oval(x+w/2,y+h/2,8,8,0xad4037);Oval(x+w/2,y+h/2-1,7,7,Rose);
                Paw(x+w/2-4,y+h/2-4,1,Light);
            }
            void Photo(int x,int y,int index)
            {
                Box(x,y,43,45,Cream);
                Rect(x+4,y+4,35,31,index==1?Deep:0x95dcd3);
                Rect(x+4,y+25,35,10,index==1?Pine:Leaf);
                if(index==0) {Petals(x+15,y+17,3,White);Petals(x+26,y+23,3,Rose);}
                else if(index==1){Star(x+14,y+12,4);Star(x+24,y+18,3);}
                else if(index==2) {Book(x+3,y+30);Leaflet(x+14,y+17,14,Foliage);}
                else if(index==3){Box(x+10,y+16,24,17,Peach);Paw(x+17,y+22,1,Shade);}
                else if(index==5){
                    Line(x+17,y+32,x+30,y+16,Ink,7);Line(x+16,y+32,x+29,y+16,Peach,5);
                    Rect(x+26,y+19,6,3,Clay);
                }
                else {Paw(x+10,y+9,3,Shade);}
                Rect(x+14,y-2,15,6,Light);
            }
            void DeskTools()
            {
                if(desk==0)
                {
                    Book(394,184);Book(400,170);Book(398,156);Cup(448,183);
                }
                else if(desk==1){
                    Box(370,169,95,17,0x688398);Rect(374,171,87,12,0xcbe0de);
                    for(int i=0;i<10;i++)for(int j=0;j<3;j++)Rect(375+i*8,172+j*4,6,3,Cream);
                    Oval(479,177,8,10,Ink);Oval(479,177,6,8,Cream);Rect(478,171,3,5,Shade);
                }
                else if(desk==2)
                {
                    for(int i=0;i<3;i++) {
                        int x=401+i*27,y=161+i*5;
                        Box(x-6,y-28,13,28,Ice);Oval(x,y,13,14,Pine);Oval(x,y,11,12,Ice);
                        Oval(x,y+4,9,7,i==0?Mint:i==1?Blush:Sun);Rect(x-6,y-3,4,5,Cream);
                        Box(x-8,y-32,17,7,White);
                    }
                }
                else{
                    for(int j=0;j<3;j++) {
                        int x=383+3*j,y=153-j*2;
                        Box(x,y,67,31,Cream,Shade,1);
                        for(int k=0;k<3;k++)Rect(x+5,y+4+k*6,37+Rand(17),1,0xc29271);
                    }
                    Line(410,175,445,153,Ink,6);Line(411,176,446,154,Sun,4);
                    Box(461,147,21,33,Blue);Rect(464,154,15,17,Ice);Rect(465,142,13,7,Deep);
                }
            }
            void RestingCat(int x,int y,int pose,int k,int outfit,int nap)
            {
                var image=(BitmapSource)Kitty.Draw(pose,outfit,act!=0 && p>.3 && p<.38,R(p*18));
                int src=image.PixelWidth;
                var a=new int[src*src];image.CopyPixels(a,src*4,0);
                for(int j=0;j<48;j++)for(int i=0;i<48;i++)
                {
                    int sw=i*3+1,sh=j*3+1,c=a[sw+sh*src];
                    if((c>>24)==0)continue;
                    if((c&0xffffff)==0x5f3920)continue;
                    int u=i,v=j;
                    if(nap==1 && i>=36 && j>=28)continue;
                    if(nap==2 && i>=38 && j>=28)u-=3;
                    Rect(x+(u-22)*k,y+(v-45)*k,k,k,c&0xffffff);
                }
                if(nap==1)
                {
                    for(int layer=0;layer<2;layer++)for(int i=0;i<20;i++){
                        int a1=x+34-i*3,b=y-R(Math.Cos(i*Math.PI/17)*5)-6;
                        Oval(a1,b,10-3*layer,10-3*layer,layer==0?Ink:Peach);
                    }
                    for(int i=0;i<3;i++){
                        int b=y-R(Math.Cos((i*6+3)*Math.PI/17)*5)-6;
                        Line(x+24-i*18,b-6,x+21-i*18,b-2,0xdf6d32,4);
                    }
                    Rect(x-25,y-5,7,3,Light);
                }
                if(nap==2)
                {
                    Oval(x+47,y-5,10,11,Ink);Oval(x+47,y-5,8,9,Cream);Paw(x+43,y-8,1,Blush);
                }
            }

            void RenderActor()
            {
                int x=247,y=179,k=3,pose=0,nap=0,a=wear;
                if(act==2){x=Move(214,263,.18,.7);pose=p<.3?2:0;}
                if(act==25){pose=p<.5?5:0;y-=Hop(10);}
                if(act==60)x=Move(243,214,.1,.6);
                if(act==120){pose=p>.62?2:0;x=Move(213,250);y-=Hop(15);}
                if(act==180){x=218+(p>.6?R(4*Math.Sin(p*35)):0);pose=p>.64?5:0;}
                if(act==240)pose=4;
                if(act==300)pose=2;
                if(act==360)pose=0;
                if(act==540) {k=p<.43?2:3;x=Move(368,246);y=Move(147,180)-Hop(6,5);}
                if(act==720){k=2;x=125+R(25*sway);y=143-R(sway*sway*3);}
                if(act==900){pose=5;y-=Hop(10);}
                if(act==1080){y=180-Move(0,24,.1,.5);pose=p>.5?3:0;Box(x-42,y,85,27,Clay);Rect(x-37,y+7,75,20,Shade);}
                if(act==1260)pose=4;
                if(act==1440)pose=0;
                if(act==1620)pose=4;
                if(act==1800){a=5;x+=R(sway*6);}
                if(act==2100)pose=1;
                if(act==2400)pose=p<.38?4:5;
                if(act==2700){pose=4;x-=Hop(22);}
                if(act==3000){x=Move(247,164,.18,.8);y-=Hop(10,2);}
                if(act==3300)pose=1;
                if(act==3600)pose=5;
                if(act==3900){pose=2;nap=(opt>>2)&3;}
                if(act==4200){x=Move(250,208,.06,.73);pose=0;}
                if(act==4500){x=Move(225,251,.05,.45);y+=Move(0,25,.25,.55)-Hop(12,2);}
                if(act==4800){pose=3;y-=Hop(10);}
                if(act==5100)pose=4;
                if(act==5400){x=214+R(16*sway);pose=0;}
                if(act==5700){x=Move(114,248,.3,.82);y-=Hop(12,3);}
                if(act==5940){x=Move(220,261);pose=p<.5?4:0;}
                if(act==6000){pose=p>.68?3:0;x=Move(214,247);if(p>.56)a=wear==3||wear==7?7:6;}
                if(act==-1)
                {
                    x=Move(247,216,.1,.72);y-=Hop(8,2);pose=p>.46?3:0;
                    a=wear==3||wear==7?7:6;
                }
                if(act==0 && m>=3900) {pose=2;nap=(opt>>2)&3;}
                if(act!=4500&&act!=720)Oval(x,181,k*20,5,Shade);
                RestingCat(x,y,pose,k,a,nap);

                if(act==0)
                {
                    if(m>=2&&m<60)TimeSlip(182,181,2);
                    if(m>=360 && pose!=2)Butterfly(292,62,5);
                    if(m>=5940&&m<6000)Envelope(111,128,45);
                    return;
                }
                int u,v;
                switch(act)
                {
                    case 2:
                        if(p<.84)TimeSlip(Move(115,190,.15,.84),Move(145,172)-Hop(18),3);
                        else
                        {
                            int width=Move(68,38,.84,1);
                            Box(258-width,167,width,16,Cream,Shade);
                            Rect(263-width,176,width-8,3,Light);
                            Oval(244,166,13,8,Ink);Oval(244,166,10,6,Cream);
                            Rect(240,169,2,3,Peach);Rect(246,169,2,3,Peach);
                        }
                        break;
                    case 25:
                        Box(125,123,92,67,Mint);Box(129,127,84,59,Cream,Shade,1);Rect(145,128,2,57,Blush);
                        if(p>.30){Paw(159,142,5,Rose);Stars(176,157);}
                        break;
                    case 60:
                        if(p>.6)Star(150,177,7,White);
                        break;
                    case 120:Stars(249,175);break;
                    case 180:
                        Jug(157,168-Hop(12),Hop(12));
                        for(int i=0;i<9;i++)
                        {
                            double t=(p*2+i/9d)%1;
                            int xx=p<.5?136-R(12*t):157+R(62*t),yy=p<.5?128+R(18*t):124-R(Math.Sin(t*Math.PI)*49)-R(12*t);
                            Oval(xx,yy,3,4,Blue);Oval(xx,yy-1,2,3,0x8dddee);Dot(xx-1,yy-2,White);
                        }
                        break;
                    case 240:
                        Book(132,158);Leaflet(Move(111,149),Move(47,139),21,Foliage);break;
                    case 300:
                        Box(303,151,53,29,Light);for(int i=0;i<3;i++)Rect(312,157+i*6,23+i*4,2,Shade);
                        Oval(306,158,12,9,Ink);Oval(306,158,10,7,Peach);break;
                    case 360:
                        Butterfly(Move(388,291,.05,.8),Move(83,60,.2,.85)-Hop(20),3+Hop(4,7));break;
                    case 540:
                        for(int i=0;i<6*Ease(p);i++)Paw(396-i*18,145+i%2*7,1,Shade);
                        break;
                    case 720:Stars(x,134);break;
                    case 900:Stars(235,114);break;
                    case 1080:
                        Line(334,12,334,126-Hop(25),Ink,2);Oval(335,124-Hop(25),6,8,Sun);
                        if(p>.35)Halo(337,77,50,Light,125);break;
                    case 1260:
                        Box(315,127,31,47,Ice,Pine);Box(313,124-Hop(12),35,6,Clay);
                        u=Move(330,395,.2,.9);v=Move(145,74,.2,.94)-Hop(10,2);
                        Halo(u,v,31,Light,189);Star(u,v,6,Sun);break;
                    case 1440:Stars(339,70);break;
                    case 1620:
                        Box(129,109,56,62,Cream);Rect(135,116,44,4,Peach);
                        for(int i=0;i<5;i++)Rect(135,128+6*i,24+Rand(18),2,Blue);
                        u=Move(52,101,.15,.76);Box(143,u,26,20,Sun);Box(150,u+3,12,12,Cream,Shade);
                        break;
                    case 1800:
                        u=R(46*Math.Abs(Math.Cos(Math.PI*p)))+4;
                        Box(x-46,159-u/2,92,u,Green);Rect(x-4,161-u/2,8,Math.Max(0,u-4),Mint);
                        if(u>20){Paw(x-35,150,3,Light);for(int j=0;j<3;j++)Rect(x+8,150+j*6,31-j*4,2,Ice);}
                        break;
                    case 2100:
                        for(int i=0;i<2;i++){
                            u=Move(i==0?96:380,i==0?118:323);v=Move(i==0?64:103,105);
                            Box(u,v,53,60,Cream,Deep);Rect(u+6,v+7,38,4,Mint);
                            for(int j=0;j<4;j++)Rect(u+7+j*10,v+39-j*7,7,10+j*7,j%2==0?Rose:Blue);
                        }break;
                    case 2400:
                        u=Move(239,455,.3,1);v=Move(160,26,.3,1)-Hop(24,2);
                        Line(u-38,v-5,u+21,v-13,Ink,3);Line(u-38,v-5,u-13,v+6,Ink,3);
                        Line(u-13,v+6,u+21,v-13,Ink,3);
                        for(int i=0;i<47;i++)Line(u-38+i,v-4,u+20,v-12,Cream);
                        Line(u-16,v,u+17,v-11,Blue,2);break;
                    case 2700:
                        Box(341,109,9,68,Shade);Box(315,96,60,42,Rose);Box(320,105,48,8,Ink);
                        Rect(375,67,4,54,Shade);Rect(379,68,16,11,Rose);
                        Envelope(Move(303,269),Move(104,132)-Hop(37),42);break;
                    case 3000:
                        for(int i=0;i<3;i++)Book(Move(269,77)+i*3,189-i*15);
                        Box(266,157,99,34,Cream,Shade);Rect(274,165,45,2,Blue);Rect(274,171,74,1,Shade);
                        break;
                    case 3300:Stars(421,142);break;
                    case 3600:Star(343,75,5,White);break;
                    case 3900:Star(212,79,5,White);break;
                    case 4200:
                        Box(263,131,117,52,0xcc8a53);Rect(268,136,107,39,Shade);
                        Jug(286,173,0);Book(332,172);Leaflet(349,152-Hop(7),15,Foliage);break;
                    case 4500:
                        u=Move(410,344);Box(u,87,65,85,0xd5844b);Rect(u+7,94,51,53,0xe8b16a);
                        for(int i=0;i<4;i++)Rect(u+9+i*14,96,5,49,Clay);
                        Box(u-9,147,83,9,Shade);Box(u-5,154,8,37,Clay);Box(u+58,154,8,37,Clay);
                        Box(x-66,158,136,52,0xd99452);Box(x-72,152,146,12,0xf8c07a);
                        Rect(x-10,164,19,42,0xf6ca8d);Paw(x+23,174,3,Shade);break;
                    case 4800:
                        Line(33,47,466,47,Shade,3);
                        for(int i=0;i<5;i++)
                        {
                            u=43+63*i+(i>1?138:0);
                            if(i<4)Photo(u,Move(198,50+i%2*9,i*.1,.60+i*.1),(i+((opt>>8)&3))%4);
                            Box(u+16,42,7,20,Light,Shade,1);
                        }
                        break;
                    case 5100:
                        Box(109,80,68,83,Peach);Box(115,86,56,71,Cream);
                        Leaflet(125,Move(48,127),36,Foliage);Star(168,87,6);break;
                    case 5400:
                        TimeSlip(131+Move(0,17),174,2);break;
                    case 5700:
                        Box(318,129,63,47,Deep);Box(356,119,18,14,Ink);
                        Rect(324,135,51,7,Ice);Oval(347,153,18,18,Ink);Oval(347,153,14,14,Blue);Oval(347,153,9,9,Deep);
                        Rect(340,147,6,4,White);Photo(135,Move(139,81),5);
                        if(p>.36&&p<.49)Halo(338,137,100,White,219);break;
                    case 5940:
                        Envelope(Move(195,119),Move(119,133)-Hop(16),68);Star(133,132,5);break;
                    case -1:
                        // Final photograph. The desk object stands in for the reader.
                        for(int i=0;i<62;i++)
                        {
                            u=Rand(W);v=(Rand(H)+R(169*Ease(p)))%H;
                            if(u>165 && u<330 && v>31)continue;
                            if(i%4==0)Star(u,v,3+Rand(4),Light);
                            else Line(u,v,u+Rand(7)-3,v+4,i%3==0?Rose:i%3==1?Sun:Ice,2);
                        }
                        if(!indoor && (opt&32)==0)DeskTools();
                        TimeSlip(77,179,2);
                        if(p>.8)Star(131,162,6,Light);
                        break;
                    case 6000:
                        TimeSlip(Move(133,65,.1,.74),Move(176,109,.15,.78)-Hop(24),4);
                        u=Move(307,331,.18,.83);v=Move(156,47,.18,.83);
                        Box(u-4,v-4,118,137,Shade);Box(u,v,110,129,Cream,Peach);
                        Rect(u+34,v-4,40,10,Light);
                        for(int j=0;j<100*Ease((p-.1)/.65);j++)
                            Paw(u+6+(j%10)*10,v+16+j/10*10,1,j==0?Rose:j%10==9?Clay:0xb46446);
                        Stars(104,120);Stars(383,91);break;
                }
            }
            internal ImageSource Draw()
            {
                if(indoor)Studio();else GardenSky();
                Platform();Pots();
                if(indoor && (opt&32)==0)DeskTools();
                if(quiet)
                {
                    // A radial glow, keeping dark timer digits legible at night.
                    for(int y=0;y<160;y++)for(int x=35;x<465;x++)
                    {
                        double t=(x-250)*(x-250)/(215d*215)+(y-28)*(y-28)/(132d*132);
                        int strength=world==2?221:world==0||world==3?44:world==4?154:117;
                        int a=R(strength*Ease((1-t)/.88));
                        px[y*W+x]=Mix(px[y*W+x],world==2?0xb3d9ed:0xfff5dc,a);
                    }
                }
                else RenderActor();
                var result=BitmapSource.Create(W,H,96,96,PixelFormats.Bgr32,null,px,W*4);
                result.Freeze();return result;
            }
        }
    }
}
