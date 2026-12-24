using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Xiaoqi
{
    public partial class Desk
    {
        // Only an explicit Save writes the note. Re-rendering the window, or
        // switching between days, must not discard an unfinished reflection.
        readonly Dictionary<DateTime,string> reviewDrafts=new Dictionary<DateTime,string>();
        TextBox reviewInput;
        TextBlock promptLine,promptTime,promptCount;

        void RefreshReviewStats()
        {
            var date=state.LocalNow.Date;
            var items=plans.Items(date);
            int count=items.Count,finished=items.Count(x=>x.Done);
            promptLine.Text=date.ToString("M月d日")+"  ·  "+(count==0?"没列计划也能写小结。":
                finished==count?"计划都完成了，给自己点个赞。":"想想明天从哪里接着做。");
            promptTime.Text=TimeSpent(state.FocusSecondsOn(date));
            promptCount.Text=count==0?"今天没列计划":finished+" / "+count+" 件";
        }

        Canvas ReviewPrompt()
        {
            var pane=Frame(415,222,"#FCFFFD",17);
            Cat(pane,14,10,62,2,state.Equipped);
            Text(pane,"今天辛苦啦，一起复盘吗？",86,17,281,17,Ink,true);
            promptLine=Text(pane,"",86,48,311,13,Muted);
            Small(pane,372,10,"close","关闭复盘提醒",HideReview);

            Box(pane,18,83,379,63,Mint,11);
            Text(pane,"已结算专注",34,90,179,12,Muted);
            promptTime=Text(pane,"",34,111,180,16,Green,true);
            Box(pane,219,96,1,37,"#C7DED2");
            Text(pane,"计划完成",240,90,147,12,Muted);
            promptCount=Text(pane,"",240,111,147,16,Green,true);
            RefreshReviewStats();

            ActionBtn(pane,18,160,155,43,"今晚跳过",HideReview,null,false,14,Clear,Muted);
            ActionBtn(pane,183,160,214,43,"开始复盘",()=>{
                HideReview();
                if(StillToday())OpenReview(day);
            },"notes",true,15);
            pane.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;HideReview();}};
            return pane;
        }

        void ReviewBanner(int seconds,string message)
        {
            var band=Box(main,24,59,500,109,"#253F61",15);
            band.Background=new LinearGradientBrush(Color.FromRgb(27,57,80),Color.FromRgb(63,77,128),0);
            Text(main,"已结算专注",44,72,250,13,"#C1E0ED");
            Text(main,TimeSpent(seconds),43,92,300,22,Paper,true);
            Text(main,message,44,133,318,14,"#ECF7FC");
            // A few pixel stars and a crescent above the cat's sleeping spot.
            var sky=Put(main,new Canvas(),355,64,155,99);
            foreach(var star in new[]{new[]{8,47},new[]{55,18},new[]{134,27},new[]{27,77},new[]{146,65}})
            {
                Box(sky,star[0],star[1]-3,2,8,"#FFDF92");
                Box(sky,star[0]-3,star[1],8,2,"#FFF3C3");
            }
            string[] moon={"   ##   ","  ##    "," ##     "," ##     "," ###    ","  #### #","   #### "};
            for(int i=0;i<moon.Length;i++)
                for(int j=0;j<moon[i].Length;j++)
                    if(moon[i][j]=='#')Box(sky,12+3*j,10+3*i,3,3,"#FFE9A3");
            Box(sky,39,84,91,6,"#233959",3);
            Cat(sky,37,1,96,2,state.Equipped);
        }

        void ReviewTasks(List<PlanItem> items)
        {
            int count=items.Count,finished=items.Count(i=>i.Done);
            Text(main,"计划回顾",24,185,140,16,Ink,true);
            Text(main,count==0?"没有列计划":"已完成 "+finished+" 件    ·    待继续 "+(count-finished)+" 件",
                164,187,360,14,Green,true).TextAlignment=TextAlignment.Right;
            Box(main,24,219,500,5,Soft,2);
            if(finished!=0)Box(main,24,219,500.0*finished/count,5,Green,2);
            if(count==0)
            {
                Put(main,Icon("notes",30,"#70A18B"),259,273);
                Text(main,"清单空着也没关系，可以在下面写两句。",24,319,500,14,Muted,false,true);
                return;
            }
            var list=new StackPanel();
            foreach(var item in items.OrderByDescending(i=>i.Done))
            {
                var row=new DockPanel{Margin=new Thickness(0,7,5,7)};
                var badge=new Border{Background=B(item.Done?Mint:"#FFF4DF"),CornerRadius=new CornerRadius(7),
                    Padding=new Thickness(9,5,9,5),Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Top,
                    Child=Label(item.Done?"已完成":"待继续",13,item.Done?Green:Gold,true)};
                DockPanel.SetDock(badge,Dock.Left);
                row.Children.Add(badge);
                var name=Label(item.Text,15,Ink);
                name.TextWrapping=TextWrapping.Wrap;
                name.TextTrimming=TextTrimming.None;
                name.ToolTip=item.Text;
                row.Children.Add(name);
                list.Children.Add(row);
            }
            Put(main,new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false},24,233,500,167);
        }

        void ReviewPage()
        {
            DateTime date=reviewDate.Date;
            var items=plans.Items(date);
            int seconds=state.FocusSecondsOn(date);
            bool saved=plans.Reviewed(date);
            string note;
            bool drafting=reviewDrafts.TryGetValue(date,out note);
            if(!drafting)note=plans.ReviewNote(date);
            bool reading=saved && !drafting;
            ReviewBanner(seconds,items.Count>0 && items.All(i=>i.Done)?"计划都完成啦，可以安心歇会儿了。":
                seconds>0?"每一次回到手头的事，都算进步。":"这一天，有什么想记下来的吗？");
            ReviewTasks(items);
            Box(main,24,405,500,1,LineColor);
            Text(main,"一句小结",24,418,144,16,Ink,true);
            var status=Text(main,reading?"已保存":drafting?"草稿未保存":"选填，可直接保存",161,420,363,13,reading?Green:Muted,reading);
            status.TextAlignment=TextAlignment.Right;
            reviewInput=PlanEntry(main,24,450,500,85,reading?"没有填写小结。":"哪一点最有收获？下次从哪一步开始？",note);
            var edit=reviewInput;
            AutomationProperties.SetName(edit,"复盘小结");
            edit.IsReadOnly=reading;
            if(!reading)
            {
                edit.TextChanged+=(s,e)=>{
                    reviewDrafts[date]=edit.Text;
                    status.Text="草稿未保存";
                    status.Foreground=B(Muted);
                };
            }
            ActionBtn(main,24,554,187,46,"返回清单",BackPage,"back",false,15);
            if(reading)
                ActionBtn(main,224,554,300,46,"编辑小结",()=>{
                    reviewDrafts[date]=note;
                    Render();
                    reviewInput.Focus();
                    reviewInput.CaretIndex=reviewInput.Text.Length;
                },"edit",true,15);
            else
                ActionBtn(main,224,554,300,46,"保存复盘",()=>{
                    if(!plans.SaveReview(date,edit.Text))
                    {
                        reviewDrafts[date]=edit.Text;
                        status.Text="保存失败，草稿还在，请重试";
                        status.Foreground=B("#975523");
                        return;
                    }
                    reviewDrafts.Remove(date);
                    Render();
                },"check",true,15);
        }
    }
}
