// Build from the 小憩专注 folder with .NET Framework 4.x csc.exe:
// csc /nologo /codepage:65001 /out:tests\EngineTests.exe src\Engine.cs tests\EngineTests.cs
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xiaoqi;

internal static class EngineTests
{
    private static DateTime now;
    private static int checks;
    private static string path;
    private static Engine Open() { return new Engine(path, () => now); }
    private static void Advance(double seconds) { now = now.AddSeconds(seconds); }

    private static void Assert(bool ok, string what)
    {
        if (!ok) throw new Exception("Failed: " + what);
        checks++;
    }

    private static void Run(Action<Engine> test)
    {
        now = new DateTime(2026, 10, 15, 10, 0, 0, DateTimeKind.Local).ToUniversalTime();
        path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "engine-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            test(Open());
            Console.WriteLine("Passed " + test.Method.Name);
        }
        finally
        {
            if (Directory.Exists(path))
            {
                foreach (string file in Directory.GetFiles(path, "state.xml*")) File.Delete(file);
                Directory.Delete(path);
            }
        }
    }

    private static void Finish(Engine e, Mode mode, int minutes)
    {
        e.Begin(mode, minutes * 60, "");
        Advance(minutes * 60);
        Assert(e.Tick() && e.Phase == Phase.Finished && e.Remaining == 0 && !e.SaveFailed, "finish " + mode);
        Assert(!e.Tick(), "finished exactly once");
    }

    private static void RoundTrip(Engine e)
    {
        Assert(e.Phase == Phase.Idle && !e.Tick() && !e.SaveFailed && !e.HasParent, "initial timer");
        Assert(!e.Reminders && e.Sound && e.MiniOnStart && e.Hotkeys, "opt-in reminders");
        Assert(e.Coins == 0 && e.Owned.SequenceEqual(new[] { 0 }) && e.Equipped == 0, "starter home");
        e.Sound = e.MiniOnStart = e.Hotkeys = false;
        e.Reminders = true;
        e.Save();
        e.AddNote(null);
        e.AddNote(" ");
        e.AddNote("  读论文 <1> & 笔记 📖\u0001  ");
        e.AddNote("第二条");
        e = Open();
        Assert(e.Reminders && !e.Sound && !e.MiniOnStart && !e.Hotkeys && !e.SaveFailed, "saved settings");
        Assert(e.Notes.SequenceEqual(new[] { "第二条", "读论文 <1> & 笔记 📖" }), "note order + Unicode");
        e.Notes.RemoveAt(0);
        e.Save();
        Assert(Open().Notes.Count == 1, "delete note");
        e.Urge();
        e.Urge();
        Assert(Open().TodayUrges == 1 && e.UrgePending, "duplicate urge ignored");
        e.ResolveUrge(UrgeChoice.Dismiss);
        e.Urge();
        Assert(Open().TodayUrges == 2, "urge counter");
    }

    private static void LegacySave(Engine e)
    {
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "state.xml"),
            "<Xiaoqi version='1'><timer mode='Wait' phase='Paused' total='300' remainingTicks='1230000000' " +
            "endUtcTicks='0' reward='0'>等回复</timer><parent mode='Focus' total='600' remainingTicks='4320000000'>写作</parent>" +
            "<settings sound='false'/><home coins='11' equipped='0'><item>0</item></home><notes><note>旧记录</note></notes>" +
            "<days><day date='2026-10-15' minutes='12' sessions='2' waits='3' urges='4'/></days></Xiaoqi>");
        e = Open();
        Assert(!e.SaveFailed && !e.UrgePending && !e.AutoPaused && !e.GridPlayed && e.UrgeSeconds == 0, "version 1 defaults");
        Assert(!e.Sound && e.Coins == 11 && e.Notes.Single() == "旧记录" && e.TodayMinutes == 12 &&
            e.TodaySessions == 2 && e.TodayWaits == 3 && e.TodayUrges == 4, "retain past records");
        Assert(e.TodayReturns + e.TodayUrgeReplies + e.TodayBreaks + e.TodayBreaths == 0, "no retroactive choices");
        e.Save();
        e = Open();
        Assert(e.Task == "等回复" && e.Remaining == 123 && e.ParentTask == "写作" && e.ParentRemaining == 432,
            "old suspended session survives new format");
        Assert(e.KeepMini && e.MiniLeft == null && e.MiniBottom == null && e.MiniOnStart, "legacy mini defaults");
        Assert(e.RoundId == "" && e.PlanId == "" && e.TodaySeconds == 720 && e.ElapsedSeconds == 168,
            "legacy minutes migrate, parent remains unlinked");
        e.LinkPlan("plan-old");
        string round = e.RoundId;
        e.LinkPlan("another-plan");
        e = Open();
        Assert(round.Length > 0 && e.RoundId == round && e.PlanId == "plan-old" && e.ParentRemaining == 432,
            "link legacy parent once without moving clock");
        Assert(e.ReturnPaused() && e.Phase == Phase.Paused && !e.ReturnPaused(), "restore parent without restarting");
        Advance(90);
        e = Open();
        Assert(e.SettleFocus(false) && e.TodaySeconds == 888 && e.RoundId == round, "legacy linked return");
    }

    private static void MiniPosition(Engine e)
    {
        Assert(e.KeepMini && e.MiniLeft == null && e.MiniBottom == null, "default mini location");
        e.KeepMini = false;
        e.MiniLeft = -580.125;
        e.MiniBottom = 991.75;
        e.Save();
        e = Open();
        Assert(!e.KeepMini && e.MiniOnStart && e.MiniLeft == -580.125 && e.MiniBottom == 991.75, "multi-monitor coordinates");
        e.KeepMini = true;
        e.MiniOnStart = false;
        e.MiniLeft = e.MiniBottom = null;
        e.Save();
        e = Open();
        Assert(e.KeepMini && !e.MiniOnStart && e.MiniLeft == null && e.MiniBottom == null, "reset location independently");
    }

    private static void StopFocus(Engine e)
    {
        Assert(!e.SettleFocus(true) && e.RoundId == "" && e.PlanId == "" && e.ElapsedSeconds == 0, "idle cannot settle");
        e.BeginPlan(Mode.Focus, 1800, "阅读", "plan-5");
        string first = e.RoundId;
        Assert(first != "" && e.PlanId == "plan-5" && !e.Settled && !e.TaskDone, "linked focus round");
        Advance(122.75);
        Assert(e.ElapsedSeconds == 122, "live elapsed uses whole seconds");
        e.Pause();
        Advance(900);
        e = Open();
        Assert(e.RoundId == first && e.ElapsedSeconds == 122 && e.TodaySeconds == 0, "pause excluded before settlement");
        e.Resume();
        Advance(58.5);
        Assert(e.Interrupt(Mode.Wait, 300, "等待") && e.PlanId == "plan-5" && e.ElapsedSeconds == 181,
            "wait preserves actual work and plan");
        Advance(130);
        e = Open();
        Assert(!e.SettleFocus(true) && e.RoundId == first && e.ElapsedSeconds == 181 && !e.Settled,
            "interruption is not a finishable focus round");
        Assert(e.Return() && e.PlanId == "plan-5" && e.RoundId == first, "return same focus");
        Advance(119.8);
        Assert(e.SettleFocus(false) && e.Phase == Phase.Finished && e.Remaining == 0 && e.ElapsedSeconds == 301,
            "stop unfinished with actual whole seconds");
        e = Open();
        Assert(e.Settled && !e.TaskDone && e.PlanId == "plan-5" && e.RoundId == first && e.ElapsedSeconds == 301,
            "unfinished choice persists");
        Assert(e.TodaySeconds == 301 && e.TodayMinutes == 5 && e.LifetimeMinutes == 5 && e.TodaySessions == 1 &&
            e.LastReward == 0 && e.Coins == 0, "partial credit only");
        Assert(!e.SettleFocus(true) && !e.Tick() && !e.TaskDone && e.TodaySeconds == 301 && e.Coins == 0,
            "duplicate choice cannot flip outcome or double credit");
        e.BeginPlan(Mode.Start, 120, "继续", "plan-5");
        Assert(e.RoundId != first && e.PlanId == "plan-5" && !e.Settled && e.ElapsedSeconds == 0, "new round identity");
        Advance(60);
        e.Pause();
        Advance(500);
        Assert(e.SettleFocus(true) && e.TaskDone && e.TodaySeconds == 361 && e.LastReward == 0,
            "paused early completion includes one active minute");
        e = Open();
        Assert(e.TaskDone && e.Settled && e.ElapsedSeconds == 60 && !e.SettleFocus(false), "early completion persists");
        e.Reset();
        Assert(e.RoundId == "" && e.PlanId == "" && e.ElapsedSeconds == 0 && !e.TaskDone && !e.Settled,
            "reset clears only round details");
        e.BeginPlan(Mode.Focus, 600, "最后一毫秒", "plan-6");
        Advance(59.999);
        Assert(e.Interrupt(Mode.Reply, 180, "回复") && e.ElapsedSeconds == 59, "fractional progress saved");
        Advance(20);
        Assert(e.ReturnPaused() && e.ElapsedSeconds == 59 && e.Remaining == 541, "atomic paused return keeps fraction");
        Advance(600);
        e = Open();
        Assert(e.ElapsedSeconds == 59 && e.Phase == Phase.Paused, "no extra second during confirmation");
        e.Resume();
        Advance(0.001);
        Assert(e.SettleFocus(true) && e.ElapsedSeconds == 60 && e.LastReward == 0, "one more millisecond reaches minute");
    }

    private static void ShortRounds(Engine e)
    {
        e.Begin(Mode.Start, 120, "误触");
        Advance(0.75);
        Assert(e.SettleFocus(false) && e.ElapsedSeconds == 0 && e.TodaySessions == 0 && e.Coins == 0, "zero seconds no credit");
        foreach (int seconds in new[] { 35, 24, 1 })
        {
            e.Begin(Mode.Focus, 600, "短任务");
            Advance(seconds + 0.5);
            Assert(e.SettleFocus(true) && e.LastReward == 0 && e.ElapsedSeconds == seconds, "no subminute base coins");
            e = Open();
        }
        Assert(e.TodaySeconds == 60 && e.TodayMinutes == 1 && e.LifetimeMinutes == 1 && e.WeekMinutes[6] == 1 &&
            e.TodaySessions == 3 && e.Coins == 0, "aggregate seconds across restarts");
        e.Begin(Mode.Focus, 1800, "将满 25 分钟");
        Advance(1439);
        Assert(e.SettleFocus(false) && e.TodaySeconds == 1499 && e.TodayMinutes == 24 && e.LastReward == 2,
            "bonus withheld until 1500 cumulative seconds");
        e.Begin(Mode.Focus, 600, "满 25 分钟");
        Advance(1);
        Assert(e.SettleFocus(false) && e.LastReward == 2 && e.TodaySeconds == 1500, "daily bonus once on exact threshold");
        e = Open();
        Finish(e, Mode.Focus, 25);
        Assert(e.TodayMinutes == 50 && e.LastReward == 3 && e.Coins == 7, "no second bonus");
    }

    private static void NaturalSettlement(Engine e)
    {
        e.BeginPlan(Mode.Focus, 600, "自然结束", "plan");
        string round = e.RoundId;
        Advance(900);
        e = Open();
        Assert(e.RoundId == round && e.PlanId == "plan" && !e.Settled && !e.TaskDone && e.ElapsedSeconds == 600 &&
            e.TodaySeconds == 600 && e.Coins == 1, "natural expiry credited before decision");
        Assert(e.SettleFocus(false) && !e.SettleFocus(true) && !e.TaskDone && e.Settled && e.LastReward == 1,
            "natural expiry accepts one explicit choice");
        e = Open();
        Assert(e.TodaySessions == 1 && e.Coins == 1 && e.RoundId == round && e.ElapsedSeconds == 600,
            "no duplicate natural credit after reload");
        e.Begin(Mode.Start, 120, "刚好结束");
        Advance(120);
        Assert(e.SettleFocus(true) && e.TaskDone && e.TodaySessions == 2 && e.TodaySeconds == 720 && e.Coins == 1,
            "settle wins UI race at natural deadline");
        e.Begin(Mode.Start, 120, "未结束");
        Advance(7.5);
        e.Urge();
        Advance(600);
        Assert(e.ElapsedSeconds == 17 && e.SettleFocus(false) && e.TodaySeconds == 737 && !e.UrgePending,
            "honor urge cutoff before settling");
        e = Open();
        Assert(e.Settled && e.ElapsedSeconds == 17 && e.Coins == 1 && !e.SaveFailed, "urge settlement persists");
    }

    private static void LegacyFinished(Engine e)
    {
        Directory.CreateDirectory(path);
        string legacy = "<Xiaoqi version='1'><timer mode='Start' phase='Finished' total='120' remainingTicks='0' " +
            "endUtcTicks='0' reward='1'>旧记录</timer><settings/><home coins='1' equipped='0'/><notes/>" +
            "<days><day date='2026-10-15' minutes='2' sessions='1' waits='0' urges='0'/></days></Xiaoqi>";
        string file = Path.Combine(path, "state.xml");
        File.WriteAllText(file, legacy);
        e = Open();
        Assert(e.RoundId == "" && !e.Settled && e.ElapsedSeconds == 120, "legacy finished round has no ID");
        e.LinkPlan("new-link");
        e = Open();
        Assert(e.PlanId == "new-link" && e.RoundId != "" && e.SettleFocus(true) && e.TodaySeconds == 120 &&
            e.TodaySessions == 1 && e.Coins == 1, "link already credited legacy finish");
        File.WriteAllText(file, legacy);
        e = Open();
        Assert(e.SettleFocus(false) && e.RoundId != "" && e.PlanId == "" && Open().RoundId == e.RoundId,
            "unlinked legacy finish receives stable settlement ID");
    }

    private static void UrgeTiming(Engine e)
    {
        e.Begin(Mode.Focus, 600, "写作");
        Advance(42.25);
        e.Urge();
        Assert(e.UrgeSeconds == 10 && !e.AutoPaused && e.Remaining == 558, "urge starts at click");
        Advance(4.25);
        e = Open();
        e.Urge();
        Assert(e.UrgeSeconds == 6 && e.TodayUrges == 1 && e.Remaining == 554, "restart and duplicate keep deadline");
        Advance(5.749);
        Assert(!e.Tick() && e.Phase == Phase.Running && e.UrgeSeconds == 1, "ten seconds chargeable");
        Advance(0.001);
        Assert(!e.Tick() && e.Phase == Phase.Paused && e.UrgeSeconds == 0 && e.AutoPaused, "exact cutoff");
        Advance(7200);
        e = Open();
        Assert(e.Remaining == 548 && e.AutoPaused && e.UrgePending && !e.Tick() && e.Coins == 0,
            "freeze survives restart");
        e.ResolveUrge(UrgeChoice.Back);
        Assert(!e.UrgePending && !e.AutoPaused && e.Phase == Phase.Paused && e.TodayReturns == 1,
            "choice leaves resume to caller");
        e.Resume();
        Advance(547.749);
        Assert(!e.Tick() && e.Remaining == 1, "fractional time preserved");
        Advance(0.001);
        Assert(e.Tick() && e.TodayMinutes == 10 && e.TodaySessions == 1, "exact remaining duration");
    }

    private static void DelayedUrge(Engine e)
    {
        e.Begin(Mode.Start, 120, "起步");
        Advance(5);
        e.Urge();
        Advance(3000);
        e = Open();
        Assert(e.AutoPaused && e.UrgePending && e.Phase == Phase.Paused && e.Remaining == 105,
            "suspended process recovers at cutoff");
        Assert(e.TodaySessions == 0 && e.TodayMinutes == 0 && e.LifetimeMinutes == 0 && e.Coins == 0,
            "late tick never awards phantom work");
        e.ResolveUrge(UrgeChoice.Dismiss);
        Assert(!Open().UrgePending && e.TodayReturns == 0 && e.TodayBreaks == 0, "dismiss counts no decision");
        e.Urge();
        Advance(30);
        e.Tick();
        Assert(!e.AutoPaused && e.UrgeSeconds == 0 && e.Remaining == 105, "manual pause not claimed by urge");
        e.ResolveUrge(UrgeChoice.Back);
        Assert(e.Phase == Phase.Paused && e.Remaining == 105, "manual pause retained");
        e.Resume();
        e.Urge();
        Advance(600);
        e.ResolveUrge(UrgeChoice.Reply);
        Assert(e.Phase == Phase.Paused && e.Remaining == 95 && e.TodayUrgeReplies == 1, "resolve before overdue tick");
        Assert(e.Interrupt(Mode.Reply, 180, "回复") && e.ParentRemaining == 95, "reply receives exact frozen parent");
        Advance(20);
        Assert(e.Return() && e.Remaining == 95 && e.TodayMinutes == 0, "real reply time excluded");
        e.Urge();
        Advance(3);
        e.ResolveUrge(UrgeChoice.Back);
        Assert(!Open().UrgePending && e.Phase == Phase.Running && e.Remaining == 92, "early return stays running");
        Advance(11);
        Assert(!e.Tick() && e.Remaining == 81 && !e.AutoPaused, "resolved deadline cannot freeze timer");
    }

    private static void UrgeFinish(Engine e)
    {
        foreach (int remaining in new[] { 7, 10 })
        {
            e.Begin(Mode.Start, 120, "快完成了");
            Advance(120 - remaining);
            e.Urge();
            Advance(300);
            Assert(e.Tick() && !e.AutoPaused && e.UrgePending && e.Phase == Phase.Finished,
                "completion wins before or exactly at cutoff");
            e = Open();
            Assert(e.UrgePending && e.UrgeSeconds == 0 && !e.Tick(), "keep prompt over finished timer");
            e.ResolveUrge(UrgeChoice.Back);
            Assert(e.TodayReturns == 0, "no active task to return to");
        }
        Assert(e.TodaySessions == 2 && e.TodayMinutes == 4 && e.Coins == 0, "finished timers credited once");
        e.Begin(Mode.Focus, 600, "");
        e.Urge();
        e.Reset();
        Assert(!Open().UrgePending && !e.AutoPaused, "reset dismisses stale urge");
    }

    private static void UrgeChoices(Engine e)
    {
        e.ResolveUrge(UrgeChoice.Reply);
        e.Urge();
        e.ResolveUrge(UrgeChoice.Dismiss);
        e.Begin(Mode.Focus, 1800, "任务");
        foreach (UrgeChoice choice in new[] { UrgeChoice.Back, UrgeChoice.Reply, UrgeChoice.Break, UrgeChoice.Breathe })
        {
            e.Urge();
            Advance(1);
            e.ResolveUrge(choice);
            e.ResolveUrge(choice);
        }
        e = Open();
        Assert(e.TodayUrges == 5 && e.TodayReturns == 1 && e.TodayUrgeReplies == 1 &&
            e.TodayBreaks == 2 && e.TodayBreaths == 1, "count choices once, breathing included in breaks");
        Assert(e.TodaySessions == 0 && e.TodayWaits == 0 && e.Coins == 0 && e.Remaining == 1796,
            "decisions do not generate rewards");
        e.Reset();
        Advance(86400);
        Assert(e.TodayUrges + e.TodayReturns + e.TodayUrgeReplies + e.TodayBreaks + e.TodayBreaths == 0,
            "daily choice counters reset");
    }

    private static void RestAndWait(Engine e)
    {
        foreach (Mode mode in new[] { Mode.Wait, Mode.Reply, Mode.Rest })
        {
            e.Begin(mode, 300, "");
            e.Urge();
            Advance(25);
            e = Open();
            Assert(e.Phase == Phase.Running && e.Remaining == 275 && e.UrgePending && !e.AutoPaused,
                "non-focus timer continues " + mode);
            e.ResolveUrge(UrgeChoice.Back);
        }
        Advance(275);
        Assert(e.Tick() && e.LastReward == 0 && e.TodaySessions == 0 && e.TodayWaits == 0, "standalone rest no reward");
        e.Begin(Mode.Focus, 600, "任务");
        Advance(61.25);
        e.Urge();
        Advance(2);
        e.ResolveUrge(UrgeChoice.Break);
        e.Pause();
        Assert(e.Interrupt(Mode.Rest, 300, "休息") && !e.Interrupt(Mode.Reply, 180, "nested"), "five minutes, one level");
        Advance(270);
        e = Open();
        Assert(e.Mode == Mode.Rest && e.Remaining == 30 && e.ParentRemaining == 537 && e.ParentTask == "任务",
            "restart suspended focus during break");
        Advance(30);
        Assert(e.Tick() && e.LastReward == 0 && e.TodayBreaks == 1 && e.TodayMinutes == 0 && e.Coins == 0,
            "rest timer awards no work or duplicate choice");
        Assert(e.Return() && e.Mode == Mode.Focus && e.Remaining == 537, "resume after break");
        Advance(536.75);
        Assert(e.Tick() && e.TodayMinutes == 10 && e.Coins == 1, "no break time charged");
    }

    private static void GridLimit(Engine e)
    {
        e.MarkGridPlayed();
        Assert(!e.GridPlayed, "grid unavailable outside wait");
        e.Begin(Mode.Wait, 300, "等 AI");
        e.SetWaitStep("核对结果");
        e.MarkGridPlayed();
        e.MarkGridPlayed();
        e = Open();
        Assert(e.GridPlayed && e.TodayWaits == 0 && e.Coins == 0, "grid records use, no reward");
        Assert(e.Interrupt(Mode.Rest, 300, "休息"), "suspend solo wait");
        e = Open();
        Assert(e.Return() && e.GridPlayed && e.WaitStep == "核对结果", "suspended wait keeps grid and review step");
        Assert(e.FinishWaitEarly() && Open().GridPlayed && e.WaitAgain("继续等") && Open().GridPlayed,
            "extension cannot reset grid");
        e.Begin(Mode.Focus, 600, "主任务");
        Assert(e.Interrupt(Mode.Wait, 300, "再等一次") && !e.GridPlayed, "new wait allows grid");
        e.MarkGridPlayed();
        Advance(300);
        Assert(e.Tick() && e.WaitAgain("继续") && Open().GridPlayed && e.ParentRemaining == 600, "nested wait extension");
        Assert(e.Return() && !e.GridPlayed && e.TodayWaits == 1 && e.TodayMinutes == 0, "grid belongs to wait only");
        e.Begin(Mode.Wait, 300, "等 AI");
        e.MarkGridPlayed();
        e.Begin(Mode.Wait, 300, "下一轮");
        Assert(!Open().GridPlayed, "standalone wait starts fresh");
    }

    private static void Timing(Engine e)
    {
        e.Begin(Mode.Start, 120, "先打开一个文档");
        Advance(7.62);
        Assert(!e.Tick() && e.Remaining == 113, "ceil seconds");
        e = Open();
        Assert(e.Remaining == 113 && e.TotalSeconds == 120 && e.Task == "先打开一个文档", "running restore");
        e.Pause();
        Advance(5000);
        e = Open();
        Assert(e.Phase == Phase.Paused && !e.Tick() && e.Remaining == 113, "pause survives restart");
        e.Resume();
        Advance(112.37);
        Assert(!e.Tick() && e.Remaining == 1, "preserve fractional seconds");
        Advance(0.01);
        Assert(e.Tick() && !e.Tick() && e.TodayMinutes == 2 && e.Coins == 0, "complete once");
        e = Open();
        Assert(!e.Tick() && e.Coins == 0 && e.LastReward == 0 && e.Phase == Phase.Finished, "persist reward");
        e.Begin(Mode.Focus, 900, "backward clock");
        Advance(5);
        e.Tick();
        Advance(-60);
        Assert(!e.Tick() && e.Remaining == 895 && Open().Remaining == 895, "clock correction");
        e.Reset();
        Advance(1800);
        Assert(Open().Phase == Phase.Idle && !e.Tick() && e.Coins == 0 && e.TodaySessions == 1, "discard");
    }

    private static void Rewards(Engine e)
    {
        Finish(e, Mode.Wait, 10);
        Assert(e.Coins == 0 && e.TodayWaits == 1 && e.TodayMinutes == 0 && e.TodaySessions == 0, "wait credit");
        Finish(e, Mode.Reply, 3);
        Assert(e.LastReward == 0 && e.Coins == 0 && e.TodayWaits == 1 && e.LifetimeMinutes == 0, "reply credit");
        Finish(e, Mode.Start, 2);
        Finish(e, Mode.Focus, 15);
        Assert(e.Coins == 1 && e.TodayMinutes == 17 && e.TodaySessions == 2 && e.FocusLevel == 1, "initial focus");
        Finish(e, Mode.Focus, 15);
        Assert(e.LastReward == 4 && e.Coins == 5, "cross 25");
        e = Open();
        Finish(e, Mode.Focus, 45);
        Assert(e.LastReward == 4 && e.Coins == 9 && e.FocusLevel == 2 && e.LifetimeMinutes == 77, "once per day");
        Assert(!e.Buy(1, 23) && !e.Buy(1, -1) && !e.Buy(-1, 1) && e.Coins == 9, "reject invalid buy");
        Assert(!e.Buy(1, 0) && !e.Buy(1, 7) && !e.Buy(777, 0), "price and ID must match the catalogue");
        Assert(e.Buy(1, 3) && e.Equipped == 1 && e.Coins == 6, "shop");
        Assert(e.Buy(0, 0) && e.Equipped == 0 && e.Buy(1, 3) && e.Coins == 6, "re-equip free");
        e = Open();
        Assert(e.Equipped == 1 && e.Coins == 6 && e.Owned.SequenceEqual(new[] { 0, 1 }), "persist items");
        Advance(86400);
        Assert(e.TodaySessions == 0 && e.TodayWaits == 0 && e.TodayMinutes == 0, "new day");
        Finish(e, Mode.Focus, 25);
        Assert(e.LastReward == 5 && e.WeekMinutes.SequenceEqual(new[] { 0, 0, 0, 0, 0, 77, 25 }), "week order");
        Advance(7 * 86400);
        Assert(Open().WeekMinutes.Sum() == 0 && Open().LifetimeMinutes == 102, "rolling week");
    }

    private static void RewardBoundaries(Engine e)
    {
        Assert(e.LifetimeSeconds == 0 && e.FocusDays == 0 && e.HundredDate == null, "fresh progress");
        e.Begin(Mode.Focus, 600, "留下一秒");
        Advance(599);
        Assert(e.SettleFocus(false) && e.LifetimeSeconds == 599 && e.Coins == 0 && e.FocusDays == 1,
            "no rounding up on early settlement");
        Advance(86400);
        Finish(e, Mode.Wait, 10);
        Finish(e, Mode.Reply, 3);
        Finish(e, Mode.Rest, 5);
        e = Open();
        Assert(e.LifetimeSeconds == 599 && e.FocusDays == 1 && e.TodayWaits == 1 && e.Coins == 0,
            "non-focus day excluded, no AI waiting incentive");
        Advance(86400);
        e.Begin(Mode.Start, 120, "补最后一秒");
        Advance(1);
        Assert(e.SettleFocus(true) && e.ElapsedSeconds == 1 && e.LastReward == 1 && e.Coins == 1 &&
            e.LifetimeSeconds == 600 && e.FocusDays == 2, "first coin spans days and modes");
        e = Open();
        Assert(!e.Tick() && !e.SettleFocus(true) && e.LifetimeSeconds == 600 && e.Coins == 1,
            "claim is idempotent across restarts");
        for (int i = 0; i < 5; i++) Finish(e, Mode.Start, 2);
        Assert(e.Coins == 2 && e.FocusDays == 2 && e.TodaySeconds == 601, "five sprints equal ten minutes");
        e.Begin(Mode.Focus, 3599, "补足一小时");
        Advance(2999);
        Assert(e.SettleFocus(false) && e.TodaySeconds == 3600 && e.LifetimeSeconds == 4199 &&
            e.Coins == 8 && e.LastReward == 6 && e.FocusLevel == 2, "one daily bonus plus six ten-minute coins");
        e.Begin(Mode.Focus, 1, "一秒");
        Advance(1);
        Assert(e.Tick() && e.LastReward == 1 && e.LifetimeSeconds == 4200 && e.Coins == 9,
            "one second carries a remainder without a repeated daily bonus");
    }

    private static void Decorations(Engine e)
    {
        Assert(!e.BuyDecoration(3, 0) && !e.Buy(10, 0) && !e.Buy(11, 0) && !e.BuyDecoration(10, -1) &&
            !e.BuyDecoration(11, 100) && !e.Buy(7, 0) && e.Equipped == 0 && e.Owned.Count == 1,
            "separate wardrobe from furniture and require crown for combined outfit");
        Finish(e, Mode.Focus, 1440);
        Finish(e, Mode.Focus, 240);
        Assert(e.Buy(3, 15) && e.Equipped == 3, "wear crown");
        int purse = e.Coins;
        Assert(e.BuyDecoration(10, 50) && e.BuyDecoration(11, 100) && e.Equipped == 3 &&
            e.Coins == purse - 150, "purchases decorate home without changing outfit");
        e = Open();
        Assert(!e.SaveFailed && e.Equipped == 3 && e.Owned.SequenceEqual(new[] { 0, 3, 10, 11 }) &&
            e.BuyDecoration(10, 50) && e.BuyDecoration(11, 100) && e.Coins == purse - 150,
            "crown and furniture persist and can be reused without charge");
        Assert(!e.Buy(5, 0) && !e.Buy(6, 0) && !e.Buy(7, 0), "time requirements apply to purchases");
        Finish(e, Mode.Focus, 120);
        Assert(e.Buy(5, 0) && !e.Buy(6, 0) && !e.Buy(7, 0), "only glasses at 30h");
        Finish(e, Mode.Focus, 1440);
        Finish(e, Mode.Focus, 1440);
        Finish(e, Mode.Focus, 1320);
        int left = e.Coins;
        Assert(e.Buy(6, 0) && e.Buy(7, 0) && Open().Equipped == 7 &&
            e.Buy(3, 15) && e.Buy(7, 0) && Open().Coins == left, "story outfits and combined crown");
    }

    private static void LegacyGrowthAndWait(Engine e)
    {
        // Legacy natural waits earned one, while early returns earned none.
        Directory.CreateDirectory(path);
        string file = Path.Combine(path, "state.xml");
        foreach (int reward in new[] { 1, 0 })
        {
            File.WriteAllText(file,
                "<Xiaoqi version='1'><timer mode='Wait' phase='Finished' total='300' remainingTicks='0' " +
                "endUtcTicks='0' reward='" + reward + "'>旧等待</timer><settings/>" +
                "<home coins='22' equipped='3'><item>3</item></home><notes/><days>" +
                "<day date='2026-10-14' minutes='60' sessions='2' waits='0' urges='0'/>" +
                "<day date='2026-10-15' seconds='4500' minutes='75' sessions='4' waits='1' urges='1'/>" +
                "</days></Xiaoqi>");
            e = Open();
            Assert(!e.SaveFailed && e.WaitEndedEarly == (reward == 0) && e.Coins == 22 &&
                e.Equipped == 3 && e.Owned.SequenceEqual(new[] { 0, 3 }) && e.FocusLevel == 3 &&
                e.LifetimeSeconds == 8100 && e.FocusDays == 2 && e.HundredDate == null,
                "legacy crown, purse, seconds and wait outcome migrate");
            e.Save();
            e = Open();
            Assert(e.WaitEndedEarly == (reward == 0) && e.LastReward == reward && e.Coins == 22,
                "legacy outcomes retained without retroactive coin changes");
            Assert(e.WaitAgain("继续") && !e.WaitEndedEarly, "wait extension clears early flag");
            Advance(300);
            e = Open();
            Assert(!e.WaitEndedEarly && e.Phase == Phase.Finished && e.LastReward == 0 &&
                e.Coins == 22 && e.TodayWaits == 2 && !Open().WaitEndedEarly, "new timeout survives reload with zero coins");
            Assert(e.WaitAgain("再等") && e.FinishWaitEarly() && Open().WaitEndedEarly,
                "early flag persists even with the same reward as expiration");
            e.Reset();
            Assert(!e.WaitEndedEarly && !Open().WaitEndedEarly, "reset clears early flag");
            Finish(e, Mode.Focus, 45);
            e = Open();
            Assert(e.FocusLevel == 4 && e.LifetimeSeconds == 10800 && e.Coins == 27 && e.LastReward == 5 &&
                e.FocusDays == 2 && e.Equipped == 3, "old remainder contributes, old daily bonus is not repeated");
        }
    }

    private static void HundredHours(Engine e)
    {
        for (int i = 0; i < 4; i++) Finish(e, Mode.Focus, 24 * 60);
        Finish(e, Mode.Focus, 232);
        Assert(e.LifetimeSeconds == 360000 - 480 && e.FocusDays == 4 && e.HundredDate == null,
            "99 hours 52 minutes reached");
        e.Begin(Mode.Focus, 1800, "最后一轮");
        Advance(480);
        Assert(!e.Tick() && e.HundredDate == null && e.Phase == Phase.Running && e.Remaining == 1320,
            "never interrupt a round at 100 hours");
        DateTime goalDate = now.AddSeconds(1320).ToLocalTime().Date;
        Advance(1320 + 86400);
        e = Open();
        Assert(e.HundredDate == goalDate && e.LifetimeSeconds == 361320 && e.LifetimeMinutes == 6022 &&
            e.LastReward == 3 && e.FocusLevel == 101 && e.FocusDays == 4, "delayed settlement uses actual end date");
        int coins = e.Coins;
        Assert(e.SettleFocus(true) && !e.SettleFocus(true) && Open().Coins == coins &&
            e.HundredDate == goalDate, "confirmation never reissues achievement");
        Finish(e, Mode.Start, 2);
        e = Open();
        Assert(e.FocusDays == 5 && e.HundredDate == goalDate && e.LifetimeSeconds == 361440,
            "continued use after goal retains first finish date");
        string file = Path.Combine(path, "state.xml");
        var xml = XElement.Load(file);
        xml.Element("home").Attribute("hundredDate").Remove();
        // Deliberately reorder historical days in the old file.
        var days = xml.Element("days");
        days.ReplaceNodes(days.Elements("day").Reverse().ToArray());
        xml.Save(file);
        e = Open();
        Assert(!e.SaveFailed && e.HundredDate == goalDate && e.FocusDays == 5 && e.Coins == coins,
            "old file restores the historical date without reissuing past rewards");
        e.Save();
        Assert(Open().HundredDate == goalDate, "reconstructed date persists");
    }

    private static void HundredHoursEarly(Engine e)
    {
        for (int i = 0; i < 4; i++) Finish(e, Mode.Focus, 24 * 60);
        e.Begin(Mode.Focus, 14400, "还差一秒");
        Advance(14399);
        Assert(e.SettleFocus(false) && e.HundredDate == null && e.LifetimeSeconds == 359999, "one second before finish");
        Advance(86400);
        e.Begin(Mode.Start, 120, "回到工作");
        Advance(1);
        DateTime date = now.ToLocalTime().Date;
        Assert(e.SettleFocus(true) && e.HundredDate == date && e.LifetimeSeconds == 360000 && e.LastReward == 1,
            "early completion crosses both coin and story thresholds");
        e = Open();
        Assert(e.HundredDate == date && e.TodaySeconds == 1 && e.FocusDays == 5 && !e.SettleFocus(false),
            "one-second finish restores without re-settlement");
    }

    private static void Midnight(Engine e)
    {
        now = now.ToLocalTime().Date.AddHours(23).AddMinutes(55).ToUniversalTime();
        e.Urge();
        e.Begin(Mode.Start, 120, "before midnight");
        Advance(600);
        e = Open();
        Assert(e.Phase == Phase.Finished && !e.Tick() && e.Coins == 0 && Open().Coins == 0, "closed recovery");
        Assert(e.TodayUrges == 0 && e.TodayMinutes == 0 && e.WeekMinutes[5] == 2, "prior day credit");
        now = now.ToLocalTime().Date.AddHours(23).AddMinutes(55).ToUniversalTime();
        Finish(e, Mode.Focus, 25);
        Assert(e.TodayMinutes == 25 && e.WeekMinutes[4] == 2 && e.LastReward == 4, "cross midnight");
    }

    private static void Interruptions(Engine e)
    {
        Assert(!e.Interrupt(Mode.Reply, 180, "") && !e.Return(), "idle rejects interrupt");
        e.Begin(Mode.Focus, 1500, "主任务");
        Advance(153.25);
        Assert(!e.Interrupt(Mode.Start, 120, "") && !e.Interrupt(Mode.Wait, 0, ""), "invalid interrupt");
        Assert(e.Interrupt(Mode.Wait, 300, "等 AI") && e.HasParent && e.ParentMode == Mode.Focus, "interrupt");
        Assert(!e.Interrupt(Mode.Reply, 180, "nested") && e.Task == "等 AI", "no nesting");
        Advance(32);
        e = Open();
        Assert(e.Remaining == 268 && e.Mode == Mode.Wait && e.HasParent && e.ParentMode == Mode.Focus, "restart");
        e.Pause();
        Advance(1200);
        e = Open();
        Assert(e.Phase == Phase.Paused && e.Remaining == 268 && e.HasParent, "temporary pause");
        e.Resume();
        Advance(300);
        e = Open();
        Assert(e.HasParent && e.Phase == Phase.Finished && e.Coins == 0 && e.TodayWaits == 1, "finished wait");
        Assert(e.Return() && !e.HasParent && e.Phase == Phase.Running && e.Remaining == 1347, "resume");
        Assert(e.Task == "主任务" && e.TotalSeconds == 1500 && e.Mode == Mode.Focus && !e.Return(), "restore task");
        e.Pause();
        Advance(1000);
        Assert(e.Interrupt(Mode.Reply, 180, "回微信"), "paused original");
        Advance(10);
        Assert(e.Return() && e.Phase == Phase.Running && e.Remaining == 1347 && e.Coins == 0, "return early");
        Advance(1346.75);
        Assert(e.Tick() && e.Coins == 4 && e.TodayMinutes == 25, "exact focus time");
        e.Begin(Mode.Start, 120, "");
        e.Interrupt(Mode.Wait, 300, "");
        e.Reset();
        Assert(!Open().HasParent && !e.Return(), "reset clears original");
        e.Begin(Mode.Start, 120, "");
        e.Interrupt(Mode.Reply, 180, "");
        e.Begin(Mode.Focus, 900, "");
        Assert(!Open().HasParent && !e.Return(), "begin clears original");
    }

    private static void EarlyReview(Engine e)
    {
        e.SetWaitStep("ignore");
        Assert(e.WaitStep == "" && !e.WaitEndedEarly && !e.FinishWaitEarly() && !e.StartReview(), "idle review disabled");
        Assert(e.ParentTask == "" && e.ParentRemaining == 0, "no parent details");
        e.Begin(Mode.Wait, 300, "倒杯水");
        e.SetWaitStep("  核对 <图1> & 表格 📖\u0001  ");
        Assert(e.WaitStep == "核对 <图1> & 表格 📖" && !e.StartReview(), "clean step while waiting");
        Advance(299.75);
        Assert(e.FinishWaitEarly() && !e.FinishWaitEarly(), "only finish early once");
        Advance(600);
        e = Open();
        Assert(e.WaitEndedEarly && e.Phase == Phase.Finished && e.Remaining == 0 && !e.Tick(), "early finish restored");
        Assert(e.TodayWaits == 0 && e.LastReward == 0 && e.Coins == 0 && e.TodayMinutes == 0, "early wait gives no reward");
        Assert(e.WaitStep == "核对 <图1> & 表格 📖" && e.Task == "倒杯水", "review and waiting tasks are separate");
        e.SetWaitStep("先检查第二段");
        Assert(e.StartReview() && !e.StartReview() && e.Mode == Mode.Start && e.Phase == Phase.Running, "one review");
        e = Open();
        Assert(e.Remaining == 120 && e.Task == "先检查第二段" && e.WaitStep == "" && !e.WaitEndedEarly, "consume latest step");
        Advance(120);
        Assert(e.Tick() && e.Coins == 0 && e.TodayMinutes == 2 && e.TodaySessions == 1 && e.TodayWaits == 0, "review credit");

        e.Begin(Mode.Wait, 300, "伸懒腰");
        e.Pause();
        Advance(500);
        Assert(e.FinishWaitEarly() && e.WaitEndedEarly && e.TodayWaits == 0, "finish a paused wait");
        Assert(e.StartReview() && e.Task == "先检查 AI 回答的第一点", "default step");
    }

    private static void ReviewLifetime(Engine e)
    {
        e.Begin(Mode.Wait, 300, "散步");
        e = Open(); // Old version-1 saves do not have a waitStep element either.
        Assert(e.WaitStep == "" && !e.SaveFailed, "missing optional step");
        e.SetWaitStep("查看数据来源");
        e.Save();
        e = Open();
        Advance(14.25);
        Assert(e.Interrupt(Mode.Reply, 180, "回消息"), "interrupt standalone wait");
        Advance(75);
        e = Open();
        Assert(e.ParentTask == "散步" && e.ParentRemaining == 286 && e.WaitStep == "查看数据来源", "suspended wait restored");
        e.SetWaitStep("ignore");
        Assert(!e.StartReview() && !e.FinishWaitEarly() && e.Return() && e.WaitStep == "查看数据来源", "retain step through reply");
        Advance(285.75);
        Assert(e.FinishWaitEarly() && !e.WaitEndedEarly && e.TodayWaits == 1 && e.LastReward == 0, "deadline beats early click");
        Assert(!e.FinishWaitEarly() && e.Coins == 0 && e.WaitAgain("去窗边"), "extend settled wait");
        e = Open();
        Assert(e.WaitStep == "查看数据来源" && e.Task == "去窗边" && e.Remaining == 300, "step survives extension");
        Advance(300);
        Assert(e.Tick() && e.TodayWaits == 2 && e.Coins == 0 && e.StartReview(), "review after normal timeout");
        Assert(e.Task == "查看数据来源" && e.WaitStep == "" && e.ParentRemaining == 0, "consume extended wait step");
        e.Begin(Mode.Wait, 300, "新一轮");
        e.SetWaitStep("任务一");
        e.Begin(Mode.Wait, 300, "换一轮");
        Assert(e.WaitStep == "" && Open().WaitStep == "", "new wait clears previous step");
        e.SetWaitStep("任务二");
        e.Reset();
        e.SetWaitStep("ignore");
        Assert(e.WaitStep == "" && Open().WaitStep == "" && !e.StartReview(), "reset clears and disables editing");

        e.Begin(Mode.Focus, 1500, "返回原任务");
        Advance(123.45);
        Assert(e.Interrupt(Mode.Wait, 300, "伸懒腰"), "wait during focus");
        e.SetWaitStep("ignore");
        Assert(!e.FinishWaitEarly() && e.WaitStep == "" && e.ParentRemaining == 1377, "no standalone review on interruption");
        Advance(300);
        e = Open();
        Assert(e.ParentTask == "返回原任务" && !e.StartReview() && e.Return(), "restore parent instead of review");
        Assert(e.Task == "返回原任务" && e.Remaining == 1377 && e.ParentTask == "", "parent remains intact");
    }

    private static void Corruption(Engine e)
    {
        e.AddNote("recover");
        string file = Path.Combine(path, "state.xml");
        string xml = File.ReadAllText(file);
        File.WriteAllText(file, xml.Replace("phase=\"Idle\"", "phase=\"Running\""));
        e = Open();
        Assert(e.Phase == Phase.Idle && e.SaveFailed && e.Coins == 0, "inconsistent timer rejected");
        File.WriteAllText(file, "<invalid");
        e = Open();
        Assert(e.Phase == Phase.Idle && e.SaveFailed && e.Notes.Count == 0, "malformed xml recovery");
        e.AddNote("新记录");
        Assert(!e.SaveFailed && Open().Notes.Single() == "新记录", "resume saves");
        Assert(File.ReadAllText(Directory.GetFiles(path, "state.xml.bad-*").Single()) == "<invalid", "preserve damaged");
        Engine unwritable = new Engine(file);
        unwritable.AddNote("暂存");
        Assert(unwritable.SaveFailed && unwritable.Notes.Count == 1, "failed save leaves working memory");
    }

    public static void Main()
    {
        Run(RoundTrip);
        Run(LegacySave);
        Run(MiniPosition);
        Run(StopFocus);
        Run(ShortRounds);
        Run(NaturalSettlement);
        Run(LegacyFinished);
        Run(UrgeTiming);
        Run(DelayedUrge);
        Run(UrgeFinish);
        Run(UrgeChoices);
        Run(RestAndWait);
        Run(GridLimit);
        Run(Timing);
        Run(Rewards);
        Run(RewardBoundaries);
        Run(Decorations);
        Run(LegacyGrowthAndWait);
        Run(HundredHours);
        Run(HundredHoursEarly);
        Run(Midnight);
        Run(Interruptions);
        Run(EarlyReview);
        Run(ReviewLifetime);
        Run(Corruption);
        Console.WriteLine("PASS: {0} assertions", checks);
    }
}
