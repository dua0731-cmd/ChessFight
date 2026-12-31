using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ChessFight.Network;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229, the user: "킹 왕의 반격 이펙트가 약간 밋밋해"): films the king's counter (F) in the skill test scene: the
    /// guard, an enemy's cut taken on it, his answer - as its player sees it, from the side, and close by frame by frame from
    /// the block on - and the guard that nobody cuts at. Sheets: Logs/SwordKingFilm/*.png, a few kept large.
    /// It also measures that the rules are what they were: the guard's length, who his cut reaches (within its reach and its
    /// arc) and who not, how far they are sent. Not a play test, not online; no HUD in batch mode.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed class SwordKingFilmProbe : SwordSkillFilm
    {
        protected override string Folder => "Logs/SwordKingFilm";

        /// <summary>The frames' times (s after F; the cut comes at about 0.5).</summary>
        static readonly float[] GuardWhen = { .03f, .08f, .14f, .22f, .32f, .42f };
        /// <summary>And after the block.</summary>
        static readonly float[] BlockWhen = { 0f, .034f, .08f, .13f, .17f, .2f, .234f, .27f, .3f, .35f, .42f, .5f, .62f, .8f };
        static readonly float[] CloseWhen = { 0f, .017f, .034f, .067f, .1f, .15f, .184f, .2f, .217f, .234f, .25f, .284f, .317f, .35f, .4f, .5f };
        static readonly float[] WhiffWhen = { .1f, .3f, .5f, .7f, .8f, .88f, .93f, .97f, 1.02f, 1.1f, 1.2f, 1.4f };

        protected override IEnumerator Run()
        {
            yield return Begin("왕의 반격");
            if (Done) yield break;
            me = bed.Local;
            bed.RivalView.Choose(SwordRivalView.Size.Off);
            var S = bed.skills;
            Line($"왕의 반격: the guard {S.kingGuard:0.00} s, a beat of {S.kingCounterBeat:0.00} s, the cut {S.kingCounterTime:0.00} s, {S.kingCounterRadius:0.0} m by {S.kingCounterArc:0} degrees, {S.kingCounterPush:0.0} m.");
            bed.RivalView.PixelsHigh = HighH;
            foreach (string view in new[] { "player", "side", "close", "rival" }) { yield return FilmCounter(view); if (Done) yield break; }
            yield return FilmFoe();
            if (Done) yield break;
            yield return FilmWhiff();
            yield return Prewarm();
            Finish();
        }

        /// <summary>He stands facing east. One enemy in front cuts at him; one stands out at the end of his answer's reach, one
        /// just past it, one behind him.</summary>
        IEnumerator FilmCounter(string view)
        {
            bool close = view == "close";
            NewSheet(close ? CloseWhen.Length : GuardWhen.Length + BlockWhen.Length);
            SwordFightSkillFx.ViewOverride = view == "side" || close ? shooter : null;
            bed.RivalView.Choose(view == "rival" ? SwordRivalView.Size.Small : SwordRivalView.Size.Off);
            bed.SetPieceNow(me, PieceKind.King);
            var S = bed.skills;
            foreach (var a in bed.Dummies(0)) Stand(a, new Vector3(-5.8f, 0f, 5.8f), Vector3.right);
            var foes = bed.Ensure(1, 4);
            foreach (var f in foes) bed.SetPieceNow(f, PieceKind.Knight);
            var home = Home();
            Vector3 Way(float right) => Quaternion.AngleAxis(right, Vector3.up) * Vector3.right;
            (float at, float metres)[] stand = { (6f, 1.15f), (-52f, S.kingCounterRadius - .15f), (48f, S.kingCounterRadius + .45f), (180f, 1.9f) };
            if (close) stand[2] = (S.kingCounterArc * .5f + 14f, 1.8f);   // near enough, but beside the arc
            if (view == "player" || view == "rival") bed.Game.CameraRig.yaw = 90f;   // behind him, as who plays him has it
            Stand(me, home, Vector3.right);
            for (int i = 0; i < 4; i++) Stand(foes[i], home + Way(stand[i].at) * stand[i].metres, -Way(stand[i].at));
            yield return Frames(75);
            moments.Clear();
            me.Skills.PressKey();
            for (int i = 0; i < 20 && !me.Skills.Guarding; i++) yield return null;
            if (!me.Skills.Guarding) { Fail($"왕의 반격 {view}: it did not start"); yield break; }
            int next = 0, broken = 0;
            float t = me.Skills.StageTime, blocked = -1f, near = 0f, far = 0f, high_ = 0f, askew = 0f;
            bool asked = false;
            Vector3 middle = me.Pawn.Hips.position;
            var from = new Vector3[4]; var sent = new float[4];
            var real = new (float, float)[4];
            int shots = close ? CloseWhen.Length : GuardWhen.Length + BlockWhen.Length;
            while (next < shots || blocked >= 0f && t - blocked < 1.2f)
            {
                if (view == "side") Beside(new Vector3(1.2f, 3.0f, -5.6f), new Vector3(.8f, -.15f, 0f), 48f);
                else if (close) Beside(new Vector3(2.7f, 1.9f, -2.7f), new Vector3(.75f, -.1f, .1f), 46f);
                if (!asked && t > .28f)
                {
                    asked = true;
                    bed.Cut(foes[0], me.Pawn.Hips.position);
                    me.Skills.HoldGuard(SwordFightPawn.SwingDuration + .1f);
                }
                if (blocked < 0f && moments.Exists(m => m.kind == SfFxKind.KingParry))
                {
                    blocked = t;
                    for (int i = 0; i < 4; i++) from[i] = foes[i].Pawn.Hips.position;
                    Line($"  {t:0.00} s: the cut is taken");
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 to = from[i] - me.Pawn.Hips.position;
                        to.y = 0f;
                        real[i] = (to.magnitude, Vector3.SignedAngle(Vector3.right, to, Vector3.up));
                        Line($"    enemy {i + 1} stands {real[i].Item1:0.00} m from him, {real[i].Item2:0} degrees");
                    }
                }
                if (blocked < 0f && t > 2f) { Fail($"왕의 반격 {view}: nobody's cut was taken"); yield break; }
                if (blocked >= 0f)
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 d = foes[i].Pawn.Hips.position - from[i];
                        d.y = 0f;
                        sent[i] = Mathf.Max(sent[i], d.magnitude);
                    }
                float when = next >= shots ? -1f : close ? (blocked < 0f ? 1e9f : blocked + CloseWhen[next])
                    : next < GuardWhen.Length ? GuardWhen[next] : blocked < 0f ? 1e9f : blocked + BlockWhen[next - GuardWhen.Length];
                if (when >= 0f && t >= when - .002f)
                {
                    if (view == "rival")
                    {
                        // The screen of whoever cuts at him, as they see it: his skill in the other side's red.
                        var rival = bed.RivalView;
                        if (rival.Rival == null || rival.Seen == null || rival.Eye == null) { Fail("상대 화면: it shows no one"); yield break; }
                        if (next == 0 && rival.Rival.Pawn != foes[0].Pawn) Fail($"상대 화면: it is {rival.Rival.Pawn.DisplayName}'s", false);
                        rival.Eye.Render();
                        Take(rival.Seen, high);
                    }
                    else
                    {
                        if (view == "player") Player();
                        broken += Broken();
                        Shoot();
                    }
                    string name = close ? $"close_{Mathf.RoundToInt(CloseWhen[next] * 1000f):000}ms" : next < GuardWhen.Length ? $"{view}_guard_{Mathf.RoundToInt(GuardWhen[next] * 1000f):000}ms"
                        : $"{view}_block_{Mathf.RoundToInt(BlockWhen[next - GuardWhen.Length] * 1000f):000}ms";
                    Keep(name);
                    Tile(next++);
                    if (view == "side" && (name == "side_guard_220ms" || name == "side_block_034ms" || name == "side_block_270ms"))
                    {
                        Above(home);
                        Shoot();
                        shooter.orthographic = false;
                        Keep(name.Replace("side", "top"));
                    }
                }
                if (blocked < 0f || t - blocked < S.kingCounterBeat) middle = me.Pawn.Hips.position;
                Spread(middle, ref near, ref far, ref high_);
                askew = Mathf.Max(askew, OffSquare(home));
                yield return null;
                t += Time.deltaTime;
            }
            SaveSheet("counter_" + view);
            var hits = moments.FindAll(m => m.kind == SfFxKind.KingCounterHit);
            string Who(int i) => $"{stand[i].metres:0.0} m, {stand[i].at:0} degrees";
            Check(hits.Exists(h => h.target == foes[0].Pawn), $"왕의 반격 {view}: whoever cut at him is struck back ({sent[0]:0.0} m)");
            Check(hits.Exists(h => h.target == foes[1].Pawn), $"왕의 반격 {view}: so is who stands within its reach ({Who(1)}; {sent[1]:0.0} m)");
            Check(!hits.Exists(h => h.target == foes[2].Pawn), $"왕의 반격 {view}: {(close ? "not who stands beside its arc" : "not who stands past it")} ({Who(2)})");
            Check(!hits.Exists(h => h.target == foes[3].Pawn), $"왕의 반격 {view}: nor who stands behind him ({Who(3)})");
            Check(broken == 0, $"왕의 반격 {view}: {broken} broken (NaN) pixels");
            Check(near > .3f && near <= 1f, $"왕의 반격 {view}: his shield and its pieces keep near him ({near:0.00} m)");
            Check(askew < .01f, $"왕의 반격 {view}: the light on the floor is the board square he stands on, border to border ({askew * 1000f:0} mm off)");
            Check(far > 1f && far <= S.kingCounterRadius && high_ <= .8f, $"왕의 반격 {view}: the cut reaches no farther than it strikes ({far:0.00} m of {S.kingCounterRadius:0.00}, {high_:0.00} m high)");
            Check(Drawn() == 0, $"왕의 반격 {view}: nothing of it is left at the end ({Drawn()} parts)");
            SwordFightSkillFx.ViewOverride = null;
            bed.RivalView.Choose(SwordRivalView.Size.Off);
            yield return Frames(230);
        }

        /// <summary>The other side's red as a match online lays it on (SwordFightSkillFx.TeamTint: it is off in this scene, which
        /// is offline), over what this frame drew of <paramref name="foe"/>'s.</summary>
        static void Redden(RagdollPawn foe)
        {
            var hold = typeof(SwordFightSkillFx).GetField("teamTint", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var fx in FindObjectsByType<SwordFightSkillFx>(FindObjectsSortMode.None))
                (hold?.GetValue(fx) as SkillTeamTint)?.Apply(p => p == foe);
        }

        /// <summary>The other side's king answers an ally of ours: on our screen all of it is the other side's red.</summary>
        IEnumerator FilmFoe()
        {
            float[] when = { -.2f, .05f, .1f, .17f, .234f, .27f, .35f, .5f };
            NewSheet(when.Length);
            SwordFightSkillFx.ViewOverride = null;
            var king = bed.Dummies(1)[0]; var ally = bed.Dummies(0)[0];
            bed.SetPieceNow(king, PieceKind.King);
            foreach (var f in bed.Dummies(1)) if (f != king) Stand(f, new Vector3(5.6f, 0f, 5.6f), Vector3.left);
            Stand(me, new Vector3(-2.5f, 0f, 2.2f), Vector3.right);
            Stand(king, new Vector3(.8f, 0f, .9f), Vector3.left);
            Stand(ally, new Vector3(-.3f, 0f, 1.1f), Vector3.right);
            bed.Game.CameraRig.yaw = 90f;
            yield return Frames(75);
            moments.Clear();
            king.Skills.PressKey();
            for (int i = 0; i < 20 && !king.Skills.Guarding; i++) yield return null;
            if (!king.Skills.Guarding) { Fail("적 킹: the guard did not start"); yield break; }
            yield return Frames(14);
            bed.Cut(ally, king.Pawn.Hips.position);
            king.Skills.HoldGuard(SwordFightPawn.SwingDuration + .1f);
            float t = 0f, blocked = -1f;
            int next = 0;
            while (next < when.Length)
            {
                if (blocked < 0f && moments.Exists(m => m.kind == SfFxKind.KingParry)) blocked = t;
                if (blocked < 0f && t > 2f) { Fail("적 킹: nobody's cut was taken"); yield break; }
                if (when[next] < 0f || blocked >= 0f && t - blocked >= when[next] - .002f)
                {
                    Player();
                    Redden(king.Pawn);
                    Shoot();
                    Keep($"foe_{next}");
                    Tile(next++);
                }
                yield return null;
                t += Time.deltaTime;
            }
            SaveSheet("counter_foe");
            bed.SetPieceNow(king, PieceKind.Knight);
            yield return Frames(120);
        }

        /// <summary>Nobody cuts at him: the guard runs out.</summary>
        IEnumerator FilmWhiff()
        {
            NewSheet(WhiffWhen.Length);
            var foes = bed.Dummies(1);
            for (int i = 0; i < foes.Count; i++) Stand(foes[i], new Vector3(5.2f, 0f, -3f + 2f * i), Vector3.left);
            Stand(me, Home(), Vector3.right);
            bed.Game.CameraRig.yaw = 90f;
            yield return Frames(75);
            moments.Clear();
            me.Skills.PressKey();
            for (int i = 0; i < 20 && !me.Skills.Guarding; i++) yield return null;
            float t = me.Skills.StageTime, over = -1f;
            int next = 0;
            while (next < WhiffWhen.Length)
            {
                if (over < 0f && moments.Exists(m => m.kind == SfFxKind.KingWhiff)) over = t;
                if (t >= WhiffWhen[next] - .002f)
                {
                    Player();
                    Shoot();
                    Tile(next++);
                }
                yield return null;
                t += Time.deltaTime;
            }
            SaveSheet("whiff_player");
            Check(Mathf.Abs(over - bed.skills.kingGuard) < .04f, $"왕의 반격 빈틈: the guard lasts {over:0.00} s");
            yield return Frames(60);
            Check(Drawn() == 0, $"왕의 반격 빈틈: nothing of it is left ({Drawn()} parts)");
            yield return Frames(60);
        }

        /// <summary>Put just there (SwordFightSkillBed.Place spreads its spots out with a floor wider than its 14 m).</summary>
        static void Stand(SwordFightPawn f, Vector3 at, Vector3 face)
        {
            var floor = SwordFightEdgeFloor.Current;
            float k = floor != null && floor.Found ? Mathf.Max(1f, floor.Area.width / 14f) : 1f;
            SwordFightSkillBed.Place(f, new Vector3(at.x / k, at.y, at.z / k), face);
        }

        /// <summary>Where he stands: a board square's middle and a little off it, so its light is seen to be the square's and not his.</summary>
        static Vector3 Home()
        {
            var board = FindFirstObjectByType<SwordFightArena>();
            Vector3 at = new Vector3(-1f, 0f, 1f);
            return (board != null && board.SquareAt(at, out var middle, out _) ? middle : at) + new Vector3(.22f, 0f, -.14f);
        }

        /// <summary>How far the light on the floor is from being the board square he stands on (its middle and its side, m).</summary>
        static float OffSquare(Vector3 home)
        {
            var board = FindFirstObjectByType<SwordFightArena>();
            if (board == null || !board.SquareAt(home, out var middle, out float side)) return 99f;
            float off = 0f;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.name != "King counter (floor)") continue;
                var b = r.bounds;
                off = Mathf.Max(off, Mathf.Abs(b.min.x - middle.x + side * .5f), Mathf.Abs(b.max.x - middle.x - side * .5f));
                off = Mathf.Max(off, Mathf.Abs(b.min.z - middle.z + side * .5f), Mathf.Abs(b.max.z - middle.z - side * .5f));
            }
            return off;
        }

        /// <summary>Straight down on him, the board square to the picture.</summary>
        void Above(Vector3 home)
        {
            shooter.orthographic = true;
            shooter.orthographicSize = 2.6f;
            shooter.transform.SetPositionAndRotation(new Vector3(home.x, me.Pawn.Hips.position.y + 2.6f, home.z), Quaternion.Euler(90f, 0f, 0f));
        }

        /// <summary>How far from him (level) his shield and its pieces are seen this frame, and the cut; how high the cut stands.</summary>
        static void Spread(Vector3 middle, ref float near, ref float far, ref float high)
        {
            float floor = SkillInkKit.FloorUnder(middle, 1.5f).y;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                bool cut = r.name == "King counter (cut)";
                if (!r.enabled || !cut && !r.name.Contains("shield)")) continue;
                foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    Vector3 at = r.transform.TransformPoint(v), d = at - middle;
                    d.y = 0f;
                    if (!cut) { near = Mathf.Max(near, d.magnitude); continue; }
                    far = Mathf.Max(far, d.magnitude);
                    high = Mathf.Max(high, at.y - floor);
                }
            }
        }

        static int Drawn()
        {
            int n = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.enabled && r.name.StartsWith("King counter")) n++;
            return n;
        }

        /// <summary>What the match's warm-up makes of it: no exception, its parts among them.</summary>
        IEnumerator Prewarm()
        {
            var made = new List<Object>();
            var names = new List<string>();
            var fx = FindFirstObjectByType<SwordFightSkillFx>();
            try { fx.PrewarmParts((m, mesh) => names.Add(m.name), made); }
            catch (Exception e) { Fail("the warm-up threw: " + e.Message, false); }
            foreach (var o in made) if (o != null) Destroy(o);
            Line($"미리 데우기: {names.FindAll(n => n.StartsWith("Sword counter ")).Count} looks of the counter");
            yield return null;
        }

        void Beside(Vector3 eye, Vector3 at, float fov)
        {
            Vector3 c = me.Pawn.Hips.position;
            Look(c + eye, c + at, fov);
        }
    }
}
