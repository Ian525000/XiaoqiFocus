using System;
using System.Collections.Generic;

namespace Xiaoqi
{
    // Draw once when a wait or phone prompt starts. History lives only on the UI thread.
    internal static class CatLines
    {
        private static readonly Random Dice = new Random();
        private static readonly Queue<string> RecentWait = new Queue<string>();
        private static readonly Queue<string> RecentPhone = new Queue<string>();

        private static readonly string[] Waiting = {
            // 小满在桌角
            "我把爪子收好了，陪你等。",
            "借你一截尾巴，当书签。",
            "你看远处，我看你。",
            "这块桌角，刚好够我打个盹。",
            "猫的耐心，一半用来等罐头。",
            "要是有阳光，分我一小块。",
            "小满值班，今天负责陪等。",
            "猫生大事，挑个地方晒太阳。",
            "陪你等的工钱，一条小鱼干。",
            "我先眯一只眼，另一只陪你。",
            "你靠椅背，我靠尾巴。",
            "我的胡须说，今天适合慢一点。",
            "键盘归你，旁边那片暖和的归我。",
            "你伸个懒腰，我检查动作。",
            "你松手吧，鼠标我来盯。",
            "我在练习安静，呼噜声不算。",
            "桌上缺个纸箱，我先想象一个。",
            "等一等，刚好够我洗把脸。",
            "耳朵借你，听听窗外。",
            "说好一起发呆，谁也别抢跑。",

            // 留一点空白
            "这几分钟，你不用交作业。",
            "空着的时间，也归你。",
            "有些空白，留着就很好。",
            "现在没事做，也挺好。",
            "这一小会儿，可以没有计划。",
            "事情有先后，人也有快慢。",
            "一首歌里，停顿也算一拍。",
            "今天的事，咱们一件一件来。",
            "等一个答案的工夫，云能走多远？",
            "慢一点，刚好看见路过的光。",
            "一页纸好读，也靠四周的留白。",
            "水烧开前，可以先挑个杯子。",
            "句号后面，不急着写下一句。",
            "这一小段路，咱们慢慢走。",
            "把这一分钟留给自己吧。",
            "不用把每次等候都变成任务。",
            "有些好主意，喜欢趁安静来。",
            "发一小会儿呆，天还在转。",
            "眼下这件事，值得慢慢想。",
            "歇一会儿，也不用挑个好理由。",

            // 把目光从屏幕挪开
            "看看周围，哪样东西离你最远？",
            "窗外最亮的地方在哪儿？",
            "听听看，最远的声音是什么？",
            "找找桌上最圆的东西。",
            "今天的天，是什么颜色？",
            "看看手边，有没有一抹绿色？",
            "闭一会儿眼，听听房间里的声音。",
            "挑个远处的角落，看看有什么。",
            "找找看，光是从哪边来的？",
            "桌上的影子，像不像一只猫？",
            "这会儿能听见几种声音？",
            "看一眼窗外，风有没有来？",
            "从我的个头看，椅子就是座山。",
            "瞧瞧你平时很少看的那面墙。",
            "找个方形的东西，屏幕可不算。",
            "你身边最柔软的东西是什么？",
            "不看键盘，还记得空格键有多长吗？",
            "抬头看看，今天的光偏暖还是偏冷？",
            "最喜欢手边哪样小东西？",
            "要是我能跳到桌上，坐哪儿好？",

            // 伸个懒腰
            "肩膀可以下班一小会儿。",
            "把手从鼠标上挪开，松一松。",
            "靠好椅背，慢慢呼一口气。",
            "喝口水吧，我用小碟子。",
            "把脚放稳，感受一下地面。",
            "手指张开，再轻轻握一下。",
            "伸个懒腰，像刚睡醒的猫。",
            "松松眉头，我也松松胡须。",
            "坐累了，就站起来等一会儿。",
            "去接杯水？我在这儿等你。",
            "给眼睛放个小假，看远一点。",
            "试试把手心朝上，歇一会儿。",
            "慢慢眨眨眼，算跟我打招呼。",
            "下巴松一点，牙齿也歇会儿。",
            "找个舒服的坐姿，咱们慢慢等。",
            "双手搓一搓，暖和了再放下。",
            "手腕歇会儿，鼠标跑不了。",
            "想打个哈欠？我陪你。",
            "换个姿势，说不定更舒服。",
            "小满提议，起来走两步。",

            // 等 AI 时留住思路
            "答案来了，你最想先看哪一点？",
            "想想看，怎样的结果算满意？",
            "等会儿，先核对最要紧的那句。",
            "这次的结果，你最期待哪一部分？",
            "有没有一句话，想留给回来的自己？",
            "现在这件事，最难的是哪一步？",
            "想好下一步，就可以安心歇了。",
            "有个小疑问？先在纸上记个词。",
            "你会怎么回答刚才的问题？",
            "先想一个例子，待会儿拿来试试。",
            "把最想确认的事，缩成一句话。",
            "答案可以等，你的判断也很重要。",
            "回来时，从最熟悉的地方接上。",
            "这件事做好了，谁会最开心？",
            "留个关键词，回来一眼就认得。",
            "等会儿看看，哪里和你想得不同。",
            "你想让这份结果帮你省下哪一步？",
            "等答案的空档，给自己留个问号。",
            "等会儿，先看看有没有答到点上。",
            "现在只记住下一步就够了。",

            // 轻轻挡一下下意识的切换
            "不急着换窗口，先换口气。",
            "手痒的话，先借我挠挠下巴。",
            "这次等候，试试让手机也打个盹。",
            "把手机放远点，水杯挪近点。",
            "想看点什么？窗外是实时更新的。",
            "小满这儿没有下一条，只有一只猫。",
            "空出来的手，可以捧着杯子。",
            "脑袋想开新标签？先留个书签。",
            "一时想起的事，写两个字就行。",
            "拇指也有休假权，小满批准了。",
            "手机先躺着，我也想躺着。",
            "先别往下滑，这里已经到底啦。",
            "想找点事做？借你数数我的胡须。",
            "这条寄语读完，就可以抬头啦。",
            "要是想刷一刷，我的毛正好缺把梳子。",
            "双手合十，给自己击个掌。",
            "慢慢呼一口气，再决定做什么。",
            "不用一直盯着屏幕陪我。",
            "想歇一会儿，双手也可以空着。",
            "一只猫陪你等，够不够热闹？"
        };

