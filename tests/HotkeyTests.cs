using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xiaoqi
{
    public class HotkeyTests
    {
        [STAThread]
        public static int Main()
        {
            try {Desk.ValidateHotkeys();return 0;}
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
    public partial class Desk
    {
        static int keyChecks;
        static void VerifyKey(bool ok,string description)
        {
            if(!ok)throw new Exception(description);
            keyChecks++;
        }
        void HotkeyClick(string name)
        {
            var button=main.Children.OfType<Button>().FirstOrDefault(x=>AutomationProperties.GetName(x)==name);
            VerifyKey(button!=null && button.IsEnabled,"missing button "+name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void KeyPreview(string name)
        {
            TextOptions.SetTextFormattingMode(main,TextFormattingMode.Display);
            main.Measure(new Size(main.Width,main.Height));
            main.Arrange(new Rect(0,0,main.Width,main.Height));
            main.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)main.Width*2,(int)main.Height*2,192,192,PixelFormats.Pbgra32);
            bmp.Render(main);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create("tests/"+name+".png"))png.Save(stream);
            foreach(FrameworkElement element in main.Children)
                VerifyKey(Canvas.GetLeft(element)+element.ActualWidth<=main.Width+1 &&
                    Canvas.GetTop(element)+element.ActualHeight<=main.Height+1,"Bounds: "+name+" "+element);
        }
        internal static void ValidateHotkeys()
        {
            string dir=Path.Combine(Environment.CurrentDirectory,"tests","keys-"+Guid.NewGuid().ToString("N"));
            try
            {
                var e=new Engine(dir);
                var d=new Desk(e,true);
                VerifyKey(d.CaptureKeyEnabled&&d.CaptureKeyActive&&!d.CaptureQuick,"default shortcut and editor");
                VerifyKey(d.ShortcutText(1)=="Ctrl + Alt + J"&&d.ShortcutText(2)=="Ctrl + Alt + K"&&
                    d.ShortcutText(3)=="Ctrl + Alt + U"&&d.ShortcutText(4)=="Alt + A","default names");
                d.Go("settings");d.HotkeyClick("快捷键与截图");
                VerifyKey(d.page=="hotkeys","open settings");d.KeyPreview("Hotkeys");
                d.HotkeyClick("松手即复制");
                d.HotkeyClick("修改快速截图");
                d.RecordGesture(ModifierKeys.None,Key.A);
                VerifyKey(d.listening==4 && d.keyWarning && d.CaptureKeyActive,"typing a plain letter rejected");
                d.RecordGesture(ModifierKeys.Control|ModifierKeys.Shift,Key.S);
                VerifyKey(d.ShortcutText(4)=="Ctrl + Shift + S" && d.CaptureKeyActive && d.CaptureQuick,"custom copy shortcut");
                d.HotkeyClick("修改等 AI");
                VerifyKey(d.TryRecordRegisteredKey(4)&&d.listening==0&&d.keyWarning&&d.ShortcutText(1)=="Ctrl + Alt + J","reserved by own command");
                d.HotkeyClick("修改速记想法");
                d.RecordGesture(ModifierKeys.None,Key.Escape);
                VerifyKey(d.listening==0 && d.keyK && d.ShortcutText(2)=="Ctrl + Alt + K","escape keeps current");
                d.HotkeyClick("修改想刷手机");d.RecordGesture(ModifierKeys.None,Key.F8);
                VerifyKey(d.liveKeys[3]==0x77 && d.ShortcutText(3)=="F8","function key");
                d.HotkeyClick("修改速记想法");d.RecordGesture(ModifierKeys.Control|ModifierKeys.Alt,Key.D1);
                d.HotkeyClick("修改等 AI");d.RecordGesture(ModifierKeys.Control,Key.NumPad5);
                d.HotkeyClick("截图快捷键，已开启");
                VerifyKey(!d.CaptureKeyActive && d.keyJ && d.keyK && d.keyU,"independent capture switch");
                var reloaded=new Desk(new Engine(dir),true);
                VerifyKey(!reloaded.CaptureKeyEnabled&&reloaded.CaptureQuick&&reloaded.ShortcutText(4)=="Ctrl + Shift + S"&&
                    reloaded.ShortcutText(1)=="Ctrl + Num 5"&&reloaded.ShortcutText(2)=="Ctrl + Alt + 1"&&
                    reloaded.ShortcutText(3)=="F8","saved key assignment and modes");
                d.HotkeyClick("截图快捷键，已关闭");d.HotkeyClick("框选后编辑");
                d.HotkeyClick("全局快捷键，已开启");
                VerifyKey(!d.CaptureKeyActive&&!d.keyJ&&!d.keyK&&!d.keyU&&!new Engine(dir).Hotkeys,"global switch saved");
                var disabled=new Desk(new Engine(dir),true);
                VerifyKey(!disabled.CaptureKeyActive&&!disabled.CaptureKeyEnabled&&!disabled.keyJ&&!disabled.keyK&&!disabled.keyU,
                    "disabled after restart");
                disabled.Go("hotkeys");disabled.KeyPreview("HotkeysOff");
                d.HotkeyClick("全局快捷键，已关闭");d.HotkeyClick("恢复默认按键");
                VerifyKey(d.ShortcutText(4)=="Alt + A" && d.liveKeys[2]==0x034B,"reset all");
                d.UnbindKeys();
                var occupied=new HashSet<int>{0x0141};
                var claims=new Dictionary<int,int>();
                d.claimKey=(id,chord)=>{
                    if(occupied.Contains(chord)||claims.ContainsValue(chord))return false;
                    claims.Add(id,chord);return true;
                };
                d.releaseKey=id=>VerifyKey(claims.Remove(id),"release only owned bindings");
                d.BindKeys();d.Render();
                VerifyKey(!d.CaptureKeyActive && d.keyJ && d.keyK && d.keyU,"external conflict");
                d.KeyPreview("HotkeysBusy");d.HotkeyClick("改用 Ctrl + Alt + A");
                VerifyKey(d.CaptureKeyActive && claims[4]==0x0341,"fallback active");
                d.HotkeyClick("修改快速截图");d.RecordGesture(ModifierKeys.Alt,Key.A);
                VerifyKey(d.keyWarning && claims[4]==0x0341 && ShortcutProfile.Read(d.KeyFile).Keys[4]==0x0341,"conflict restores active combo");
                d.HotkeyClick("恢复默认按键");VerifyKey(claims[4]==0x0341 && d.keyWarning,"busy default rollback");
                occupied.Clear();d.HotkeyClick("恢复默认按键");
                VerifyKey(d.liveKeys[4]==0x0141 && claims.Count==4,"restore when available");
                d.UnbindKeys();occupied.Add(0x0141);d.BindKeys();occupied.Clear();d.RetryHotkeys();
                VerifyKey(d.CaptureKeyActive && claims.Count==4,"manual retry");
                d.HotkeyClick("修改快速截图");d.Go("settings");
                VerifyKey(d.listening==0 && d.CaptureKeyActive,"leave without saving");
                d.Go("hotkeys");
                using(var locked=File.Open(d.KeyFile,FileMode.Open,FileAccess.Read,FileShare.None))
                {
                    d.HotkeyClick("修改快速截图");d.RecordGesture(ModifierKeys.Control,Key.F7);
                    VerifyKey(d.keyWarning && claims[4]==0x0141 && d.CaptureKeyActive,"rollback blocked write");
                }
                VerifyKey(!ShortcutProfile.Valid(0x0140)&&!ShortcutProfile.Valid(0x0240)&&!ShortcutProfile.Valid(0x0441)&&
                    !ShortcutProfile.Valid(0x0173)&&!ShortcutProfile.Valid(0x7B)&&!ShortcutProfile.Valid(0x0841),"reserved keys rejected");
                foreach(char letter in "ACSVXYZ")
                    VerifyKey(!ShortcutProfile.Valid(0x0200|letter)&&ShortcutProfile.Valid(0x0300|letter),"editing combo "+letter);
                File.WriteAllText(d.KeyFile,"<Shortcuts version='1' capture='true' quick='true' key1='321' key2='321' key3='321' key4='321'/>");
                var fallback=new Desk(new Engine(dir),true);
                VerifyKey(fallback.keepKeyBackup&&fallback.ShortcutText(4)=="Alt + A","malformed file fallback");
                fallback.Go("hotkeys");fallback.HotkeyClick("松手即复制");
                VerifyKey(Directory.GetFiles(dir,"shortcuts.xml.bad-*").Length==1&&ShortcutProfile.Read(d.KeyFile).Quick,"preserve original");
                Console.WriteLine("Shortcut profile, conflict, reassignment, UI and keyboard flow passed: "+keyChecks+" checks.");
            }
            finally
            {
                if(Directory.Exists(dir))
                {
                    foreach(var path in Directory.GetFiles(dir,"shortcuts.xml*"))File.Delete(path);
                    File.Delete(Path.Combine(dir,"state.xml"));
                    Directory.Delete(dir,false);
                }
            }
        }
    }
}
