using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // One course's prepared ways (R1152, dy 12-23: people's own runs through each course instead of a way worked out while the
    // match runs): short pieces of how people went, 20 looks a second - where the hips were, what they stood on, what they
    // pressed - from a place one can stop at to the next one. Tools/BotRoutes/build_routes.py makes them; there is no person,
    // match or time in them. Resources/BotRoutes/<course>.bytes, or -botRoutes <folder> (a run with other ones).
    public sealed class RouteBook
    {
        public const float Step = .05f;
        public const float ClimbRate = .85f, FullBreath = 8f;   // m/s up a wall; s of climbing or sprinting that a full breath is
        public enum On : byte { Ground, Mover, Air, Dive, Up, Climb, Loose }
        public const byte Sprint = 1, Grab = 2, Jump = 4, Dive = 8, Use = 16, Thrown = 32, Hold = 64;

        public struct Row
        {
            public Vector3 P;          // the hips in the course's frame, metres
            public Vector3 L;          // on a moving part: in the part's frame
            public float Clear;        // s nothing came over the spot in the record (-1: not known)
            public float Mx, Mz, Aim;  // the keys' direction (world), the camera's (degrees)
            public On Kind;
            public byte Keys;
            public short Part, Hit;    // what it stood on; what touched it and did nothing (-1: none)
            public bool Stands => Kind == On.Ground || Kind == On.Mover;
        }

        // From the last look on one support (A) to the first on the next (B).
        public struct Hop
        {
            public int A, B;
            public bool Jumps, Moving;  // (Moving: a moving part at one end)
            public int Slide;           // the look from which it slid along on the moving part it came down on (0: it did not)
        }

        // What the body does at a look: leaves the ground (by a jump, off an edge, thrown, up a wall it stands at), throws
        // itself down.
        public enum Do : byte { Jump, Off, Thrown, Dive, AirDive, Climb }
        public struct Act
        {
            public Do What;
            public int Row;             // the last look before it (an air dive: the look it is at)
            public int Land;            // the first look on its feet again (past the end: none)
            public int Down;            // a dive: its last look flat out
            public int Wall, Top;       // up a wall by the hands on the way: its first and last look on it (0: none)
            public int Held;            // the moving part that wall is, +1 (0: the course's own)
            public bool Hung;           // the person hung on there for the most part, keys let go: to be carried along
            public float Breath;        // the breath it takes, a part of a full one (hanging on still takes none)
            public float Haste;         // the breath there has to be at the wall to be up it as fast as the person was
            public bool Climbs => Wall > 0;
        }

        public sealed class Clip
        {
            public Act[] Acts;
            public int Index;
            public Row[] R;
            public float ToGo, Behind;  // s from its end to the course's end by the best chain; s slower than the best from its place
            public bool Goal;
            public float More;          // s it cost the bots over that when they tried it (Tools/BotRoutes/score_routes.py; 0: not tried)
            public int[] Next;           // the pieces that go on from its end, the best first
            public float[] Link;        // s between its end and the next one's start
            public Hop[] Hops;
            public int[] HopAt;         // the hop a look is in the middle of (-1: none)
            public short[] HeldBy;      // the moving part whose wall the hands go up at a look, +1 (0: none; null: none in all of it)
            public int FirstLeave;      // the first look off its feet
            public float Speed0;        // m/s at its start
            public float RunUp;         // m on its feet before the first look off them
            public float Effort;        // the breath all of it takes
            public float Need;          // and what there has to be at its start for the first wall it goes up (0: it goes up none)
            public float Fast;          // the same to be up that wall in the person's time (what comes along there does not wait)
            public float Seconds => (R.Length - 1) * Step;
            // s from its end to another one's start (one that does not go on from it: a step's time)
            public float LinkTo(Clip c)
            {
                for (int i = 0; i < Next.Length; i++) if (Next[i] == c.Index) return Link[i];
                return .3f;
            }
        }

        public string Key = "";
        public float Stand, ExitZ;
        public string[] Parts, Types;
        public Clip[] Clips;
        public bool Cogged;             // the pieces over turning gears are joined tooth to tooth (RouteCourse.Cogs.cs)

        // 'Early_1-1_RoyalWaterGarden' -> 'early_1-1'.
        public static string KeyOf(string id)
        {
            var c = (id ?? "").ToLowerInvariant().Split('_');
            return c.Length < 2 ? "" : c[0] + "_" + c[1];
        }

        // The prepared ways steer (-botNoRoutes: off, the way planner everywhere).
        public static readonly bool Steer = Array.IndexOf(BotPlayConfig.Args, "-botNoRoutes") < 0;
        // Marks are being made of recorded ways (RouteAnnotator), nobody plays.
        public static readonly bool Annotates = Array.IndexOf(BotPlayConfig.Args, "-botRouteAnnotate") >= 0;
        // The eyes know the war room's carriage: there are prepared ways over it, or its marks are being made.
        public static bool Rides => Annotates || Steer && For("Final_WarRoom") != null;

        // The courses whose prepared ways steer in the game: where they did better on the bench than the planner's live ways
        // (Docs/Network/BOTS.md). On any other the planner goes on as before, whether there is a file or not; -botAllRoutes takes
        // every file there is, -botRoutes <folder> the ones of that folder.
        static readonly HashSet<string> InUse = new HashSet<string>
        {
            "early_1-1", "early_1-2", "early_1-3", "early_1-4", "early_1-5", "early_1-6", "early_1-7", "mid_2-1", "mid_2-2",
            "mid_2-4", "mid_2-5", "mid_2-6", "mid_2-7", "mid_2-8", "late_3-1", "late_3-2", "late_3-3", "late_3-4", "late_3-5",
            "late_3-6", "final_audiencehall", "final_warroom"
        };
        static readonly bool All = Array.IndexOf(BotPlayConfig.Args, "-botAllRoutes") >= 0;

        static readonly Dictionary<string, RouteBook> books = new Dictionary<string, RouteBook>();

        // A course's ways, read once a run (null: none made yet).
        public static RouteBook For(string id)
        {
            if (!Steer) return null;
            string key = KeyOf(id);
            if (books.TryGetValue(key, out var b)) return b;
            try { b = Load(id); }
            catch (Exception e) { b = null; Debug.LogError("[BotPlay] prepared ways of " + id + ": " + e.Message); }
            books[key] = b;
            return b;
        }

        static string Folder
        {
            get
            {
                var a = BotPlayConfig.Args;
                int i = Array.IndexOf(a, "-botRoutes");
                return i >= 0 && i + 1 < a.Length ? a[i + 1] : "";
            }
        }

        public static RouteBook Load(string id)
        {
            string key = KeyOf(id);
            if (key.Length == 0) return null;
            byte[] data = null;
            if (Folder.Length > 0)
            {
                var file = Path.Combine(Folder, key + ".bytes");
                if (File.Exists(file)) data = File.ReadAllBytes(file);
            }
            else if (All || InUse.Contains(key))
            {
                var asset = Resources.Load<TextAsset>("BotRoutes/" + key);
                if (asset != null) data = asset.bytes;
            }
            if (data == null) return null;
            var book = Read(data);
            if (book != null) book.Key = key;
            return book;
        }

        public static RouteBook Read(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                var mark = Encoding.ASCII.GetString(r.ReadBytes(4));
                if (mark != "CFR1" && mark != "CFR2") return null;
                var b = new RouteBook { Stand = r.ReadSingle(), ExitZ = r.ReadSingle() };
                int parts = r.ReadUInt16();
                b.Parts = new string[parts];
                b.Types = new string[parts];
                for (int i = 0; i < parts; i++) { b.Parts[i] = Text(r); b.Types[i] = Text(r); }
                b.Clips = new Clip[r.ReadUInt32()];
                for (int i = 0; i < b.Clips.Length; i++)
                {
                    var c = new Clip { Index = i, R = new Row[r.ReadUInt16()], ToGo = r.ReadSingle(), Behind = r.ReadSingle(), Goal = r.ReadByte() != 0 };
                    int n = r.ReadByte();
                    c.Next = new int[n];
                    c.Link = new float[n];
                    for (int j = 0; j < n; j++) { c.Next[j] = r.ReadUInt16(); c.Link[j] = r.ReadByte() * .01f; }
                    if (mark == "CFR2") c.More = r.ReadSingle();
                    for (int j = 0; j < c.R.Length; j++)
                    {
                        Row x = default;
                        x.P = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * .01f;
                        x.Kind = (On)r.ReadByte();
                        x.Keys = r.ReadByte();
                        x.Mx = r.ReadSByte() * .01f;
                        x.Mz = r.ReadSByte() * .01f;
                        x.Aim = r.ReadByte() * 2f;
                        int clear = r.ReadInt16();
                        x.Clear = clear < 0 ? -1f : clear * .1f;
                        x.Part = (short)(r.ReadByte() - 1);
                        x.Hit = (short)(r.ReadByte() - 1);
                        if (x.Kind == On.Mover) x.L = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * .01f;
                        c.R[j] = x;
                    }
                    Work(c);
                    b.Clips[i] = c;
                }
                return b;
            }
        }

        static string Text(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));

        static void Work(Clip c)
        {
            var hops = new List<Hop>();
            c.HopAt = new int[c.R.Length];
            for (int i = 0; i < c.HopAt.Length; i++) c.HopAt[i] = -1;
            c.FirstLeave = c.R.Length;
            int last = -1;
            for (int i = 0; i < c.R.Length; i++)
            {
                if (!c.R[i].Stands) { if (c.FirstLeave == c.R.Length) c.FirstLeave = i; continue; }
                if (last >= 0 && (i > last + 1 || c.R[i].Kind != c.R[last].Kind || c.R[i].Part != c.R[last].Part))
                {
                    bool moving = c.R[i].Kind == On.Mover || c.R[last].Kind == On.Mover;
                    for (int j = last + 1; j < i; j++) c.HopAt[j] = hops.Count;
                    int slide = 0;
                    if (c.R[i].Kind == On.Mover)
                        for (int j = last + 1; j < i - 1 && slide == 0; j++)
                            if ((c.R[j].Kind == On.Dive || c.R[j].Kind == On.Up) && c.R[j].P.y < c.R[i].P.y + .1f && Mathf.Abs(c.R[j + 1].P.y - c.R[j].P.y) < .04f) slide = j;
                    hops.Add(new Hop { A = last, B = i, Jumps = i - last > 3, Moving = moving, Slide = slide });
                }
                last = i;
            }
            c.Hops = hops.ToArray();
            var acts = new List<Act>();
            for (int i = 1; i < c.R.Length; i++)
            {
                On was = c.R[i - 1].Kind, now = c.R[i].Kind;
                if (was == now) continue;
                // (over the edge a moment before the press: it left from the last look it stood at, not from the empty ones after
                // it - 44 such pieces had no leap at all, and the bot stopped at the edge or walked off it: lost 108 times of 113)
                int off = i - 1;
                if (now != On.Loose) while (off > 0 && i - off < 6 && c.R[off].Kind == On.Loose) off--;
                was = c.R[off].Kind;
                bool stood = c.R[off].Stands;
                var a = new Act { Row = off, Land = c.R.Length, Down = i };
                for (int j = i; j < c.R.Length; j++) if (c.R[j].Stands) { a.Land = j; break; }
                for (int j = i; j < a.Land && j < c.R.Length; j++) if (c.R[j].Kind == On.Climb) { if (a.Wall == 0) a.Wall = j; a.Top = j; }
                if (a.Climbs)
                {
                    a.Held = Touched(c, a.Wall - 2, a.Top + 1) + 1;
                    int on = 0, still = 0;
                    for (int j = a.Wall; j <= a.Top; j++) if (c.R[j].Kind == On.Climb) { on++; if (Mathf.Abs(c.R[j].Mx) + Mathf.Abs(c.R[j].Mz) < .2f) still++; }
                    a.Hung = a.Held > 0 && on >= 12 && still * 2 >= on;
                    float rise = Mathf.Max(0f, c.R[Mathf.Min(a.Land, c.R.Length - 1)].P.y - c.R[a.Wall].P.y);
                    a.Breath = a.Hung ? (on - still) * Step / FullBreath + .1f : Mathf.Min(.95f, rise / ClimbRate / FullBreath + .08f);
                    a.Haste = a.Hung ? a.Breath : Mathf.Max(a.Breath, Hurry(rise, (a.Top - a.Wall) * Step));
                }
                if ((now == On.Air || now == On.Climb) && (stood || was == On.Dive || was == On.Up))
                {
                    bool jump = false, thrown = false;
                    for (int j = Mathf.Max(0, i - 5); j <= i; j++) jump |= (c.R[j].Keys & Jump) != 0;
                    for (int j = i; j < Mathf.Min(c.R.Length, i + 5); j++) thrown |= (c.R[j].Keys & Thrown) != 0;
                    if (!stood) continue;       // (slid off an edge: the dive goes on)
                    a.What = thrown ? Do.Thrown : jump ? Do.Jump : now == On.Climb ? Do.Climb : Do.Off;
                    // (a stair, a kerb: walked over)
                    if (a.What == Do.Off && a.Land < c.R.Length && a.Land - a.Row <= 5 && Mathf.Abs(c.R[a.Land].P.y - c.R[a.Row].P.y) < .45f) continue;
                }
                else if (now == On.Dive && stood && a.Climbs) a.What = Do.Jump;    // (thrown at a wall: a limp body takes no hold, a jump does)
                else if (now == On.Dive && (stood || was == On.Air))
                {
                    a.What = stood ? Do.Dive : Do.AirDive;
                    if (!stood) a.Row = i;
                    for (int j = i; j < a.Land; j++) if (c.R[j].Kind == On.Dive) a.Down = j;
                }
                else continue;
                acts.Add(a);
            }
            c.Acts = acts.ToArray();
            foreach (var a in c.Acts)
            {
                if (!a.Climbs || a.Held <= 0) continue;
                if (c.HeldBy == null) c.HeldBy = new short[c.R.Length];
                for (int j = a.Row + 1; j <= a.Land && j < c.R.Length; j++) c.HeldBy[j] = (short)a.Held;
            }
            for (int i = 1; i < c.FirstLeave; i++) c.RunUp += Flat(c.R[i].P - c.R[i - 1].P).magnitude;
            int wall = -1;
            for (int i = 0; i < c.Acts.Length && wall < 0; i++) if (c.Acts[i].Climbs) wall = i;
            for (int i = 0; i < c.R.Length; i++)
            {
                if (wall >= 0 && i == c.Acts[wall].Wall)
                {
                    c.Need = Mathf.Min(.95f, c.Effort + c.Acts[wall].Breath);
                    c.Fast = Mathf.Min(.95f, c.Effort + c.Acts[wall].Haste);
                }
                if (c.R[i].Stands && (c.R[i].Keys & Sprint) != 0) c.Effort += Step / FullBreath;
            }
            foreach (var a in c.Acts) if (a.Climbs) c.Effort += a.Breath;
            int k = Mathf.Min(2, c.R.Length - 1);
            c.Speed0 = k > 0 ? Flat(c.R[k].P - c.R[0].P).magnitude / (k * Step) : 0f;
        }

        // The breath for a climb of so many metres in that time: the person jumped up the wall as often as that takes (1 m in 0.3 s
        // for 1.2 s of breath, one every 0.85 s here), and at each jump there has to be enough for it and for the rest of the way.
        // (Out of breath on the rampart's banner bots crept up it and the next gust had them, three times in a row, 12-24.)
        const float ClimbPace = 1.2f, JumpGain = .64f, JumpTakes = 1.2f, JumpEvery = .85f;

        static float Hurry(float rise, float secs)
        {
            int jumps = Mathf.Clamp(Mathf.RoundToInt((rise - ClimbPace * secs) / JumpGain), 0, 4);
            float most = 0f;
            for (int k = 0; k < jumps; k++)
                most = Mathf.Max(most, (rise - k * (1f + (JumpEvery - .3f) * ClimbPace)) / ClimbPace + JumpTakes + k * (JumpTakes + JumpEvery));
            return Mathf.Min(.95f, most / FullBreath + .03f);
        }

        // The part that touched the person most from one look to another (-1: none did).
        static int Touched(Clip c, int from, int to)
        {
            int best = -1, most = 0;
            for (int i = Mathf.Max(0, from); i <= to && i < c.R.Length; i++)
            {
                if (c.R[i].Hit < 0 || c.R[i].Hit == best) continue;
                int n = 0;
                for (int j = i; j <= to && j < c.R.Length; j++) if (c.R[j].Hit == c.R[i].Hit) n++;
                if (n > most) { most = n; best = c.R[i].Hit; }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
