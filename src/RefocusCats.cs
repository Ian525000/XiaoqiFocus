using System;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Xiaoqi
{
    public partial class Desk
    {
        public sealed partial class Exercise
        {
            internal static Exercise SpotCat(Action done,Action close)
            {
                var game=new Exercise("找到不同的小满",close);
                var hint=Text(game.View,"点出唯一一只不一样的小满",0,42,348,15,Green,true,true);

                // Keep every sprite still. Each difference is visible from its shape.
                ImageSource common,unique;
                string clue;
                int hat=shuffle.Next(4);
                switch(shuffle.Next(4))
                {
                    case 0:
                        common=Kitty.Draw(0,hat,false);
                        unique=Kitty.Draw(0,hat,true);
                        clue="看看眼睛，谁悄悄眯起了眼？";
                        break;
                    case 1:
                        common=Kitty.Draw(0,1,false);
                        unique=Kitty.Draw(0,3,false);
                        clue="看看耳朵中间，谁戴着小皇冠？";
                        break;
                    case 2:
                        common=Kitty.Draw(0,hat,false);
                        unique=Kitty.Draw(5,hat,false);
                        clue="看看小爪子，谁在伸手要抱抱？";
                        break;
                    default:
                        common=Kitty.Draw(0,hat,false);
                        unique=Kitty.Draw(4,hat,false);
                        clue="看看怀里，谁藏着一封信？";
                        break;
                }

                int target=shuffle.Next(12);
                for(int i=0;i<12;i++)
                {
                    bool different=i==target;
                    var image=new Image{Width=62,Height=62,Source=different?unique:common};
                    RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
                    var cell=Btn(game.View,18+i%4*80,74+i/4*78,72,70,image,()=>{
                        if(game.finished)return;
                        if(different)game.Finish(done);
                        else hint.Text=clue;
                    },null,"#FFF8EC","#FCEBCB",12,"#F1E4CA");
                    AutomationProperties.SetName(cell,"小满 "+(i+1));
                }
                return game;
            }
        }
    }
}
