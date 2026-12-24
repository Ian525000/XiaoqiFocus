using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Xiaoqi
{
    public partial class Desk
    {
        public sealed partial class Exercise
        {
            static readonly Random shuffle=new Random();
            public Canvas View { get; private set; }
            bool finished;
            Action<double> drawStep;

            Exercise(string title,Action close)
            {
                View=new Canvas{Width=348,Height=304,Background=Brushes.Transparent};
                Text(View,title,16,10,150,16,Ink,true);
                Small(View,308,5,"close","收起练习",()=>Finish(close));
            }

            void Finish(Action callback)
            {
                if(finished)return;
                finished=true;
                callback();
            }

            internal void Stop(){finished=true;drawStep=null;}

            public static Exercise Grid(int size,Action done,Action close)
            {
                if(size!=3 && size!=4)throw new ArgumentOutOfRangeException("size");
                var exercise=new Exercise("舒尔特方格",close);
                var view=exercise.View;
                Text(view,size+" × "+size,107,12,64,13,Muted);
                int next=1;
                var hint=Text(view,"从小到大点数字，先找 1",0,42,348,15,Green,true,true);
                int[] tiles=new int[size*size];
                for(int i=0;i<tiles.Length;i++)
                {
                    int j=shuffle.Next(i+1);
                    tiles[i]=tiles[j];
                    tiles[j]=i+1;
                }
                int side=size==3?68:50;
                int step=side+(size==3?7:6);
                for(int i=0;i<tiles.Length;i++)
                {
                    int number=tiles[i];
                    var label=Label(number.ToString(),size==3?24:20,Ink,true);
                    label.FontFamily=Digits;
                    Button cell=null;
                    cell=Btn(view,65+i%size*step,74+i/size*step,side,side,label,()=>{
                        if(exercise.finished || !cell.IsEnabled)return;
                        if(number!=next){hint.Text="不着急，再找找 "+next;return;}
                        cell.Content=Icon("check",22,Green);
                        cell.IsEnabled=false;
                        if(++next>tiles.Length){exercise.Finish(done);return;}
                        hint.Text="下一个找 "+next;
                    },null,Soft,Mint,10,LineColor);
                    AutomationProperties.SetName(cell,"数字 "+number);
                }
                return exercise;
            }

            public static Exercise Breath(Action done,Action close,bool chime=false,int outfit=0)
            {
                var exercise=new Exercise("呼吸放松",close);
                var view=exercise.View;
                var left=Text(view,"",185,12,111,13,Muted);
                left.TextAlignment=TextAlignment.Right;
                var scale=new ScaleTransform();
                Put(view,new Ellipse{Fill=B(Mint),Stroke=B("#AEDBC9"),StrokeThickness=2,
                    RenderTransformOrigin=new Point(.5,.5),RenderTransform=scale},90,46,168,168);
                var cat=Cat(view,134,86,80,2,outfit);
                var swing=new RotateTransform(0,12,0);
                if(chime)
                {
                    var bell=Put(view,new Canvas{RenderTransform=swing},259,44,24,60);
                    Box(bell,11,0,2,16,Muted);
                    Box(bell,2,14,20,16,"#FDC15A",7,Gold);
                    Box(bell,0,26,24,4,Gold,2);
                    Box(bell,11,29,2,11,Gold);
                    Box(bell,7,37,10,20,"#56AB9C",2);
                }
                var cue=Text(view,"",0,225,348,21,Green,true,true);
                Text(view,"跟着圆圈，用舒服的节奏呼吸",0,265,348,14,Muted,false,true);
                int previous=-1;
                exercise.drawStep=elapsed=>{
                    if(elapsed>=30){exercise.Finish(done);return;}
                    // Three 10-second cycles. Use elapsed time so missed frames never stretch a breath.
                    double phase=elapsed%10;
                    bool inhale=phase<4;
                    double progress=inhale?phase/4:(10-phase)/6;
                    scale.ScaleX=scale.ScaleY=.86-.14*Math.Cos(Math.PI*progress);
                    if(chime){swing.Angle=15*Math.Sin(Math.PI*2*elapsed/5);cat.Source=Kitty.Draw(progress>.65?5:2,outfit,false);}
                    int second=(int)elapsed;
                    if(second==previous)return;
                    previous=second;
                    left.Text="还剩 "+(30-second)+" 秒";
                    cue.Text=inhale?"慢慢吸气":"轻轻呼气";
                };
                exercise.Update(0);
                return exercise;
            }

            public void Update(double elapsedSeconds)
            {
                if(!finished && drawStep!=null)drawStep(Math.Max(0,elapsedSeconds));
            }
        }
    }
}
