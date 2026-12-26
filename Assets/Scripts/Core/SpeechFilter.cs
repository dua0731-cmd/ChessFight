using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ChessFight.Network
{
    // R1193: swearing in recognised speech (the bubbles over the pieces). The recogniser writes a swear in many ways
    // ("쉬발", "시 발", "개색기"), and ordinary words hold the same letters ("다시 발로", "불이 꺼져서"), so this looks for
    // patterns with exceptions where the typed chat's list (ChatFilter) looks for words. Its numbers, on Korean lines it had
    // never seen: 110 of 120 swears found (96 with ChatFilter's list), 6 of 150 harmless look-alikes covered (20). English,
    // spoken by made-up voices: 55 of 56, and none of 140.
    public static class SpeechFilter
    {
        // The signs a swear is written with; SpeechBubbles draws each as a small red piece.
        public const string Pieces = "\u265F\u265E\u265C\u265D\u265B\u265A";   // pawn, knight, rook, bishop, queen, king

        sealed class Safe
        {
            public readonly Regex Re;
            public readonly bool Tight;
            public Safe(string re, bool tight = false) { Re = Make(re); Tight = tight; }
        }

        // AnyGap: the match may run over a space freely; else only when it stands spaced out on its own ("시 발").
        // Start, End: it must begin, finish a word. Not: no match when this follows.
        sealed class Bad
        {
            public readonly Regex Re, Not;
            public readonly bool AnyGap, Start, End;
            public Bad(string re, bool anyGap = false, bool start = false, bool end = false, string not = null)
            { Re = Make(re); AnyGap = anyGap; Start = start; End = end; Not = not == null ? null : Make(not); }
        }

        static Regex Make(string re) => new Regex(re, RegexOptions.CultureInvariant);

        // Harmless stretches that hold a listed word, looked for first. Tight: only when written without a space inside.
        static readonly Safe[] Harmless =
        {
            new Safe(@"시발(?:점|역|택시|차|력)"),
            new Safe(@"시바(?:견|이누|신)"),
            new Safe(@"(?:다|역|혹|잠|즉|무|감|표|도|택|접|낚|가|임|몇|두|세|네|한|열|수|동|일|반드|항|적|다섯|여섯|일곱|여덟|아홉)시(?=[발빨바])"),
            new Safe(@"\d시(?=[발빨바])"),
            new Safe(@"새끼(?:손가락|발가락|줄|고양이|강아지|돼지|사자|호랑이|오리|곰|말|새|펭귄|토끼|독수리)"),
            new Safe(@"새끼(?=를?낳)"),
            new Safe(@"새끼워(?:줘|져|주|봐|넣|서)"),
            new Safe(@"저새끼(?:어|여|오)들"),
            new Safe(@"꺼져(?:서|도|요|야|간|갈|지|라도)", tight: true),
            new Safe(@"꺼져(?:있|버려|버렸|버린|가는|갔)"),
            new Safe(@"(?:불|전등|전기|화면|컴퓨터|조명|촛불|모니터|폰|티비|게임)(?:이|가|은|는|도|다|또|안)*꺼져"),
            new Safe(@"닥치는대로|닥쳐(?:올|오는|왔|온)"),
            new Safe(@"씹(?:는|고|어|을|은|으|던|히|지|기|다가|자)"),
            new Safe(@"졸라(?:매|맸|맨|서|댔|대|봐|볼|야)"),
            new Safe(@"(?:십|1)(?:팔|8)(?:번|초|분|층|개|명|점|일|시|살|세|등|판|위|호|대|년|월|만|원|회)"),
            new Safe(@"애비(?:켜|키)"),
            new Safe(@"애미(?:안|끄)"),
            new Safe(@"니미(?:안|는)"),
            new Safe(@"조까지"),
            new Safe(@"개새로|개새것|개새벽"),
            new Safe(@"염병(?:이돌|균)|연병장"),
            new Safe(@"존나(?:단|봐$)"),
            new Safe(@"지랄탄"),
            new Safe(@"감쪽같"),
        };

        static readonly Bad[] Swears =
        {
            new Bad(@"[씨시쒸쉬씌씹쓰십][발빨팔벌펄뻘](?:로마|루마|노마|놈아|놈|년|롬|럼)?"),
            new Bad(@"시발", anyGap: true, start: true, not: @"시발(?:표|사|생|견|전|차|동|판|명)"),
            new Bad(@"[씨시쒸쉬]바(?:알|ㄹ)?", start: true, end: true),
            new Bad(@"[병븅평뼝][신싄심](?:아|새끼|들아|들|같)?", not: @"평신(?:도|하)"),
            new Bad(@"(?:개|걔|계|게|캐|깨)(?:새|세|섀|쌔|색|셋|쉐|섹)(?:끼|기|키|꺄|깨|이야)(?:야|들아|들|랑)?", anyGap: true),
            new Bad(@"(?:호로|호루|후루|포로|호르|후레)(?:새|세|쉐|셋|색|섀)(?:끼|기|키)?", anyGap: true),
            new Bad(@"(?:씹|십|쉽|10|십0)(?:새|세|쌔|색|쉐)(?:끼|기끼|기|키)(?:야|들아|들)?", anyGap: true, not: @"(?:십|10)세기(?:에|의|부|까|말|초|동|이|$)"),
            new Bad(@"새끼(?:야|들아|들)?"),
            new Bad(@"(?:씨발|시발|병신|미친|개)(?:세끼|색끼|색기|새기|세기)(?:야|들아|들)?", anyGap: true),
            new Bad(@"(?:이|저|그)(?:세끼야|색끼야|색기야|새기야|세기야)", anyGap: true, start: true),
            new Bad(@"[존좃졷좇좋쫀졸][나내]", not: @"[좋졸][나내]|존내"),
            new Bad(@"(?:좋나|졸나)(?=[가-힣])", start: true, not: @"좋나(?:봐|요|보|이|그|저|아|싶|하|마)"),
            new Bad(@"졸라"),
            new Bad(@"[좆좃좇족좋졷][같갔갓](?:네|은|애|아|음|게|냐|다|잖)?", anyGap: true, not: @"좋[같갔갓](?:다|아|은|네요|습)"),
            new Bad(@"족간네|조깐네|조까네|좆간네"),
            new Bad(@"[좆좃좇](?:까|됐|댔|됬|되|돼|된|만|도|밥|나)"),
            new Bad(@"[좋족존조](?:밥|빱)(?=이|아|새|들|$)", start: true),
            new Bad(@"[존좋](?:만한)", anyGap: true, start: true),
            new Bad(@"조까(?=$|[^\p{L}]|라|세|고|네)|좋까", start: true),
            new Bad(@"[좆좃좇]"),
            new Bad(@"지[랄럴](?:하|마|떨|이|발|병|맞|염|도|만|을|은)?"),
            new Bad(@"지[라알](?:하|라고|떨|났)|질[랄알](?:하|떨|났|이)?|칠랄하|지란하", start: true),
            new Bad(@"(?:개|계|게)(?:지|질)(?:랄|날|럴)", anyGap: true),
            new Bad(@"(?:개|계)(?:질|지를|지알|질알)(?:하|떨)", anyGap: true, start: true),
            new Bad(@"(?:닥|닭)(?:쳐|처)(?=$|[^\p{L}]|좀|줘|라|봐|죠|져|줌|점|이|요|[가-힣])"),
            new Bad(@"닥치(?:고|라|세|시|자)"),
            new Bad(@"아가리(?:쳐|처|닥|닫)", anyGap: true),
            new Bad(@"꺼져"),
            new Bad(@"(?:미친|밑친|미칀)(?:놈|넘|녀|년|새|노마|농만)(?:아|이|들|끼)?", anyGap: true),
            new Bad(@"미치노마|미친너마"),
            new Bad(@"염병|연병(?!장)"),
            new Bad(@"쪽같은", start: true),
            new Bad(@"엠창|엠챵"),
            new Bad(@"느금(?:마|아)?|느그(?:마|엄마|애미|어미|어매)|너금마|누금마|네금마"),
            new Bad(@"(?:니|너|네)(?:애미|에미|엄마없|애비|에비|어미|엠이|얘미)", anyGap: true),
            new Bad(@"니미|애미|애비"),
            new Bad(@"씹"),
            new Bad(@"썅|[쌍샹](?:놈|년|로마|루마|노마)"),
            new Bad(@"엿(?:이나)?(?:먹|머거|멱|쳐먹|드)", anyGap: true),
            new Bad(@"[뻐뻑버][큐뀨](?=$|[^\p{L}]|나|머|먹|야|다|요)|뻑혀나", not: @"버큐"),
            new Bad(@"버큐나?먹", anyGap: true),
            new Bad(@"ㅅㅂ|ㅆㅂ|ㅆ발|ㅂㅅ|ㅄ|ㅅㄲ|ㅈㄴ|ㅈㄹ"),
        };

        // English and Chinese are looked for in the text as it stands. English: what is a swear inside any word, which is covered
        // whole, then what is one only as a word of its own ("push it", "cocktail" and "saltwater" hold none).
        static readonly Regex English = Make(
            "(?i)[a-z]*(?:f+[^a-z]*u+[^a-z]*c+[^a-z]*k|fck|(?<!mi)shit(?!ak)|bitch|bastard|cunt(?!horpe)|(?<!s)nigg(?:er|a|uh)(?!rd)|fagg?[oi]?t|dickhead|cocksuck|motherf|whore)[a-z]*" +
            "|(?<![a-z])(?:(?:dick|cock|fag|prick|slu+t|twat|retard|chink|kike|spic|gook|niga|rapist|w(?:an)?ker|knt)s?|puss(?:y|ies)|slutty|retarded|rap(?:e|es|ed|ing)|wank(?:ing)?|trann(?:y|ies)|kys|" +
            "(?:ass|arse) ?holes?|kill (?:yo)?urself|(?:jerk|jack)(?:ing)? off|(?:blow|hand) ?jobs?)(?![a-z])");
        // Chinese has no spaces: what a listed word is only a part of stands behind it ("我操作失误", "他妈妈", "快去死角").
        static readonly Regex Chinese = Make(
            "[操草艹肏曹日][你尼泥][妈马玛码吗嘛]的?[逼屄]?|干你[妈娘]|去[你尼]妈(?![妈咪家那])的?|滚[你尼][妈吗]的?|[你他她]妈死|[你他她它][妈娘]的?[逼屄](?![着迫近我你他她人])|[你真太都又就还]他妈(?![妈咪])的?|他妈的|(?<!\\p{L})妈的|" +
            "傻[逼比笔币批屄屌叉吊bB]|煞[笔逼比]|沙[比逼币]|[装骚贱臭烂二苦撕]逼(?![着迫近真])|狗日的?|狗娘养的?|狗?杂种|王八[蛋羔]子?|龟儿子|婊子|贱[人货]|鸡巴|鸡八(?![块只个元十百])|滚蛋|滚犊子|尼玛|" +
            "(?<![出上下进回过])去死(?![\\p{L}-[吧八啊呀啦]])|死全家|全家死|脑残|智障|弱智|[我卧][操艹肏](?![作控场练心纵盘办持劳刀])|我日(?!\\p{L})|[操艹肏](?:蛋|他妈|死你|你(?!的?心))|(?<!\\p{L})操(?!\\p{L})|" +
            "(?<![a-zA-Z])(?:w?cnm|nmsl|tmd|sb)(?![a-zA-Z])");

        // Letters and digits only, lower case, each with where it stands and whether a space came before it.
        sealed class Letters
        {
            public string Text;
            public readonly List<int> At = new List<int>();
            public readonly List<bool> Gap = new List<bool>();

            public Letters(string text, bool digits)
            {
                var b = new StringBuilder(text.Length);
                bool space = false;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (char.IsLetter(c) || IsDigit(c))
                    {
                        // Without its digits a word keeps the space that stood before it, not one inside ("시1발").
                        if (digits || !IsDigit(c)) { b.Append(char.ToLowerInvariant(c)); At.Add(i); Gap.Add(space); }
                        space = false;
                    }
                    else if (char.IsWhiteSpace(c)) space = true;
                }
                Text = b.ToString();
            }

            public bool Split(int s, int e)
            {
                for (int i = s + 1; i < e && i < Gap.Count; i++) if (Gap[i]) return true;
                return false;
            }
            public bool Begins(int s) => s == 0 || Gap[s];
            public bool Ends(int e) => e >= Text.Length || Gap[e];
        }

        static bool IsDigit(char c) => c >= '0' && c <= '9';

        // Which characters of `text` belong to a swear; null when none does.
        public static bool[] Find(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            bool[] hit = null;
            Scan(new Letters(text, true), text, ref hit);
            foreach (char c in text) if (IsDigit(c)) { Scan(new Letters(text, false), text, ref hit); break; }
            foreach (var re in new[] { English, Chinese })
                for (var m = re.Match(text); m.Success; m = m.NextMatch())
                {
                    if (hit == null) hit = new bool[text.Length];
                    for (int i = m.Index; i < m.Index + m.Length; i++) hit[i] = true;
                }
            return hit;
        }

        static void Scan(Letters q, string text, ref bool[] hit)
        {
            string s = q.Text;
            var safe = new bool[s.Length + 1];
            foreach (var a in Harmless)
                for (var m = a.Re.Match(s); m.Success; m = m.NextMatch())
                    if (!(a.Tight && q.Split(m.Index, m.Index + m.Length)))
                        for (int i = m.Index; i < m.Index + m.Length; i++) safe[i] = true;
            foreach (var b in Swears)
                for (int from = 0; from <= s.Length;)
                {
                    var m = b.Re.Match(s, from);
                    if (!m.Success) break;
                    int at = m.Index, end = at + m.Length;
                    bool ok = m.Length > 0 && !safe[at] && (!b.Start || q.Begins(at)) && (!b.End || q.Ends(end));
                    if (ok && b.Not != null)
                    {
                        var x = b.Not.Match(s.Substring(at, Math.Min(s.Length, end + 3) - at));
                        ok = !(x.Success && x.Index == 0);
                    }
                    // Its first two letters make the word; split by a space they count only standing on their own.
                    if (ok && !b.AnyGap && q.Split(at, Math.Min(end, at + 2))) ok = q.Begins(at) && q.Ends(end);
                    if (ok)
                    {
                        if (hit == null) hit = new bool[text.Length];
                        for (int i = q.At[at]; i <= q.At[end - 1]; i++) hit[i] = true;
                    }
                    from = ok ? end : at + 1;
                }
        }

        // `text` with every swear drawn as two to four chess pieces.
        public static string Cover(string text)
        {
            var hit = Find(text);
            if (hit == null) return text ?? "";
            var b = new StringBuilder(text.Length + 8);
            int k = 0;
            for (int i = 0; i < text.Length;)
            {
                if (!hit[i]) { b.Append(text[i++]); continue; }
                int e = i;
                while (e < text.Length && hit[e]) e++;
                if (i > 0 && char.IsLetter(text[i - 1])) b.Append(' ');
                for (int n = Math.Max(2, Math.Min(4, e - i)); n > 0; n--) b.Append(Pieces[(k++ * 5 + 1) % 6]);
                if ((text[e - 1] == '야' || text[e - 1] == '아') && e < text.Length && char.IsLetter(text[e])) b.Append(' ');
                i = e;
            }
            return b.ToString();
        }

        // Spaces the recogniser puts inside a word ("밀 었 네", "맞 고", "나 도"): before what begins no Korean word, before what is
        // no word by itself, and before a last syllable.
        static readonly Regex LooseMiddle = Make("(?<=[가-힣]) (?=[었았였겠]|지[마말않]|[를을는은들고지면도만에의로랑](?: |$))"),
                              LooseEnd = Make("(?<=[가-힣]) (?=[다네요어아야까라자죠](?:$|[.?!~]))");

        // Letters of the languages the recogniser knows: kana, Chinese characters, Hangul.
        const string Kana = "\u3040-\u30FF", Hanzi = "\u3400-\u9FFF\uF900-\uFAFF", Hangul = "\u1100-\u11FF\u3130-\u318F\uAC00-\uD7A3";
        static readonly Regex NotKorean = Make("[" + Kana + Hanzi + "]+"), NotEnglish = Make("[" + Kana + Hanzi + Hangul + "]+"),
                              NotChinese = Make("[" + Kana + Hangul + "]+"), Snigger = Make("[크킄큭ㅋ咳]{3,}"),
                              Gaps = Make(@"(?:<\|.*?\|>|\s)+");   // and the names it has for sounds, "<|Speech|>"
        // What it writes for wind, engines and other noise, when it is all there is ("그" for one noise in nine, and in English
        // "y" or "the" for four in ten). Nobody says one of these alone.
        static readonly Regex Nothing = Make("^(?:그|嗯|我|在|[b-z]|the|theah|yah|yh|oah|okah|re|and)$");
        static readonly Regex Latin = Make("^[A-Za-z]+$");
        // Listening for Korean it writes a short cry now and then as an English word: the cry, and what it was read as.
        static readonly string[] Misheard =
        {
            "야 ya yah", "헐 hor hort hart heart hert hurt horse horll her hall", "와 wa wah", "오 o oh 5", "아 a ah", "하 ha", "흠 hm hmm", "예 yeah", "얍 yep", "가 ka car",
            "봐 pa part", "고 go", "노 no", "굿 good could ku", "슛 shoot hoot should", "나이스 nice", "오케이 ok okay ok케", "오예 5예 5해",
        };

        static string Heard(string text)
        {
            foreach (string row in Misheard)
            {
                string[] words = row.Split(' ');
                if (Array.IndexOf(words, text, 1) > 0) return words[0];
            }
            return text;
        }

        // One syllable, one short word, or none: what a noise may be read as.
        public static bool Scrap(string text) => text.Length < 2 || (text.Length < 5 && Latin.IsMatch(text));

        // Laughter written out, in any of its languages, and a row of open vowels: what a laugh and a scream may be read as.
        static readonly Regex Ha = Make("[하허흐호히헤哈呵嘿嘻はひふへほハヒフヘホ]|h[aeiu]h?(?![aeiu])"),
                              Open = Make("^[아어으악억윽하허흐호히헤啊呃哦嗯欧呜哎呀哇哈呵嘿嘻あいうえおんアイウエオンわワっッーはひふへほハヒフヘホaehou ]+$");

        // How many syllables of laughter it is; 0 when there is anything else in it.
        public static int Laughs(string text)
        {
            int n = 0;
            return Ha.Replace(text, m => { n++; return ""; }).Trim() == "" ? n : 0;
        }

        // Too little to go by, so that TalkCry looks closer at the sound.
        public static bool Stray(string text) => Scrap(text) || Open.IsMatch(text);

        // Shouts that are drawn out, as they are written then.
        static readonly string[] Called =
        {
            "야 야아아아!", "와 와아아아!", "오 오오오오!", "예 예에에에!", "노 노오오오!", "왜 왜애애애!",
            "no nooooo!", "go gooooo!", "yeah yeaaah!", "yay yaaaay!", "yes yeeees!", "hey heeeey!", "wow woooow!", "bye byeeee!", "by byeeee!",
            "不 不!!!", "快 快!!!", "跑 跑!!!", "走 走!!!", "滚 滚!!!",
        };
        // Scraps it writes for a scream in English that are words too.
        static readonly Regex Screamed = Make("^(?:..?|yah|wah|hah|noh|nah|oah|the|okay|w[aeo]h|h[aeu]l)$");

        // A single word over a long loud tone: drawn out, or as it is ("help!"). "" where it is no more than a scream.
        public static string Drawn(string text)
        {
            foreach (string row in Called)
                if (row.StartsWith(text + " ", StringComparison.OrdinalIgnoreCase)) return row.Substring(text.Length + 1);
            return Latin.IsMatch(text) && !Screamed.IsMatch(text) ? text + "!" : "";
        }

        // What the recogniser wrote, as it is shown. For a sound that is no word it may write a letter of another language
        // ("う" for a gasp, "크咳咳" for a snigger). `language`: the one it was told to listen for (SpeechReader.Open); "none":
        // one it does not know, whose words would all be wrong.
        public static string Tidy(string text, string language = "auto")
        {
            if (string.IsNullOrEmpty(text) || language == "none") return "";
            if (language == "ko") text = NotKorean.Replace(Snigger.Replace(text, m => new string('ㅋ', m.Length)), " ");
            else if (language == "en") text = NotEnglish.Replace(text, " ");
            else if (language == "zh") text = NotChinese.Replace(text, " ");
            text = LooseEnd.Replace(LooseMiddle.Replace(Gaps.Replace(text, " ").Trim(), ""), "");
            if (language == "ko" && text.Length < 7) text = Heard(text);
            if (language == "ko" && Open.IsMatch(text)) text = text.Replace(" ", "");   // "어 어 어 어"
            return Nothing.IsMatch(text) ? "" : text;
        }
    }
}