        private static readonly string[] WaitAfter25 = {
            "今天已专注满 25 分钟，歇口气吧。",
            "攒够 25 分钟啦，击个爪！",
            "今天专注了好一阵，换个姿势吧。",
            "刚好有空，犒劳一下忙碌的眼睛。"
        };

        private static readonly string[] WaitAfter60 = {
            "今天攒够一小时专注啦，伸个懒腰？",
            "一小时的专注，值得我多呼噜两声。",
            "今天已专注满一小时，喝口水吧。",
            "今天专注了挺久，起来走走也好。"
        };

        private static readonly string[] WaitAfterTask = {
            "今天清单上有勾啦，给你盖个爪印。",
            "清单上的勾，是你今天走过的路。",
            "有件事已经收尾啦，慢慢来。",
            "今天的勾，我看着就开心。",
            "想想今天做完的事，哪一步最难？",
            "清单上那一勾，值得停下来高兴一下。"
        };

        private static readonly string[] WaitAfterUrges = {
            "要是又想摸手机，先陪我坐坐？",
            "手闲下来了？把水杯捧一会儿吧。",
            "想刷的时候，先问问自己想看什么。",
            "这次等候，试试把手机翻个面。",
            "要是惦记消息，先想想在等谁。",
            "有点坐不住的话，站起来等也行。"
        };

        private static readonly string[] PhonePrompts = {
            "想回一条消息，还是想歇一会儿？",
            "这次拿起手机，你想做哪一件事？",
            "有谁的消息需要现在回吗？",
            "想打开微信，是在等谁的回复吗？",
            "如果没有新消息，你打算做什么？",
            "有事要查，还是手指想散个步？",
            "想看手机，还是想暂时离开屏幕？",
            "现在更想聊两句，还是安静一会儿？",
            "如果只打开一个对话框，会是谁的？",
            "想点开微信之前，先想好在哪儿停。",
            "如果要回消息，回完就收工，好吗？",
            "有件事得马上办，还是等会儿也行？",
            "想找点新鲜事？先听听周围有什么声音。",
            "先松开手，看看这股念头会不会变。",
            "把手机扣一会儿，想想刚才要做什么。",
            "如果是累了，可以直接歇一会儿。",
            "这会儿你更需要一条消息，还是一口水？",
            "手指先停一停，你想从手机里找到什么？",
            "想回消息的话，先想好发给谁、说什么。",
            "要不要先把手放在膝盖上，等一小会儿？",
            "要是没有非看不可的事，陪我眨眨眼？",
            "打算看一眼就放下？先定好这一眼看什么。",
            "这次是想联系谁，还是顺手想点开看看？",
            "要是只是想换换心情，去窗边站站呢？"
        };

