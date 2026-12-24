using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace Xiaoqi
{
    public partial class Desk
    {
        ImageSource AlbumImage(int slot)
        {
            int m=Story.Ends[slot];
            if(slot==4)
            {
                int place=new[]{0,2,3}[style.Photo];
                return Picture(6000,place,-1);
            }
            var s=Story.All[Story.Last(m)];
            return Picture(m,s.Place,m,1);
        }
        void Album()
        {
            int photos=0;
            foreach(int end in Story.Ends)if(end<=Age)photos++;
            Text(main,albumSlot<0?"一起走过的日子":Story.Photos[albumSlot],25,339,282,18,Ink,true);
            if(Age>=4800)ActionBtn(main,365,334,159,34,"交换照片位置",()=>{
                style.Order=(style.Order+1)%4;style.Save();Render();
            },"rotate",false,13,Mint,Green);
            else Text(main,"已收藏  "+photos+" / 5",380,343,143,14,Green,true).TextAlignment=TextAlignment.Right;
            for(int i=0;i<5;i++)
            {
                int slot=i<4 && Age>=4800?(i+style.Order)%4:i;
                bool ready=slot<photos,chosen=slot==albumSlot;
                double x=24+101*i;
                var frame=new Canvas{Height=92,Width=96,IsHitTestVisible=false};
                if(ready)ArtPanel(frame,AlbumImage(slot),5,5,86,56,7);
                else
                {
                    Box(frame,5,5,86,56,"#E7EEE9",7);
                    Put(frame,Icon("lock",18,"#789489"),39,24);
                }
                Text(frame,Story.Ends[slot]/60+" 小时",2,66,92,13,chosen?Green:Muted,true,true);
                var b=Btn(main,x,382,96,92,frame,()=>{albumSlot=slot;Render();},ready?"查看合影"+Story.Photos[slot]:"等待解锁"+Story.Photos[slot],
                    chosen?Mint:Soft,Mint,11,chosen?Green:LineColor);
                b.IsEnabled=ready;
            }
            int selected=albumSlot>=0?albumSlot:photos-1;
            if(selected>=0)
            {
                if(albumSlot<0)Text(main,"最近收藏  ·  "+Story.Photos[selected],25,496,496,15,Green,true);
                else Text(main,"第"+"一二三四五"[selected]+"章  ·  "+Story.Names[selected]+"     "+Story.Ends[selected]/60+" 小时纪念",25,496,497,15,Green,true);
                ActionBtn(main,24,550,211,48,"成长手册",OpenBook,"list");
                ActionBtn(main,247,550,277,48,selected==4?"重拍与保存纪念卡":"回看这段故事",()=>{
                    if(selected==4)Go("graduate");else ShowStory(Story.Last(Story.Ends[selected]));
                },selected==4?"album":"play",true,15);
            }
            else
            {
                Text(main,"再专注 "+SpanLabel(360-Age)+"，和小满拍第一张合影。",25,499,495,14,Green,true);
                ActionBtn(main,24,550,500,48,"看看成长手册",OpenBook,"list",true,15);
            }
        }
        void Furnish()
        {
            Text(main,"家园景色",25,337,148,16,Ink,true);
            Text(main,style.Scene<0?"按本地时间切换已解锁的景色":"已选"+scenes[style.Scene+1]+"，可随时切换",177,340,346,13,Muted).TextAlignment=TextAlignment.Right;
            for(int i=0;i<scenes.Length;i++)
            {
                int n=i-1;bool selected=style.Scene==n;
                int at=n<0?0:HomeStyle.SceneAt[n];
                bool available=Age>=at;
                double x=24+84*i;
                var b=ActionBtn(main,x,371,79,34,scenes[i],()=>{style.Scene=n;style.Save();Render();},
                    !available?"lock":selected?"check":null,selected,13);
                if(!available){b.IsEnabled=false;Text(main,at/60+" 小时",x,407,79,11,Muted,false,true);}
            }
            Text(main,"书桌",25,437,74,15,Ink,true);
            for(int i=0;i<4;i++)
            {
                int n=i;
                var b=ActionBtn(main,87+i*111,430,104,36,desks[i],()=>{
                    style.Desk=n;
                    if(style.Scene!=4)style.Scene=3;
                    style.Save();Render();
                },null,i==style.Desk&&Age>=3300,13);
                b.IsEnabled=Age>=3300;
            }
            Text(main,Age<3300?"55 小时开放四种陈设。":"选择陈设会自动切换到书房。",25,478,496,13,Muted);
            int place=0;
            foreach(var item in ShopItem.All.Where(v=>v.Furniture))
            {
                int id=item.Id,cost=item.Price;
                string name=item.Name;
                bool own=state.Owned.Contains(id),active=own && (id==ShopItem.Rug?style.Rug:style.Tea);
                double x=24+255*place++;
                Box(main,x,517,245,80,active?Mint:Soft,12);
                Text(main,name,x+13,529,103,15,Ink,true);
                Text(main,active?"已摆放":own?"已收藏":"家园装饰",x+13,557,104,12,Muted);
                string title=own?active?"收起":"摆放":cost+" 金币";
                var button=ActionBtn(main,x+121,538,112,37,title,()=>{
                    if(!own && !state.BuyDecoration(id,cost))return;
                    if(id==ShopItem.Rug)style.Rug=!active;else style.Tea=!active;
                    style.Save();Render();
                },own?(active?"minus":"add"):null,!active&&(own||state.Coins>=cost),14,Paper,Green);
                button.IsEnabled=own||state.Coins>=cost;
                AutomationProperties.SetName(button,(own?title:"兑换")+name);
            }
        }

        void Wardrobe()
        {
            int pos=0;
            foreach(var item in ShopItem.All.Where(v=>!v.Furniture))
            {
                int n=item.Id,cost=item.Price;
                double x=24+84*(pos%6),y=333+110*(pos/6);
                pos++;
                bool available=item.Unlocked(state),wear=state.Equipped==n,own=state.Owned.Contains(n)||cost==0;
                var row=new Canvas{Width=77,Height=103,IsHitTestVisible=false};
                Cat(row,11,1,55,0,n);
                Text(row,item.Name,1,55,75,13,Ink,true,true);
                if(available&&!own)Put(row,Row(Coin(15),Label(cost+"",13,Gold,true)),cost<10?23:cost<100?20:16,76,double.NaN,21);
                else Text(row,!available?(Age<item.Minutes?item.Minutes/60+" 小时":"需小皇冠"):
                    wear?"穿戴中":"穿戴",0,77,77,13,wear?Green:Muted,true,true);
                var b=Btn(main,x,y,79,104,row,()=>{
                    state.Buy(n,cost);Render();
                },own?"穿戴"+item.Name:"消费 "+cost+" 金币兑换"+item.Name,wear?Mint:Soft,"#DBF1E5",11,wear?Green:null);
                b.IsEnabled=available && (own||state.Coins>=cost);
            }
            var offer=new CollectionOffer(state);
            Text(main,CollectionProgress(offer),25,557,314,14,Green,true);
            Text(main,"每 10 分钟 1 枚，每天满 25 分钟再得 2 枚。",25,580,314,13,Muted);
            if(offer.Missing.Length==0)ActionBtn(main,352,558,156,42,"去布置家园",()=>ChangeShelf(2),"settings",false,14,Mint,Green);
            else if(FinishedStory)CollectionButton(offer,558);
            else Text(main,"100 小时可一键换齐",333,568,190,14,Muted,true).TextAlignment=TextAlignment.Right;
        }

        static string CollectionProgress(CollectionOffer offer)
        {
            return "已收藏  "+(offer.Total-offer.Missing.Length)+" / "+offer.Total+" 件"+
                (offer.Discount>0?"    ·    通关可补足":offer.Price>0?"    ·    还需 "+offer.Price+" 枚":"    ·    全部集齐");
        }

        int previousShelf;
        void CollectionButton(CollectionOffer offer,double y)
        {
            ActionBtn(main,352,y,156,42,"一键换齐 "+offer.Missing.Length+" 件",()=>{
                previousShelf=shelf;
                ChangeShelf(4);
            },"check",false,14,"#FFF1CD","#81510C");
        }

        static void FurniturePreview(Panel panel,double x,double y,int id)
        {
            var tile=Put(panel,new Canvas(),x,y,42,42);
            if(id==ShopItem.Rug)
            {
                for(int k=0;k<8;k++)Box(tile,5+k*4,10,2,24,"#CDA379");
                Box(tile,2,12,38,20,"#693E39");
                Box(tile,4,14,34,16,"#B5484A");
                Box(tile,4,15,34,1,"#FFE4AF");
                Box(tile,4,28,34,1,"#FFE4AF");
                for(int k=0;k<3;k++)
                {
                    Box(tile,10+k*10,19,2,6,"#FFE4AF");
                    Box(tile,8+k*10,21,6,2,"#FFE4AF");
                }
                return;
            }
            for(int k=0;k<2;k++)
            {
                Box(tile,7+k*24,22,4,13,"#885632");
                Box(tile,8+k*24,22,2,12,"#C1764C");
                Box(tile,14+k*13,13,5,5,"#5B4136");
                Box(tile,8+k*13,12,9,8,"#5B4136");
                Box(tile,9+k*13,13,6,6,"#B8DECC");
                Box(tile,10+k*13,13,5,1,"#976147");
                Box(tile,11+k*13,7,2,3,"#A4C7BF");
            }
            Box(tile,2,20,38,6,"#593D32");
            Box(tile,3,21,36,3,"#FFB379");
        }

        void Checkout()
        {
            var offer=new CollectionOffer(state);
            Text(main,"换齐剩余的 "+offer.Missing.Length+" 件装扮？",24,69,500,21,Ink,true);
            Text(main,"只收下未拥有的物品，保留当前的穿戴和家园布置。",25,111,498,15,Muted);
            int pos=0;
            foreach(var item in ShopItem.All.Where(v=>v.Price>0))
            {
                bool own=state.Owned.Contains(item.Id);
                double x=24+254*(pos%2),y=154+56*(pos/2);
                pos++;
                Box(main,x,y,246,50,own?Soft:"#FFF8E9",10);
                if(item.Furniture)FurniturePreview(main,x+8,y+4,item.Id);
                else Cat(main,x+8,y+4,42,0,item.Id);
                Text(main,item.Name,x+57,y+14,100,14,Ink,true);
                if(own)Text(main,"已收藏",x+170,y+15,72,13,Muted,true);
                else Put(main,Row(Coin(16),Label(item.Price+"",14,Gold,true)),x+172,y+13,double.NaN,24);
            }
            Box(main,24,453,500,77,Mint,12);
            Text(main,"共 "+offer.Price+" 枚"+(offer.Discount>0?"   ·   通关补足 "+offer.Discount+" 枚":""),
                 40,463,465,15,Green,true);
            Text(main,"现有 "+offer.Balance+" 枚，兑换后剩余 "+(offer.Balance-offer.Due)+" 枚。",40,493,465,14,Muted);
            ActionBtn(main,24,551,188,47,"稍后再换",()=>ChangeShelf(previousShelf),"back");
            var button=ActionBtn(main,225,551,299,47,"确认兑换  ·  支付 "+offer.Due+" 枚",()=>{
                if(page!="shop"||shelf!=4)return;
                if(state.RedeemCollection(offer))ChangeShelf(3);
                else Render();
            },"check",true,15);
            button.IsEnabled=state.CollectionReady && offer.Missing.Length>0;
        }
    }
}
