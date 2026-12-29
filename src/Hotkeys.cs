using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Xml;
using System.Xml.Linq;

namespace Xiaoqi
{
    // The high byte contains Windows MOD_ALT, MOD_CONTROL and MOD_SHIFT flags.
    // Stable command IDs also index the serialized keyboard assignments.
    internal sealed class ShortcutProfile
    {
        internal readonly int[] Keys={0,0x034A,0x034B,0x0355,0x0141};
        internal bool CaptureEnabled=true,Quick;

        internal ShortcutProfile Copy()
        {
            var result=new ShortcutProfile{CaptureEnabled=CaptureEnabled,Quick=Quick};
            Array.Copy(Keys,result.Keys,Keys.Length);
            return result;
        }

        internal static bool Valid(int chord)
        {
            int mods=chord>>8,vk=chord&255;
            if(mods<0 || mods>7)return false;
            // Reserve F12 for the debugger, Alt+F4 for Close, and Win for the OS.
            if(vk>=0x70 && vk<=0x7A)return !(vk==0x73 && (mods&1)!=0);
            // Never consume common editing commands while a document or the snip editor has focus.
            if(mods==2 && "ACSVXYZ".IndexOf((char)vk)>=0)return false;
            return (mods&3)!=0 && ((vk>=0x41 && vk<=0x5A)||(vk>=0x30 && vk<=0x39)||(vk>=0x60 && vk<=0x69));
        }

        internal static string Display(int chord)
        {
            int mods=chord>>8,vk=chord&255;
            string key=vk>=0x70?"F"+(vk-0x6F):vk>=0x60?"Num "+(vk-0x60):((char)vk).ToString();
            return ((mods&2)!=0?"Ctrl + ":"")+((mods&1)!=0?"Alt + ":"")+((mods&4)!=0?"Shift + ":"")+key;
        }

        internal static ShortcutProfile Read(string path)
        {
            var profile=new ShortcutProfile();
            if(!File.Exists(path))return profile;
            var options=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8192};
            XElement root;
            using(var reader=XmlReader.Create(path,options))root=XElement.Load(reader);
            if(root.Name!="Shortcuts" || (int)root.Attribute("version")!=1)throw new InvalidDataException();
            profile.CaptureEnabled=(bool)root.Attribute("capture");
            profile.Quick=(bool)root.Attribute("quick");
            for(int i=1;i<=4;i++)
            {
                int chord=(int)root.Attribute("key"+i);
                if(!Valid(chord)||Array.IndexOf(profile.Keys,chord,1,i-1)>=0)throw new InvalidDataException();
                profile.Keys[i]=chord;
            }
            return profile;
        }

