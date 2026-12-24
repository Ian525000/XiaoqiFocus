using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Xiaoqi
{
    public enum Mode { Start, Wait, Focus, Reply, Rest }
    public enum Phase { Idle, Running, Paused, Finished }
    public enum UrgeChoice { Back, Reply, Break, Breathe, Dismiss }
    internal enum RefocusGame { Classic, Paws, Spot, Desk, Route }

    // One catalogue drives the wardrobe, furnishings, checkout and budget tests.
    // IDs are persisted, so they must never depend on the order of the cards.
    internal sealed class ShopItem
    {
        internal readonly int Id, Price, Minutes;
        internal readonly string Name;
        internal readonly bool Furniture;
        internal const int Crown = 3, CrownAndCape = 7, Rug = 10, Tea = 11;

        private ShopItem(int id, string name, int price, int minutes = 0, bool furniture = false)
        {
            Id = id;
            Name = name;
            Price = price;
            Minutes = minutes;
            Furniture = furniture;
        }

        internal static readonly System.Collections.ObjectModel.ReadOnlyCollection<ShopItem> All =
            Array.AsReadOnly(new[] {
                new ShopItem(0, "原来的样子", 0),
                new ShopItem(1, "嫩芽", 3),
                new ShopItem(2, "蝴蝶结", 8),
                new ShopItem(Crown, "小皇冠", 15),
                new ShopItem(4, "暖绒围巾", 20),
                new ShopItem(8, "雏菊花环", 45),
                new ShopItem(9, "薄荷耳机", 65),
                new ShopItem(12, "星月睡帽", 85),
                new ShopItem(13, "博士帽", 125),
                new ShopItem(5, "阅读眼镜", 0, 30 * 60),
                new ShopItem(6, "星花披肩", 0, 100 * 60),
                new ShopItem(CrownAndCape, "皇冠与披肩", 0, 100 * 60),
                new ShopItem(Rug, "小地毯", 50, furniture: true),
                new ShopItem(Tea, "花园茶桌", 100, furniture: true)
            });

        internal static ShopItem Find(int id) { return All.FirstOrDefault(i => i.Id == id); }
        internal bool Unlocked(Engine e)
        {
            return e.LifetimeMinutes >= Minutes && (Id != CrownAndCape || e.Owned.Contains(Crown));
        }
    }

    internal sealed class CollectionOffer
    {
        internal readonly ShopItem[] Missing;
        internal readonly int Total, Price, Balance, Due;
        internal int Discount { get { return Price - Due; } }

        internal CollectionOffer(Engine e)
        {
            var items = ShopItem.All.Where(i => i.Price > 0).ToArray();
            Total = items.Length;
            Missing = items.Where(i => !e.Owned.Contains(i.Id)).ToArray();
            Price = Missing.Sum(i => i.Price);
            Balance = e.Coins;
            // Only old ledgers might need a discount. Never mint spendable credit.
            Due = e.CollectionReady ? Math.Min(Price, Balance) : Price;
        }
    }

    // All calls run on the UI thread. Persist the UTC deadline, not one write per tick.
    public sealed class Engine
    {
        private sealed class Day
        {
            internal int Seconds, Sessions, Waits, Urges, Returns, UrgeReplies, Breaks, Breaths;
            internal bool WarmupPlayed;
            internal int Minutes { get { return Seconds / 60; } }
        }

        private sealed class Suspended
        {
            internal Mode Mode;
            internal int Total;
            internal long Left;
            internal string Task;
            internal bool GridPlayed;
        }

        private readonly Dictionary<DateTime, Day> history = new Dictionary<DateTime, Day>();
        private static readonly Day empty = new Day();
        private readonly Func<DateTime> clock;
        private readonly string file;
        private const int UrgeWindow = 10;
        private const int SecondsPerCoin = 10 * 60;
        private const int DailyGoal = 25 * 60;
        private const int HundredHours = 100 * 3600;
        private long deadline, left, urgeDeadline, lifetimeSeconds;
        private int settledSeconds;
        private bool preserveOriginal;
        private Suspended parent;

        public Mode Mode { get; private set; }
        public Phase Phase { get; private set; }
        public string Task { get; private set; }
        public int TotalSeconds { get; private set; }
        public int Remaining { get { return (int)Math.Ceiling(left / (double)TimeSpan.TicksPerSecond); } }
        public int Coins { get; private set; }
        public long LifetimeSeconds { get { return lifetimeSeconds; } }
        public int LifetimeMinutes { get { return (int)(lifetimeSeconds / 60); } }
        public int FocusLevel { get { return 1 + LifetimeMinutes / 60; } }
        public int FocusDays { get { return history.Values.Count(d => d.Seconds > 0); } }
        public DateTime? HundredDate { get; private set; }
        public int TodaySeconds { get { return Today.Seconds; } }
        public int FocusSecondsOn(DateTime day) { return Lookup(day.Date,false).Seconds; }
        public int TodayMinutes { get { return Today.Minutes; } }
        public int TodaySessions { get { return Today.Sessions; } }
        public int TodayWaits { get { return Today.Waits; } }
        public int TodayUrges { get { return Today.Urges; } }
        public int TodayReturns { get { return Today.Returns; } }
        public int TodayUrgeReplies { get { return Today.UrgeReplies; } }
        public int TodayBreaks { get { return Today.Breaks; } }
        public int TodayBreaths { get { return Today.Breaths; } }
        public bool UrgePending { get { return urgeDeadline > 0; } }
        public int UrgeSeconds
        {
            get
            {
                long ticks = Math.Max(0, urgeDeadline - Now.Ticks);
                return (int)Math.Min(UrgeWindow, Math.Ceiling(ticks / (double)TimeSpan.TicksPerSecond));
            }
        }
        public bool AutoPaused { get; private set; }
        public bool GridPlayed { get; private set; }
        public bool WarmupPlayed { get { return Today.WarmupPlayed; } }
        public bool RefocusPlayed { get; private set; }
        internal RefocusGame? SuggestedGame { get; private set; }
        internal bool RefocusSwapped { get; private set; }
        private RefocusGame? lastOffer, lastPlayed;
        private static readonly Random gameRandom = new Random();
        public int LastReward { get; private set; }
        public List<string> Notes { get; private set; }
        public bool Reminders { get; set; }
        public bool Sound { get; set; }
        public int SoundStyle { get; set; }
        public int SoundVolume { get; set; }
        public bool CatVoice { get; set; }
        public bool MiniOnStart { get; set; }
        public bool KeepMini { get; set; }
        public double? MiniLeft { get; set; }
        public double? MiniBottom { get; set; }
        public bool Hotkeys { get; set; }
        public bool SaveFailed { get; private set; }
        public int Equipped { get; private set; }
        public List<int> Owned { get; private set; }
        public bool HasParent { get { return parent != null; } }
        public Mode ParentMode { get { return HasParent ? parent.Mode : Mode.Start; } }
        public string ParentTask { get { return HasParent ? parent.Task : ""; } }
        public int ParentRemaining
        {
            get { return HasParent ? (int)Math.Ceiling(parent.Left / (double)TimeSpan.TicksPerSecond) : 0; }
        }
        // One focus round can outlive several temporary wait, reply and rest timers.
        public string PlanId { get; private set; }
        public string RoundId { get; private set; }
        public bool Settled { get; private set; }
        public bool TaskDone { get; private set; }
        private bool HasFocusRound
        {
            get { return Phase != Phase.Idle && (IsFocus || (HasParent && IsFocusMode(parent.Mode))); }
        }
        public int ElapsedSeconds
        {
            get
            {
                if (!HasFocusRound) return 0;
                if (HasParent) return parent.Total - ParentRemaining;
                if (Settled) return settledSeconds;
                if (Phase != Phase.Running) return TotalSeconds - Remaining;
                long now = UrgePending ? Math.Min(Now.Ticks, urgeDeadline) : Now.Ticks;
                long remaining = Math.Max(0, Math.Min(left, deadline - now));
                return TotalSeconds - (int)Math.Ceiling(remaining / (double)TimeSpan.TicksPerSecond);
            }
        }
        private bool StandaloneWait { get { return Mode == Mode.Wait && !HasParent && Phase != Phase.Idle; } }
        public string WaitStep { get; private set; }
        public bool WaitEndedEarly { get; private set; }

        public int[] WeekMinutes
        {
            get
            {
                DateTime date = Now.ToLocalTime().Date;
                int[] week = new int[7];
                for (int i = 0; i < 7; i++) week[i] = Lookup(date.AddDays(i - 6), false).Minutes;
                return week;
            }
        }

        private DateTime Now { get { return DateTime.SpecifyKind(clock(), DateTimeKind.Utc); } }
        internal DateTime LocalNow { get { return Now.ToLocalTime(); } }
        internal string DataDirectory { get { return Path.GetDirectoryName(file); } }
        private Day Today { get { return Lookup(Now.ToLocalTime().Date, false); } }

        private Day Lookup(DateTime date, bool create)
        {
            Day value;
            if (history.TryGetValue(date, out value)) return value;
            if (!create) return empty;
            return history[date] = new Day();
        }

        public Engine(string directory) : this(directory, () => DateTime.UtcNow) { }

        public Engine(string directory, Func<DateTime> utcNow)
        {
            clock = utcNow;
            file = Path.Combine(Path.GetFullPath(directory), "state.xml");
            Initialize();
            try
            {
                if (File.Exists(file)) Load();
            }
            catch (Exception)
            {
                Initialize();
                // Keep the original file if a future save replaces unreadable data.
                preserveOriginal = SaveFailed = true;
            }
            Tick();
        }

        private void Initialize()
        {
            Mode = Mode.Start;
            Phase = Phase.Idle;
            Task = WaitStep = "";
            TotalSeconds = Coins = Equipped = LastReward = 0;
            lifetimeSeconds = left = deadline = 0;
            HundredDate = null;
            WaitEndedEarly = false;
            ClearRound();
            lastOffer = lastPlayed = null;
            ClearUrge();
            GridPlayed = false;
            parent = null;
            Reminders = false;
            Sound = MiniOnStart = KeepMini = Hotkeys = true;
            SoundStyle = 0;
            SoundVolume = 60;
            CatVoice = true;
            MiniLeft = MiniBottom = null;
            Notes = new List<string>();
            Owned = new List<int> { 0 };
            history.Clear();
        }

        public void Begin(Mode mode, int seconds, string task)
        {
            BeginPlan(mode, seconds, task, "");
        }

        private void ClearRound()
        {
            PlanId = RoundId = "";
            if (SuggestedGame.HasValue) lastOffer = SuggestedGame;
            SuggestedGame = null;
            RefocusPlayed = RefocusSwapped = false;
            Settled = TaskDone = false;
            settledSeconds = 0;
        }

        public void BeginPlan(Mode mode, int seconds, string task, string planId)
        {
            if (!Enum.IsDefined(typeof(Mode), mode)) throw new ArgumentOutOfRangeException("mode");
            if (seconds < 1 || seconds > 86400) throw new ArgumentOutOfRangeException("seconds");
            Tick();
            parent = null;
            WaitStep = "";
            GridPlayed = false;
            ClearRound();
            if (IsFocusMode(mode))
            {
                RoundId = Guid.NewGuid().ToString("N");
                PlanId = Clean(planId);
            }
            Run(mode, seconds, task, seconds * TimeSpan.TicksPerSecond);
        }

        public void LinkPlan(string planId)
        {
            if (!HasFocusRound || PlanId.Length != 0 || Settled) return;
            string id = Clean(planId);
            if (id.Length == 0) return;
            PlanId = id;
            if (RoundId.Length == 0) RoundId = Guid.NewGuid().ToString("N");
            Save();
        }

        private static bool CanInterrupt(Mode mode)
        {
            return mode == Mode.Wait || mode == Mode.Reply || mode == Mode.Rest;
        }

        // Suspend one session without charging the wait, reply or break time to it.
        public bool Interrupt(Mode mode, int seconds, string task)
        {
            if (HasParent || !CanInterrupt(mode) || seconds < 1 || seconds > 86400) return false;
            Tick();
            if (Phase != Phase.Running && Phase != Phase.Paused) return false;
            parent = new Suspended { Mode = Mode, Total = TotalSeconds, Task = Task, Left = left, GridPlayed = GridPlayed };
            GridPlayed = false;
            Run(mode, seconds, task, seconds * TimeSpan.TicksPerSecond);
            return true;
        }

        public bool Return() { return RestoreParent(false); }
        public bool ReturnPaused() { return RestoreParent(true); }

        private bool RestoreParent(bool paused)
        {
            if (!HasParent) return false;
            Tick();
            Suspended original = parent;
            parent = null;
            GridPlayed = original.GridPlayed;
            Run(original.Mode, original.Total, original.Task, original.Left, paused);
            return true;
        }

        // A second wait must not discard the original focus timer.
        public bool WaitAgain(string task)
        {
            if (Mode != Mode.Wait || Phase != Phase.Finished) return false;
            Run(Mode.Wait, 300, task, 300 * TimeSpan.TicksPerSecond);
            return true;
        }

        public void MarkGridPlayed()
        {
            if (GridPlayed || Mode != Mode.Wait || (Phase != Phase.Running && Phase != Phase.Paused)) return;
            GridPlayed = true;
            Save();
        }

        // A daily warm-up, a focus round and a wait each have an independent allowance.
        public bool StartWarmup()
        {
            if (Phase != Phase.Idle || UrgePending) return false;
            Day day = Lookup(LocalNow.Date, true);
            if (day.WarmupPlayed) return false;
            day.WarmupPlayed = true;
            Save();
            return true;
        }

        private RefocusGame PickGame()
        {
            var games = ((RefocusGame[])Enum.GetValues(typeof(RefocusGame)))
                .Where(g => g != SuggestedGame && g != lastOffer && g != lastPlayed).ToArray();
            return games[gameRandom.Next(games.Length)];
        }

        private void PrepareRefocus()
        {
            if (!UrgePending || !IsFocus || RefocusPlayed || SuggestedGame.HasValue ||
                (Phase != Phase.Running && Phase != Phase.Paused)) return;
            if (RoundId.Length == 0) RoundId = Guid.NewGuid().ToString("N");
            SuggestedGame = PickGame();
        }

        internal bool SwapRefocus()
        {
            if (!UrgePending || !IsFocus || RefocusPlayed || RefocusSwapped || !SuggestedGame.HasValue ||
                (Phase != Phase.Running && Phase != Phase.Paused) || Tick()) return false;
            SuggestedGame = PickGame();
            RefocusSwapped = true;
            Save();
            return true;
        }

        public bool StartRefocus()
        {
            if (!IsFocus || !UrgePending || RefocusPlayed || !SuggestedGame.HasValue) return false;
            Pause();
            if (Phase != Phase.Paused) return false; // Timer won the click race.
            lastPlayed = SuggestedGame;
            RefocusPlayed = true;
            ResolveUrge(UrgeChoice.Break);
            return true;
        }

        // The UI can coalesce saves during typing. Keep this step across extensions and a reply break.
        public void SetWaitStep(string text)
        {
            if (StandaloneWait) WaitStep = Clean(text);
        }

        public bool FinishWaitEarly()
        {
            if (!StandaloneWait || (Phase != Phase.Running && Phase != Phase.Paused)) return false;
            if (Tick()) return true; // An elapsed deadline still counts as a completed wait.
            Phase = Phase.Finished;
            WaitEndedEarly = true;
            left = deadline = 0;
            LastReward = 0;
            Save();
            return true;
        }

        public bool StartReview()
        {
            if (!StandaloneWait || Phase != Phase.Finished) return false;
            Begin(Mode.Start, 120, WaitStep.Length == 0 ? "先检查 AI 回答的第一点" : WaitStep);
            return true;
        }

        private void Run(Mode mode, int seconds, string task, long ticks, bool paused = false)
        {
            ClearUrge();
            Mode = mode;
            TotalSeconds = seconds;
            Task = Clean(task);
            WaitEndedEarly = false;
            LastReward = 0;
            left = ticks;
            deadline = paused ? 0 : Now.Ticks + left;
            Phase = paused ? Phase.Paused : Phase.Running;
            Save();
        }

        public bool Tick() { return Tick(Now.Ticks); }

        private static bool IsFocusMode(Mode mode) { return mode == Mode.Focus || mode == Mode.Start; }
        private bool IsFocus { get { return IsFocusMode(Mode); } }

        private bool Tick(long now)
        {
            if (Phase != Phase.Running) return false;
            // Compare both UTC deadlines before crediting a completion. A late tick (including
            // waking from sleep) must leave exactly the time remaining at the ten-second mark.
            if (UrgePending && IsFocus && now >= urgeDeadline && deadline > urgeDeadline)
            {
                left = deadline - urgeDeadline;
                deadline = 0;
                Phase = Phase.Paused;
                AutoPaused = true;
                Save();
                return false;
            }
            if (now < deadline)
            {
                // Keep the remaining time from increasing after a clock adjustment.
                if (deadline - now > left)
                {
                    if (UrgePending) urgeDeadline -= deadline - now - left;
                    deadline = now + left;
                    Save();
                }
                else left = deadline - now;
                return false;
            }

            // A timer that ended while the app was closed belongs to its actual end date.
            DateTime date = new DateTime(deadline, DateTimeKind.Utc).ToLocalTime().Date;
            left = deadline = 0;
            Phase = Phase.Finished;
            LastReward = 0;
            if (Mode == Mode.Wait) Lookup(date, true).Waits++;
            else if (IsFocus) LastReward = CreditFocus(date, TotalSeconds);
            Coins += LastReward;
            Save();
            return true;
        }

        private int CreditFocus(DateTime date, int seconds)
        {
            if (seconds <= 0) return 0;
            Day day = Lookup(date, true);
            // Only pay for newly crossed boundaries. The existing time ledger retains
            // partial minutes across rounds and days, without repricing old purchases.
            int reward = (int)((lifetimeSeconds % SecondsPerCoin + seconds) / SecondsPerCoin);
            if (day.Seconds < DailyGoal && day.Seconds + seconds >= DailyGoal) reward += 2;
            if (lifetimeSeconds < HundredHours && lifetimeSeconds + seconds >= HundredHours)
                HundredDate = date;
            day.Seconds += seconds;
            day.Sessions++;
            lifetimeSeconds += seconds;
            return reward;
        }

        public bool SettleFocus(bool completed)
        {
            if (!IsFocus || Phase == Phase.Idle || Settled) return false;
            DateTime now = Now;
            Tick(now.Ticks);
            // Natural expiration already credited the session, including when it wins a click race.
            settledSeconds = TotalSeconds - Remaining;
            if (Phase != Phase.Finished)
            {
                LastReward = CreditFocus(now.ToLocalTime().Date, settledSeconds);
                Coins += LastReward;
                left = deadline = 0;
                Phase = Phase.Finished;
            }
            ClearUrge();
            if (RoundId.Length == 0) RoundId = Guid.NewGuid().ToString("N");
            Settled = true;
            TaskDone = completed;
            Save();
            return true;
        }

        public void Pause()
        {
            if (Phase != Phase.Running || Tick()) return;
            Phase = Phase.Paused;
            deadline = 0;
            Save();
        }

        public void Resume()
        {
            if (Phase != Phase.Paused || (UrgePending && IsFocus)) return;
            deadline = Now.Ticks + left;
            Phase = Phase.Running;
            Save();
        }

        public void Reset()
        {
            Tick();
            parent = null;
            Phase = Phase.Idle;
            left = deadline = 0;
            ClearRound();
            ClearUrge();
            GridPlayed = false;
            WaitEndedEarly = false;
            TotalSeconds = LastReward = 0;
            Task = WaitStep = "";
            Save();
        }

        public void AddNote(string s)
        {
            string note = Clean(s);
            if (note.Length == 0) return;
            Notes.Insert(0, note);
            Save();
        }

        public void Urge()
        {
            DateTime now = Now;
            Tick(now.Ticks);
            if (UrgePending) return;
            urgeDeadline = now.AddSeconds(UrgeWindow).Ticks;
            Lookup(now.ToLocalTime().Date, true).Urges++;
            PrepareRefocus();
            Save();
        }

        private void ClearUrge()
        {
            urgeDeadline = 0;
            AutoPaused = false;
        }

        public void ResolveUrge(UrgeChoice choice)
        {
            if (!UrgePending) return;
            DateTime now = Now;
            Tick(now.Ticks);
            Day day = Lookup(now.ToLocalTime().Date, true);
            switch (choice)
            {
                case UrgeChoice.Back:
                    if (Phase == Phase.Running || Phase == Phase.Paused) day.Returns++;
                    break;
                case UrgeChoice.Reply: day.UrgeReplies++; break;
                case UrgeChoice.Break: day.Breaks++; break;
                case UrgeChoice.Breathe: day.Breaks++; day.Breaths++; break;
                case UrgeChoice.Dismiss: break;
                default: throw new ArgumentOutOfRangeException("choice");
            }
            ClearUrge();
            Save();
        }

        private bool CanWear(int id)
        {
            var item = ShopItem.Find(id);
            return item != null && !item.Furniture && item.Unlocked(this);
        }

        public bool Buy(int id, int cost)
        {
            return Purchase(id, cost, true);
        }

        public bool BuyDecoration(int id, int cost)
        {
            return Purchase(id, cost, false);
        }

        private bool Purchase(int id, int cost, bool wear)
        {
            var item = ShopItem.Find(id);
            if (item == null || item.Furniture == wear || cost != item.Price || !item.Unlocked(this))
                return false;
            bool alreadyOwned = Owned.Contains(id);
            return CommitPurchase(alreadyOwned ? new int[0] : new[] { id }, alreadyOwned ? 0 : cost,
                wear ? id : Equipped);
        }

        internal bool CollectionReady { get { return lifetimeSeconds >= HundredHours; } }

        internal bool RedeemCollection(CollectionOffer offer)
        {
            if (!CollectionReady || offer == null) return false;
            var now = new CollectionOffer(this);
            if (now.Missing.Length == 0 || !now.Missing.SequenceEqual(offer.Missing)
                || now.Balance != offer.Balance || now.Due != offer.Due
                || now.Missing.Any(i => !i.Unlocked(this))) return false;
            return CommitPurchase(now.Missing.Select(i => i.Id), now.Due, Equipped);
        }

        // One save for the whole order. A failed save leaves neither a partial wardrobe
        // nor a partial coin deduction in memory on the next automatic save.
        private bool CommitPurchase(IEnumerable<int> ids, int cost, int wear)
        {
            if (cost < 0 || Coins < cost) return false;
            int count = Owned.Count, previous = Equipped;
            Coins -= cost;
            Owned.AddRange(ids);
            Equipped = wear;
            Save();
            if (!SaveFailed) return true;
            Coins += cost;
            Owned.RemoveRange(count, Owned.Count - count);
            Equipped = previous;
            return false;
        }

        // Clipboard input may include control characters. Preserve valid surrogate pairs.
        private static string Clean(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            StringBuilder result = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                if (XmlConvert.IsXmlChar(value[i])) result.Append(value[i]);
                else if (char.IsSurrogatePair(value, i)) result.Append(value[i]).Append(value[++i]);
            }
            return result.ToString().Trim();
        }

        private XElement Snapshot()
        {
            return new XElement("Xiaoqi",
                new XAttribute("version", 1),
                new XElement("timer", new XAttribute("mode", Mode), new XAttribute("phase", Phase),
                    new XAttribute("total", TotalSeconds), new XAttribute("remainingTicks", left),
                    new XAttribute("endUtcTicks", deadline), new XAttribute("reward", LastReward),
                    StandaloneWait && Phase == Phase.Finished ? new XAttribute("waitEndedEarly", WaitEndedEarly) : null,
                    GridPlayed ? new XAttribute("gridPlayed", true) : null, Task),
                HasParent ? new XElement("parent", new XAttribute("mode", parent.Mode),
                    new XAttribute("total", parent.Total), new XAttribute("remainingTicks", parent.Left),
                    parent.GridPlayed ? new XAttribute("gridPlayed", true) : null, parent.Task) : null,
                RoundId.Length == 0 ? null : new XElement("focus", new XAttribute("roundId", RoundId),
                    RefocusPlayed ? new XAttribute("refocusPlayed", true) : null,
                    SuggestedGame.HasValue ? new XAttribute("refocusGame", SuggestedGame.Value) : null,
                    RefocusSwapped ? new XAttribute("refocusSwapped", true) : null,
                    new XAttribute("planId", PlanId), new XAttribute("settled", Settled),
                    new XAttribute("taskDone", TaskDone), new XAttribute("settledSeconds", settledSeconds)),
                UrgePending ? new XElement("urge", new XAttribute("endUtcTicks", urgeDeadline),
                    new XAttribute("autoPaused", AutoPaused)) : null,
                WaitStep.Length == 0 ? null : new XElement("waitStep", WaitStep),
                new XElement("settings", new XAttribute("reminders", Reminders), new XAttribute("sound", Sound),
                    lastOffer.HasValue ? new XAttribute("lastOffer", lastOffer.Value) : null,
                    lastPlayed.HasValue ? new XAttribute("lastPlayed", lastPlayed.Value) : null,
                    new XAttribute("soundStyle", SoundStyle), new XAttribute("soundVolume", SoundVolume),
                    new XAttribute("catVoice", CatVoice),
                    new XAttribute("mini", MiniOnStart), new XAttribute("hotkeys", Hotkeys),
                    new XAttribute("keepMini", KeepMini),
                    MiniLeft.HasValue ? new XAttribute("miniLeft", MiniLeft.Value) : null,
                    MiniBottom.HasValue ? new XAttribute("miniBottom", MiniBottom.Value) : null),
                new XElement("home", new XAttribute("coins", Coins), new XAttribute("equipped", Equipped),
                    HundredDate.HasValue ? new XAttribute("hundredDate",
                        HundredDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) : null,
                    Owned.Select(id => new XElement("item", id))),
                new XElement("notes", Notes.Select(s => new XElement("note", Clean(s)))),
                new XElement("days", history.OrderBy(k => k.Key).Select(k =>
                    new XElement("day", new XAttribute("date", k.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                        k.Value.WarmupPlayed ? new XAttribute("warmupPlayed", true) : null,
                        new XAttribute("minutes", k.Value.Minutes), new XAttribute("seconds", k.Value.Seconds),
                        new XAttribute("sessions", k.Value.Sessions),
                        new XAttribute("waits", k.Value.Waits), new XAttribute("urges", k.Value.Urges),
                        new XAttribute("returns", k.Value.Returns), new XAttribute("urgeReplies", k.Value.UrgeReplies),
                        new XAttribute("breaks", k.Value.Breaks), new XAttribute("breaths", k.Value.Breaths)))));
        }

        // Saving is explicit after direct changes to the settings or Notes list.
        public void Save()
        {
            string temp = file + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using (FileStream stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    Snapshot().Save(stream);
                    stream.Flush(true);
                }
                if (File.Exists(file))
                {
                    string copy = preserveOriginal ? file + ".bad-" + Guid.NewGuid().ToString("N") : null;
                    File.Replace(temp, file, copy);
                }
                else File.Move(temp, file);
                preserveOriginal = SaveFailed = false;
            }
            catch (Exception) { SaveFailed = true; }
        }

        private static int Count(XElement item, string key, bool optional = false)
        {
            if (optional && item.Attribute(key) == null) return 0;
            int n = (int)item.Attribute(key);
            if (n < 0 || n > 1000000000) throw new InvalidDataException();
            return n;
        }

        private static double? Coordinate(XAttribute value)
        {
            double n;
            if (!double.TryParse((string)value, NumberStyles.Float, CultureInfo.InvariantCulture, out n)
                || double.IsInfinity(n) || double.IsNaN(n)) return null;
            return n;
        }

        private static RefocusGame? ReadGame(XAttribute attribute)
        {
            RefocusGame game;
            if (Enum.TryParse((string)attribute, out game) && Enum.IsDefined(typeof(RefocusGame), game)) return game;
            return null;
        }

        private void Load()
        {
            var options = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            XElement root;
            using (XmlReader reader = XmlReader.Create(file, options)) root = XElement.Load(reader);
            if (root.Name != "Xiaoqi" || (int)root.Attribute("version") != 1) throw new InvalidDataException();
            XElement timer = root.Element("timer");
            Mode mode;
            Phase phase;
            if (!Enum.TryParse((string)timer.Attribute("mode"), out mode) || !Enum.IsDefined(typeof(Mode), mode) ||
                !Enum.TryParse((string)timer.Attribute("phase"), out phase) || !Enum.IsDefined(typeof(Phase), phase))
                throw new InvalidDataException();
            Mode = mode;
            Phase = phase;
            TotalSeconds = Count(timer, "total");
            left = (long)timer.Attribute("remainingTicks");
            deadline = (long)timer.Attribute("endUtcTicks");
            LastReward = Count(timer, "reward");
            GridPlayed = Mode == Mode.Wait && ((bool?)timer.Attribute("gridPlayed") ?? false);
            Task = timer.Value;
            bool active = Phase == Phase.Running || Phase == Phase.Paused;
            if (TotalSeconds > 86400 || left < 0 || left > TotalSeconds * TimeSpan.TicksPerSecond ||
                active != (left > 0) || deadline < 0 || deadline > DateTime.MaxValue.Ticks ||
                (Phase == Phase.Running) != (deadline > 0)) throw new InvalidDataException();

            XElement urge = root.Element("urge");
            if (urge != null)
            {
                urgeDeadline = (long)urge.Attribute("endUtcTicks");
                AutoPaused = (bool)urge.Attribute("autoPaused");
                if (urgeDeadline <= 0 || urgeDeadline > DateTime.MaxValue.Ticks ||
                    (AutoPaused && (!IsFocus || Phase != Phase.Paused))) throw new InvalidDataException();
            }

            XElement saved = root.Element("parent");
            if (saved != null)
            {
                Mode original;
                int total = Count(saved, "total");
                long ticks = (long)saved.Attribute("remainingTicks");
                if (!Enum.TryParse((string)saved.Attribute("mode"), out original) || !Enum.IsDefined(typeof(Mode), original) ||
                    total > 86400 || ticks <= 0 || ticks > total * TimeSpan.TicksPerSecond ||
                    Phase == Phase.Idle || !CanInterrupt(Mode)) throw new InvalidDataException();
                parent = new Suspended { Mode = original, Total = total, Left = ticks, Task = saved.Value,
                    GridPlayed = original == Mode.Wait && ((bool?)saved.Attribute("gridPlayed") ?? false) };
            }
            if (StandaloneWait || (HasParent && parent.Mode == Mode.Wait))
                WaitStep = Clean((string)root.Element("waitStep"));
            // Older builds paid exactly one coin at timeout and none on early return.
            // Both paths now pay zero, so preserve the outcome separately.
            if (StandaloneWait && Phase == Phase.Finished)
                WaitEndedEarly = (bool?)timer.Attribute("waitEndedEarly") ?? (LastReward == 0);

            XElement focus = root.Element("focus");
            if (focus != null)
            {
                RoundId = Clean((string)focus.Attribute("roundId"));
                RefocusPlayed = (bool?)focus.Attribute("refocusPlayed") ?? false;
                SuggestedGame = ReadGame(focus.Attribute("refocusGame"));
                RefocusSwapped = (string)focus.Attribute("refocusSwapped") == "true";
                PlanId = Clean((string)focus.Attribute("planId"));
                Settled = (bool)focus.Attribute("settled");
                TaskDone = (bool)focus.Attribute("taskDone");
                settledSeconds = Count(focus, "settledSeconds");
                if (!HasFocusRound || RoundId.Length == 0 ||
                    (Settled && (!IsFocus || Phase != Phase.Finished || settledSeconds > TotalSeconds)) ||
                    (!Settled && (TaskDone || settledSeconds != 0))) throw new InvalidDataException();
            }

            XElement settings = root.Element("settings");
            lastOffer = ReadGame(settings.Attribute("lastOffer"));
            lastPlayed = ReadGame(settings.Attribute("lastPlayed"));
            PrepareRefocus(); // Existing saves may already have an unanswered phone prompt.
            Reminders = (bool?)settings.Attribute("reminders") ?? false;
            Sound = (bool?)settings.Attribute("sound") ?? true;
            int style, volume;
            SoundStyle = Int32.TryParse((string)settings.Attribute("soundStyle"),out style) && style>=0 && style<=2 ? style : 0;
            SoundVolume = Int32.TryParse((string)settings.Attribute("soundVolume"),out volume) && volume>=0 && volume<=100 ? volume : 60;
            CatVoice = (string)settings.Attribute("catVoice") != "false";
            MiniOnStart = (bool?)settings.Attribute("mini") ?? true;
            KeepMini = (bool?)settings.Attribute("keepMini") ?? true;
            MiniLeft = Coordinate(settings.Attribute("miniLeft"));
            MiniBottom = Coordinate(settings.Attribute("miniBottom"));
            Hotkeys = (bool?)settings.Attribute("hotkeys") ?? true;
            XElement home = root.Element("home");
            Coins = Count(home, "coins");
            Equipped = Count(home, "equipped");
            Owned = Owned.Concat(home.Elements("item").Select(x => (int)x)).Where(x => x >= 0).Distinct().ToList();
            Notes = root.Element("notes").Elements("note").Select(x => x.Value).ToList();
            foreach (XElement x in root.Element("days").Elements("day"))
            {
                DateTime date = DateTime.ParseExact((string)x.Attribute("date"), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                int seconds = x.Attribute("seconds") == null ? checked(Count(x, "minutes") * 60) : Count(x, "seconds");
                history.Add(date, new Day { Seconds = seconds, Sessions = Count(x, "sessions"),
                    WarmupPlayed = (bool?)x.Attribute("warmupPlayed") ?? false,
                    Waits = Count(x, "waits"), Urges = Count(x, "urges"),
                    Returns = Count(x, "returns", true), UrgeReplies = Count(x, "urgeReplies", true),
                    Breaks = Count(x, "breaks", true), Breaths = Count(x, "breaths", true) });
            }
            lifetimeSeconds = history.Values.Sum(x => (long)x.Seconds);
            if (!Owned.Contains(Equipped) || !CanWear(Equipped)) Equipped = 0;
            if (lifetimeSeconds >= HundredHours)
            {
                DateTime reached;
                Day earned;
                if (DateTime.TryParseExact((string)home.Attribute("hundredDate"), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out reached) &&
                    history.TryGetValue(reached, out earned) && earned.Seconds > 0)
                    HundredDate = reached;
                else
                {
                    // Reconstruct the date from older saves without issuing any rewards.
                    long cumulative = 0;
                    foreach (var day in history.OrderBy(item => item.Key))
                    {
                        cumulative += day.Value.Seconds;
                        if (cumulative >= HundredHours) { HundredDate = day.Key; break; }
                    }
                }
            }
        }
    }
}
