using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Xiaoqi
{
    public partial class Desk
    {
        public sealed partial class Exercise
        {
            // Keep the same four-toed print used by the growth book. Only the
            // print tilts, so the digits stay upright and the hit area is fixed.
            static Canvas PawPad(int digit, bool checkedOff, double angle)
            {
                var tile=new Canvas{Width=56,Height=56,IsHitTestVisible=false};
                var mark=Put(tile,new Canvas{RenderTransform=new RotateTransform(angle,28,28)},0,0,56,56);
                string shade=checkedOff?"#086046":digit==0?"#ABCEBB":"#D48542";
                string face=checkedOff?"#218469":digit==0?"#D0E7D9":"#FFD297";
                Foot(mark,-1,1,58,shade);
                Foot(mark,-1,-1,58,face);
                if(checkedOff)Put(tile,Icon("check",20,Paper),18,26);
                else if(digit>0)Text(tile,digit.ToString(),0,20,56,21,"#673B20",true,true).FontFamily=Digits;
                return tile;
            }

            static Point[] ScatteredPrints()
            {
                var positions=new Point[9];
                // Sample inside the play area. Retry a crowded layout from scratch
                // rather than shrinking the buttons or moving them during play.
                for(int pass=0;pass<24;pass++)
                {
                    int count=0;
                    for(int attempt=0;attempt<300;attempt++)
                    {
                        var at=new Point(shuffle.Next(8,281),shuffle.Next(79,236));
                        int i=0;
                        while(i<count && (Math.Abs(at.X-positions[i].X)>=64 ||
                                          Math.Abs(at.Y-positions[i].Y)>=64))i++;
                        if(i!=count)continue;
                        positions[count++]=at;
                        if(count==positions.Length)return positions;
                    }
                }
                // Bounded fallback with the same 60 x 60 targets and 4 px gaps.
                return new[]{new Point(12,85),new Point(140,97),new Point(253,80),
                             new Point(58,153),new Point(165,164),new Point(271,153),
                             new Point(24,223),new Point(131,233),new Point(211,229)};
            }

            internal static Exercise PawNumbers(Action done,Action close)
            {
                var exercise=new Exercise("不规则舒尔特",close);
                var view=exercise.View;
                var hint=Text(view,"从 1 点到 9，带小满走回去",0,42,348,15,Green,true,true);
                Box(view,0,71,348,232,"#FFFAF0",18,"#F4E8D2");
                for(int dot=1;dot<10;dot++)Box(view,148+dot*15,23,4,4,"#D4E4D9",2);
                var cat=Cat(view,134,3,32,0,0);
                var positions=ScatteredPrints();
                int next=1;
                // Shuffle tab order as well as position. The keyboard cannot
                // accidentally solve the puzzle just by tabbing through it.
                int[] numbers={1,2,3,4,5,6,7,8,9};
                for(int i=0;i<numbers.Length;i++)
                {
                    int j=shuffle.Next(i,numbers.Length);
                    int value=numbers[j];numbers[j]=numbers[i];numbers[i]=value;
                    double tilt=shuffle.Next(-17,18);
                    Button cell=null;
                    cell=Btn(view,positions[i].X,positions[i].Y,60,60,PawPad(value,false,tilt),()=>{
                        if(exercise.finished || !cell.IsEnabled)return;
                        if(value!=next){hint.Text="慢慢找，下一枚是 "+next;return;}
                        cell.Content=PawPad(0,true,tilt);
                        cell.IsEnabled=false;cell.Opacity=.85;
                        Canvas.SetLeft(cat,134+next*15);
                        cat.Source=Kitty.Draw(0,0,false,2*next);
                        if(++next>9){exercise.Finish(done);return;}
                        hint.Text="下一个找 "+next;
                    },null,Clear,"#FFECC9",18);
                    AutomationProperties.SetName(cell,"数字 "+value);
                }
                return exercise;
            }

            internal static Exercise PawRoute(Action done,Action close)
            {
                var exercise=new Exercise("记住小满的路线",close);
                var view=exercise.View;
                var hint=Text(view,"",0,42,348,15,Green,true,true);
                Box(view,0,71,348,232,"#EFF7F0",18,"#DCEBDF");
                var tiles=new Button[6];
                int[] route={0,1,2,3,4,5};
                const int steps=3;
                for(int i=0;i<steps;i++)
                {
                    int j=shuffle.Next(i,route.Length);
                    int swap=route[i];route[i]=route[j];route[j]=swap;
                }
                int correct=0,shown=-1;
                double lastTime=0,startedAt=0;
                Action<int> paint=stage=>{
                    shown=stage;
                    bool watch=stage<steps;
                    hint.Text=watch?"记住亮起的顺序  ·  "+(stage+1)+" / 3":
                        "轮到你啦，点亮第 "+(correct+1)+" 个脚印";
                    for(int i=0;i<tiles.Length;i++)
                    {
                        int order=Array.IndexOf(route,i);
                        bool lit=watch && order==stage;
                        bool chosen=!watch && order<correct;
                        var cell=tiles[i];
                        cell.Content=PawPad(lit?stage+1:0,chosen,0);
                        cell.IsEnabled=!watch && !chosen;
                        cell.Opacity=1;
                        cell.Background=B(lit?"#FFEACA":Paper);
                        AutomationProperties.SetItemStatus(cell,lit?"第 "+(stage+1)+" 步":chosen?"已找到":"");
                    }
                };
                for(int i=0;i<tiles.Length;i++)
                {
                    int slot=i;
                    var cell=Btn(view,25+(i%3)*106,93+(i/3)*102,86,86,PawPad(0,false,0),()=>{
                        if(exercise.finished || shown<steps || !tiles[slot].IsEnabled)return;
                        if(route[correct]!=slot)
                        {
                            hint.Text="再想想第 "+(correct+1)+" 步，也可以再看一遍";
                            return;
                        }
                        if(++correct==steps){exercise.Finish(done);return;}
                        paint(steps);
                    },null,Paper,"#FFF4DD",17,LineColor);
                    AutomationProperties.SetName(cell,"脚印 "+(i+1));
                    tiles[i]=cell;
                }
                var again=ActionBtn(view,183,4,116,33,"再看一遍",()=>{
                    if(exercise.finished || shown<steps)return;
                    startedAt=lastTime;
                    shown=-1;
                    exercise.Update(lastTime);
                },"rotate",false,13,Mint,Green);
                // Only play the sequence on first entry or explicit replay.
                // A replay keeps the same order and the answers already entered.
                exercise.drawStep=elapsed=>{
                    lastTime=elapsed;
                    int stage=(int)Math.Min(steps,Math.Max(0,elapsed-startedAt));
                    if(shown==stage)return;
                    paint(stage);
                    again.IsEnabled=stage==steps;
                };
                exercise.Update(0);
                return exercise;
            }
        }
    }
}
