using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;

namespace Xiaoqi
{
    // UI thread only. No hooks or background polling. The UI decides when to call Poll.
    public sealed class Guard
    {
        private const double Dwell = 12.0;
        private const double Cooldown = 90.0;
        private const double MaxSampleGap = 3.0;
        private readonly Func<double> now;
        private readonly Func<string> probe;
        private string category;
        private double since, lastSample, nextAlert, mutedUntil;

        public Guard() : this(MonotonicSeconds, ForegroundCategory) { }

        internal Guard(Func<double> clock, Func<string> readCategory)
        {
            now = clock;
            probe = readCategory;
        }

        private static double MonotonicSeconds()
        {
            return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        }

        public void Reset()
        {
            category = null;
            since = lastSample = nextAlert = mutedUntil = 0;
        }

        public void Snooze(int seconds)
        {
            category = null;
            mutedUntil = now() + Math.Max(0, seconds);
        }

        public string Poll()
        {
            double time = now();
            if (time < mutedUntil) return null;
            string current = probe();
            // Do not count a pause, a blocked UI thread or sleep as continuous use.
            if (current != category || time - lastSample > MaxSampleGap || time < lastSample)
            {
                since = time;
                category = current;
            }
            lastSample = time;
            if (current == null || time - since < Dwell || time < nextAlert) return null;
            nextAlert = time + Cooldown;
            return current;
        }

        private static readonly HashSet<string> Browsers = new HashSet<string>(
            new[] { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc",
                    "iexplore", "qqbrowser", "360se", "360chrome", "360chromex", "sogouexplorer" },
            StringComparer.OrdinalIgnoreCase);

        private static bool Contains(string value, string keyword)
        {
            return value.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static string Classify(string processName, string browserTitle)
        {
            if (String.IsNullOrEmpty(processName)) return null;
            switch (processName.ToLowerInvariant())
            {
                case "wechat":
                case "weixin":
                case "wechatappex":
                case "weixinappex":
                case "wechatbrowser":
                case "微信":
                    return "微信";
                case "xiaohongshu":
                case "rednote":
                case "小红书":
                    return "小红书";
            }
            if (!Browsers.Contains(processName) || String.IsNullOrEmpty(browserTitle)) return null;
            if (Contains(browserTitle, "视频号") || Contains(browserTitle, "channels.weixin.qq.com"))
                return "视频号";
            if (Contains(browserTitle, "小红书") || Contains(browserTitle, "xiaohongshu.com") ||
                Contains(browserTitle, "rednote.com"))
                return "小红书";
            if (Contains(browserTitle, "微信网页版") || Contains(browserTitle, "网页版微信") ||
                Contains(browserTitle, "WeChat for Web") || Contains(browserTitle, "Web WeChat") ||
                Contains(browserTitle, "wx.qq.com") || Contains(browserTitle, "web.wechat.com"))
                return "微信";
            return null;
        }

        private static string ForegroundCategory()
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                int pid;
                if (hwnd == IntPtr.Zero || GetWindowThreadProcessId(hwnd, out pid) == 0 || pid <= 0)
                    return null;
                string name;
                using (Process process = Process.GetProcessById(pid))
                    name = process.ProcessName;

                // Native apps are identified solely by name. Only the browser branch
                // reads a window title, at most 256 UTF-16 units, never retained.
                if (!Browsers.Contains(name)) return Classify(name, null);
                int owner;
                if (hwnd != GetForegroundWindow() || GetWindowThreadProcessId(hwnd, out owner) == 0 ||
                    owner != pid) return null;
                var title = new StringBuilder(257);
                if (GetWindowTextW(hwnd, title, title.Capacity) <= 0) return null;
                return Classify(name, title.ToString());
            }
            // A foreground process may exit or deny access between samples.
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
            catch (NotSupportedException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            return null;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);

        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextW(IntPtr hwnd, StringBuilder title, int capacity);
    }
}
