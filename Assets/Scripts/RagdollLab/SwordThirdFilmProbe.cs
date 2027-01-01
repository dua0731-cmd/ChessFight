using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using ChessFight.Network;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229): films the king's 왕명, the rook's 성채검, the bishop's 그림자 비숍 and the queen's 장미 사슬검 of the reworked version in the match scene
    /// (SwordThirdFilmCheck plays it alone, in batch mode on the test copy: Tools/Run-SwordThirdFilm.ps1). An ally, driven
    /// here (Scripted, so the match does not still it), uses the skill on enemies that stand still, once for each view (dust
    /// and mist face the camera they are made for, ViewOverride); twenty moments a skill and more go on a sheet a view,
    /// Logs/SwordThirdFilm/&lt;skill&gt;_player.png (from behind it, as its player sees it), &lt;skill&gt;_side.png and
    /// &lt;skill&gt;_close.png, four across, in time order. It also measures: where the king's sword, as drawn, came down against
    /// where the splits run from, whether each enemy lies on its front while he holds it, that an enemy gets up again after he is
    /// struck out of it, and where the queen's chain leaves the one it brought; how many the rook's sweep threw; that the bishop
    /// never leaves the board's outline and stands on it after. The bishop's _player sheet is the game's own camera on him.
    /// The knight's 달빛 행마: SwordThirdFilmProbe.Knight.cs. -thirdfilm rook,bishop: only those (bishop_f: his F, the X cut, filmed the same way: the silver the third skill is held to). Not a play test, not online.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed partial class SwordThirdFilmProbe : MonoBehaviour
    {
        public const string Folder = "Logs/SwordThirdFilm";
        public static bool Done { get; private set; }
        public static int Failures { get; private set; }

        static readonly FieldInfo RulesField = typeof(SwordFightMatch).GetField("rules", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>The frames' times (s after the press).</summary>
        static readonly float[] King =
        {
            .15f, .34f, .46f, .52f, .57f, .64f, .74f, .88f, 1.02f, 1.2f,
            1.38f, 1.5f, 1.6f, 1.67f, 1.74f, 1.86f, 1.94f, 2.04f, 2.2f, 2.55f,
        };
        static readonly float[] Queen =
        {
            .12f, .26f, .34f, .42f, .5f, .58f, .63f, .68f, .74f, .8f,
            .87f, .94f, 1.01f, 1.08f, 1.15f, 1.22f, 1.29f, 1.4f, 1.62f, 2f,
        };
        static readonly float[] Rook =
        {
            .14f, .26f, .34f, .39f, .43f, .50f, .55f, .62f, .67f, .75f, .81f, .88f, .93f, 1.00f,
            1.05f, 1.11f, 1.15f, 1.20f, 1.27f, 1.34f, 1.42f, 1.49f, 1.53f, 1.56f, 1.60f, 1.64f, 1.68f, 1.72f,
            1.76f, 1.82f, 1.90f, 2.00f, 2.12f, 2.28f, 2.50f, 2.80f,
        };
        /// <summary>The bishop: down (.5 s), across under the board, the click, the half second, up.</summary>
        static readonly float[] Bishop =
        {
            .08f, .18f, .26f, .33f, .40f, .47f, .53f, .58f, .66f, .78f, .92f, 1.06f, 1.20f, 1.34f,
            1.48f, 1.60f, 1.72f, 1.82f, 1.92f, 1.99f, 2.04f, 2.08f, 2.12f, 2.16f, 2.21f, 2.27f, 2.34f, 2.42f,
            2.52f, 2.62f, 2.74f, 2.88f, 3.05f, 3.3f, 3.7f, 4.2f,
        };
        /// <summary>Under it, from below and beside him: a turn all the way round, then hanging still, then up (his strokes, Swims).</summary>
        static readonly float[] BishopUnder =
        {
            .54f, .60f, .67f, .74f, .81f, .88f, .95f, 1.02f, 1.09f, 1.16f, 1.23f, 1.30f, 1.37f, 1.44f, 1.51f, 1.58f,
            1.65f, 1.72f, 1.79f, 1.86f, 2.0f, 2.2f, 2.4f, 2.6f, 2.8f, 3.0f, 3.08f, 3.14f, 3.2f, 3.3f, 3.4f, 3.5f, 3.6f, 3.7f, 3.8f, 3.9f, 4.0f, 4.2f, 4.5f,
        };
        /// <summary>The rook walking with it, his camera turning.</summary>
        static readonly float[] RookWalk =
        {
            .2f, .4f, .6f, .8f, 1.0f, 1.2f, 1.35f, 1.48f, 1.53f, 1.57f, 1.61f, 1.65f, 1.69f, 1.73f, 1.77f, 1.85f, 1.95f, 2.1f, 2.3f, 2.6f,
        };
        static readonly float[] BishopEdge = { .3f, .5f, .7f, 1f, 1.5f, 2.5f, 3.5f, 4.4f, 4.8f, 5f, 5.1f, 5.2f, 5.3f, 5.5f, 5.8f, 6.4f };
        /// <summary>His F: the draw, the throw, the crossing, the way back.</summary>
        static readonly float[] BishopF = { .2f, .45f, .6f, .7f, .78f, .85f, .92f, .98f, 1.04f, 1.1f, 1.16f, 1.22f, 1.28f, 1.36f, 1.5f, 1.7f };
        /// <summary>The frames a whole picture is kept of too (Bishop's, his own player's view).</summary>
        static readonly int[] Whole = { 5, 6, 7, 8, 10, 14, 17, 18, 19, 20, 21, 22, 23, 24 };
        const int TileW = 640, TileH = 360, Across = 4;
        /// <summary>("under" is asked for by itself only.)</summary>
        static readonly string[] Views = { "player", "side", "close", "under" };

        readonly StringBuilder report = new StringBuilder();
        readonly List<SwordFightPawn> foes = new List<SwordFightPawn>();
        readonly List<SfFxEvent> moments = new List<SfFxEvent>();
        SwordFightGame game;
        SwordFightPawn hero, me;
        Camera shooter;
        Texture2D sheet;
        int view;
        PropertyInfo drawnTip;
        string folder;
        float top, pressedAt = -1f;
        float[] times;
        int next;
        Vector3 spot;

        void Start()
        {
            Done = false;
            Failures = 0;
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Folder));
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.GetFiles(folder, "*.png")) File.Delete(old);
            SwordFightSkills.Fx += OnFx;
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            SwordFightSkills.Fx -= OnFx;
            if (SwordFightSkillFx.ViewOverride == shooter) SwordFightSkillFx.ViewOverride = null;
            if (sheet != null) Destroy(sheet);
            if (reader != null) Destroy(reader);
        }

        void OnFx(SfFxEvent e)
        {
            moments.Add(e);
            if (e.by != null && e.by.Fighter == hero && e.kind == SfFxKind.KingDecreeStrike) { blow = e.at; blowAt = Time.time; }
        }

        Vector3 blow;
        float blowAt = -1f;

        /// <summary>The sword's point as it is drawn this frame, against where the splits run from.</summary>
        void MeasureBlow()
        {
            if (drawnTip == null) drawnTip = typeof(SwordFightPawn).GetProperty("DrawnTip", BindingFlags.Instance | BindingFlags.NonPublic);
            if (drawnTip == null || !(drawnTip.GetValue(hero) is Vector3 tip)) return;
            float t = Time.time - pressedAt;
            if (t < .36f || t > .8f) return;
            Vector3 at = blowAt >= 0f ? blow : hero.Skills.KingBlowAt;
            Vector3 ahead = hero.Skills.ThirdDir, off = tip - at;
            Vector3 cut = hero.SwordBody.transform.position + hero.SwordBody.transform.forward * .88f - at;
            Line($"  {t:0.000} s{(blowAt >= 0f ? " (struck)" : "")}: the drawn point {tip.y - top:0.00} m over the floor, {Vector3.Dot(off, ahead):0.00} m past the splits' start and {Vector3.Dot(off, Vector3.Cross(Vector3.up, ahead)):0.00} m right of it; the cut's own line {cut.y + at.y - top:0.00} m up, {Vector3.Dot(cut, ahead):0.00} m past");
        }

        void FixedUpdate()
        {
            if (hero != null)
            {
                var input = new PawnInput { aim = Vector3.forward, ability2 = true };
                if (pressedAt >= 0f && times == Bishop && foes.Count > 0)
                {
                    // To the first enemy's feet, and the click there.
                    Vector3 to = foes[0].Pawn.Hips.position - hero.Pawn.Hips.position;
                    to.y = 0f;
                    input.move = Vector3.ClampMagnitude(to * 1.5f, 1f);
                    input.shove = hero.Skills.ShadeBelow && to.magnitude < .35f && Time.time - pressedAt > 1.4f;
                }
                if (pressedAt >= 0f && times == BishopEdge && (hero.Skills.ThirdStage == SfThird.Windup || hero.Skills.ShadeBelow)) input.move = input.aim = Vector3.right;   // out over the edge, and no click
                if (pressedAt >= 0f && times == BishopUnder)
                {
                    float t = Time.time - pressedAt;
                    if (t < 1.9f) input.move = Quaternion.AngleAxis(Mathf.Max(0f, t - .9f) * 330f, Vector3.up) * Vector3.forward;
                    input.shove = t > 2.5f && t < 2.55f;
                }
                if (pressedAt >= 0f && times == RookWalk)
                {
                    // Ahead and to his left, his camera swinging to his right.
                    input.move = new Vector3(-.5f, 0f, .85f);
                    input.aim = Quaternion.AngleAxis(50f * Mathf.Clamp01((Time.time - pressedAt) / .8f), Vector3.up) * Vector3.forward;
                }
                if (times == BishopSlide) input.aim = slideAim;
                hero.SetInput(input);
                if (pressedAt >= 0f && times == RookWalk) WatchRook();
                if (pressedAt >= 0f && (times == Bishop || times == BishopUnder)) WatchSwim();
                if (pressedAt >= 0f && (times == Bishop || times == BishopEdge)) WatchBishop();
            }
            foreach (var f in foes) if (f != null) f.SetInput(pressedAt >= 0f && times == Knight && f == runner ? KnightRunner() : new PawnInput { aim = Vector3.back, ability2 = true });
        }

        // The rook's walk: how far to the sweep's start and through it, and how far off its own half circle he faced.
        float walked, sweptOver, faceOff;
        Vector3 rookAt;

        void WatchRook()
        {
            Vector3 at = hero.Pawn.Hips.position;
            at.y = 0f;
            var stage = hero.Skills.ThirdStage;
            if (stage == SfThird.Windup) walked += (at - rookAt).magnitude;
            if (stage == SfThird.Active) sweptOver += (at - rookAt).magnitude;
            if (stage == SfThird.Windup || stage == SfThird.Active) faceOff = Mathf.Max(faceOff, Vector3.Angle(hero.Pawn.Facing, hero.Skills.ThirdDir));
            rookAt = at;
        }

        // The bishop's limbs under the board (in the body they hang on), and his leap.
        Vector3 armLow, armHigh;
        float kickLow, kickHigh, highest, aloft;

        void WatchSwim()
        {
            var b = hero.Pawn.bodies;
            if (hero.Skills.ShadeLeft > 0f && Time.time - pressedAt > .8f)
            {
                Vector3 arm = Quaternion.Inverse(b[(int)BodyId.Chest].rotation) * (b[(int)BodyId.HandL].position - b[(int)BodyId.ArmL].position).normalized;
                armLow = Vector3.Min(armLow, arm);
                armHigh = Vector3.Max(armHigh, arm);
                float kick = (Quaternion.Inverse(b[0].rotation) * (b[(int)BodyId.FootL].position - b[(int)BodyId.FootR].position)).z;
                kickLow = Mathf.Min(kickLow, kick);
                kickHigh = Mathf.Max(kickHigh, kick);
            }
            if (hero.Skills.ThirdDetail == SwordFightSkills.ThirdRiseText)
            {
                float up = b[0].position.y - top - hero.Pawn.standHeight;
                highest = Mathf.Max(highest, up);
                if (up > .15f) aloft += Time.fixedDeltaTime;
            }
        }

        void SwimClear() { armLow = Vector3.one * 9f; armHigh = Vector3.one * -9f; kickLow = 9f; kickHigh = -9f; highest = aloft = 0f; }

        float fell, outside, travelled;
        Vector3 wasAt;

        /// <summary>He is never knocked loose on the way and never past the board's outline.</summary>
        void WatchBishop()
        {
            Vector3 at = hero.Pawn.Hips.position;
            if (hero.Pawn.State != PawnState.Active) fell += Time.fixedDeltaTime;
            var floor = SwordFightEdgeFloor.Current;
            if (floor != null && floor.Found)
            {
                var a = floor.Area;
                outside = Mathf.Max(outside, Mathf.Max(Mathf.Max(a.xMin - at.x, at.x - a.xMax), Mathf.Max(a.yMin - at.z, at.z - a.yMax)));
            }
            if (hero.Skills.ShadeBelow) travelled += new Vector2(at.x - wasAt.x, at.z - wasAt.z).magnitude;
            wasAt = at;
        }

        void LateUpdate()
        {
            if (pressedAt < 0f || times == null) return;
            if (times == King && view == 0) MeasureBlow();
            Vector3 mid = spot + new Vector3(0f, 0f, times == Queen ? 2.4f : .3f), eye, look;
            float fov = 50f;
            if (times == Rook && view > 0)
            {
                // From behind his left shoulder, and from ahead of him.
                eye = spot + (view == 1 ? new Vector3(-4.9f, 2.3f, -2.7f) : new Vector3(1.9f, 2.0f, 6.4f));
                look = spot + (view == 1 ? new Vector3(.2f, 1.25f, 1.5f) : new Vector3(.1f, 1.45f, .9f));
                fov = view == 1 ? 56f : 52f;
            }
            else if (times == RookWalk)
            {
                eye = view == 0 ? hero.Pawn.Hips.position + new Vector3(.6f, 2.2f, -4.6f) : spot + new Vector3(-1f, 7.5f, -2.5f);
                look = view == 0 ? hero.Pawn.Hips.position + new Vector3(0f, .4f, 1.5f) : spot + new Vector3(-.8f, 0f, 2.6f);
                fov = view == 0 ? 60f : 64f;
            }
            else if (times == BishopUnder)
            {
                // Below him and to his left, going with him; then the spot, from over the board.
                bool over = hero.Pawn.Hips.position.y > top - 0.3f;
                Vector3 at = hero.Pawn.Hips.position;
                eye = over ? new Vector3(at.x, top, at.z) + new Vector3(-3.2f, 1.5f, -3.4f) : at + new Vector3(-1.7f, -1.15f, -1.2f);
                look = over ? new Vector3(at.x, top + 1.5f, at.z) : at;
                fov = 58f;
            }
            else if (times == Bishop && view == 0 && game.CameraRig != null)
            {
                // The game's own camera, following him: what his player sees.
                var cam = game.CameraRig.Cam;
                eye = cam.transform.position; look = eye + cam.transform.forward; fov = cam.fieldOfView;
            }
            else if (times == Bishop && view == 1) { eye = spot + new Vector3(-5.6f, 2.5f, .6f); look = spot + new Vector3(0f, .35f, 2.9f); fov = 62f; }
            else if (times == Bishop)
            {
                // Close: where he goes down, then where he comes up.
                Vector3 at = Time.time - pressedAt < 1f ? spot : spot + new Vector3(.2f, 0f, 6f);
                eye = at + new Vector3(-1.7f, 1.5f, -3.1f); look = at + new Vector3(0f, .75f, 0f); fov = 52f;
            }
            else if (times == Knight) { eye = look = spot; KnightEye(ref eye, ref look, ref fov); KnightLook(); }
            else if (times == BishopSlide) { eye = look = spot; BishopSlideEye(ref eye, ref look, ref fov); }
            else if (times == BishopThrow) { eye = look = spot; BishopThrowEye(ref eye, ref look, ref fov); }
            else if (times == BishopEdge) { eye = spot + new Vector3(-2.2f, 3.2f, -4.8f); look = spot + new Vector3(.4f, 0f, 0f); fov = 60f; }
            else if (view == 0) { eye = spot + new Vector3(.55f, 2.35f, -3.6f); look = mid + new Vector3(0f, .55f, .6f); fov = 58f; }
            else if (view == 1)
            {
                eye = mid + (times == Queen ? new Vector3(-3.9f, 1.7f, -.5f) : new Vector3(-3.7f, 2.2f, 2.9f));
                look = mid + new Vector3(0f, times == Queen ? .5f : .35f, .1f);
            }
            else if (times == Queen)
            {
                Vector3 at = (hero.Skills.ThirdTarget != null ? hero.Skills.ThirdTarget : foes[0].Pawn).Hips.position;
                eye = at + new Vector3(-1.35f, .75f, -1.05f);
                look = at + new Vector3(0f, .05f, -.1f);
            }
            else { eye = spot + new Vector3(-1.9f, 1.25f, 1.75f); look = spot + new Vector3(.05f, .4f, .55f); }
            shooter.fieldOfView = fov;
            shooter.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            if (next >= times.Length || Time.time - pressedAt < times[next]) return;
            Shoot(next);
            if (times == Bishop && view == 0 && Array.IndexOf(Whole, next) >= 0) ShootWhole(next);
            if (times == Knight && Array.IndexOf(KnightWhole, next) >= 0) KnightPicture(next);
            CountBroken(next);
            next++;
        }

        IEnumerator Run()
        {
            Line("# R1229 third skills film (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")");
            float until = Time.realtimeSinceStartup + 40f;
            while ((game = FindFirstObjectByType<SwordFightGame>()) == null || game.Match == null || game.Local == null || game.Fighters.Count < 4)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the match scene never started with four fighters"); yield break; }
                yield return null;
            }
            game.Match.SetVariant(SwordVariant.Trio);
            game.ResetRound();
            yield return null;
            me = game.Local;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f == me) continue;
                if (f.Pawn.Team == me.Pawn.Team) { if (hero == null) hero = f; }
                else foes.Add(f);
                f.Scripted = true;
            }
            if (hero == null || foes.Count == 0) { Fail("an ally to use it and an enemy to take it"); yield break; }
            until = Time.realtimeSinceStartup + 40f;
            while (!(RulesField != null && RulesField.GetValue(game.Match) is SwordMatchRules rules && rules.Phase == SwordPhase.Playing) || SwordFightGame.InputLocked)
            {
                if (Time.realtimeSinceStartup > until) { Fail("the match never reached play"); yield break; }
                yield return null;
            }
            var floor = SwordFightEdgeFloor.Current;
            top = floor != null && floor.Found ? floor.Top : 0f;
            Line($"Playing ({game.Match.Variant}, third skills {(SwordReworkNow.Has(SwordFeature.Third) ? "on" : "OFF")}). Floor top {top:0.00} m, {foes.Count} enemies.");
            if (!SwordReworkNow.Has(SwordFeature.Third)) { Fail("the version has no third skills"); yield break; }
            MakeShooter();
            SwordFightSkillFx.ViewOverride = shooter;
            // -thirdfilm rook,king: only those (Run-SwordThirdFilm.ps1 -Only).
            string only = "";
            var given = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < given.Length; i++) if (given[i] == "-thirdfilm") only = given[i + 1].ToLowerInvariant();
            bool Wanted(string skill) => only.Length == 0 || Array.IndexOf(only.Split(','), skill) >= 0;
            if (Wanted("king")) yield return FilmKing();
            if (Wanted("queen")) yield return FilmQueen();
            if (Wanted("rook")) yield return FilmRook();
            // (steady steps: a whole picture takes longer to write than a frame lasts)
            if (Wanted("bishop")) { Time.captureFramerate = 60; yield return FilmBishop(); Time.captureFramerate = 0; }
            if (only.Length > 0 && Wanted("bishop_f"))
                yield return Film(BishopF, "bishop_f", () => Ready(PieceKind.Bishop, new Vector3(0f, top, -2.6f), new[] { new Vector3(.1f, 0f, 4f), new Vector3(-.7f, 0f, 4.4f), new Vector3(3.2f, 0f, 3.6f) }), null, 0);
            if (only.Length > 0 && Wanted("bishop_throw")) { Time.captureFramerate = 60; yield return FilmBishopThrow(); Time.captureFramerate = 0; }
            if (only.Length > 0 && Wanted("bishop_slide")) { Time.captureFramerate = 60; yield return FilmBishopSlide(); Time.captureFramerate = 0; }
            if (Wanted("knight")) { Time.captureFramerate = 60; yield return FilmKnight(); Time.captureFramerate = 0; }
            if (only.Length > 0 && Wanted("knight_f"))
                yield return Film(KnightF, "knight_f", () => Ready(PieceKind.Knight, new Vector3(0f, top, -2.6f), new[] { new Vector3(.1f, 0f, 2.6f), new Vector3(1.6f, 0f, 2.6f), new Vector3(-1.6f, 0f, 2.6f) }), null, 0);
            Check(brokenPixels == 0, $"no broken pixel for the bloom to spread ({brokenPixels} in {brokenFrames} frames; brightest {brightest:0.0})");
            Finish();
        }

        IEnumerator FilmRook()
        {
            var stand = new[] { new Vector3(1.9f, 0f, 2.3f), new Vector3(-.2f, 0f, 3.6f), new Vector3(-2.3f, 0f, 1.7f) };
            yield return Film(Rook, "rook", () => Ready(PieceKind.Rook, new Vector3(0f, top, -2.2f), stand), null);
            Check(Count(SfFxKind.RookKeepSweep) == 1, "성채검: swept once");
            Check(Count(SfFxKind.RookKeepHit) == Mathf.Min(stand.Length, foes.Count), $"성채검: threw {Count(SfFxKind.RookKeepHit)} of the {Mathf.Min(stand.Length, foes.Count)} in the half circle");
            // Struck while it is being built: it blows apart.
            yield return Film(RookOff, "rook_off", () => Ready(PieceKind.Rook, new Vector3(0f, top, -2.2f), stand), RookStruck, 0);
            Check(Count(SfFxKind.RookKeepSweep) == 0, "성채검: struck out of it, no sweep");
            // Walking with it all the way, once from behind him and once from over the board (the groove stays where it was cut).
            for (int v = 0; v < 2; v++)
            {
                yield return Film(RookWalk, "rook_walk", () => RookReady(stand), null, v);
                float most = SwordFightSkills.Third.rookWalk * hero.Pawn.P.moveSpeed * hero.Pawn.PieceStats.Move;
                Line($"  walked {walked:0.00} m while it was built, {sweptOver:0.00} m in the sweep ({most:0.00} m/s at most); faced at most {faceOff:0} degrees off its half circle");
                Check(walked > 2f && walked < most * SwordFightSkills.Third.rookWindup * 1.1f, $"성채검: he walks as it is built ({walked:0.00} m)");
                Check(sweptOver > .25f, $"성채검: and as he sweeps ({sweptOver:0.00} m)");
                Check(faceOff < 12f, $"성채검: he faces his half circle whichever way he walks ({faceOff:0} degrees)");
                Check(Count(SfFxKind.RookKeepSweep) == 1 && Count(SfFxKind.RookKeepHit) >= 1, $"성채검: walking, swept once and threw {Count(SfFxKind.RookKeepHit)}");
            }
        }

        IEnumerator RookReady(Vector3[] stand)
        {
            yield return Ready(PieceKind.Rook, new Vector3(0f, top, -3.4f), new[] { stand[0] + Vector3.forward * 1.6f, stand[1] + Vector3.forward * 1.6f, stand[2] + Vector3.forward * 1.2f });
            walked = sweptOver = faceOff = 0f;
            rookAt = hero.Pawn.Hips.position;
            rookAt.y = 0f;
        }

        IEnumerator Confirm()
        {
            yield return Wait(.3f);
            hero.Skills.Confirm();
        }

        IEnumerator FilmBishop()
        {
            var fx = FindFirstObjectByType<SwordFightSkillFx>();
            var stand = new[] { new Vector3(.2f, 0f, 6f), new Vector3(-.75f, 0f, 6.5f), new Vector3(3.2f, 0f, 3.6f) };
            var rig = game.CameraRig;
            // The match points the camera at this PC's own player again every LateUpdate (order -90): this one puts it on the bishop
            // after that and before the camera moves (150).
            var follow = gameObject.AddComponent<FollowHero>();
            follow.rig = rig;
            fx.ViewerOverride = () => hero.Pawn;
            IEnumerator Set(Vector3 at, Vector3[] enemies)
            {
                yield return Ready(PieceKind.Bishop, at, enemies);
                follow.who = hero.Pawn;
                yield return null;   // the camera cuts to him and takes his heading; then it is turned to the enemies
                if (rig != null) { rig.yaw = 0f; rig.pitch = 18f; }
                yield return Wait(.3f);
                fell = outside = travelled = 0f;
                SwimClear();
                outside = -99f;
                wasAt = hero.Pawn.Hips.position;
            }
            SwordFightSkillFx.ShadeThroughFilm = true;
            // Once unfilmed: what the first use of all has to make ready would fall into the film.
            yield return Set(new Vector3(0f, top, -2.6f), stand);
            hero.Skills.PressThird();
            yield return Wait(1f);
            hero.Skills.PressThird();   // up again at once
            yield return Wait(2f);
            Line("bishop: used once before the film");
            yield return Film(Bishop, "bishop", () => Set(new Vector3(0f, top, -2.6f), stand), null, 0);
            SwordFightSkillFx.ShadeThroughFilm = false;
            BishopCheck("from mid board", 4f);
            Check(colourMost >= 0f && colourMost < .22f, $"그림자 비숍: his screen under the board is his own silver ({colourMost:0.00} at most between its channels)");
            Check(Count(SfFxKind.BishopShadeRise) == 1 && Count(SfFxKind.BishopShadeHit) == 2, $"그림자 비숍: rose once, threw {Count(SfFxKind.BishopShadeHit)} of the 2 in its reach");
            yield return Film(Bishop, "bishop", () => Set(new Vector3(0f, top, -2.6f), stand), null, 1);
            yield return Film(Bishop, "bishop", () => Set(new Vector3(0f, top, -2.6f), stand), null, 2);
            // Round under the board and still, from below: how he moves himself.
            yield return Film(BishopUnder, "bishop", () => Set(new Vector3(0f, top, -3f), new[] { new Vector3(5f, 0f, 6f), new Vector3(6f, 0f, 6f), new Vector3(7f, 0f, 6f) }), null, 3);
            Vector3 arm = armHigh - armLow;
            Check(arm.y > 1.1f, $"그림자 비숍: his free arm reaches ahead and pulls to his side ({arm.x:0.00}, {arm.y:0.00}, {arm.z:0.00})");
            Check(kickHigh - kickLow > .2f, $"그림자 비숍: his legs beat ({kickHigh - kickLow:0.00} m between the feet's furthest)");
            Check(highest > 2f && highest < 2.6f, $"그림자 비숍: leapt {highest:0.00} m");
            Check(aloft > .72f && aloft < .95f, $"그림자 비숍: {aloft:0.00} s in the air");
            // At the lip, pushing out over it all the while, and never clicking.
            var a = SwordFightEdgeFloor.Current.Area;
            yield return Film(BishopEdge, "bishop_edge", () => Set(new Vector3(a.xMax - .45f, top, .6f), new[] { new Vector3(-6f, 0f, 3f), new Vector3(-7f, 0f, 2f), new Vector3(-6f, 0f, -4f) }), null, 1);
            BishopCheck("at the lip, no click", 0f);
            Check(Count(SfFxKind.BishopShadeRise) == 1, "그림자 비숍: comes up by himself when his time is out");
            fx.ViewerOverride = null;
            Destroy(follow);
        }

        [DefaultExecutionOrder(0)]
        sealed class FollowHero : MonoBehaviour
        {
            public LabCamera rig;
            public RagdollPawn who;
            void LateUpdate() { if (rig != null && who != null) rig.soloTarget = who; }
        }

        void BishopCheck(string where, float least)
        {
            Vector3 at = hero.Pawn.Hips.position;
            Check(fell <= 0f, $"그림자 비숍 ({where}): on his feet all the way (down {fell:0.00} s)");
            Check(outside < 0f, $"그림자 비숍 ({where}): never past the board's outline (nearest {-outside:0.00} m inside it)");
            Check(hero.Pawn.State == PawnState.Active && at.y > top + hero.Pawn.standHeight * .7f, $"그림자 비숍 ({where}): stands on the board after it ({at.y - top:0.00} m up)");
            Check(travelled >= least, $"그림자 비숍 ({where}): went {travelled:0.0} m under it");
        }

        static readonly float[] RookOff = { .5f, .8f, .92f, .98f, 1.04f, 1.1f, 1.18f, 1.28f, 1.4f, 1.6f, 1.8f, 2.1f };

        IEnumerator RookStruck()
        {
            while (Time.time - pressedAt < .95f) yield return new WaitForFixedUpdate();
            SwordFightPawn.Down(hero.Pawn, Vector3.back * 4f, .65f, 0f, true, default, null);
        }

        IEnumerator FilmKing()
        {
            float until = Time.time;

            // ---------------- the king
            yield return Film(King, "king", () => Ready(PieceKind.King, new Vector3(0f, top, -1f), new[] { new Vector3(-.35f, 0f, 1.9f), new Vector3(1.75f, 0f, .7f), new Vector3(-1.6f, 0f, -.7f), new Vector3(.5f, 0f, 2.75f) }), KingCheck);
            int downs = Count(SfFxKind.KingDecreeDown), cut = Count(SfFxKind.KingDecreeHit);
            Check(Count(SfFxKind.KingDecreeStrike) == 1 && Count(SfFxKind.KingDecreePlant) == 1 && Count(SfFxKind.KingDecreeSpin) == 1, "왕명: struck, driven in, turned - once each");
            Check(downs == Mathf.Min(4, foes.Count), $"왕명: brought down {downs} of the {Mathf.Min(4, foes.Count)} in the circle");
            Check(cut >= 1, $"왕명: the turn threw {cut}");

            // ---------------- the king, struck while he holds them down
            yield return Ready(PieceKind.King, new Vector3(0f, top, -1f), new[] { new Vector3(-.35f, 0f, 1.7f), new Vector3(1.6f, 0f, .7f) });
            moments.Clear();
            hero.Skills.PressThird();
            while (Count(SfFxKind.KingDecreeDown) < Mathf.Min(2, foes.Count) && Time.time < until + 200f && hero.Skills.ThirdStage != SfThird.None) yield return new WaitForFixedUpdate();
            SwordFightPawn.Down(hero.Pawn, Vector3.back * 4f, .65f, 0f, true, default, null);
            float struck = Time.time;
            yield return Wait(.1f);
            Check(hero.Skills.ThirdStage == SfThird.None, "왕명: a blow on him ends it");
            float up = -1f;
            while (Time.time - struck < 3f)
            {
                bool all = true;
                for (int i = 0; i < Mathf.Min(2, foes.Count); i++) all &= foes[i].Pawn.State == PawnState.Active;
                if (all) { up = Time.time - struck; break; }
                yield return new WaitForFixedUpdate();
            }
            Check(up > 0f && Count(SfFxKind.KingDecreePlant) == 0, $"왕명: called off, the ones it held were on their feet {up:0.00} s later");

        }

        IEnumerator FilmQueen()
        {
            yield return Film(Queen, "queen", () => Ready(PieceKind.Queen, new Vector3(0f, top, -2.6f), new[] { new Vector3(.12f, 0f, 5f), new Vector3(3f, 0f, 4.2f) }), QueenCheck);
            Check(Count(SfFxKind.QueenChainCatch) == 1 && Count(SfFxKind.QueenChainHit) == 1, "장미 사슬검: caught one and floored it before her");

            // ---------------- the queen, missing
            yield return Film(Queen, "queen_miss", () => Ready(PieceKind.Queen, new Vector3(0f, top, -2.6f), new[] { new Vector3(2.2f, 0f, 4f), new Vector3(3f, 0f, 5f) }), null, 1);
            Check(Count(SfFxKind.QueenChainMiss) == 1 && Count(SfFxKind.QueenChainCatch) == 0, "장미 사슬검: a miss catches no one");
        }

        int Count(SfFxKind kind) => moments.FindAll(m => m.kind == kind && m.by != null && m.by.Fighter == hero).Count;

        IEnumerator Ready(PieceKind piece, Vector3 at, Vector3[] enemies)
        {
            game.PieceRequest?.Invoke(hero.Id, piece);
            yield return Wait(.4f);
            spot = at;
            Place(hero, spot, Vector3.forward);
            for (int i = 0; i < foes.Count; i++)
                Place(foes[i], i < enemies.Length ? spot + enemies[i] : new Vector3(7f - i, top, 8f), Vector3.back);
            Place(me, new Vector3(-8f, top, -8f), Vector3.forward);
            yield return Wait(.9f);
            foreach (var f in foes) f.EndProtection();
        }

        /// <summary>The skill once for each view; what it did is checked at the last.</summary>
        IEnumerator Film(float[] when, string name, Func<IEnumerator> ready, Func<IEnumerator> check, int only = -1)
        {
            for (int v = 0; v < Views.Length; v++)
            {
                if (only >= 0 ? v != only : v == 3) continue;
                bool last = only >= 0 || v == 2;
                yield return ready();
                moments.Clear();
                if (sheet != null) Destroy(sheet);
                sheet = Sheet(when.Length);
                next = 0;
                view = v;
                times = when;
                blowAt = -1f;
                pressedAt = Time.time;
                Line(name + " (" + Views[v] + "):");
                if (when == BishopF || when == BishopThrow || when == KnightF) { hero.Skills.PressKey(); StartCoroutine(Confirm()); }
                else hero.Skills.PressThird();
                if (check != null && last) StartCoroutine(check());
                float until = Time.time + 8f;
                while (next < times.Length && Time.time < until) yield return null;
                pressedAt = -1f;
                File.WriteAllBytes(Path.Combine(folder, name + "_" + Views[v] + ".png"), sheet.EncodeToPNG());
                yield return Wait(last ? 1f : .6f);
            }
        }

        /// <summary>Just before the sword goes in again, and before the turn: how each enemy in the circle lies.</summary>
        IEnumerator KingCheck()
        {
            var T = SwordFightSkills.Third;
            foreach (float at in new[] { T.kingSplit + .2f, T.KingPlantAt, T.KingSpinAt - .04f })
            {
                float when = pressedAt + T.kingWindup + at;
                while (Time.time < when) yield return new WaitForFixedUpdate();
                for (int i = 0; i < Mathf.Min(4, foes.Count); i++)
                {
                    var p = foes[i].Pawn;
                    float front = -Vector3.Dot(p.bodies[0].rotation * Vector3.forward, Vector3.up), chest = -Vector3.Dot(p.bodies[1].rotation * Vector3.forward, Vector3.up);
                    Vector3 toKing = hero.Pawn.Hips.position - p.Hips.position;
                    toKing.y = 0f;
                    float head = Vector3.Dot((p.bodies[0].rotation * Vector3.up), toKing.normalized);
                    bool flat = p.State == PawnState.Ragdoll && front > .7f && p.Hips.position.y - top < .5f;
                    string line = $"  {at:0.00} s after the blow, enemy {i + 1}: {p.State}, face down {front:0.00} (chest {chest:0.00}), head toward him {head:0.00}, hips {p.Hips.position.y - top:0.00} m up";
                    if (at > T.kingSplit + .3f) Check(flat, line.TrimStart()); else Line(line);
                }
            }
        }

        IEnumerator QueenCheck()
        {
            RagdollPawn held = null;
            float turned = 0f, was = 0f, highest = 0f, fastest = 0f;
            float until = Time.time + 3f;
            while (Time.time < until && Count(SfFxKind.QueenChainHit) == 0)
            {
                if (hero.Skills.ThirdTarget != null && hero.Skills.ThirdDetail == SwordFightSkills.ThirdPullText)
                {
                    var p = hero.Skills.ThirdTarget;
                    Vector3 f = p.bodies[0].rotation * Vector3.forward;
                    float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                    if (held == null) was = yaw;
                    held = p;
                    turned += Mathf.DeltaAngle(was, yaw);
                    was = yaw;
                    highest = Mathf.Max(highest, p.Hips.position.y - top);
                    fastest = Mathf.Max(fastest, p.Hips.linearVelocity.magnitude);
                }
                yield return new WaitForFixedUpdate();
            }
            if (held == null) { Fail("장미 사슬검: no one was wound in it"); yield break; }
            Vector3 gap = held.Hips.position - hero.Pawn.Hips.position;
            gap.y = 0f;
            Line($"  the piece in it turned {turned:0} degrees, its hips at most {highest:0.00} m up, {fastest:0.0} m/s at most, let go {gap.magnitude:0.00} m from her");
            Check(turned > 300f, $"장미 사슬검: it turns with the chain ({turned:0} degrees)");
            Check(gap.magnitude > 1f && gap.magnitude < 2.1f, $"장미 사슬검: brought to {gap.magnitude:0.00} m before her");
            yield return Wait(1.6f);
            Check(held.State == PawnState.Active, $"장미 사슬검: up again afterwards ({held.State})");
        }

        void Place(SwordFightPawn f, Vector3 at, Vector3 facing)
        {
            f.Respawn(at, facing, true);
            f.EndProtection();
            f.Skills?.EndCooldowns();
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return new WaitForFixedUpdate();
        }

        void MakeShooter()
        {
            var main = Camera.main;
            shooter = new GameObject("R1229 third film camera").AddComponent<Camera>();
            if (main != null) shooter.CopyFrom(main);
            shooter.enabled = false;
            shooter.targetTexture = null;
            shooter.allowHDR = true;
            shooter.nearClipPlane = .05f;
            shooter.farClipPlane = 200f;
#if CF_URP
            var data = shooter.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            if (main != null)
            {
                var from = main.GetUniversalAdditionalCameraData();
                data.volumeLayerMask = from.volumeLayerMask;
                data.antialiasing = from.antialiasing;
                data.renderShadows = from.renderShadows;
            }
#endif
        }

        // Before the bloom, a full HD picture read as floats: a pixel that is no number any more (NaN, infinity) is what the
        // bloom spreads over the screen as white (PITFALLS 247), and an 8-bit picture does not show it.
        const int ReadW = 1920, ReadH = 1080;
        const float Broken = 65500f;
        int brokenPixels, brokenFrames;
        float brightest;
        Texture2D reader;

        void CountBroken(int slot)
        {
            var rt = RenderTexture.GetTemporary(ReadW, ReadH, 24, RenderTextureFormat.ARGBFloat);
            var was = RenderTexture.active;
            try
            {
#if CF_URP
                shooter.GetUniversalAdditionalCameraData().renderPostProcessing = false;
#endif
                shooter.targetTexture = rt;
                shooter.Render();
                RenderTexture.active = rt;
                if (reader == null) reader = new Texture2D(ReadW, ReadH, TextureFormat.RGBAFloat, false, true);
                reader.ReadPixels(new Rect(0, 0, ReadW, ReadH), 0, 0, false);
                var px = reader.GetRawTextureData<Vector4>();
                int bad = 0, hot = 0;
                float top = 0f;
                for (int i = 0; i < px.Length; i++)
                {
                    Vector4 c = px[i];
                    float v = Mathf.Max(c.x, Mathf.Max(c.y, c.z));
                    if (!(v < Broken) || !(c.x + c.y + c.z < 3f * Broken)) { bad++; continue; }
                    if (v > 1.5f) hot++;
                    if (v > top) top = v;
                }
                brokenPixels += bad;
                if (bad > 0) brokenFrames++;
                brightest = Mathf.Max(brightest, top);
                Line($"  frame {slot} ({times[slot]:0.00} s): {bad} broken pixels, brightest {top:0.0}, {100f * hot / px.Length:0.0} % over 1.5");
            }
            finally
            {
#if CF_URP
                shooter.GetUniversalAdditionalCameraData().renderPostProcessing = true;
#endif
                shooter.targetTexture = null;
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static Texture2D Sheet(int frames)
        {
            var t = new Texture2D(TileW * Across, TileH * ((frames + Across - 1) / Across), TextureFormat.RGB24, false);
            t.SetPixels32(new Color32[t.width * t.height]);
            return t;
        }

        void Shoot(int slot)
        {
            if (shooter == null) return;
            var rt = RenderTexture.GetTemporary(TileW, TileH, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            try
            {
                shooter.targetTexture = rt;
                shooter.Render();
                RenderTexture.active = rt;
                int x = slot % Across, y = slot / Across, rows = sheet.height / TileH;
                sheet.ReadPixels(new Rect(0, 0, TileW, TileH), x * TileW, (rows - 1 - y) * TileH, false);
            }
            catch (Exception e) { Line("(frame " + slot + " not taken: " + e.Message + ")"); }
            finally
            {
                shooter.targetTexture = null;
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>The most the channels of a picture under the board are apart, over the whole of it (0: grey, 1: one colour
        /// alone; his silver under the room's blue light 0.16, the green goggles it had first 0.33).</summary>
        float colourMost = -1f;

        void ShootWhole(int slot)
        {
            const int W = 1280, H = 720;
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            var whole = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                shooter.targetTexture = rt;
                shooter.Render();
                RenderTexture.active = rt;
                whole.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
                File.WriteAllBytes(Path.Combine(folder, $"bishop_whole_{slot:00}.png"), whole.EncodeToPNG());
                if (hero.Skills.ShadeBelow)
                {
                    double r = 0, g = 0, b = 0;
                    foreach (var c in whole.GetPixels32()) { r += c.r; g += c.g; b += c.b; }
                    double most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b));
                    if (most > 4.0 * W * H) colourMost = Mathf.Max(colourMost, (float)((most - least) / Math.Max(1.0, most)));
                }
            }
            finally
            {
                shooter.targetTexture = null;
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(whole);
            }
        }

        void Check(bool ok, string what)
        {
            if (!ok) Failures++;
            Line((ok ? "OK   " : "FAIL ") + what);
        }

        void Fail(string what)
        {
            Failures++;
            Line("FAIL " + what);
            Finish();
        }

        void Line(string text)
        {
            report.AppendLine(text);
            Debug.Log("[SwordThirdFilm] " + text);
        }

        void Finish()
        {
            Line($"\nRESULT {Failures} failed. Sheets: {folder}");
            try { File.WriteAllText(Path.Combine(folder, "report.txt"), report.ToString(), new UTF8Encoding(false)); }
            catch (Exception e) { Debug.LogError("[SwordThirdFilm] report not written: " + e.Message); }
            Done = true;
        }
    }
}
