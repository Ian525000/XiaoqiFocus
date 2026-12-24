using System;
using System.IO;
using System.Linq;
using Xiaoqi;

internal static class PlannerTests
{
    static int checks;
    static string directory;
    static readonly DateTime Monday = new DateTime(2026, 12, 14, 9, 30, 0, DateTimeKind.Local);

    static void Check(bool condition, string what)
    {
        if (!condition) throw new Exception("Planner test failed: " + what);
        checks++;
    }

    static Planner Open() { return new Planner(directory); }

    static void DailyRhythm()
    {
        string file = Path.Combine(directory, "planner.xml");
        string engine = Path.Combine(directory, "state.xml");
        var p = Open();
        Check(!p.Configured && p.Enabled && !p.AllWeek && p.PlanMinute == 570 &&
            p.ReviewMode == 0 && p.ReviewMinute == 1260 && p.ReviewEnabled, "new profile schedule");
        Check(!File.Exists(file), "no writes on startup");
        Directory.CreateDirectory(directory);
        File.WriteAllText(engine,"old engine marker");
        try
        {
            Check(Open().Configured && !File.Exists(file), "state-only legacy user");
            p.Add(Monday,"已有任务");
            Check(!Open().Configured, "unconfirmed preference survives writing tasks");
        }
        finally { File.Delete(engine); }

        DateTime first = Monday.Date.AddHours(21);
        Check(!p.ShouldReview(first.AddTicks(-1)) && p.ShouldReview(first), "default review minute");
        Check(p.ShouldReview(first.AddDays(4)) && !p.ShouldReview(first.AddDays(5)) &&
            !p.ShouldReview(first.AddDays(6)), "weekday evenings");
        Check(p.ShouldReview(first.Date.AddDays(1).AddTicks(-1)) && !p.ShouldReview(first.Date.AddDays(1)),
            "late review ends at midnight");
        Check(!p.ShouldAsk(Monday) && p.ShouldReview(first), "early plan does not consume review");
        p.MarkReviewAsked(first);
        p = Open();
        Check(!p.ShouldReview(first) && p.InReviewWindow(first) && !p.Reviewed(first) &&
            p.ReviewNote(first) == "", "invited, skipped, can still review manually");
        p.MarkReviewAsked(first);
        Check(!p.Reviewed(first) && p.SaveReview(first,"  "), "empty review accepted");
        p = Open();
        Check(p.Reviewed(first) && p.ReviewNote(first) == "" && !p.ShouldReview(first), "empty review persisted");
        string note = "读了 <图表> & 方法 🎉\n明天核对单位";
        Check(p.SaveReview(first," "+note+"\u0006\ud800 "), "replace note");
        p.MarkReviewAsked(first);
        p = Open();
        Check(p.Reviewed(first) && p.ReviewNote(Monday) == note && p.Items(first).Single().Text=="已有任务",
            "multi-line note stays separate from items");

        DateTime next = Monday.AddDays(1);
        Check(p.ShouldAsk(next) && p.ShouldReview(first.AddDays(1)), "next day is independent with zero tasks");
        Check(p.SaveReview(next,"未填计划，先记复盘") && Open().ShouldAsk(next) &&
            !Open().ShouldReview(first.AddDays(1)), "manual review never marks the plan");
        p.MarkAsked(next.AddDays(1));
        Check(!p.ShouldAsk(next.AddDays(1)) && p.InPlanWindow(next.AddDays(1)) &&
            p.ShouldReview(first.AddDays(2)), "plan invitation never marks the review");

        var saturday = Monday.Date.AddDays(5);
        Check(p.Configure(true,true,483,0,1183), "all week, arbitrary minutes");
        p = Open();
        Check(p.Configured && p.Enabled && p.AllWeek && p.PlanMinute==483 && p.ReviewMinute==1183 &&
            p.ReviewEnabled && p.ReviewMode==0 && !p.SaveFailed,"restart with new schedule");
        for (int i=0;i<2;i++)
        {
            var start=saturday.AddDays(i).AddMinutes(483);
            var end=saturday.AddDays(i).AddMinutes(1183);
            Check(!p.ShouldAsk(start.AddTicks(-1)) && p.ShouldAsk(start) && !p.ShouldAsk(start.Date.AddHours(12)),
                "weekend plan prompt");
            Check(!p.ShouldReview(end.AddTicks(-1)) && p.ShouldReview(end), "weekend review prompt");
        }
        Check(p.Configure(false,true,483,0,1183) && !p.ShouldAsk(saturday.AddMinutes(483)) &&
            !p.ShouldReview(saturday.AddMinutes(1183)) && !Open().ReviewEnabled, "disable both in follow mode");
        Check(p.Configure(false,true,483,1,1183) && !p.ShouldAsk(saturday.AddMinutes(483)) &&
            Open().ShouldReview(saturday.AddMinutes(1183)), "review only");
        Check(p.Configure(true,true,483,2,1183) && p.ShouldAsk(saturday.AddMinutes(483)) &&
            !Open().ShouldReview(saturday.AddMinutes(1183)), "plan only");
        Check(p.Configure(true,false,0,0,1439) && p.ShouldAsk(next.Date) &&
            !p.ShouldReview(next.AddDays(1).Date.AddMinutes(1439).AddTicks(-1)) &&
            p.ShouldReview(next.AddDays(1).Date.AddMinutes(1439)), "minute boundaries");
        Check(p.Configure(true,true,720,1,800) && p.ShouldAsk(saturday.AddHours(12)) &&
            p.ShouldAsk(saturday.AddMinutes(800).AddTicks(-1)) && !p.ShouldAsk(saturday.AddMinutes(800)) &&
            p.ShouldReview(saturday.AddMinutes(800)), "plan window never overlaps review");
        Check(p.Configure(true,true,825,0,1200) && p.ShouldAsk(saturday.AddMinutes(975).AddTicks(-1)) &&
            !p.ShouldAsk(saturday.AddMinutes(975)), "custom afternoon catch-up");
        Check(p.Configure(true,true,1439,2,1) && p.ShouldAsk(saturday.AddMinutes(1439)) &&
            !p.ShouldAsk(saturday.AddDays(1)), "late plan never spills into next day");
        Check(p.Configure(true,true,480,0,1200), "default follow mode restored");
        var original=File.ReadAllText(file);
        Check(!p.Configure(true,false,-1,0,1200) && !p.Configure(true,false,1440,2,1200) &&
            !p.Configure(true,false,600,0,-1) && !p.Configure(false,false,600,1,1440) &&
            !p.Configure(true,false,600,-1,1200) && !p.Configure(true,false,600,3,1200) &&
            !p.Configure(true,false,600,0,600) && !p.Configure(true,false,640,1,600),
            "invalid time, mode, order rejected");
        Check(!p.SaveFailed && p.PlanMinute==480 && p.AllWeek && File.ReadAllText(file)==original,
            "invalid settings never applied");
        using(var held=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))
        {
            Check(!p.Configure(false,false,560,2,1250) && p.SaveFailed && p.Enabled &&
                p.AllWeek && p.PlanMinute==480 && p.ReviewMinute==1200 && p.ReviewMode==0,
                "schedule rollback after write failure");
            Check(!p.SaveReview(first,"不能保存") && p.SaveFailed && p.ReviewNote(first)==note,
                "failed edit does not replace saved note");
            Check(!p.SaveReview(saturday,"新的一天") && p.SaveFailed && p.ShouldReview(saturday.AddHours(21)) &&
                !p.Reviewed(saturday), "failed new note leaves no marker");
        }
        Check(p.Configure(true,true,480,0,1200) && !p.SaveFailed && Open().ReviewNote(first)==note &&
            !Open().Reviewed(saturday), "retry persists prior values");
        File.WriteAllText(file,"<Planner version='1' enabled='true' reviewMode='99' planMinute='88888'>"+
            "<review date='bad'/><day date='2026-12-14'><item id='id' done='false'>原任务</item></day></Planner>");
        p=Open();
        Check(!p.SaveFailed && p.PlanMinute==570 && p.ReviewMode==0 && p.Configured &&
            p.Items(Monday).Single().Text=="原任务", "malformed optional data cannot erase tasks");
        File.Delete(file);
    }

    static void Schedule()
    {
        var p = Open();
        Check(p.Enabled && !p.SaveFailed, "new profile");
        for (int i = 0; i < 7; i++)
        {
            DateTime d = Monday.AddDays(i);
            Check(!p.ShouldAsk(d.AddTicks(-1)), "before 09:30");
            Check(p.ShouldAsk(d) == (i < 5), "weekday 09:30");
            Check(p.ShouldAsk(d.Date.AddHours(12).AddTicks(-1)) == (i < 5), "late open");
            Check(!p.ShouldAsk(d.Date.AddHours(12)), "noon");
            Check(!p.ShouldAsk(d.Date.AddHours(19)), "evening");
        }
        Check(p.Items(Monday).Count == 0 && p.ShouldAsk(Monday), "view only");
        Check(p.Add(Monday, " ；\r\n  - [ ] ;、\u0001") == 0 && p.ShouldAsk(Monday), "no blank plans");
        p.MarkAsked(Monday);
        Check(!p.ShouldAsk(Monday.AddMinutes(5)), "once");
        p = Open();
        Check(!p.ShouldAsk(Monday) && p.ShouldAsk(Monday.AddDays(1)), "restart marker");
        p.Enabled = false;
        p.Save();
        p = Open();
        Check(!p.Enabled && !p.ShouldAsk(Monday.AddDays(1)), "disabled");
        p.Enabled = true;
        p.Save();
        Check(Open().ShouldAsk(Monday.AddDays(1)), "re-enable");
    }

    static void Lists()
    {
        var p = Open();
        DateTime d = Monday.AddDays(1);
        string input = "- [ ] 发邮件；看图 2、3 的单位; 画草图、约同事\r\n• 完成图表，写下结论。\n发邮件";
        Check(p.Add(d.AddHours(-2), input) == 5 && !p.ShouldAsk(d), "early plan");
        p = Open();
        Check(!p.ShouldAsk(d) && p.Items(d).Select(t => t.Text).SequenceEqual(new[]{
            "发邮件", "看图 2、3 的单位", "画草图", "约同事", "完成图表，写下结论。"
        }), "separators, numbers and order");
        Check(p.Add(d,input)==0, "duplicate batch");
        Check(p.Add(d,"1. 改论文 2. 整理数据 3. 备份") == 3, "inline list");
        Check(p.Add(d,"1、写摘要，2、写正文；（三）写结论\n① 准备 ② 汇报") == 5, "other markers");
        Check(p.Items(d).Skip(5).Select(t=>t.Text).SequenceEqual(new[]{
            "改论文","整理数据","备份","写摘要","写正文","写结论","准备","汇报"
        }), "markers stripped");
        string longText = "备份 👋 <A&B> " + new string('表',10000);
        Check(p.Add(d,longText + "\u0007\ud800") == 1 && Open().Items(d).Last().Text==longText, "XML clean");
        var items = p.Items(d);
        string id = items.First().Id;
        items.Clear();
        Check(p.Items(d).Count==14, "external list not mutable");
        Check(!p.Toggle(Monday,id) && !p.Remove(d,"not-an-id") && !p.Edit(Monday,id,"x"), "wrong date/id");
        Check(!p.Edit(d,id," ") && !p.Edit(d,id,"约同事"), "invalid edit");
        Check(p.Toggle(d,id) && Open().Items(d).First().Done, "complete");
        Check(p.Edit(d,id,"修改 A、B；发邮件") && Open().Items(d).First().Done, "one edited task stays done");
        DateTime later=d.AddDays(45);
        Check(p.CopyTo(d,id,later) && !p.CopyTo(d,id,later), "copy a single item, skip duplicates");
        Check(Open().Items(later).Single().Text=="修改 A、B；发邮件"&&!Open().Items(later).Single().Done,"verbatim new pending item");
        Check(p.Add(later,"今天我要核对表格，改完报告，准备组会。")==3,"conversational list");
        Check(p.Toggle(d,id) && !Open().Items(d).First().Done, "reopen");
        Check(p.Remove(d,id) && Open().Items(d).First().Text=="看图 2、3 的单位", "remove one");
        var next = d.AddDays(1);
        Check(p.Add(next,"约同事")==1, "new day accepts same text");
        Check(p.Remove(next,p.Items(next).Single().Id) && !Open().ShouldAsk(next), "delete last keeps marker");
        var sat = Monday.AddDays(5);
        Check(p.Add(sat,"自愿加班")==1 && !Open().ShouldAsk(sat), "manual weekend");
        Check(!p.SaveFailed && !File.Exists(Path.Combine(directory, "state.xml")), "independent file");
    }

    static void Durations()
    {
        var p = Open();
        DateTime d = Monday.AddDays(18), next = d.AddDays(1);
        p.Add(d,"短任务、长任务、全天任务");
        var items = p.Items(d);
        Check(items.All(x=>x.Minutes==10), "default duration for every new item");
        string id = items[1].Id;
        Check(!p.SetMinutes(next,id,30) && !p.SetMinutes(d,"missing",30), "wrong day or missing id");
        Check(p.SetMinutes(d,id,135) && p.SetMinutes(d,id,135), "custom duration and same value");
        Check(!p.SetMinutes(d,id,-1) && !p.SetMinutes(d,id,0) && !p.SetMinutes(d,id,1441), "out of range");
        Check(items[1].Minutes==135 && items[0].Minutes==10, "per-item duration survives invalid edits");
        Check(p.SetMinutes(d,items[0].Id,1) && p.SetMinutes(d,items[2].Id,1440), "both boundaries");
        p.Toggle(d,id);
        p.Edit(d,id,"长任务修订");
        p = Open();
        Check(p.Items(d).Select(x=>x.Minutes).SequenceEqual(new[]{1,135,1440}), "durations survive edit, toggle and restart");
        Check(p.Items(d)[1].Done && p.Items(d)[1].Text=="长任务修订", "name and state retained");
        Check(p.CopyTo(d,id,next), "carry item over");
        var copied = Open().Items(next).Single();
        Check(copied.Minutes==135 && !copied.Done && copied.Id!=id,"copy retains duration as a new pending item");
        Check(p.SetMinutes(next,copied.Id,50) && Open().Items(d)[1].Minutes==135,"independent copies");
    }

    static void RecordedTime()
    {
        var p = Open();
        DateTime d = Monday.AddDays(20), next = d.AddDays(1);
        p.Add(d, "核对图表");
        p.Add(next, "核对图表");
        string id = p.Items(d).Single().Id;
        Check(p.ById(id).SpentSeconds == 0 && p.ById(null) == null, "initial spent time");
        Check(!p.Record("missing", "r1", 2, true) && !p.Record(id, " ", 2, true) &&
            !p.Record(id, "r1", -1, true) && p.ById(id).SpentSeconds == 0 && !p.ById(id).Done, "invalid results");
        Check(p.Record(id, "r1", 468, false), "stop early");
        p = Open();
        Check(p.Record(id, "r1", 468, false) && p.ById(id).SpentSeconds == 468 &&
            !p.ById(id).Done, "replay after restart is idempotent");
        p.Edit(d, id, "核对第二张图");
        p.SetMinutes(d, id, 30);
        Check(p.Record(id, "r2", 1800, false) && !p.ById(id).Done &&
            p.ById(id).SpentSeconds == 2268, "natural expiry credits another round without marking done");
        p = Open();
        Check(p.Record(id, "r2", 1800, true) && p.ById(id).Done &&
            p.ById(id).SpentSeconds == 2268, "confirm after expiry without crediting twice");
        Check(!p.Items(next).Single().Done && p.Items(next).Single().SpentSeconds == 0, "other day unaffected");
        Check(p.Toggle(d, id), "undo automatic check");
        p = Open();
        Check(p.Record(id, "r2", 1800, true) && !p.ById(id).Done &&
            p.ById(id).SpentSeconds == 2268, "undo survives replay");
        Check(p.Record(id, "r3", 32, true) && p.ById(id).Done && p.ById(id).SpentSeconds == 2300,
            "finish early adds seconds and marks done");
        Check(p.CopyTo(d, id, next) && p.Items(next).Last().SpentSeconds == 0 &&
            !p.Items(next).Last().Done && p.Items(next).Last().Minutes == 30, "copy starts fresh");
        p = Open();
        Check(p.Record(id, "r3", 32, false) && p.ById(id).Done && p.ById(id).SpentSeconds == 2300,
            "expired replay cannot clear check");
        Check(p.Remove(d, id) && !p.Record(id, "r4", 60, true) && p.ById(id) == null,
            "removed task cannot affect another day");
        string other = p.Items(next).First().Id;
        Check(p.Record(other, "instant", 0, true) && p.ById(other).SpentSeconds == 0 &&
            p.ById(other).Done, "instant finish");
        p.Toggle(next, other);
        p = Open();
        Check(p.Record(other, "instant", 0, true) && !p.ById(other).Done, "zero time replay");
    }

    static void LegacyDurations()
    {
        string file = Path.Combine(directory,"planner.xml");
        File.WriteAllText(file,
            "<Planner version=\"1\" enabled=\"false\"><day date=\"2026-12-14\">" +
            "<item id=\"a\" done=\"true\">旧任务</item>" +
            "<item id=\"b\" done=\"false\" minutes=\"90\">后续</item>" +
            "<item id=\"c\" done=\"false\" minutes=\"0\">零</item>" +
            "<item id=\"d\" done=\"false\" minutes=\"bad\">无效</item>" +
            "<item id=\"e\" done=\"false\" minutes=\"1441\">过长</item>" +
            "<item id=\"f\" done=\"false\" minutes=\"999999999999\">越界</item>" +
            "<item id=\"g\" done=\"false\" minutes=\"2\">保留两分钟</item>" +
            "</day></Planner>");
        var p = Open();
        Check(!p.SaveFailed && !p.Enabled && p.Configured && !p.ReviewEnabled &&
            p.PlanMinute==570 && !p.AllWeek && p.ReviewMode==0, "legacy file and preferences");
        Check(p.Items(Monday).Select(x=>x.Minutes).SequenceEqual(new[]{10,90,10,10,10,10,2}),"fallback to 10 while preserving saved 2");
        Check(p.SetMinutes(Monday,"a",25), "change legacy duration");
        p = Open();
        Check(p.Items(Monday).Select(x=>x.Minutes).SequenceEqual(new[]{25,90,10,10,10,10,2}),"save upgraded durations");
        var first = p.Items(Monday).First();
        Check(first.Id=="a" && first.Text=="旧任务" && first.Done && !p.Enabled, "legacy details preserved");
        Check(p.Items(Monday).All(x=>x.SpentSeconds==0) && p.Record("b","legacy-round",73,true) &&
            Open().ById("b").SpentSeconds==73, "legacy tasks gain time without losing preferences");
    }

    static void Corruption()
    {
        string file = Path.Combine(directory, "planner.xml");
        string malformed = "<Planner version=\"1\" enabled=\"true\"><day";
        File.WriteAllText(file,malformed);
        var p=Open();
        Check(p.SaveFailed && p.Items(Monday).Count==0 && File.ReadAllText(file)==malformed, "bad data retained");
        p.Add(Monday,"恢复");
        Check(!p.SaveFailed && Open().Items(Monday).Single().Text=="恢复", "recovery");
        Check(File.ReadAllText(Directory.GetFiles(directory,"planner.xml.bad-*").Single())==malformed,"backup");
        using (var held=new FileStream(file, FileMode.Open, FileAccess.Read,FileShare.None))
        {
            p.Add(Monday,"暂时不能保存");
            Check(p.SaveFailed && p.Items(Monday).Count==2,"locked disk, retain in memory");
        }
        string id=p.Items(Monday).First().Id;
        using (var held=new FileStream(file, FileMode.Open, FileAccess.Read,FileShare.None))
        {
            Check(p.Record(id,"retry",34,true) && p.SaveFailed && p.ById(id).SpentSeconds==34,
                "keep result in memory while locked");
        }
        Check(p.Record(id,"retry",34,true) && !p.SaveFailed && Open().Items(Monday).Count==2 &&
            Open().ById(id).SpentSeconds==34 && Open().ById(id).Done, "retry without double credit");
    }

    static int Main()
    {
        directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"plan-tests-"+Guid.NewGuid().ToString("N"));
        try
        {
            DailyRhythm();
            Schedule();
            Lists();
            Durations();
            RecordedTime();
            LegacyDurations();
            Corruption();
            Console.WriteLine("Planner: {0} checks passed",checks);
            return 0;
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            if(Directory.Exists(directory))
            {
                foreach(string file in Directory.GetFiles(directory,"planner.xml*")) File.Delete(file);
                Directory.Delete(directory,false);
            }
        }
    }
}
