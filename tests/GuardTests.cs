using System;
using Xiaoqi;

// Compile with Guard.cs and /codepage:65001. No real window or process is probed.
internal static class GuardTests
{
    private static int checks;

    private static void Equal(object expected, object actual)
    {
        checks++;
        if (!Object.Equals(expected, actual))
            throw new Exception("Check " + checks + ": expected [" + expected + "], got [" + actual + "]");
    }

    public static void Main()
    {
        Equal("微信", Guard.Classify("WeChat", null));
        Equal("微信", Guard.Classify("WEIXIN", null));
        Equal("微信", Guard.Classify("WeChatAppEx", "小红书"));
        Equal("小红书", Guard.Classify("RedNote", null));
        Equal("视频号", Guard.Classify("msedge", "视频号 - Edge"));
        Equal("视频号", Guard.Classify("chrome", "channels.weixin.qq.com"));
        Equal("微信", Guard.Classify("QQBrowser", "微信网页版"));
        Equal("微信", Guard.Classify("Brave", "WEB WECHAT"));
        Equal("小红书", Guard.Classify("FIREFOX", "小红书 - 你的生活指南"));
        Equal("小红书", Guard.Classify("chrome", "XIAOHONGSHU.COM"));
        Equal(null, Guard.Classify("msedge", "微信读书"));
        Equal(null, Guard.Classify("winword", "小红书"));
        Equal(null, Guard.Classify("mywechat", null));
        Equal(null, Guard.Classify("chrome", null));
        Equal(null, Guard.Classify(null, null));

        double now = 0;
        string label = "微信";
        int calls = 0;
        var guard = new Guard(() => now, () => { calls++; return label; });
        for (now = 0; now < 12; now++) Equal(null, guard.Poll());
        now = 11.99;
        Equal(null, guard.Poll());
        now = 12;
        Equal("微信", guard.Poll());
        for (now = 13; now < 102; now++) Equal(null, guard.Poll());
        Equal("微信", guard.Poll());
        label = "视频号";
        for (now = 103; now < 192; now++) Equal(null, guard.Poll());
        Equal("视频号", guard.Poll());

        guard.Reset();
        for (now = 193; now < 204; now++) Equal(null, guard.Poll());
        label = null;
        Equal(null, guard.Poll());
        label = "小红书";
        for (now = 205; now < 216; now++) Equal(null, guard.Poll());
        label = "微信";
        for (now = 216; now < 228; now++) Equal(null, guard.Poll());
        Equal("微信", guard.Poll());

        guard.Reset();
        for (now = 229; now < 240; now++) Equal(null, guard.Poll());
        // A sample gap is not evidence of continuous foreground use.
        for (now = 600; now < 612; now++) Equal(null, guard.Poll());
        Equal("微信", guard.Poll());
        int before = calls;
        guard.Snooze(180);
        for (now = 613; now < 792; now++) Equal(null, guard.Poll());
        Equal(before, calls);
        for (now = 792; now < 804; now++) Equal(null, guard.Poll());
        Equal("微信", guard.Poll());
        guard.Snooze(20);
        for (now = 805; now < 894; now++) Equal(null, guard.Poll());
        Equal("微信", guard.Poll());
        guard.Snooze(180);
        guard.Reset();
        for (now = 895; now < 907; now++) Equal(null, guard.Poll());
        Equal("微信", guard.Poll());
        Console.WriteLine("Guard: {0} checks passed", checks);
    }
}
