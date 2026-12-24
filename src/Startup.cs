using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace Xiaoqi
{
    internal enum LaunchMode { Main, Morning, Tray }
    internal enum LoginState { Off, On, Moved, Conflict, Unavailable }

    // One opt-in entry for this Windows user. Its current value is the source of
    // truth. Reading the plan never creates a key or silently moves an entry.
    internal sealed class LoginStartup
    {
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string EntryName="小憩专注";
        const string Tail="\" --tray";
        readonly string executable;
        readonly Func<string> read;
        readonly Action<string,string> replace;

        internal static LaunchMode Parse(string[] args)
        {
            if(args.Length==1 && args[0]=="--morning")return LaunchMode.Morning;
            if(args.Length==1 && args[0]=="--tray")return LaunchMode.Tray;
            return LaunchMode.Main;
        }

        static string ReadSlot(RegistryKey key)
        {
            if(key==null || !Array.Exists(key.GetValueNames(),x=>String.Equals(x,EntryName,StringComparison.OrdinalIgnoreCase)))
                return null;
            if(key.GetValueKind(EntryName)!=RegistryValueKind.String)return String.Empty;
            return key.GetValue(EntryName,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? String.Empty;
        }

        internal static LoginStartup ForCurrentUser()
        {
            return new LoginStartup(Assembly.GetExecutingAssembly().Location,()=>{
                using(var key=Registry.CurrentUser.OpenSubKey(RunKey,false))return ReadSlot(key);
            },(prior,next)=>{
                // Only reached by an explicit click on the login toggle / update button.
                using(var key=next==null ? Registry.CurrentUser.OpenSubKey(RunKey,true) : Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if(key==null || ReadSlot(key)!=prior)throw new IOException("Login entry changed");
                    if(next==null)key.DeleteValue(EntryName);
                    else key.SetValue(EntryName,next,RegistryValueKind.String);
                }
            });
        }

        internal LoginStartup(string file,Func<string> reader,Action<string,string> writer)
        {
            executable=file;
            read=reader;
            replace=writer;
        }

        string Command { get {return "\""+executable+Tail;} }

        // Never modify a different executable, non-string value or a command
        // with extra arguments, even if another program reused the display name.
        LoginState Classify(string value)
        {
            if(value==null)return LoginState.Off;
            if(String.Equals(value,Command,StringComparison.OrdinalIgnoreCase))return LoginState.On;
            if(value.Length>1+Tail.Length && value[0]=='"' && value.EndsWith(Tail,StringComparison.Ordinal))
            {
                string priorPath=value.Substring(1,value.Length-1-Tail.Length);
                if(priorPath.IndexOfAny(Path.GetInvalidPathChars())<0 && Path.IsPathRooted(priorPath) &&
                   String.Equals(Path.GetFileName(priorPath),Path.GetFileName(executable),StringComparison.OrdinalIgnoreCase) &&
                   String.Equals(Path.GetFullPath(priorPath),priorPath,StringComparison.OrdinalIgnoreCase))
                    return LoginState.Moved;
            }
            return LoginState.Conflict;
        }

        internal LoginState Inspect(out string current)
        {
            current=null;
            try{current=read();return Classify(current);}
            catch(Exception){return LoginState.Unavailable;}
        }

        internal string Set(string displayed,bool enabled)
        {
            string current;
            LoginState status=Inspect(out current);
            if(status==LoginState.Unavailable)return "无法读取启动项，请检查权限";
            if(status==LoginState.Conflict)return "同名启动项已被占用，未更改";
            if(current!=displayed)return "启动项已变化，请确认后重试";
            string target=enabled?Command:null;
            if(enabled && target.Length>260)return "路径过长，请移至较短路径后重试";
            if((enabled && status==LoginState.On)||(!enabled && status==LoginState.Off))return "";
            try
            {
                replace(current,target);
                if(read()==target)return "";
            }
            catch(Exception){}
            return "未能更改，请检查启动项权限";
        }
    }
}
