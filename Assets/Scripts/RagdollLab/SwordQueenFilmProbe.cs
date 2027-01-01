using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ChessFight.Network;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229): films the reworked queen's 암전 (E) and 왕관 검진 (F) in the skill test scene (SwordQueenFilmCheck
    /// plays it alone, in batch mode on the test copy: Tools/Run-SwordQueenFilm.ps1; -Part Dark or Crown for one of the two).
    /// 암전, in the middle of the board since the user's word of the same day, three times over: as its player sees
    /// it, as the piece caught in it sees it (the test scene's own rival view: the match camera behind that piece with the
    /// black screen over it), and from outside; 왕관 검진 as its player sees it, from outside, and one sword's strike frame by
    /// frame. Sheets in time order, four across: Logs/SwordQueenFilm/*.png; the caught piece's screen is also kept large at
    /// a few moments (rival_*.png), and so are a few of the crown's (crown_*.png).
    /// It also measures: that it can be used far from every edge; that whoever is in it cannot walk, run or jump out of it, nor
    /// off the board, nor start a skill, and is free once a blow has sent it out; that her sword is drawn on the black screen
    /// where it really is as she swings; how each of its ends comes (E again, its time, her being struck);
    /// that while the dark is on nothing of the world is left in the caught piece's picture and nobody else
    /// is darkened, that the player's own screen goes dark for an enemy queen and comes back, that the black goes when she is
    /// struck out of it; that the swords go a quarter round, that the one nearest an enemy coming on strikes it and shoves it
    /// back on its feet, one sword a strike, that the lanes hit who stands in them and not who stands between; broken (NaN)
    /// pixels. Not a play test, not online; the HUD is not drawn in batch mode.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed class SwordQueenFilmProbe : MonoBehaviour
    {
        public const string Folder = "Logs/SwordQueenFilm";
        public static bool Done { get; private set; }
        public static int Failures { get; private set; }

        /// <summary>암전: the frames' times (s after the dark begins; she is there at 0.5, swings at <see cref="SwingAt"/>, ends it with E at <see cref="EndAt"/>).</summary>
        static readonly float[] DarkWhen =
        {
            .06f, .14f, .27f, .42f, .475f, .52f, .6f, .75f,
            .86f, .97f, 1.02f, 1.05f, 1.08f, 1.1f, 1.13f, 1.2f,
            1.75f, 1.95f, 1.98f, 2.02f, 2.05f, 2.08f, 2.13f, 2.2f,
            2.5f, 2.64f, 2.68f, 2.74f, 2.8f, 2.95f, 3.2f, 3.5f,
        };
        static readonly int[] DarkLarge = { 2, 4, 7, 9, 10, 11, 12, 13, 19, 20, 21, 27 };
        static readonly float[] SwingAt = { .9f, 1.9f };
        const float EndAt = 2.6f;
        /// <summary>왕관 검진: the frames' times (s after F; the star at 2.5, they fly at 2.9).</summary>
        static readonly float[] CrownWhen =
        {
            .06f, .12f, .18f, .26f, .4f, .7f, .95f, 1.05f, 1.2f, 1.5f,
            1.8f, 2.1f, 2.45f, 2.62f, 2.75f, 2.88f, 2.95f, 3f, 3.08f, 3.25f,
            3.45f, 3.7f, 4.3f, 5f,
        };
        static readonly int[] CrownLarge = { 4, 7, 15, 17, 21 };
        /// <summary>One strike: frames after it.</summary>
        static readonly int[] StrikeWhen = { 0, 1, 2, 3, 4, 5, 6, 7, 9, 11, 14, 18 };
        const int TileW = 640, TileH = 360, Across = 4, HighW = 1280, HighH = 720;
        const float Frame = 1f / 60f;
        /// <summary>Where the enemy who will be in a lane stands (degrees to her right of where she faces: behind her).</summary>
        const float LaneAt = 180f;

        readonly StringBuilder report = new StringBuilder();
        readonly List<SfFxEvent> moments = new List<SfFxEvent>();
        SwordFightSkillBed bed;
        SwordFightPawn me;
        Camera shooter;
        Texture2D sheet, high, wide;
        string folder, part;
        Vector3 lookAt;

        static SwordFightThirdParams T => SwordFightSkills.Third;

        void Start()
        {
            Done = false;
            Failures = 0;
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Folder));
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.GetFiles(folder, "*.png")) File.Delete(old);
            SwordFightSkills.Fx += moments.Add;
            Time.captureDeltaTime = Frame;
            running.Push(Run());
        }

        void OnDestroy()
        {
            SwordFightSkills.Fx -= moments.Add;
            if (SwordFightSkillFx.ViewOverride == shooter) SwordFightSkillFx.ViewOverride = null;
            Time.captureDeltaTime = 0f;
            foreach (var t in new[] { sheet, high, wide }) if (t != null) Destroy(t);
        }

        readonly Stack<IEnumerator> running = new Stack<IEnumerator>();

        /// <summary>The film goes on at the very end of the frame, after the effects have placed what this frame's moments
        /// started, as the game's own picture is taken (a coroutine would film before them).</summary>
        void LateUpdate()
        {
            while (running.Count > 0)
            {
                var now = running.Peek();
                if (!now.MoveNext()) { running.Pop(); continue; }
                if (now.Current is IEnumerator inner) { running.Push(inner); continue; }
                return;
            }
        }

        IEnumerator Run()
        {
            Line("# R1229 queen film: 암전, 왕관 검진 (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")");
            float until = Time.realtimeSinceStartup + 40f;
            while ((bed = FindFirstObjectByType<SwordFightSkillBed>()) == null || bed.Local == null || bed.Local.Skills == null || bed.Game.CameraRig == null)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the skill test scene never started"); yield break; }
                yield return null;
            }
            yield return Frames(60);
            me = bed.Local;
            bed.SetPieceNow(me, PieceKind.Queen);
            if (!me.Skills.QueenNew) { Fail("the scene does not play the reworked version"); yield break; }
            MakeShooter();
            high = new Texture2D(HighW, HighH, TextureFormat.RGBA32, false);
            wide = new Texture2D(TileW, TileH, TextureFormat.RGBAHalf, false, true);
            bed.RivalView.PixelsHigh = HighH;
            Line($"암전: {T.darkWarn:0.00} s, {T.darkZone:0.0} m wide, the cut {T.darkRadius:0.0} m. 왕관 검진: {T.crownHold:0.0} s, {T.crownTurn:0} degrees round, near {T.crownNear:0.0} m, the lanes {T.crownReach:0.0} m by {2f * T.crownHalf:0.0} m.");

            part = "";
            var said = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < said.Length; i++) if (said[i] == "-queenPart") part = said[i + 1];
            if (part == "Board")
            {
                // The crown alone, on the match's own board (SwordQueenFilmCheck opens that scene).
                foreach (string view in new[] { "player", "side", "strike" }) { yield return FilmCrown(view); if (Done) yield break; }
                Finish();
                yield break;
            }
            if (part == "Where") { yield return FilmWhere(); Finish(); yield break; }
            if (part != "Crown")
            {
                foreach (string view in new[] { "player", "rival", "side" }) { yield return FilmDark(view); if (Done) yield break; }
                yield return FilmWhere();
                if (Done) yield break;
                yield return ShutIn();
                if (Done) yield break;
                yield return SentOut();
                yield return EndsWithE();
                yield return StruckOutOfIt();
                yield return OwnScreen();
                if (Done) yield break;
                yield return FoesDark();
                if (Done) yield break;
            }
            if (part == "Dark") { yield return Prewarm(); Finish(); yield break; }
            foreach (string view in new[] { "player", "side", "strike" }) { yield return FilmCrown(view); if (Done) yield break; }
            yield return CrownStruckDown();
            yield return Prewarm();
            Finish();
        }

        // ---------------------------------------------------------------- 암전

        /// <summary>The middle of the board: she to the west, whom she takes <paramref name="at"/>, facing her; another enemy
        /// within the dark, one outside it, her ally within it.</summary>
        List<SwordFightPawn> StageDark(Vector3 at, bool crowd = true)
        {
            bed.SetPieceNow(me, PieceKind.Queen);
            var foes = bed.Ensure(1, 3);
            for (int i = 0; i < 3; i++) bed.SetPieceNow(foes[i], i == 0 ? PieceKind.Knight : PieceKind.Rook);
            foreach (var f in foes) { f.Scripted = true; f.SetInput(default); }
            SwordFightSkillBed.Place(me, new Vector3(-3.4f, 0f, 0f), Vector3.right);
            SwordFightSkillBed.Place(foes[0], at, Vector3.left);
            SwordFightSkillBed.Place(foes[1], crowd ? at + new Vector3(-.4f, 0f, -3f) : new Vector3(-5.9f, 0f, -5.9f), Vector3.forward);
            SwordFightSkillBed.Place(foes[2], new Vector3(-5.9f, 0f, 4.4f), Vector3.right);
            int n = 0;
            foreach (var a in bed.Dummies(0)) SwordFightSkillBed.Place(a, n++ == 0 && crowd ? at + new Vector3(1.4f, 0f, 2.8f) : new Vector3(-4.4f, 0f, 5.9f), Vector3.back);
            return foes;
        }

        void Free(List<SwordFightPawn> foes)
        {
            foreach (var f in foes) if (f != null) { f.SetInput(default); f.Scripted = false; }
        }

        /// <summary>A left click of hers (the frame's own input is read after it), at a piece.</summary>
        void Swing(RagdollPawn at) => me.SetInput(new PawnInput { shove = true, ability2 = me.ClassicControls, aim = To(me.Pawn, at) });

        static Vector3 To(RagdollPawn from, RagdollPawn at)
        {
            Vector3 d = at.Hips.position - from.Hips.position;
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : from.Facing;
        }

        static float OffEdge(RagdollPawn p) => SwordFightEdgeFloor.Current != null && SwordFightEdgeFloor.Current.Nearest(p.Hips.position, out var e) ? e.distance : -1f;

        /// <summary>E, and the dark closing. False (and said) if it did not start.</summary>
        IEnumerator Cast(string what)
        {
            yield return Frames(75);
            if (!me.Skills.EdgeCondition) { Fail($"{what}: E cannot be used here ({me.Skills.EdgeWhy})"); yield break; }
            moments.Clear();
            me.Skills.PressEdge();
            for (int i = 0; i < 20 && me.Skills.EdgeStage != SfEdge.Windup; i++) yield return null;
            if (me.Skills.EdgeStage != SfEdge.Windup) Fail($"{what}: it did not start");
        }

        IEnumerator FilmDark(string view)
        {
            NewSheet(DarkWhen.Length);
            bed.RivalView.Choose(view == "rival" ? SwordRivalView.Size.Small : SwordRivalView.Size.Off);
            SwordFightSkillFx.ViewOverride = view == "side" ? shooter : null;
            var foes = StageDark(new Vector3(.9f, 0f, .3f));
            yield return Cast("암전 " + view);
            if (Done) yield break;
            var target = me.Skills.EdgeTarget;
            Check(target == foes[0].Pawn && OffEdge(target) > 3f, $"암전 {view}: used on {(target != null ? target.DisplayName : "no one")}, {OffEdge(target):0.0} m from the nearest edge");
            float t = me.Skills.EdgeTime;
            int next = 0, broken = 0, dark = 0, leak = 0, wrongly = 0, swung = 0, idle = 0, right = 0, looked = 0, swings = 0;
            float litMost = 0f;
            bool ended = false;
            while (next < DarkWhen.Length)
            {
                if (view == "side") Outside();
                if (me.Skills.DarkUp)
                {
                    // Only whoever is caught: not her, not her side, not an enemy outside the dark. (Its edge apart.)
                    foreach (var f in bed.Game.Fighters.Values)
                    {
                        if (f == null || !f.Alive) continue;
                        Vector3 off = f.Pawn.Hips.position - me.Skills.EdgeAt;
                        off.y = 0f;
                        if (Mathf.Abs(off.magnitude - T.darkZone) < .45f || f.Protection > 0f) continue;
                        bool should = f.Pawn.Team != me.Pawn.Team && off.magnitude <= T.darkZone;
                        if ((SwordDarkView.Catching(f.Pawn) != null) != should) wrongly++;
                        if (t > .1f && f.Skills.Caged != should) wrongly++;
                    }
                }
                // It backs off from her once she is there; she swings where she stands, goes after it, swings again, and ends it.
                foes[0].SetInput(new PawnInput { move = t > .5f && t < .95f ? -To(foes[0].Pawn, me.Pawn) : Vector3.zero, aim = To(foes[0].Pawn, me.Pawn) });
                if (swings < SwingAt.Length && t >= SwingAt[swings]) { Swing(target); swings++; }
                else if (t > 1.25f && t < 1.9f && (target.Hips.position - me.Pawn.Hips.position).magnitude > 1.3f)
                    me.SetInput(new PawnInput { move = To(me.Pawn, target), aim = To(me.Pawn, target), ability2 = me.ClassicControls });
                if (!ended && t >= EndAt) { me.Skills.PressEdge(); ended = true; }
                if (t >= DarkWhen[next] - .001f)
                {
                    if (view == "rival")
                    {
                        var rival = bed.RivalView;
                        if (rival.Rival == null || rival.Seen == null || rival.Eye == null) { Fail("상대 화면: it shows no one"); yield break; }
                        if (next == 0 && rival.Rival.Pawn != target) Fail($"상대 화면: it is {rival.Rival.Pawn.DisplayName}'s, not {(target != null ? target.DisplayName : "no one")}'s", false);
                        rival.Eye.Render();
                        Take(rival.Seen, high);
                        var world = high.GetPixels32();
                        if (rival.Over != null && rival.View.On)
                        {
                            Take(rival.Over, high);
                            var over = high.GetPixels32();
                            int seen = 0, bright = 0;
                            for (int i = 0; i < over.Length; i++)
                            {
                                var o = over[i];
                                if (o.a < 255) seen++;
                                if (o.r > 24 || o.g > 24 || o.b > 24) bright++;
                                int a = o.a, b = 255 - a;
                                world[i] = new Color32((byte)((o.r * a + world[i].r * b) / 255), (byte)((o.g * a + world[i].g * b) / 255), (byte)((o.b * a + world[i].b * b) / 255), 255);
                            }
                            if (rival.View.Closed)
                            {
                                dark++;
                                if (seen > 0) leak++;
                                float lit = bright / (float)over.Length;
                                litMost = Mathf.Max(litMost, lit);
                                string sword = "";
                                if (rival.View.Swung)
                                {
                                    swung++;
                                    // Is the blade in the black where her blade is? Three places along it, as the black is looked into.
                                    int hits = 0, places = 0;
                                    for (int k = 1; k <= 3; k++)
                                    {
                                        Vector2 at = rival.View.Shown(Vector3.Lerp(me.BladeRoot, me.DrawnTip, k * .25f), HighW / (float)HighH);
                                        if (at.x < .02f || at.x > .98f || at.y < .02f || at.y > .98f) continue;
                                        places++;
                                        if (Brightest(over, Mathf.RoundToInt(at.x * HighW), Mathf.RoundToInt(at.y * HighH), 26) > 150) hits++;
                                    }
                                    if (places > 0) { looked++; if (hits == places) right++; }
                                    sword = $", her sword drawn ({hits} of {places} places along it lit)";
                                }
                                else if (t < SwingAt[0]) idle++;
                                else sword = ", no sword";
                                Line($"  {t:0.000} s: {seen} pixels let the world through, {lit * 100f:0.0} % of the picture lit{sword}");
                            }
                        }
                        high.SetPixels32(world);
                        high.Apply(false);
                        if (Array.IndexOf(DarkLarge, next) >= 0) Keep($"rival_{Mathf.RoundToInt(DarkWhen[next] * 1000f):0000}ms");
                    }
                    else
                    {
                        if (view == "player") Player();
                        broken += Broken();
                        Shoot();
                        if (view == "player" && (next == 7 || next == 11) || view == "side" && (next == 2 || next == 7 || next == 12)) Keep($"dark_{view}_{Mathf.RoundToInt(DarkWhen[next] * 1000f):0000}ms");
                    }
                    Tile(next++);
                }
                yield return null;
                t += Time.deltaTime;
            }
            Free(foes);
            SaveSheet("dark_" + view);
            Line($"암전 {view}: {next} frames, her last cut hit {moments.FindAll(m => m.kind == SfFxKind.QueenDarkHit).Count}");
            Check(moments.Exists(m => m.kind == SfFxKind.QueenDarkCut) && !me.Skills.DarkUp, $"암전 {view}: E again cut it open");
            Check(wrongly == 0, $"암전 {view}: only whoever is in it is shut in and darkened ({wrongly} wrong)");
            if (view == "rival")
            {
                Check(dark >= 12 && leak == 0, $"상대 화면: {dark} frames of the dark, {leak} of them let any of the world through");
                Check(litMost > .004f && litMost < .75f, $"상대 화면: the eyes are there (at most {litMost * 100f:0.0} % of the picture)");
                int before = Array.FindAll(DarkWhen, w => w < SwingAt[0]).Length - 1;   // (the first is not all black yet)
                Check(swung >= 6 && idle >= before, $"상대 화면: her sword is seen as she swings ({swung} frames) and not before she does ({idle} of {before} frames without it)");
                Check(looked >= 4 && right >= looked - 1, $"상대 화면: it is where her sword is ({right} of {looked} frames)");
                Check(!bed.RivalView.View.On, "상대 화면: the world is back at the end");
            }
            else Check(broken == 0, $"암전 {view}: {broken} broken (NaN) pixels");
            SwordFightSkillFx.ViewOverride = null;
            yield return Frames(200);   // whoever was thrown is back on its feet
        }

        /// <summary>Where does the caught piece see the blow come from? She swings at it from eight sides; on its screen
        /// the sword and what it leaves must lie that way from the middle, where the piece itself is: before it up, behind it down.
        /// All the light of each swing, less what the eyes alone gave just before; the sheet has four frames of each, a row a side.</summary>
        IEnumerator FilmWhere()
        {
            NewSheet(32);
            int[] kept = { 2, 6, 10, 15 };
            bed.RivalView.Choose(SwordRivalView.Size.Small);
            int read = 0;
            float worst = 0f, least = 99f;
            for (int i = 0; i < 8; i++)
            {
                // Another way round each time: it looks so that she, who comes at it from the west, is at 45 degrees more of its right.
                StageDark(new Vector3(.9f, 0f, .3f), false);
                Vector3 on = Quaternion.AngleAxis(-45f * i, Vector3.up) * new Vector3(-4.3f, 0f, -.3f).normalized;
                var it = bed.Dummies(1)[0];
                SwordFightSkillBed.Place(it, new Vector3(.9f, 0f, .3f), on);
                it.SetInput(new PawnInput { aim = on });
                yield return Cast($"어디서 {i * 45}");
                if (Done) yield break;
                for (int k = 0; k < 90 && !(me.Skills.DarkOn && me.Skills.EdgeTime > .4f); k++) { me.SetInput(new PawnInput { aim = To(me.Pawn, it.Pawn), ability2 = me.ClassicControls }); yield return null; }
                var rival = bed.RivalView;
                if (rival.Eye == null || rival.Over == null || rival.Rival != it) { Fail($"어디서 {i * 45}: the dark does not stand", false); yield return Frames(200); continue; }
                Vector3 looks = rival.Eye.transform.forward, way = To(it.Pawn, me.Pawn);
                looks.y = 0f;
                float truly = Vector3.SignedAngle(looks, way, Vector3.up), apart = (it.Pawn.Hips.position - me.Pawn.Hips.position).magnitude;
                Take(rival.Over, high);
                var still = high.GetPixels32();
                Color32[] best = null;
                Vector2 light = default;
                float most = 0f, all = 0f;
                int seenFor = 0;
                Swing(it.Pawn);
                for (int k = 0; k < 34; k++)
                {
                    yield return null;
                    if (rival.Over == null || !rival.View.Swung) continue;
                    Take(rival.Over, high);
                    var now = high.GetPixels32();
                    float sum = 0f, x = 0f, y = 0f;
                    for (int p = 0; p < now.Length; p += 3)
                    {
                        int more = now[p].g - still[p].g;   // (its gold and white: the eyes are red)
                        if (more < 30) continue;
                        sum += more;
                        x += more * (p % HighW);
                        y += more * (p / HighW);
                    }
                    int slot = Array.IndexOf(kept, seenFor++);
                    for (int p = 0; p < now.Length; p++) now[p].a = 255;
                    if (slot >= 0) { high.SetPixels32(now); high.Apply(false); Tile(i * 4 + slot); }
                    all += sum;
                    light += new Vector2(x, y);
                    if (sum <= most) continue;
                    most = sum;
                    best = now;
                }
                if (best == null) { Fail($"어디서 {i * 45}: no swing of hers was seen", false); continue; }
                light = (light / all - new Vector2(HighW, HighH) * .5f) / (HighH * .5f);
                high.SetPixels32(best);
                high.Apply(false);
                Keep($"where_{i * 45:000}");
                float seen = Mathf.Atan2(light.x, light.y) * Mathf.Rad2Deg, off = Mathf.Abs(Mathf.DeltaAngle(seen, truly));
                read++;
                worst = Mathf.Max(worst, off);
                least = Mathf.Min(least, light.magnitude);
                Line($"  she is {apart:0.0} m off at {Mathf.Repeat(truly, 360f):0} degrees from where it looks: the light of her sword is at {Mathf.Repeat(seen, 360f):0} degrees, {light.magnitude * 50f:0} % of the picture's height from its middle ({off:0} off)");
                yield return Frames(20);
                me.Skills.PressEdge();
                yield return Frames(200);
            }
            SaveSheet("dark_where");
            Check(read == 8 && worst < 35f && least > .16f, $"어디서: from eight sides the sword is seen where she strikes from (at worst {worst:0} degrees off, never nearer the middle than {least * 50f:0} % of the height)");
            foreach (var f in bed.Game.Fighters.Values) if (f != null && f != me) { f.SetInput(default); f.Scripted = false; }
        }

        /// <summary>The brightest of the pixels round one.</summary>
        static int Brightest(Color32[] p, int cx, int cy, int r)
        {
            int best = 0;
            for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(HighH - 1, cy + r); y++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(HighW - 1, cx + r); x++)
                {
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r) continue;
                    var c = p[y * HighW + x];
                    best = Mathf.Max(best, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
                }
            return best;
        }

        /// <summary>She stands still; it runs and jumps at the wall all the while, and tries its skills: once in the middle of
        /// the board, once where the dark reaches over the board's edge. Its time runs out with nobody near her.</summary>
        IEnumerator ShutIn()
        {
            bed.RivalView.Choose(SwordRivalView.Size.Off);
            for (int run = 0; run < 2; run++)
            {
                string what = run == 0 ? "가둠, 판 가운데" : "가둠, 판 끝";
                var foes = StageDark(run == 0 ? new Vector3(.9f, 0f, .3f) : new Vector3(4.6f, 0f, .3f), false);
                if (run == 1) SwordFightSkillBed.Place(me, new Vector3(1.4f, 0f, 0f), Vector3.right);
                yield return Cast(what);
                if (Done) yield break;
                var it = foes[0];
                Vector3 middle = me.Skills.EdgeAt;
                float most = 0f, least = 99f, from = 0f, held = 0f, high = 0f;
                int skills = 0, loose = 0, frames = 0;
                bool alive = true;
                Vector3 began = it.Pawn.Hips.position;
                while (me.Skills.DarkUp && frames < 400)
                {
                    float t = frames * Frame;
                    // Out past her, then along the wall and at it again from another side; at the board's edge straight off it.
                    Vector3 way = run == 1 ? Quaternion.AngleAxis(t < 1.6f ? 0f : 35f, Vector3.up) * Vector3.right : Quaternion.AngleAxis(Mathf.Floor(t / .8f) * 50f - 20f, Vector3.up) * Vector3.right;
                    it.SetInput(new PawnInput { move = way, aim = way, sprint = true, jump = frames % 40 == 20 });
                    if (frames % 30 == 15) { it.Skills.PressKey(); it.Skills.PressEdge(); }
                    if (it.Skills.Stage != SfStage.None || it.Skills.EdgeStage != SfEdge.None) skills++;
                    Vector3 off = it.Pawn.Hips.position - middle;
                    high = Mathf.Max(high, off.y);
                    off.y = 0f;
                    most = Mathf.Max(most, off.magnitude);
                    if (run == 1) least = Mathf.Min(least, OffEdge(it.Pawn));
                    if (frames > 2 && !it.Skills.Caged) loose++;
                    from = Mathf.Max(from, (it.Pawn.Hips.position - began).magnitude);
                    alive &= it.Alive && it.Pawn.State == PawnState.Active;
                    held = t;
                    frames++;
                    yield return null;
                }
                Check(most <= T.darkZone && loose == 0 && alive, $"{what}: it ran and jumped at the wall for {held:0.00} s (up to {high:0.00} m over the floor) and got {most:0.00} m from the middle of {T.darkZone:0.0}, {from:0.0} m from where it began ({loose} frames not held)");
                if (run == 1) Check(least > 0f && alive, $"{what}: it stayed on the board, never nearer its edge than {least:0.00} m");
                Check(skills == 0, $"{what}: no F and no E of its started ({skills} frames)");
                Check(Mathf.Abs(held - T.darkWarn - T.darkHold) < .12f && !moments.Exists(m => m.kind == SfFxKind.QueenDarkCut), $"{what}: over after {held:0.00} s, with no cut (nobody in reach)");
                Vector3 let = it.Pawn.Hips.position;
                for (int i = 0; i < 45; i++) { if (run == 0) it.SetInput(new PawnInput { move = To(me.Pawn, it.Pawn), aim = Vector3.right }); yield return null; }
                if (run == 0) Check((it.Pawn.Hips.position - middle).magnitude > T.darkZone + .3f, $"{what}: then it walks off, {(it.Pawn.Hips.position - middle).magnitude:0.0} m from the middle");
                Free(foes);
                yield return Frames(30);
            }
        }

        /// <summary>A blow that sends it past the edge sends it out: the dark lets it go, and is gone itself with nobody left.</summary>
        IEnumerator SentOut()
        {
            bed.RivalView.Choose(SwordRivalView.Size.Small);
            var foes = StageDark(new Vector3(-.6f, 0f, .3f), false);
            yield return Cast("밖으로 날아감");
            if (Done) yield break;
            yield return Frames(48);
            bool was = foes[0].Skills.Caged && bed.RivalView.View.On;
            Vector3 middle = me.Skills.EdgeAt;
            SwordFightPawn.Down(foes[0].Pawn, Vector3.right * 9f + Vector3.up * 2f, 1f, 0f, true, default, null);
            float outAt = -1f, freeAt = -1f, seenAt = -1f, far = 0f;
            for (int i = 0; i < 100; i++)
            {
                yield return null;
                Vector3 off = foes[0].Pawn.Hips.position - middle;
                off.y = 0f;
                far = Mathf.Max(far, off.magnitude);
                if (outAt < 0f && off.magnitude > T.darkZone + Network.SwordThird.DarkSlack) outAt = i * Frame;
                if (freeAt < 0f && !foes[0].Skills.Caged) freeAt = i * Frame;
                if (seenAt < 0f && !bed.RivalView.View.On) seenAt = i * Frame;
            }
            Check(was && outAt >= 0f && freeAt >= outAt - .05f && freeAt < outAt + .1f && seenAt >= 0f && seenAt < outAt + .25f, $"밖으로 날아감: {far:0.0} m from the middle; past the edge at {outAt:0.00} s, let go at {freeAt:0.00} s, its screen back at {seenAt:0.00} s");
            Check(!me.Skills.DarkUp, "밖으로 날아감: with nobody left in it the dark is gone");
            Free(foes);
            yield return Frames(200);
        }

        /// <summary>E again with it in reach: thrown away from her, on whichever side of her it is.</summary>
        IEnumerator EndsWithE()
        {
            bed.RivalView.Choose(SwordRivalView.Size.Off);
            var foes = StageDark(new Vector3(.9f, 0f, .3f), false);
            yield return Cast("E 한 번 더");
            if (Done) yield break;
            yield return Frames(60);
            Vector3 away = To(me.Pawn, foes[0].Pawn), at = foes[0].Pawn.Hips.position;
            float apart = (at - me.Pawn.Hips.position).magnitude, far = 0f;
            me.Skills.PressEdge();
            for (int i = 0; i < 70; i++)
            {
                yield return null;
                far = Mathf.Max(far, Vector3.Dot(foes[0].Pawn.Hips.position - at, away));
            }
            Check(moments.FindAll(m => m.kind == SfFxKind.QueenDarkHit).Count == 1 && far > 2f && !me.Skills.DarkUp && !foes[0].Skills.Caged,
                $"E 한 번 더: it stood {apart:0.0} m from her and is thrown {far:0.0} m away from her; free ({!foes[0].Skills.Caged}), her cooldown {me.Skills.EdgeCooldown:0.0} s");
            Free(foes);
            yield return Frames(200);
        }

        /// <summary>She is struck down while it stands: the black goes at once, and nobody is held or cut.</summary>
        IEnumerator StruckOutOfIt()
        {
            bed.RivalView.Choose(SwordRivalView.Size.Small);
            foreach (bool standing in new[] { false, true })
            {
                var foes = StageDark(new Vector3(.9f, 0f, .3f), false);
                yield return Cast("암전 끊김");
                if (Done) yield break;
                yield return Frames(standing ? 75 : 15);
                bool was = bed.RivalView.View.On && me.Skills.DarkOn == standing;
                SwordFightPawn.Down(me.Pawn, Vector3.back * 4f, .65f, 0f, true, default, null);
                float left = -1f;
                for (int i = 0; i < 40; i++)
                {
                    yield return null;
                    if (!bed.RivalView.View.On) { left = i * Frame; break; }
                }
                Check(was && left >= 0f && left < .3f && !me.Skills.DarkUp && !foes[0].Skills.Caged && !moments.Exists(m => m.kind == SfFxKind.QueenDarkCut),
                    $"암전 끊김 ({(standing ? "she stands in it" : "closing")}): dark before ({was}), the screen is back {left:0.00} s after the blow on her, nobody cut");
                Free(foes);
                yield return Frames(120);
            }
        }

        /// <summary>An enemy queen takes this PC's player: their own screen (SwordDarkScreen).</summary>
        IEnumerator OwnScreen()
        {
            bed.RivalView.Choose(SwordRivalView.Size.Off);
            bed.SetPieceNow(me, PieceKind.Rook);
            var foes = bed.Dummies(1);
            var foe = foes.Count > 0 ? foes[0] : null;
            if (foe == null) { Fail("no enemy to use it on me"); yield break; }
            bed.SetPieceNow(foe, PieceKind.Queen);
            SwordFightSkillBed.Place(foe, new Vector3(-2.6f, 0f, .4f), Vector3.right);
            for (int i = 1; i < foes.Count; i++) SwordFightSkillBed.Place(foes[i], new Vector3(-5f, 0f, -5f + i), Vector3.right);
            foreach (var a in bed.Dummies(0)) SwordFightSkillBed.Place(a, new Vector3(-5.5f, 0f, 5.5f), Vector3.right);
            SwordFightSkillBed.Place(me, new Vector3(1.2f, 0f, 0f), Vector3.left);
            yield return Frames(75);
            moments.Clear();
            foe.Skills.PressEdge();
            int on = 0, off = -1, whole = 0;
            for (int i = 0; i < 270; i++)
            {
                yield return null;
                var screen = FindFirstObjectByType<SwordDarkScreen>();
                bool now = screen != null && screen.On;
                if (now) { on++; off = -1; } else if (on > 0 && off < 0) off = i;
                if (now && on == 15 && screen.Picture != null)
                {
                    var p = screen.Picture;
                    var mine = new Texture2D(p.width, p.height, TextureFormat.RGBA32, false);
                    Take(p, mine);
                    foreach (var c in mine.GetPixels32()) if (c.a == 255) whole++;
                    whole = Mathf.FloorToInt(whole * 100f / (p.width * p.height));
                    Destroy(mine);
                }
            }
            Check(on > 0, $"내 화면: an enemy queen's 암전 darkens it ({on} frames; E there: {(string.IsNullOrEmpty(foe.Skills.EdgeWhy) ? "used" : foe.Skills.EdgeWhy)})");
            Check(whole == 100, $"내 화면: covered whole ({whole} %)");
            Check(Mathf.Abs(on * Frame - T.darkWarn - T.darkHold) < .6f && off > 0, $"내 화면: back after {on * Frame:0.00} s; her last cut came by itself ({moments.Exists(m => m.kind == SfFxKind.QueenDarkCut && m.by == foe.Skills)})");
            bed.SetPieceNow(foe, PieceKind.Pawn);
            yield return Frames(90);
        }

        /// <summary>An enemy queen shuts my ally in, and I look on from outside: her dark is red on my screen, where my own
        /// queen's has her gold in it (dark_foe_*; dark_side_* is the other).</summary>
        IEnumerator FoesDark()
        {
            bed.SetPieceNow(me, PieceKind.Rook);
            var foes = bed.Dummies(1);
            var friends = bed.Dummies(0);
            if (foes.Count == 0 || friends.Count == 0) { Line("적의 암전: nobody to try it on"); yield break; }
            var foe = foes[0];
            bed.SetPieceNow(foe, PieceKind.Queen);
            SwordFightSkillBed.Place(foe, new Vector3(-3.4f, 0f, 0f), Vector3.right);
            for (int i = 1; i < foes.Count; i++) SwordFightSkillBed.Place(foes[i], new Vector3(-5.8f, 0f, -5f + i), Vector3.right);
            SwordFightSkillBed.Place(friends[0], new Vector3(.9f, 0f, .3f), Vector3.left);
            for (int i = 1; i < friends.Count; i++) SwordFightSkillBed.Place(friends[i], new Vector3(-5.5f, 0f, 5.5f), Vector3.right);
            SwordFightSkillBed.Place(me, new Vector3(5.6f, 0f, -5.6f), Vector3.left);
            yield return Frames(75);
            foe.Skills.PressEdge();
            float[] when = { .3f, .75f, 1.4f, 2.4f };
            int next = 0, broken = 0;
            for (int i = 0; i < 240 && next < when.Length; i++)
            {
                yield return null;
                if (!foe.Skills.DarkUp) continue;
                if (foe.Skills.EdgeTime + (foe.Skills.DarkOn ? T.darkWarn : 0f) < when[next]) continue;
                Vector3 at = foe.Skills.EdgeAt;
                Look(at + new Vector3(-2.6f, 3.4f, 7.2f), at + new Vector3(-1.1f, .6f, 0f), 50f);
                broken += Broken();
                Shoot();
                Keep($"dark_foe_{Mathf.RoundToInt(when[next++] * 1000f):0000}ms");
            }
            Check(next == when.Length && broken == 0, $"적의 암전: seen from outside {next} times, {broken} broken (NaN) pixels");
            bed.SetPieceNow(foe, PieceKind.Pawn);
            yield return Frames(200);
        }

        // ---------------------------------------------------------------- 왕관 검진

        /// <summary>She stands facing east. One enemy walks at her from in front, one stands in the lane behind
        /// her, one between two lanes to her left.</summary>
        IEnumerator FilmCrown(string view)
        {
            bool strike = view == "strike";
            int shots = strike ? StrikeWhen.Length : CrownWhen.Length;
            NewSheet(shots);
            bed.RivalView.Choose(SwordRivalView.Size.Off);
            SwordFightSkillFx.ViewOverride = view == "player" ? null : shooter;
            bed.SetPieceNow(me, PieceKind.Queen);
            foreach (var a in bed.Dummies(0)) Stand(a, new Vector3(-5.8f, 0f, 5.8f), Vector3.right);
            var foes = bed.Ensure(1, 3);
            foreach (var f in foes) bed.SetPieceNow(f, PieceKind.Knight);
            Vector3 home = new Vector3(-.6f, 0f, 0f), front = Quaternion.AngleAxis(9f, Vector3.up) * Vector3.right;
            Stand(me, home, Vector3.right);
            Stand(foes[0], home + front * 4.3f, -front);
            Vector3 inLane = Quaternion.AngleAxis(LaneAt, Vector3.up) * Vector3.right, between = Quaternion.AngleAxis(-67.5f, Vector3.up) * Vector3.right;
            Stand(foes[1], home + inLane * 3.4f, -inLane);
            Stand(foes[2], home + between * 3.6f, -between);
            yield return Frames(75);
            Vector3 stood = foes[1].Pawn.Hips.position - me.Pawn.Hips.position;
            float guarded = foes[1].Protection;
            moments.Clear();
            me.Skills.PressKey();
            for (int i = 0; i < 20 && !me.Skills.CrownUp; i++) yield return null;
            if (!me.Skills.CrownUp) { Fail($"왕관 검진 {view}: it did not start"); yield break; }
            var walker = foes[0];
            walker.Scripted = true;
            Vector3 firstWay = me.Skills.CrownAlong, lastWay = firstWay, struckAt = Vector3.zero;
            int next = 0, broken = 0, strikes = 0, struckFrame = -1, frame = 0, leftWas = 8, left = 8;
            float t = me.Skills.StageTime, near = 99f, shoved = 0f;
            bool feet = true, right = true;
            var nearest = -1;
            // How near the floor each comes before they fly, and how much of the board is cut (till then; down the lanes; the circle).
            var fx = FindFirstObjectByType<SwordFightSkillFx>();
            float lowest = 99f, before = 0f;
            var allCut = new float[16];
            while (next < shots || t < 3.4f)
            {
                if (view != "player") Beside(strike);
                bool up = me.Skills.CrownUp;
                Vector3 to = me.Pawn.Hips.position - walker.Pawn.Hips.position;
                to.y = 0f;
                if (up)
                {
                    left = Count(me.Skills.CrownSwords);
                    lastWay = me.Skills.CrownAlong;
                }
                for (int i = 0; i < 16; i++)
                {
                    if (!fx.CrownPoint(me.Skills, i, out float over, out float cut, out bool on)) continue;
                    allCut[i] = cut;
                    if (!up) continue;
                    before = Mathf.Max(before, cut);
                    if (on && (me.Skills.CrownSwords & (1 << (i & 7))) != 0) lowest = Mathf.Min(lowest, over);
                }
                var blows = moments.FindAll(m => m.kind == SfFxKind.QueenCrownParry);
                if (blows.Count > strikes)
                {
                    var blow = blows[blows.Count - 1];
                    if (strikes == 0)
                    {
                        struckFrame = frame;
                        struckAt = walker.Pawn.Hips.position;
                        near = to.magnitude;   // (seen a frame after it was struck: it is on its way back already)
                        // The sword that struck is the one that was nearest the frame before (they turn under half a degree a frame).
                        right = blow.order == nearest;
                        Line($"  {t:0.00} s: {blow.target.DisplayName} is struck by sword {blow.order} at {near:0.00} m; {left} swords left");
                    }
                    if (leftWas - left != blows.Count - strikes) right = false;
                    strikes = blows.Count;
                }
                leftWas = left;
                if (up) nearest = me.Skills.CrownNearest(-to);
                if (struckFrame >= 0 && frame <= struckFrame + 30)
                {
                    Vector3 moved = walker.Pawn.Hips.position - struckAt;
                    moved.y = 0f;
                    shoved = Mathf.Max(shoved, moved.magnitude);
                    if (walker.Pawn.State != PawnState.Active) feet = false;
                }
                // On at her from half a second in; let go for half a second once struck, to see how far that sends it.
                bool walks = t > .5f && t < 2.35f && (struckFrame < 0 || frame > struckFrame + 30);
                walker.SetInput(walks ? new PawnInput { move = to.normalized, aim = to.normalized } : new PawnInput { aim = to.normalized });

                bool take = next < shots && (strike ? struckFrame >= 0 && frame - struckFrame >= StrikeWhen[next] : t >= CrownWhen[next] - .001f);
                if (take)
                {
                    if (view == "player") Player();
                    broken += Broken();
                    Shoot();
                    if (strike ? next == 3 || next == 5 : Array.IndexOf(CrownLarge, next) >= 0)
                        Keep(strike ? $"crown_strike_{StrikeWhen[next]:00}" : $"crown_{view}_{Mathf.RoundToInt(CrownWhen[next] * 1000f):0000}ms");
                    Tile(next++);
                }
                else if (strike && t > 3.3f) break;
                yield return null;
                t += Time.deltaTime;
                frame++;
            }
            walker.Scripted = false;
            walker.SetInput(default);
            SaveSheet("crown_" + view);
            var hits = moments.FindAll(m => m.kind == SfFxKind.QueenCrownHit);
            var burst = moments.Find(m => m.kind == SfFxKind.QueenCrownBurst);
            float round = Vector3.SignedAngle(firstWay, burst.dir, Vector3.up);
            Check(Mathf.Abs(Mathf.DeltaAngle(round, T.crownTurn)) < 1f, $"왕관 검진 {view}: the swords went {round:0} degrees round and fly on the rays she began with");
            Check(strikes >= 1 && near <= T.crownNear + .15f && right, $"왕관 검진 {view}: {strikes} strikes, the first at {near:0.00} m by the nearest sword, one sword each");
            Check(Mathf.Abs(shoved - T.crownParryPush) < .3f && feet, $"왕관 검진 {view}: it is shoved {shoved:0.00} m back on its feet ({feet})");
            Check(burst.order == MaskLeft(burst.order) && Count(burst.order) == 8 - strikes, $"왕관 검진 {view}: {Count(burst.order)} swords fly");
            int lane = LaneOf(foes[1].Pawn, home, burst);
            Check(hits.Exists(h => h.target == foes[1].Pawn) == (lane >= 0), $"왕관 검진 {view}: who stands in a lane is hit (its sword left: {lane >= 0}; it stood {stood.magnitude:0.0} m off, protected {guarded:0.0} s)");
            Check(!hits.Exists(h => h.target == foes[2].Pawn), $"왕관 검진 {view}: who stands between two lanes is not");
            Check(broken == 0, $"왕관 검진 {view}: {broken} broken (NaN) pixels");
            Check(lowest > .02f && before == 0f, $"왕관 검진 {view}: till they fly no sword is nearer the floor than {lowest * 100f:0.0} cm, and nothing of the board is cut ({before:0.00} m)");
            float laneLeast = 99f, circle = 0f;
            for (int i = 0; i < 8; i++)
                if ((burst.order & (1 << i)) != 0) { laneLeast = Mathf.Min(laneLeast, allCut[i]); circle += allCut[i + 8]; }
            Check(laneLeast > 1.5f && circle > 2f * Mathf.PI * T.crownRing * .95f, $"왕관 검진 {view}: as they fly the board is cut {laneLeast:0.0} m and more down each lane (as far as the board goes) and {circle:0.0} m round (the circle is {2f * Mathf.PI * T.crownRing:0.0} m)");
            SwordFightSkillFx.ViewOverride = null;
            yield return Frames(260);   // whoever was thrown off the board is back
        }

        /// <summary>Put just there (SwordFightSkillBed.Place spreads its spots out with a floor wider than its 14 m).</summary>
        static void Stand(SwordFightPawn f, Vector3 at, Vector3 face)
        {
            var floor = SwordFightEdgeFloor.Current;
            float k = floor != null && floor.Found ? Mathf.Max(1f, floor.Area.width / 14f) : 1f;
            SwordFightSkillBed.Place(f, new Vector3(at.x / k, at.y, at.z / k), face);
        }

        static int MaskLeft(int order) => order & 255;

        /// <summary>The lane that ran over a piece's place (its sword still there), or -1.</summary>
        int LaneOf(RagdollPawn pawn, Vector3 home, SfFxEvent burst)
        {
            Vector3 way = Quaternion.AngleAxis(LaneAt, Vector3.up) * Vector3.right;
            for (int i = 0; i < 8; i++)
                if ((burst.order & (1 << i)) != 0 && Vector3.Angle(SwordFightSkills.CrownWay(burst.dir, i), way) < 3f) return i;
            return -1;
        }

        static int Count(int mask)
        {
            int n = 0;
            for (int i = 0; i < 8; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }

        /// <summary>She is struck down under her swords: they go, and none flies.</summary>
        IEnumerator CrownStruckDown()
        {
            bed.SetPieceNow(me, PieceKind.Queen);
            foreach (var f in bed.Dummies(1)) SwordFightSkillBed.Place(f, new Vector3(-5.5f, 0f, -5.5f + 1.2f * f.Id % 5), Vector3.right);
            SwordFightSkillBed.Place(me, Vector3.zero, Vector3.right);
            yield return Frames(75);
            moments.Clear();
            me.Skills.PressKey();
            yield return Frames(50);
            bool was = me.Skills.CrownUp;
            SwordFightPawn.Down(me.Pawn, Vector3.back * 4f, .65f, 0f, true, SwordHurtKind.Edge, null);   // (an F's active part holds against a cut)
            yield return Frames(40);
            int still = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.enabled && r.name.StartsWith("Queen crown")) still++;
            Check(was && !me.Skills.CrownUp && still == 0 && !moments.Exists(m => m.kind == SfFxKind.QueenCrownBurst), $"왕관 검진 끊김: up before ({was}) and after ({me.Skills.CrownUp}), {still} parts still drawn 0.67 s after the blow");
            yield return Frames(120);
        }

        /// <summary>What the match's warm-up makes of these: no exception, the new parts among them.</summary>
        IEnumerator Prewarm()
        {
            var made = new List<Object>();
            var names = new List<string>();
            var fx = FindFirstObjectByType<SwordFightSkillFx>();
            try { fx.PrewarmParts((m, mesh) => names.Add(m.name), made); }
            catch (Exception e) { Fail("the warm-up threw: " + e.Message, false); }
            foreach (var o in made) if (o != null) Destroy(o);
            int dark = names.FindAll(n => n.StartsWith("Sword dark ")).Count, crown = names.FindAll(n => n.StartsWith("Sword crown ")).Count;
            Check(dark == 5 && crown == 10, $"미리 데우기: the dark's five looks ({dark}) and the crown's ten ({crown}) are warmed up");
            yield return null;
        }

        // ---------------------------------------------------------------- the cameras

        /// <summary>As its player sees it: the scene's own camera.</summary>
        void Player()
        {
            var cam = bed.Game.CameraRig.Cam;
            shooter.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            shooter.fieldOfView = cam.fieldOfView;
        }

        /// <summary>암전 from outside it, looking down a little.</summary>
        void Outside()
        {
            if (me.Skills.DarkUp) lookAt = me.Skills.EdgeAt;
            Look(lookAt + new Vector3(-2.6f, 3.4f, 7.2f), lookAt + new Vector3(-1.1f, .6f, 0f), 50f);
        }

        /// <summary>왕관 검진 from her side, or close by for the strike.</summary>
        void Beside(bool close)
        {
            Vector3 at = me.Pawn.Hips.position;
            if (close) Look(at + new Vector3(1.9f, 1.25f, -3.4f), at + new Vector3(1.2f, .05f, 0f), 44f);
            else Look(at + new Vector3(1.8f, 3.6f, -6.2f), at + new Vector3(.7f, -.3f, 0f), 50f);
        }

        void Look(Vector3 eye, Vector3 at, float fov)
        {
            shooter.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            shooter.fieldOfView = fov;
        }

        void MakeShooter()
        {
            var main = bed.Game.CameraRig.Cam;
            shooter = new GameObject("R1229 queen film camera").AddComponent<Camera>();
            shooter.CopyFrom(main);
            shooter.enabled = false;
            shooter.targetTexture = null;
            shooter.allowHDR = true;
#if CF_URP
            var data = shooter.GetUniversalAdditionalCameraData();
            var from = main.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.volumeLayerMask = from.volumeLayerMask;
            data.antialiasing = from.antialiasing;
            data.renderShadows = from.renderShadows;
#endif
        }

        void Shoot()
        {
            var rt = RenderTexture.GetTemporary(HighW, HighH, 24, RenderTextureFormat.ARGB32);
            shooter.targetTexture = rt;
            shooter.Render();
            Take(rt, high);
            shooter.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
        }

        /// <summary>Pixels that are no number in the world's picture before its bloom (which spreads one over the screen).</summary>
        int Broken()
        {
            var rt = RenderTexture.GetTemporary(TileW, TileH, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
#if CF_URP
            var data = shooter.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
#endif
            shooter.targetTexture = rt;
            shooter.Render();
            Take(rt, wide);
            shooter.targetTexture = null;
#if CF_URP
            data.renderPostProcessing = true;
#endif
            RenderTexture.ReleaseTemporary(rt);
            int n = 0;
            var raw = wide.GetRawTextureData<ushort>();
            for (int i = 0; i < raw.Length; i++) if ((raw[i] & 0x7C00) == 0x7C00) n++;
            return n;
        }

        static void Take(RenderTexture from, Texture2D into)
        {
            var was = RenderTexture.active;
            RenderTexture.active = from;
            into.ReadPixels(new Rect(0, 0, into.width, into.height), 0, 0, false);
            into.Apply(false);
            RenderTexture.active = was;
        }

        // ---------------------------------------------------------------- the sheets

        void NewSheet(int shots)
        {
            if (sheet != null) Destroy(sheet);
            sheet = new Texture2D(TileW * Across, TileH * Mathf.CeilToInt(shots / (float)Across), TextureFormat.RGB24, false);
            sheet.SetPixels32(new Color32[sheet.width * sheet.height]);
        }

        /// <summary>The large picture, halved, onto the sheet.</summary>
        void Tile(int slot)
        {
            var from = high.GetPixels32();
            var tile = new Color32[TileW * TileH];
            for (int y = 0; y < TileH; y++)
                for (int x = 0; x < TileW; x++)
                {
                    int i = y * 2 * HighW + x * 2;
                    Color32 a = from[i], b = from[i + 1], c = from[i + HighW], d = from[i + HighW + 1];
                    tile[y * TileW + x] = new Color32((byte)((a.r + b.r + c.r + d.r) / 4), (byte)((a.g + b.g + c.g + d.g) / 4), (byte)((a.b + b.b + c.b + d.b) / 4), 255);
                }
            int rows = sheet.height / TileH;
            sheet.SetPixels32(slot % Across * TileW, (rows - 1 - slot / Across) * TileH, TileW, TileH, tile);
        }

        void SaveSheet(string name) => File.WriteAllBytes(Path.Combine(folder, name + ".png"), sheet.EncodeToPNG());

        /// <summary>The picture just taken, large.</summary>
        void Keep(string name) => File.WriteAllBytes(Path.Combine(folder, name + ".png"), high.EncodeToPNG());

        // ---------------------------------------------------------------- small helpers

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        void Check(bool ok, string what)
        {
            if (!ok) Failures++;
            Line((ok ? "OK   " : "FAIL ") + what);
        }

        void Fail(string what, bool ends = true)
        {
            Failures++;
            Line("FAIL " + what);
            if (ends) Finish();
        }

        void Line(string text)
        {
            report.AppendLine(text);
            Debug.Log("[SwordQueenFilm] " + text);
        }

        void Finish()
        {
            if (Done) return;
            Line($"\nRESULT {Failures} failed. Sheets: {folder}");
            try { File.WriteAllText(Path.Combine(folder, "report.txt"), report.ToString(), new UTF8Encoding(false)); }
            catch (Exception e) { Debug.LogError("[SwordQueenFilm] report not written: " + e.Message); }
            Done = true;
        }
    }
}