        private static readonly string[] PhoneAfterFocus = {
            "今天专注了一阵子，想休息一下吗？",
            "要给眼睛放个假吗？可以离开屏幕一会儿。",
            "已经忙了一阵，现在想回消息还是休息？",
            "忙了一阵，想不想站起来伸个懒腰？"
        };

        private static readonly string[] PhoneAfterTask = {
            "今天做完了事，想给自己放个小假吗？",
            "清单上有勾啦。接下来想回消息还是放松？",
            "今天已经有了进展，想给自己留点空吗？"
        };

        private static readonly string[] PhoneAgain = {
            "又想看看也没关系，这次有什么具体想看的吗？",
            "念头可以来好几回。咱们这回怎么选？",
            "这回是惦记消息，还是有点累了？",
            "想看手机时能停一下，这就挺好。",
            "小满还在。要不要给自己几分钟休息？",
            "总惦记着手机？试试放到伸手够不到的地方。",
            "这回想打开哪个聊天框？没想好就先等等。",
            "每次都能重新选。这次想做什么？"
        };

        internal static string Wait(int todayMinutes, int todayDone, int todayUrges)
        {
            return Pick(RecentWait, Waiting,
                todayMinutes >= 60 ? WaitAfter60 : todayMinutes >= 25 ? WaitAfter25 : null,
                todayDone > 0 ? WaitAfterTask : null,
                todayUrges >= 2 ? WaitAfterUrges : null);
        }

        internal static string Phone(int todayUrges, int todayMinutes, int todayDone)
        {
            return Pick(RecentPhone, PhonePrompts,
                todayMinutes >= 25 ? PhoneAfterFocus : null,
                todayDone > 0 ? PhoneAfterTask : null,
                todayUrges >= 2 ? PhoneAgain : null);
        }

        private static string Pick(Queue<string> recent, string[] general, params string[][] contexts)
        {
            // Give relevant lines a chance without turning every greeting into a progress report.
            var options = new List<string>();
            if (Dice.Next(3) == 0)
            {
                foreach (var context in contexts)
                    if (context != null) options.AddRange(context);
                options.RemoveAll(recent.Contains);
            }
            if (options.Count == 0)
            {
                options.AddRange(general);
                options.RemoveAll(recent.Contains);
            }
            string line = options[Dice.Next(options.Count)];
            recent.Enqueue(line);
            if (recent.Count > 8) recent.Dequeue();
            return line;
        }

        internal static string Summary(int urges, int returns, int replies, int breaks)
        {
            // Stable on redraw. These are choices made here, not evidence of phone activity.
            if (returns > 0 && replies > 0 && breaks > 0)
                return "返回、回消息、休息，今天三种都选过。节奏由你定。";
            if (returns > 0 && replies > 0)
                return "有时选返回，有时选限时回复。下次也可以先想好回给谁。";
            if (returns > 0 && breaks > 0)
                return "今天选过返回，也选过休息。歇一会儿也是个好选择。";
            if (replies > 0 && breaks > 0)
                return "回消息和休息，今天都选过。休息时也可以看看远处。";
            if (returns > 1)
                return "今天你不止一次选了返回。来，和小满击个爪！";
            if (returns > 0)
                return "今天你选过返回。给自己留个记号，下次更容易接上。";
            if (replies > 0)
                return "你选过限时回复。下次打开微信前，也先想好回给谁。";
            if (breaks > 0)
                return "你给自己选了休息。下次累了，也可以直接歇一会儿。";
            return urges > 0 ? "你留意到了想看手机的那一刻，这就挺好。"
                             : "想看手机时，先问问自己想看什么。";
        }
    }
}
