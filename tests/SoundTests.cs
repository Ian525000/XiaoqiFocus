using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xiaoqi
{
    public class SoundTests
    {
        [STAThread] public static int Main()
        {
            try{Desk.TestSounds();return 0;}
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }

    public partial class Desk
    {
        static int soundCount;
        static void ConfirmSound(bool valid,string detail)
        {
            if(!valid)throw new Exception(detail);
            soundCount++;
        }
        void TapSound(string name)
        {
            var b=main.Children.OfType<Button>().FirstOrDefault(p=>AutomationProperties.GetName(p)==name);
            if(b==null && page=="plan")
                b=((StackPanel)planList.Content).Children.OfType<DockPanel>().SelectMany(row=>row.Children.OfType<Button>())
                   .FirstOrDefault(p=>AutomationProperties.GetName(p)==name);
            ConfirmSound(b!=null && b.IsEnabled,"cannot tap "+name+" on "+page);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void CheckSoundLayout(string image)
        {
            TextOptions.SetTextFormattingMode(main,TextFormattingMode.Display);
            main.Measure(new Size(W,H));main.Arrange(new Rect(0,0,W,H));main.UpdateLayout();
            foreach(FrameworkElement e in main.Children)
            {
                double x=Canvas.GetLeft(e),y=Canvas.GetTop(e);
                ConfirmSound(x>=0 && y>=0 && x+e.ActualWidth<=W+1 && y+e.ActualHeight<=H+1,"bounds "+image+" "+e);
                var b=e as Button;
                if(b!=null && b.Content is FrameworkElement)
                    ConfirmSound(((FrameworkElement)b.Content).ActualWidth<=b.ActualWidth+1,"label overflow "+AutomationProperties.GetName(b));
            }
            if(image==null)return;
            var pic=new RenderTargetBitmap(2*W,2*H,192,192,PixelFormats.Pbgra32);
            pic.Render(main);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pic));
            using(var file=File.Create("tests/"+image+".png"))png.Save(file);
        }
        internal static void TestSounds()
        {
            string dir=Path.Combine(Environment.CurrentDirectory,"tests","sound-"+Guid.NewGuid().ToString("N"));
            try
            {
                for(int i=0;i<=6;i++)
                {
                    var full=CuePlayer.Samples((Cue)i,100);
                    var half=CuePlayer.Samples((Cue)i,50);
                    var muted=CuePlayer.Samples((Cue)i,0);
                    int peak=0;
                    for(int p=44;p<full.Length;p+=2)
                    {
                        int s=BitConverter.ToInt16(full,p);peak=Math.Max(peak,Math.Abs(s));
                        if(BitConverter.ToInt16(half,p)!=s/2||BitConverter.ToInt16(muted,p)!=0)
                            throw new Exception("volume "+i);
                    }
                    ConfirmSound(peak>=3000 && peak<16000 && full.Length<110000,"level or duration "+i);
                }
                var time=new DateTime(2026,12,16,6,0,0,DateTimeKind.Utc);
                var e=new Engine(dir,()=>time);
                var d=new Desk(e,true);
                var heard=new List<Cue>();d.AudioTestSink=heard.Add;
                d.Go("settings");d.CheckSoundLayout("SoundEntry");
                d.TapSound("声音与试听");d.CheckSoundLayout("SoundPanel");
                ConfirmSound(e.Sound && e.CatVoice && e.SoundStyle==0 && e.SoundVolume==60,"default");
                for(int i=0;i<6;i++)
                {
                    d.TapSound("试听"+d.cueLabels[i]);
                    ConfirmSound(heard.Last()==(Cue)i,"mapping "+i);
                }
                d.TapSound("音量 40%");d.TapSound("提高音量");d.TapSound("降低音量");
                d.TapSound("小满的猫叫，已开启");d.TapSound("试听完成任务");
                ConfirmSound(heard.Last()==Cue.Simple,"cat disabled");
                d.TapSound("简约提示音");d.TapSound("试听等 AI 到点");d.CheckSoundLayout(null);
                ConfirmSound(heard.Last()==Cue.Simple,"simple");
                d.TapSound("系统原声");d.TapSound("试听解锁新故事");d.CheckSoundLayout(null);
                ConfirmSound(heard.Last()==Cue.System,"system");
                d.TapSound("完全静音");heard.Clear();d.CheckSoundLayout(null);
                d.PreviewCue(Cue.Task);d.TimerSound();d.TaskSound(true);
                var saved=new Engine(dir,()=>time);
                ConfirmSound(heard.Count==0 && !saved.Sound && !saved.CatVoice && saved.SoundStyle==2 && saved.SoundVolume==40,"mute persisted");
                d.BackPage();d.TapSound("到点提示音，已关闭");d.TapSound("声音与试听");
                d.TapSound("小满陪伴");d.TapSound("小满的猫叫，已关闭");
                d.TapSound("返回偏好设置");ConfirmSound(d.page=="settings" && e.Sound,"return");
                d.Go("home");
                foreach(Mode mode in new[]{Mode.Wait,Mode.Reply,Mode.Rest,Mode.Focus,Mode.Start})
                {
                    heard.Clear();int seconds=mode==Mode.Start?120:10;
                    e.Begin(mode,seconds,"计时");d.Started();time=time.AddSeconds(seconds);d.OnTick();d.OnTick();
                    var wanted=mode==Mode.Focus?Cue.Focus:mode==Mode.Start?Cue.Star:mode==Mode.Wait?Cue.Wait:Cue.Back;
                    ConfirmSound(heard.SequenceEqual(new[]{wanted}),"timer "+mode);
                    if(mode==Mode.Focus || mode==Mode.Start)
                    {
                        d.Settle(true);d.Render();d.OnTick();
                        ConfirmSound(heard.Count==1,"timeout+immediate click");
                    }
                    e.Reset();
                }
                d.plans.Add(d.day,"仔细阅读图注\n整理笔记\n准备组会");
                d.OpenPlan();heard.Clear();time=time.AddSeconds(5);
                d.TapSound("完成 仔细阅读图注");d.TapSound("取消完成 仔细阅读图注");
                ConfirmSound(heard.SequenceEqual(new[]{Cue.Task}),"check and undo");
                time=time.AddSeconds(2);d.TapSound("完成 仔细阅读图注");
                var item=d.plans.Items(d.day).First(x=>!x.Done);
                d.StartItem(item);time=time.AddSeconds(30);d.AskFinish(false);d.Settle(true);d.Render();
                ConfirmSound(heard.Count==3 && heard.Last()==Cue.Task && item.Done,"early check no duplicate");
                var last=d.plans.Items(d.day).Single(x=>!x.Done);
                d.StartItem(last);time=time.AddSeconds(15);d.AskFinish(false);d.Settle(true);d.SyncFocus();
                ConfirmSound(d.FinishedToday && d.FinishGreeting==DayPraise && heard.Count==4 &&
                    heard.Last()==Cue.AllDone && d.pet.RenderTransform is TranslateTransform,"final task");
                d.CheckSoundLayout("SoundFinish");
                d.OpenPlan();time=time.AddSeconds(3);
                d.TapSound("取消完成 "+last.Text);d.TapSound("完成 "+last.Text);
                ConfirmSound(heard.Count==5&&heard.Last()==Cue.AllDone && d.planFeedback==DayPraise,"all checked");
                d.CheckSoundLayout("SoundChecklist");
                d.TapSound("取消完成 "+last.Text);
                d.TapSound("取消完成 "+item.Text);
                heard.Clear();
                d.TapSound("完成 "+item.Text);
                d.TapSound("完成 "+last.Text);
                ConfirmSound(heard.SequenceEqual(new[]{Cue.Task,Cue.AllDone}),"fast distinct tasks still celebrate");
                heard.Clear();time=time.AddSeconds(10);
                d.temporarilyHidden=true;d.AnnounceFinish();d.temporarilyHidden=false;
                e.Sound=false;d.AnnounceFinish();d.TaskSound(true);
                e.Sound=true;e.SoundVolume=0;d.TimerSound();
                ConfirmSound(heard.Count==0,"hidden and mute");
                var copy=new Desk(new Engine(dir,()=>time),true);
                copy.AudioTestSink=heard.Add;copy.Render();copy.OnTick();
                ConfirmSound(heard.Count==0,"restart silent");
                Console.WriteLine("Sound checks passed: "+soundCount);
            }
            finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
    }
}
