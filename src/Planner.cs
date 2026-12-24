using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Xiaoqi
{
    public sealed class PlanItem
    {
        public string Id { get; private set; }
        public string Text { get; internal set; }
        public bool Done { get; internal set; }
        public int Minutes { get; internal set; }
        public long SpentSeconds { get; internal set; }
        internal string LastRound { get; set; }
        internal bool CompletionApplied { get; set; }

        internal PlanItem(string id, string text, bool done, int minutes)
        {
            Id = id;
            Text = text;
            Done = done;
            Minutes = minutes;
        }
    }

    // A date exists only once an invitation was shown, skipped, or answered.
    // Keep its empty list after deleting the last item to avoid asking again.
    public sealed class Planner
    {
        public const int DefaultMinutes = 10;
        public const int MinMinutes = 1;
        public const int MaxMinutes = 1440;

        private readonly Dictionary<DateTime, List<PlanItem>> days =
            new Dictionary<DateTime, List<PlanItem>>();
        // An invitation with no saved review has a null value. An empty string
        // means the user finished the review without adding a note.
        private readonly Dictionary<DateTime, string> reviews = new Dictionary<DateTime, string>();
        private readonly string file;
        private bool preserveOriginal;

        private sealed class Schedule
        {
            internal bool Configured, Enabled = true, AllWeek;
            internal int PlanMinute = 9 * 60 + 30, ReviewMinute = 21 * 60;
            internal int ReviewMode; // 0 follows the plan switch, 1 always on, 2 off
            internal bool ReviewEnabled { get { return ReviewMode == 0 ? Enabled : ReviewMode == 1; } }
            internal bool Valid
            {
                get
                {
                    return PlanMinute >= 0 && PlanMinute < 1440 && ReviewMinute >= 0 && ReviewMinute < 1440 &&
                        ReviewMode >= 0 && ReviewMode <= 2 && (!Enabled || !ReviewEnabled || ReviewMinute > PlanMinute);
                }
            }
        }

        private Schedule schedule = new Schedule();
        public bool Configured { get { return schedule.Configured; } }
        public bool Enabled { get { return schedule.Enabled; } set { schedule.Enabled = value; } }
        public bool AllWeek { get { return schedule.AllWeek; } }
        public int PlanMinute { get { return schedule.PlanMinute; } }
        public int ReviewMinute { get { return schedule.ReviewMinute; } }
        public int ReviewMode { get { return schedule.ReviewMode; } }
        public bool ReviewEnabled { get { return schedule.ReviewEnabled; } }
        public bool SaveFailed { get; private set; }

        public Planner(string directory)
        {
            file = Path.Combine(Path.GetFullPath(directory), "planner.xml");
            try
            {
                if (File.Exists(file)) Load();
                else schedule.Configured = File.Exists(Path.Combine(directory, "state.xml"));
            }
            catch (Exception)
            {
                days.Clear();
                reviews.Clear();
                preserveOriginal = SaveFailed = true;
            }
        }

        public bool Configure(bool enabled, bool allWeek, int planMinute, int reviewMode, int reviewMinute)
        {
            var next = new Schedule { Configured = true, Enabled = enabled, AllWeek = allWeek,
                PlanMinute = planMinute, ReviewMode = reviewMode, ReviewMinute = reviewMinute };
            if (!next.Valid) return false;
            var previous = schedule;
            schedule = next;
            Save();
            if (!SaveFailed) return true;
            schedule = previous;
            return false;
        }

        private bool ScheduledDay(DateTime local)
        {
            return AllWeek || (local.DayOfWeek != DayOfWeek.Saturday && local.DayOfWeek != DayOfWeek.Sunday);
        }

        // The caller supplies local wall time, including on launch and wake-up.
        public bool InPlanWindow(DateTime local)
        {
            int minute = local.Hour * 60 + local.Minute;
            int end = PlanMinute < 720 ? 720 : PlanMinute + 150;
            if (ReviewEnabled) end = Math.Min(end, ReviewMinute);
            return Enabled && ScheduledDay(local) && minute >= PlanMinute && minute < end;
        }

        public bool InReviewWindow(DateTime local)
        {
            return ReviewEnabled && ScheduledDay(local) && local.Hour * 60 + local.Minute >= ReviewMinute;
        }

        public bool ShouldAsk(DateTime local)
        {
            return InPlanWindow(local) && !days.ContainsKey(local.Date);
        }

        public bool ShouldReview(DateTime local)
        {
            return InReviewWindow(local) && !reviews.ContainsKey(local.Date);
        }

        public void MarkAsked(DateTime day)
        {
            if (days.ContainsKey(day.Date)) return;
            days.Add(day.Date, new List<PlanItem>());
            Save();
        }

        public void MarkReviewAsked(DateTime day)
        {
            if (reviews.ContainsKey(day.Date)) return;
            reviews.Add(day.Date, null);
            Save();
        }

        public bool Reviewed(DateTime day)
        {
            string note;
            return reviews.TryGetValue(day.Date, out note) && note != null;
        }

        public string ReviewNote(DateTime day)
        {
            string note;
            return reviews.TryGetValue(day.Date, out note) ? note ?? "" : "";
        }

        public bool SaveReview(DateTime day, string note)
        {
            string previous;
            bool existed = reviews.TryGetValue(day.Date, out previous);
            reviews[day.Date] = Clean(note);
            Save();
            if (!SaveFailed) return true;
            if (existed) reviews[day.Date] = previous;
            else reviews.Remove(day.Date);
            return false;
        }

        public List<PlanItem> Items(DateTime day)
        {
            List<PlanItem> items;
            return days.TryGetValue(day.Date, out items) ? new List<PlanItem>(items) : new List<PlanItem>();
        }

        private static string Clean(string s)
        {
            if (String.IsNullOrWhiteSpace(s)) return "";
            var result = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (XmlConvert.IsXmlChar(s[i])) result.Append(s[i]);
                else if (Char.IsSurrogatePair(s, i)) result.Append(s[i]).Append(s[++i]);
            }
            return result.ToString().Trim();
        }

        private const string Number = @"[\d一二三四五六七八九十]{1,3}";
        private const string Marker = @"(?:[（(]" + Number + @"[）)]|" + Number +
            @"(?:[）)]|[、.．](?!\d))|[①-⑳])";
        private static readonly Regex Bullet = new Regex(@"^(?:(?:[•●▪◦□☐✓✔]|[-*+](?!\d)|\[[ xX]?\])\s*)+");
        private static readonly Regex Numbered = new Regex(@"^" + Marker);
        private static readonly Regex NextNumber = new Regex(@"(?:^|[，,。]\s*|\s+)(?=" + Marker + ")");
        private static readonly Regex NumericPair = new Regex(@"(?<=\d)\s*、\s*(?=\d)");
        private static readonly Regex Intro = new Regex(@"^(?:(?:今天我|我今天|今天)(?:打算|想要|想|需要|要|计划|准备)|今日计划[：:])\s*[：:]?\s*");

        private static IEnumerable<string> Parse(string input)
        {
            string textInput=Clean(input);
            // A list in a conversational answer can also use Chinese commas.
            // Plain descriptions keep their punctuation.
            if(Intro.IsMatch(textInput))
            {
                string reply=Intro.Replace(textInput,"",1).TrimEnd('。');
                if(reply.Length>0)textInput=reply.Replace('，','；');
            }
            foreach (string raw in textInput.Split('\r', '\n', ';', '；'))
            {
                string line = Bullet.Replace(raw.Trim(), "");
                if (Numbered.IsMatch(line))
                    line = NextNumber.Replace(line, "\n");
                // Split everyday lists, but leave e.g. "核对图 2、3 的单位" intact.
                foreach (string piece in line.Split('\n'))
                {
                    string value = Numbered.Replace(piece.Trim(), "").Trim();
                    string protectedText = NumericPair.Replace(value, "\u0001");
                    foreach (string part in protectedText.Split('、'))
                    {
                        string text = Bullet.Replace(part.Trim(), "").Replace('\u0001', '、').Trim();
                        if (text.Length > 0) yield return text;
                    }
                }
            }
        }

        public int Add(DateTime day, string input)
        {
            return Insert(day,Parse(input),DefaultMinutes);
        }

        public bool CopyTo(DateTime from, string id, DateTime to)
        {
            var item=Find(from,id);
            return item!=null && Insert(to,new[]{item.Text},item.Minutes)==1;
        }

        private int Insert(DateTime day, IEnumerable<string> tasks, int minutes)
        {
            List<PlanItem> items;
            if (!days.TryGetValue(day.Date, out items)) items = new List<PlanItem>();
            var seen = new HashSet<string>(items.Select(t => t.Text), StringComparer.Ordinal);
            int added = 0;
            foreach (string text in tasks)
            {
                if (!seen.Add(text)) continue;
                items.Add(new PlanItem(Guid.NewGuid().ToString("N"), text, false, minutes));
                added++;
            }
            if (added > 0)
            {
                days[day.Date] = items;
                Save();
            }
            return added;
        }

        private PlanItem Find(DateTime day, string id)
        {
            List<PlanItem> items;
            return days.TryGetValue(day.Date, out items) ? items.Find(t => t.Id == id) : null;
        }

        // A session may finish after midnight or after the item was renamed.
        public PlanItem ById(string id)
        {
            if (String.IsNullOrWhiteSpace(id)) return null;
            return days.Values.SelectMany(items => items).FirstOrDefault(item => item.Id == id);
        }

        // The timer can replay its latest result at startup. An expiry credits time
        // immediately, while the user can confirm completion later or undo the check.
        public bool Record(string id, string roundId, int seconds, bool complete)
        {
            if (seconds < 0 || String.IsNullOrWhiteSpace(roundId) || Clean(roundId) != roundId) return false;
            var item = ById(id);
            if (item == null) return false;
            if (item.LastRound != roundId)
            {
                if (item.SpentSeconds > Int64.MaxValue - seconds) return false;
                item.SpentSeconds += seconds;
                item.LastRound = roundId;
                item.CompletionApplied = false;
            }
            else if ((!complete || item.CompletionApplied) && !SaveFailed) return true;
            if (complete && !item.CompletionApplied)
            {
                item.Done = true;
                item.CompletionApplied = true;
            }
            Save();
            return true;
        }

        public bool SetMinutes(DateTime day, string id, int minutes)
        {
            if (minutes < MinMinutes || minutes > MaxMinutes) return false;
            var item = Find(day, id);
            if (item == null) return false;
            if (item.Minutes == minutes && !SaveFailed) return true;
            item.Minutes = minutes;
            Save();
            return true;
        }

        public bool Toggle(DateTime day, string id)
        {
            var item = Find(day, id);
            if (item == null) return false;
            item.Done = !item.Done;
            Save();
            return true;
        }

        public bool Edit(DateTime day, string id, string text)
        {
            var item = Find(day, id);
            text = Clean(text);
            if (item == null || text.Length == 0) return false;
            if (text == item.Text) return true;
            if (days[day.Date].Exists(t => t.Text == text)) return false;
            item.Text = text;
            Save();
            return true;
        }

        public bool Remove(DateTime day, string id)
        {
            var item = Find(day, id);
            if (item == null) return false;
            days[day.Date].Remove(item);
            Save();
            return true;
        }

        public void Save()
        {
            string temp = file + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var root = new XElement("Planner", new XAttribute("version", 1), new XAttribute("enabled", Enabled),
                    new XAttribute("configured", Configured), new XAttribute("allWeek", AllWeek),
                    new XAttribute("planMinute", PlanMinute), new XAttribute("reviewMode", ReviewMode),
                    new XAttribute("reviewMinute", ReviewMinute),
                    reviews.OrderBy(pair => pair.Key).Select(pair => new XElement("review",
                        new XAttribute("date", pair.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                        pair.Value == null ? null : new XElement("note", pair.Value))),
                    days.OrderBy(pair => pair.Key).Select(pair => new XElement("day",
                        new XAttribute("date", pair.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                        pair.Value.Select(item => new XElement("item", new XAttribute("id", item.Id),
                            new XAttribute("done", item.Done), new XAttribute("minutes", item.Minutes),
                            item.SpentSeconds > 0 ? new XAttribute("spentSeconds", item.SpentSeconds) : null,
                            item.LastRound != null ? new XAttribute("lastRound", item.LastRound) : null,
                            item.CompletionApplied ? new XAttribute("completionApplied", true) : null, item.Text)))));
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    root.Save(stream);
                    stream.Flush(true);
                }
                if (File.Exists(file))
                    File.Replace(temp, file, preserveOriginal ? file + ".bad-" + Guid.NewGuid().ToString("N") : null);
                else File.Move(temp, file);
                preserveOriginal = SaveFailed = false;
            }
            catch (Exception)
            {
                SaveFailed = true;
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static int ReadInteger(XElement root, string key, int fallback)
        {
            int number;
            return Int32.TryParse((string)root.Attribute(key), NumberStyles.None,
                CultureInfo.InvariantCulture, out number) ? number : fallback;
        }

        private void Load()
        {
            var options = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            XElement root;
            using (var reader = XmlReader.Create(file, options)) root = XElement.Load(reader);
            if (root.Name != "Planner" || (int)root.Attribute("version") != 1) throw new InvalidDataException();
            var settings = new Schedule { Enabled = (bool)root.Attribute("enabled"),
                Configured = (string)root.Attribute("configured") != "false",
                AllWeek = (string)root.Attribute("allWeek") == "true" };
            settings.PlanMinute = ReadInteger(root, "planMinute", settings.PlanMinute);
            settings.ReviewMinute = ReadInteger(root, "reviewMinute", settings.ReviewMinute);
            settings.ReviewMode = ReadInteger(root, "reviewMode", settings.ReviewMode);
            // A malformed optional reminder must not make old tasks unreadable.
            schedule = settings.Valid ? settings : new Schedule { Enabled = settings.Enabled,
                Configured = settings.Configured, AllWeek = settings.AllWeek };
            foreach (XElement review in root.Elements("review"))
            {
                DateTime date;
                if (!DateTime.TryParseExact((string)review.Attribute("date"), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) continue;
                var note = review.Element("note");
                reviews[date] = note == null ? null : Clean(note.Value);
            }
            foreach (XElement day in root.Elements("day"))
            {
                DateTime date = DateTime.ParseExact((string)day.Attribute("date"), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var items = new List<PlanItem>();
                var ids = new HashSet<string>();
                foreach (XElement entry in day.Elements("item"))
                {
                    string id = (string)entry.Attribute("id");
                    string text = Clean(entry.Value);
                    if (String.IsNullOrWhiteSpace(id) || !ids.Add(id) || text.Length == 0)
                        throw new InvalidDataException();
                    // Legacy plans have no duration. Treat invalid values as a per-item fallback.
                    int minutes;
                    if (!Int32.TryParse((string)entry.Attribute("minutes"), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out minutes) || minutes < MinMinutes || minutes > MaxMinutes)
                        minutes = DefaultMinutes;
                    long spent;
                    bool applied;
                    var item = new PlanItem(id, text, (bool)entry.Attribute("done"), minutes);
                    if (Int64.TryParse((string)entry.Attribute("spentSeconds"), NumberStyles.None,
                        CultureInfo.InvariantCulture, out spent)) item.SpentSeconds = spent;
                    item.LastRound = (string)entry.Attribute("lastRound");
                    item.CompletionApplied = Boolean.TryParse((string)entry.Attribute("completionApplied"), out applied) && applied;
                    items.Add(item);
                }
                days.Add(date, items);
            }
        }
    }
}
