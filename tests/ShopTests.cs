using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace Xiaoqi
{
    internal static class ShopTests
    {
        static int checks;
        static DateTime now;
        static string root;
        static Engine Open() { return new Engine(root,()=>now); }
        static void Check(bool test,string message)
        {
            if(!test)throw new Exception("Shop: "+message);
            checks++;
        }

        static void Catalogue()
        {
            var all=ShopItem.All;
            Check(all.Select(i=>i.Id).Distinct().Count()==all.Count,"IDs must be unique");
            Check(all.All(i=>i.Price>=0 && i.Minutes>=0 && i.Minutes<=6000),"100h gate ceiling");
            Check(all.Sum(i=>i.Price)<=600,"all items must fit the 100h base reward without bonuses");
            Check(Story.All.All(s=>s.At<=6000) && Story.Ends.Max()==6000 &&
                HomeStyle.SceneAt.Max()<=6000,"all stories, photos and scenes unlock by 100h");
            Check(ShopItem.Find(1).Price==3 && ShopItem.Find(2).Price==8 && ShopItem.Find(3).Price==15 &&
                ShopItem.Find(4).Price==20 && ShopItem.Find(10).Price==50 && ShopItem.Find(11).Price==100,
                "original prices unchanged");
            Check(all.Count(i=>i.Furniture)==2 && all.Count(i=>!i.Furniture)==12,
                "new slot requires corresponding layout tests");
            // A sprite falling back to the unadorned pose should fail even on the tiny timer cat.
            for(int pose=0;pose<6;pose++)
            {
                var hashes=new HashSet<int>();
                foreach(var item in all.Where(i=>!i.Furniture))
                {
                    var picture=(BitmapSource)Kitty.Draw(pose,item.Id,false);
                    var data=new int[picture.PixelWidth*picture.PixelHeight];
                    picture.CopyPixels(data,picture.PixelWidth*4,0);
                    int hash=17;
                    unchecked{foreach(int pixel in data)hash=hash*31+pixel;}
                    Check(hashes.Add(hash),"missing or duplicate artwork for "+item.Name+", pose "+pose);
                }
            }
        }

        static void Focus(Engine e,int seconds)
        {
            e.Begin(Mode.Focus,seconds,"模拟计时");
            now=now.AddSeconds(seconds);
            Check(e.Tick()&&!e.SaveFailed,"settle simulated round");
        }

        static Engine ReachGoal()
        {
            var e=Open();
            DateTime day=new DateTime(2026,1,1,12,0,0,DateTimeKind.Local);
            // Twenty minutes a day deliberately excludes all daily bonuses. Reload
            // partway through and split the final round one second before the gate.
            for(int i=0;i<300;i++)
            {
                now=day.AddDays(i).ToUniversalTime();
                Focus(e,i==299?1199:1200);
                Check(e.LastReward==(i==299?1:2),"no daily bonuses");
                if(i%100==99)e=Open();
            }
            Check(e.LifetimeSeconds==359999 && !e.CollectionReady && !e.RedeemCollection(new CollectionOffer(e))
                && e.Coins==599 && e.Owned.Count==1,"99:59:59 cannot redeem");
            Focus(e,1);
            e=Open();
            Check(e.LifetimeSeconds==360000 && e.CollectionReady && e.HundredDate!=null && e.Coins==600
                && e.Owned.Count==1 && e.FocusDays==300,"exactly 100h, no automatic purchase");
            return e;
        }

        static void Checkout(Engine e)
        {
            int sum=ShopItem.All.Sum(i=>i.Price);
            var offer=new CollectionOffer(e);
            Check(offer.Price==sum && offer.Due==sum && offer.Discount==0,"all affordable without subsidies");
            Check(!e.BuyDecoration(11,0) && !e.Buy(1,0) && !e.Buy(7,0),"cannot bypass price or crown");
            // Exclusive lock forces save failure without damaging the original.
            using(File.Open(Path.Combine(root,"state.xml"),FileMode.Open,FileAccess.Read,FileShare.None))
                Check(!e.RedeemCollection(offer) && e.SaveFailed && e.Coins==600 &&
                    e.Owned.Count==1 && e.Equipped==0,"failed checkout rolls back in memory");
            Check(e.RedeemCollection(offer) && !e.SaveFailed && e.Coins==600-sum && e.Equipped==0,
                "retry succeeds with one coin deduction");
            Check(!e.RedeemCollection(offer) && !e.RedeemCollection(new CollectionOffer(e)),"no repeat orders");
            e=Open();
            foreach(var item in ShopItem.All)
            {
                Check(item.Unlocked(e),"all gates open after purchase");
                Check(item.Furniture?e.BuyDecoration(item.Id,item.Price):e.Buy(item.Id,item.Price),
                    "can use "+item.Name);
                Check(e.Coins==600-sum && !e.SaveFailed,"no duplicate costs");
            }
            e=Open();
            Check(e.Owned.Count==ShopItem.All.Count && e.Equipped==ShopItem.CrownAndCape &&
                e.Coins==600-sum,"persists all items and correct balance");
            Console.WriteLine("100 h without daily bonuses: 600 coins earned, "+sum+" spent, "+e.Coins+" left.");
        }

        static void Legacy(int coins)
        {
            string file=Path.Combine(root,"state.xml");
            var ledger=XDocument.Load(file);
            ledger.Root.Element("home").ReplaceWith(new XElement("home",
                new XAttribute("coins",coins),new XAttribute("equipped",3),
                new XElement("item",0),new XElement("item",3),new XElement("item",10)));
            ledger.Save(file);
            Engine e=Open();
            int price=ShopItem.All.Sum(i=>i.Price)-65;
            var offer=new CollectionOffer(e);
            Check(offer.Price==price && e.Equipped==3 && e.Coins==coins && e.Owned.Count==3,
                "old balance, crown and rug loaded unchanged");
            if(coins>=8)
            {
                Check(e.Buy(2,8) && !e.RedeemCollection(offer),"reject stale offer");
                Check(e.Buy(3,15),"restore crown");
                coins-=8;price-=8;
                offer=new CollectionOffer(e);
            }
            Check(offer.Due==Math.Min(price,coins) && offer.Discount==Math.Max(0,price-coins),
                "discount covers exactly the shortfall");
            Check(e.RedeemCollection(offer),"redeem legacy balance");
            e=Open();
            Check(e.Coins==Math.Max(0,coins-price) && e.Equipped==3 && new CollectionOffer(e).Missing.Length==0 &&
                !e.RedeemCollection(offer),"legacy unlock persists without credit or repeated charges");
        }

        [STAThread] static int Main()
        {
            root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"shop-test-"+Guid.NewGuid().ToString("N"));
            now=DateTime.UtcNow;
            try
            {
                Catalogue();
                Checkout(ReachGoal());
                Legacy(0);
                Legacy(22);
                Legacy(563);
                Console.WriteLine("Catalogue, collection guarantee, checkout and migration: "+checks+" checks passed.");
                return 0;
            }
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            finally
            {
                if(Directory.Exists(root))
                {
                    foreach(string file in Directory.GetFiles(root,"state.xml*"))File.Delete(file);
                    Directory.Delete(root,false);
                }
            }
        }
    }
}
