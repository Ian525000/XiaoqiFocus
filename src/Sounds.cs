using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Xiaoqi
{
    internal enum Cue { Focus, Task, Wait, Back, AllDone, Star, Simple, System, Quiet }

    // Play embedded mono PCM directly. No temporary WAV files, changes to mixer
    // volume or Windows sound scheme. Keep the buffer pinned until stopped.
    internal sealed class CuePlayer
    {
        const uint Async=1, NoDefault=2, Memory=4;
        [DllImport("winmm.dll",EntryPoint="PlaySoundW",ExactSpelling=true)]
        static extern bool PlaySound(IntPtr data,IntPtr module,uint flags);
        GCHandle playing;
        bool system;
        static readonly string[] files={"focus","meow","bell","back","pair","star","simple"};
        internal static byte[] Samples(Cue cue,int volume)
        {
            string name=files[(int)cue]+".wav";
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if(stream==null)throw new InvalidDataException("Missing "+name);
                using(var reader=new BinaryReader(stream))
                {
                    var wave=reader.ReadBytes((int)stream.Length);
                    if(wave.Length<46 || wave.Length%2!=0 || BitConverter.ToUInt32(wave,0)!=0x46464952 ||
                        BitConverter.ToUInt32(wave,8)!=0x45564157 || BitConverter.ToUInt32(wave,12)!=0x20746D66 ||
                        BitConverter.ToInt32(wave,16)!=16 || BitConverter.ToUInt16(wave,20)!=1 ||
                        BitConverter.ToUInt16(wave,22)!=1 || BitConverter.ToInt32(wave,24)!=44100 ||
                        BitConverter.ToUInt16(wave,34)!=16 || BitConverter.ToUInt32(wave,36)!=0x61746164 ||
                        BitConverter.ToInt32(wave,40)!=wave.Length-44)throw new InvalidDataException(name);
                    volume=Math.Min(100,Math.Max(0,volume));
                    for(int i=44;i<wave.Length;i+=2)
                    {
                        int value=BitConverter.ToInt16(wave,i)*volume/100;
                        wave[i]=(byte)value;
                        wave[i+1]=(byte)(value>>8);
                    }
                    return wave;
                }
            }
        }
        internal void Stop()
        {
            if(!playing.IsAllocated && !system)return;
            PlaySound(IntPtr.Zero,IntPtr.Zero,0);
            if(playing.IsAllocated)playing.Free();
            system=false;
        }
        internal bool Play(Cue cue,int volume)
        {
            Stop();
            if(cue==Cue.Quiet)return true;
            if(cue==Cue.System)
            {
                System.Media.SystemSounds.Asterisk.Play();system=true;return true;
            }
            byte[] bytes;
            try {bytes=Samples(cue,volume);}
            catch(IOException){return false;}
            catch(InvalidDataException){return false;}
            playing=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            if(PlaySound(playing.AddrOfPinnedObject(),IntPtr.Zero,Async|NoDefault|Memory))return true;
            playing.Free();return false;
        }

        internal static Cue Choose(Engine data,Cue requested)
        {
            if(!data.Sound)return Cue.Quiet;
            if(data.SoundStyle==2)return Cue.System;
            if(data.SoundVolume==0)return Cue.Quiet;
            if(data.SoundStyle==1 || (!data.CatVoice&&(requested==Cue.Task||requested==Cue.AllDone)))
                return Cue.Simple;
            return requested;
        }
    }

    public partial class Desk
    {
        const string DayPraise="今天的事情都做完啦，辛苦啦！";
        readonly CuePlayer tones=new CuePlayer();
        readonly string[] audioStyles={"小满陪伴","简约提示音","系统原声","完全静音"};
        readonly string[] cueLabels={"专注到点","完成任务","等 AI 到点","休息或回复结束","今日全部完成","解锁新故事"};
        DateTime lastExpiry=DateTime.MinValue;
        string expiryRound="";
        string audioMessage="";
        internal Action<Cue> AudioTestSink {get;set;}
        int CurrentStyle {get{return state.Sound?state.SoundStyle:3;}}
        string SoundSummary
        {
            get{return audioStyles[CurrentStyle]+(CurrentStyle==2?"   ·   跟随 Windows 音量":
                CurrentStyle==3?"   ·   保留画面提醒":"   ·   音量 "+state.SoundVolume+"%");}
        }
        bool FinishedToday
        {
            get{
                if(!state.TaskDone || state.PlanId=="")return false;
                var today=plans.Items(state.LocalNow.Date);
                return today.Any(x=>x.Id==state.PlanId) && today.All(x=>x.Done);
            }
        }
        bool Ring(Cue requested,bool preview)
        {
            Cue cue=CuePlayer.Choose(state,requested);
            if(cue==Cue.Quiet || quitting || (!preview && (temporarilyHidden||Capturing)))return false;
            if(testing)
            {
                if(AudioTestSink!=null)AudioTestSink(cue);
                return true;
            }
            return tones.Play(cue,state.SoundVolume);
        }
        void TimerSound()
        {
            Cue cue=mode==Mode.Wait?Cue.Wait:!FocusTimer?Cue.Back:NewStory?Cue.Star:Cue.Focus;
            if(Ring(cue,false) && FocusTimer)
            {
                expiryRound=state.RoundId;
                lastExpiry=state.LocalNow;
            }
        }
        void TaskSound(bool last,bool fromTimer=false)
        {
            // Only an explicit completion gets a meow. A recent timeout has
            // priority. Never enqueue a delayed second call after the user leaves.
            double elapsed=(state.LocalNow-lastExpiry).TotalMilliseconds;
            if(!fromTimer || state.RoundId!=expiryRound || elapsed<0 || elapsed>=1600)
                Ring(last?Cue.AllDone:Cue.Task,false);
            if(pet!=null && style.Motion)
            {
                pet.Source=Kitty.Draw(3,state.Equipped,false);
                var hop=new TranslateTransform();
                pet.RenderTransform=hop;
                var motion=new DoubleAnimationUsingKeyFrames();
                int[] offsets=last?new[]{0,-12,0,-7,0}:new[]{0,3,0};
                for(int i=0;i<offsets.Length;i++)
                    motion.KeyFrames.Add(new EasingDoubleKeyFrame(offsets[i],
                        KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i*145)),
                        new QuadraticEase{EasingMode=i%2==1?EasingMode.EaseOut:EasingMode.EaseIn}));
                hop.BeginAnimation(TranslateTransform.YProperty,motion);
            }
        }
        void SetAudioPreference(Action set)
        {
            tones.Stop();audioMessage="";
            Preference(set);
        }
        void PreviewCue(Cue cue)
        {
            bool ok=Ring(cue,true);
            audioMessage=ok?"刚刚试听了「"+cueLabels[(int)cue]+"」":"未能播放，请检查音频设备。";
            Render();
        }
        void SoundSettings()
        {
            int selected=CurrentStyle;
            bool companion=selected==0,custom=selected<2;
            bool audible=selected==2 || (custom && state.SoundVolume>0);
            Box(main,24,59,500,82,Mint,15);
            Cat(main,35,66,66,selected==3?2:3,state.Equipped);
            string[] examples={"做完一件事，听小满轻轻喵一声。","每次只响一声轻短的提示音。","沿用 Windows 的系统提示音。","只看小满的动作和屏幕提示。"};
            Text(main,SoundSummary,111,73,399,17,Green,true);
            Text(main,companion&&!state.CatVoice?"任务完成时用轻音代替猫叫。":examples[selected],111,105,400,14,Muted);
            for(int i=0;i<4;i++)
            {
                int n=i;
                ActionBtn(main,24+i*127,158,119,42,audioStyles[i],()=>SetAudioPreference(()=>{
                    state.Sound=n!=3;if(state.Sound)state.SoundStyle=n;
                }),null,i==selected,14);
            }
            Text(main,"提示音量",25,224,105,15,Ink,true);
            if(custom)
            {
                Text(main,state.SoundVolume+"%",460,222,64,16,Green,true,true);
                Small(main,120,217,"minus","降低音量",()=>SetAudioPreference(()=>state.SoundVolume=Math.Max(0,state.SoundVolume-10)));
                Small(main,423,217,"add","提高音量",()=>SetAudioPreference(()=>state.SoundVolume=Math.Min(100,state.SoundVolume+10)));
                for(int i=0;i<10;i++)
                {
                    int v=(i+1)*10;
                    var bar=new Canvas{Width=24,Height=32};
                    Box(bar,0,9,23,14,v<=state.SoundVolume?Green:LineColor,4);
                    Btn(main,159+26*i,217,25,32,bar,()=>SetAudioPreference(()=>state.SoundVolume=v),"音量 "+v+"%");
                }
            }
            else Text(main,selected==3?"静音时保留上次的音量":"使用 Windows 的系统声音音量",147,224,375,14,Muted);
            Text(main,"任务完成时让小满叫一声",25,271,376,15,Ink,true);
            Toggle(main,481,266,companion&&state.CatVoice,"小满的猫叫",v=>SetAudioPreference(()=>state.CatVoice=v)).IsEnabled=companion;
            Box(main,24,311,500,1,LineColor);
            Text(main,"试听",25,328,78,16,Ink,true);
            Text(main,!audible?"当前静音":selected==2?"每个场景使用同一种系统声音":selected==1?"每个场景使用同一种轻音":"点击下方的场景，听听它的声音",96,331,426,13,Muted).TextAlignment=TextAlignment.Right;
            for(int i=0;i<6;i++)
            {
                int n=i;
                var b=ActionBtn(main,24+255*(i%2),366+55*(i/2),245,45,cueLabels[i],()=>PreviewCue((Cue)n),"play",false,15,Mint,Green);
                AutomationProperties.SetName(b,"试听"+cueLabels[i]);b.IsEnabled=audible;
            }
            Text(main, String.IsNullOrEmpty(audioMessage)?"刚响过到点提示时，立即打勾不会再响。":audioMessage,25,533,499,13,Muted,false,true);
            ActionBtn(main,24,563,500,40,"返回偏好设置",BackPage,"back",true,14);
        }
    }
}