        internal void Write(string path,bool backup)
        {
            var xml=new XElement("Shortcuts",new XAttribute("version",1),new XAttribute("capture",CaptureEnabled),
                new XAttribute("quick",Quick));
            for(int i=1;i<=4;i++)xml.Add(new XAttribute("key"+i,Keys[i]));
            string temp=path+".tmp-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    xml.Save(stream);
                    stream.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,backup?path+".bad-"+Guid.NewGuid().ToString("N"):null);
                else File.Move(temp,path);
            }
            finally { if(File.Exists(temp))File.Delete(temp); }
        }
    }

    public partial class Desk
    {
        const string KeyAlert="#944813";
        static readonly string[] CommandNames={"","等 AI","速记想法","想刷手机","快速截图"};
        readonly int[] liveKeys=new int[5];
        ShortcutProfile shortcuts;
        int listening;
        bool keepKeyBackup,keyWarning;
        string keyMessage="";
        Func<int,int,bool> claimKey;
        Action<int> releaseKey;

        bool CaptureQuick {get{return shortcuts.Quick;}}
        bool CaptureKeyEnabled {get{return state.Hotkeys && shortcuts.CaptureEnabled;}}
        bool CaptureKeyActive {get{return liveKeys[4]!=0;}}
        string ShortcutText(int id){return ShortcutProfile.Display(shortcuts.Keys[id]);}
        string KeyFile {get{return Path.Combine(state.DataDirectory,"shortcuts.xml");}}

        void InitHotkeys()
        {
            try {shortcuts=ShortcutProfile.Read(KeyFile);}
            catch(Exception)
            {
                shortcuts=new ShortcutProfile();
                keepKeyBackup=true;
            }
            claimKey=(id,chord)=>testing || (hwnd!=IntPtr.Zero && RegisterHotKey(hwnd,id,0x4000u|(uint)(chord>>8),(uint)(chord&255)));
            releaseKey=id=>{if(!testing&&hwnd!=IntPtr.Zero)UnregisterHotKey(hwnd,id);};
            if(testing)BindKeys();
        }

        bool WantsKey(ShortcutProfile profile,int id)
        {
            return state.Hotkeys && (id!=4||profile.CaptureEnabled);
        }
        bool ClaimMissingKey(ShortcutProfile profile,int id)
        {
            if(liveKeys[id]!=0 || !WantsKey(profile,id) || !claimKey(id,profile.Keys[id]))return false;
            liveKeys[id]=profile.Keys[id];
            return true;
        }

        // Release only assignments that changed. A failed retry must not disturb
        // any working shortcuts, even when a second application is also running.
        void ApplyKeys(ShortcutProfile profile)
        {
            for(int id=1;id<=4;id++)
            {
                if(liveKeys[id]==0 || (WantsKey(profile,id) && liveKeys[id]==profile.Keys[id]))continue;
                releaseKey(id);
                liveKeys[id]=0;
            }
            for(int id=1;id<=4;id++)ClaimMissingKey(profile,id);
            keyJ=liveKeys[1]!=0;keyK=liveKeys[2]!=0;keyU=liveKeys[3]!=0;
        }
        void BindKeys(){ApplyKeys(shortcuts);}
        void UnbindKeys()
        {
            for(int id=1;id<=4;id++)
            {
                if(liveKeys[id]!=0)releaseKey(id);
                liveKeys[id]=0;
            }
            keyJ=keyK=keyU=false;
        }
        void ToggleAllKeys(bool value)
        {
            listening=0;keyMessage="";
            Preference(()=>{state.Hotkeys=value;BindKeys();});
        }
        void RetryCaptureIfMissing()
        {
            // Never rebind working keys or cancel a user's in-progress recording.
            if(quitting || listening!=0 || Capturing || !ClaimMissingKey(shortcuts,4))return;
            if(page=="hotkeys")
            {
                if(!keyWarning || keyMessage=="")
                {
                    keyMessage=ShortcutText(4)+" 已自动恢复，可以截图了。";
                    keyWarning=false;
                }
                Render();
            }
            else if(page=="settings")Render();
            else RefreshCaptureLabels();
        }
        void RetryHotkeys()
        {
            listening=0;
            BindKeys();
            keyMessage=state.Hotkeys?"已重新检测快捷键。":"全局快捷键已关闭。";
            keyWarning=false;
            if(page=="hotkeys"||page=="settings"||page=="home"||page=="notes")Render();
        }
        void KeyFeedback(string message,bool warning)
        {
            keyMessage=message;keyWarning=warning;
            Render();
        }
        void SaveShortcuts(ShortcutProfile proposed,string message)
        {
            listening=0;
            ApplyKeys(proposed);
            for(int id=1;id<=4;id++)
            {
                if(shortcuts.Keys[id]==proposed.Keys[id] || !WantsKey(proposed,id) || liveKeys[id]!=0)continue;
                ApplyKeys(shortcuts);
                KeyFeedback(ShortcutProfile.Display(proposed.Keys[id])+" 不可用，已保留原设置。",true);
                return;
            }
            try {proposed.Write(KeyFile,keepKeyBackup);}
            catch(Exception)
            {
                ApplyKeys(shortcuts);
                KeyFeedback("保存失败，已保留原设置。请检查本机存储空间或文件权限。",true);
                return;
            }
            shortcuts=proposed;keepKeyBackup=false;
            KeyFeedback(message,false);
        }
        void ChangeShortcut(int id,int chord)
        {
            int other=Array.IndexOf(shortcuts.Keys,chord);
            listening=0;
            if(other>0 && other!=id)
            {
                KeyFeedback("这个组合已用于「"+CommandNames[other]+"」，请换一组。",true);
                return;
            }
            var next=shortcuts.Copy();
            next.Keys[id]=chord;
            SaveShortcuts(next,CommandNames[id]+"已设为 "+ShortcutProfile.Display(chord)+"。");
        }

        void StartRecording(int id)
        {
            listening=id;keyMessage="";
            Render();
        }
        void StopRecording()
        {
            if(listening==0)return;
            listening=0;keyMessage="";
            if(page=="hotkeys"&&!quitting)Render();
        }
        // An already registered shortcut arrives through WM_HOTKEY, not PreviewKeyDown.
        bool TryRecordRegisteredKey(int id)
        {
            if(page!="hotkeys" || listening==0 || id<1 || id>4)return false;
            ChangeShortcut(listening,shortcuts.Keys[id]);
            return true;
        }
        bool TryRecordKey(KeyEventArgs e)
        {
            if(page!="hotkeys" || listening==0)return false;
            e.Handled=true;
            if(!e.IsRepeat)
            {
                var key=e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key;
                RecordGesture(Keyboard.Modifiers,key);
            }
            return true;
        }
        void RecordGesture(ModifierKeys modifiers,Key key)
        {
            if(listening==0)return;
            if(key==Key.Escape){StopRecording();return;}
            if(key==Key.LeftAlt||key==Key.RightAlt||key==Key.LeftCtrl||key==Key.RightCtrl||
                key==Key.LeftShift||key==Key.RightShift||key==Key.LWin||key==Key.RWin)return;
            int chord=((int)modifiers<<8)|KeyInterop.VirtualKeyFromKey(key);
            if(!ShortcutProfile.Valid(chord))
            {
                KeyFeedback("请避开常用编辑键。可用 Ctrl 或 Alt 加字母、数字，或 F1–F11。",true);
                return;
            }
            ChangeShortcut(listening,chord);
        }

        void SetCaptureMode(bool quickCopy)
        {
            if(quickCopy==CaptureQuick){StopRecording();return;}
            var next=shortcuts.Copy();next.Quick=quickCopy;
            SaveShortcuts(next,quickCopy?"框选后松开鼠标即可复制。":"框选后可标注，双击或按 Enter 复制。");
        }
        void ShortcutRow(int id,int y)
        {
            bool selected=listening==id;
            bool enabled=WantsKey(shortcuts,id);
            bool failed=enabled&&liveKeys[id]==0;
            string color=selected?Paper:failed?KeyAlert:enabled?Green:Muted;
            string title=id==4?"截图按键":CommandNames[id];
            Text(main,title,39,y+7,105,15,Ink,true);
            var name=selected?"请按新快捷键":ShortcutText(id);
            var key=Btn(main,144,y,247,37,Label(name,14,color,true),()=>StartRecording(id),
                "设置"+CommandNames[id]+"快捷键",selected?Green:failed?"#FFF0DC":id==4?Paper:Soft,
                selected?Green:failed?"#FFE5C2":"#DCF0E6",9);
            if(selected&&!testing)key.Loaded+=(s,e)=>{if(listening==id&&page=="hotkeys")key.Focus();};
            var change=ActionBtn(main,402,y,109,37,selected?"取消":"修改",()=>{
                if(selected)StopRecording();else StartRecording(id);
            },selected?"close":"edit",false,14,Clear,Green);
            AutomationProperties.SetName(change,(selected?"取消修改":"修改")+CommandNames[id]);
        }
        void HotkeySettings()
        {
            Text(main,"全局快捷键",25,69,120,17,Ink,true);
            Text(main,state.Hotkeys?"小满在托盘时也可使用。":"仍可在托盘右键菜单里截图。",147,74,325,13,Muted);
            Toggle(main,480,66,state.Hotkeys,"全局快捷键",ToggleAllKeys);

            Box(main,24,114,500,179,Mint,15);
            Text(main,"快速截图",39,128,116,17,Green,true);
            Text(main,state.Hotkeys?"启用截图快捷键":"已随总开关关闭",306,131,142,13,Muted).TextAlignment=TextAlignment.Right;
            var cameraSwitch=Toggle(main,462,124,CaptureKeyEnabled,"截图快捷键",enabled=>{
                var next=shortcuts.Copy();next.CaptureEnabled=enabled;
                SaveShortcuts(next,enabled?"已开启截图快捷键。":"已关闭截图快捷键，仍可从托盘截图。");
            });
            cameraSwitch.IsEnabled=state.Hotkeys;
            ShortcutRow(4,164);
            for(int i=0;i<2;i++)
            {
                bool fast=i==1,chosen=fast==CaptureQuick;
                ActionBtn(main,39+i*240,213,230,37,fast?"松手即复制":"框选后编辑",()=>SetCaptureMode(fast),
                    chosen?"check":null,chosen,14,Paper,Green);
            }
            Text(main,CaptureQuick?"松开鼠标就复制选区，按 Esc 可放弃框选。":"框选后可标注、贴图和保存，双击或按 Enter 复制。",39,260,469,13,Muted);
            for(int id=1;id<=3;id++)
            {
                int y=306+(id-1)*52;
                ShortcutRow(id,y);
                if(id<3)Box(main,24,y+44,500,1,LineColor);
            }
            int conflict=new[]{4,1,2,3}.FirstOrDefault(id=>WantsKey(shortcuts,id)&&liveKeys[id]==0);
            bool backup=conflict==4 && listening==0 && Array.IndexOf(shortcuts.Keys,0x0341)<0;
            string info=keyMessage;
            bool alert=keyWarning && info!="";
            if(listening!=0 && info=="")info="按下新的组合键。可用 Ctrl 或 Alt 搭配字母、数字。\n也可以使用 F1–F11。按 Esc 取消。";
            else if(listening==0 && conflict!=0 && !alert)
            {
                info=conflict==4?ShortcutText(4)+" 暂不可用，正在自动重试。\n按键释放后会自动恢复。":
                    ShortcutText(conflict)+" 不可用，可能已被占用。\n释放按键后可点「重新检测」。";
                alert=true;
            }
            else if(info=="" && keepKeyBackup){info="未能读取快捷键文件，暂用默认设置。\n下次更改时会保留原文件。";alert=true;}
            else if(info=="")info="点「修改」后按下新的快捷键，Esc 可取消。\n截图默认只复制到剪贴板，小满不保存截图历史。";
            Box(main,24,462,500,68,alert?"#FFF3E5":Soft,11);
            var hint=Text(main,info,38,0,backup?293:472,14,alert?KeyAlert:Muted);
            hint.TextWrapping=TextWrapping.Wrap;hint.MaxHeight=45;hint.ToolTip=info;
            hint.Measure(new Size(hint.Width,45));Canvas.SetTop(hint,496-hint.DesiredSize.Height/2);
            if(backup)ActionBtn(main,341,477,170,38,"改用 Ctrl + Alt + A",()=>ChangeShortcut(4,0x0341),null,false,13,Paper,KeyAlert);
            ActionBtn(main,24,548,162,45,"恢复默认按键",()=>{
                var next=new ShortcutProfile{Quick=CaptureQuick,CaptureEnabled=shortcuts.CaptureEnabled};
                SaveShortcuts(next,"已恢复默认按键。");
            },"rotate",false,14);
            ActionBtn(main,196,548,146,45,"重新检测",RetryHotkeys,"keys",false,14,Mint,Green);
            ActionBtn(main,352,548,172,45,"返回设置",()=>Go("settings"),"back",true,14);
        }
    }
}
