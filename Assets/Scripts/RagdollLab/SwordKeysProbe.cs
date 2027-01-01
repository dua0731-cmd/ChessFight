using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229; the user: "킹은 왕의 귀환이 우클릭. 왕의 반격 f 왕명 e키 ... 비숍 대각선 미끄럼틀을 ... 판 전체에서도 ... 스킬 UI 배치가 다
    /// 뒤죽박죽이니까 딱딱 맞춰서 정리해"): in the skill test scene, presses each piece's keys as a player's come in (PressKey, PressE,
    /// CancelAim: the right click) and says which skill each started, slides the bishop from the board's middle, and keeps a
    /// picture of the skill tiles of every piece (Logs/SwordKeys/dock.png, a row a piece: ready, then after use; the last
    /// rows the black king's and queen's). SwordKeysCheck plays it, Tools/Run-SwordKeys.ps1 on the test copy
    /// - with a window: the tiles are IMGUI, drawn into a game view only. Not a play test, not online.
    /// </summary>
    public sealed class SwordKeysProbe : MonoBehaviour
    {
        public const string Folder = "Logs/SwordKeys";
        public static bool Done { get; private set; }
        public static int Failures { get; private set; }

        const int TileW = 560, TileH = 150;
        static readonly PieceKind[] Five = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };

        readonly StringBuilder report = new StringBuilder();
        readonly List<Color[]> tiles = new List<Color[]>();
        SwordFightSkillBed bed;
        SwordFightPawn me;
        SwordFightSkills Sk => me.Skills;

        void Start()
        {
            Done = false;
            Failures = 0;
            Application.runInBackground = true;
            Directory.CreateDirectory(Folder);
            StartCoroutine(Run());
        }

        void Line(string s) { report.AppendLine(s); Debug.Log("[SwordKeys] " + s); }
        void Check(bool ok, string what)
        {
            if (!ok) Failures++;
            Line((ok ? "OK   " : "FAIL ") + what);
        }

        static WaitForFixedUpdate Step => new WaitForFixedUpdate();
        static IEnumerator Steps(int n) { for (int i = 0; i < n; i++) yield return Step; }

        IEnumerator Run()
        {
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && (bed == null || bed.Local == null || bed.Local.Skills == null))
            {
                bed = FindFirstObjectByType<SwordFightSkillBed>();
                yield return null;
            }
            if (bed == null || bed.Local == null || bed.Local.Skills == null) { Check(false, "the skill test scene came up"); Finish(); yield break; }
            me = bed.Local;
            typeof(SwordFightSkillBed).GetField("showPanel", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(bed, false);
            yield return Steps(60);
            Line($"screen {Screen.width} x {Screen.height}, version {SwordReworkNow.Settings.Variant}");
            Check(SwordReworkNow.Settings.Variant == SwordVariant.Trio, "the bed plays the lobby's version");

            foreach (var kind in Five) yield return Keys(kind);
            yield return KingFalls(true);
            yield return KingFalls(false);
            yield return Slide(new Vector3(0f, 0f, 0f), "the board's middle");
            yield return Slide(new Vector3(2.6f, 0f, -2.2f), "off the middle");
            yield return Slide(new Vector3(6.1f, 0f, 0.9f), "the edge, as before");
            yield return StruckKing();
            yield return StruckBishop();
            foreach (var kind in new[] { PieceKind.Queen, PieceKind.Rook, PieceKind.Knight }) yield return StruckOther(kind);
            Sheet("struck");
            yield return Shields();
            Sheet("shield");

            foreach (var kind in Five)
            {
                yield return Ready(kind);
                yield return Shot();
                yield return Used(kind);
                yield return Shot();
            }
            // The black team's.
            me.Pawn.Team = 1;
            yield return Ready(PieceKind.King);
            yield return Shot();
            yield return Ready(PieceKind.Queen);
            yield return Shot();
            me.Pawn.Team = 0;

            Finish();
        }

        // ---- 2026-12-31 (the user: "왕의 반격 대각선 미끄럼틀 같은 경우는 상대에게 맞아도 스킬을 쓸 수 있게 해줘")

        readonly List<Color[]> snaps = new List<Color[]>();
        const int SnapW = 480, SnapH = 270;

        /// <summary>A blow on him as an enemy's lands (the one door every knockdown goes through).</summary>
        SwordLanding Floor(SwordHurtKind kind, Vector3 push) =>
            SwordFightPawn.Down(me.Pawn, push + Vector3.up * .7f, .65f, 0f, true, kind, bed.Ensure(1, 3)[0].Skills);

        IEnumerator Snap()
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            var rt = RenderTexture.GetTemporary(SnapW, SnapH, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(shot, rt);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var small = new Texture2D(SnapW, SnapH, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0, 0, SnapW, SnapH), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            snaps.Add(small.GetPixels());
            Destroy(shot);
            Destroy(small);
        }

        IEnumerator StruckKing()
        {
            yield return Ready(PieceKind.King);
            var foe = bed.Ensure(1, 3)[0];
            SwordFightSkillBed.Place(foe, new Vector3(0f, 0f, .9f), Vector3.back);
            yield return Steps(20);
            Floor(SwordHurtKind.Sword, Vector3.back * 2.5f);
            yield return Steps(8);
            Check(me.Pawn.State == PawnState.Ragdoll, $"King: a cut knocks him down ({me.Pawn.State})");
            yield return Snap();
            Sk.PressKey();
            yield return Steps(2);
            Check(Sk.Stage == SfStage.Windup && me.Pawn.State != PawnState.Ragdoll, $"King, knocked down: F is his guard and he gets up ({Sk.Stage}, {me.Pawn.State})");
            // How long he takes to be on his feet (measured, not taken from the tuning), the guard holding all the while.
            var clock = typeof(RagdollPawn).GetField("stateTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            int rising = 2;
            bool held = true;
            for (; rising < 60 && me.Pawn.State != PawnState.Active; rising++)
            {
                if (rising == 8) yield return Snap();
                if (rising % 5 == 0) Line($"     {rising * Time.fixedDeltaTime:0.00} s: {me.Pawn.State}, clock {clock.GetValue(me.Pawn):0.00}, stiff {me.Pawn.StateFactor:0.00}, hips {me.Pawn.Hips.position.y:0.00} m");
                yield return Step;
                held &= Sk.Stage == SfStage.Windup;
            }
            Line($"     on his feet {rising * Time.fixedDeltaTime:0.00} s after the press (tuning: {me.Pawn.tuning.values.getUpBlendTime:0.00} s)");
            Check(held && me.Pawn.State == PawnState.Active, $"King: on his feet with his guard still up ({Sk.Stage}, {me.Pawn.State})");
            yield return Snap();
            bool took = Sk.Parry(foe, me.Pawn.Hips.position + Vector3.forward * .4f);
            Check(took && Sk.KingCountered, "King: the next cut is blocked and answered");
            for (int i = 0; i < 40 && foe.Pawn.State == PawnState.Active; i++) yield return Step;
            yield return Steps(3);
            Check(foe.Pawn.State == PawnState.Ragdoll, $"King: the one who cut goes down ({foe.Pawn.State})");
            yield return Snap();
            for (int i = 0; i < 100 && Sk.Stage != SfStage.None; i++) yield return Step;
            Check(Sk.Stage == SfStage.None && me.Alive, "King: and the counter runs to its end");

            // Thrown off the board there is nothing to guard on: nothing starts, so no cooldown is spent.
            yield return Ready(PieceKind.King);
            SwordFightSkillBed.Place(me, new Vector3(0f, 0f, -7.6f), Vector3.forward);
            yield return Steps(20);
            Floor(SwordHurtKind.Sword, Vector3.back * 7f);
            for (int i = 0; i < 60 && Sk.FallTime < 0f; i++) yield return Step;
            bool off = Sk.FallTime >= 0f && me.Pawn.State == PawnState.Ragdoll;
            Sk.PressKey();
            yield return Steps(2);
            Check(off && Sk.Stage == SfStage.None, $"King, thrown off the board: F starts nothing ({Sk.Stage})");
        }

        IEnumerator StruckBishop()
        {
            // Knocked down, then E and E again.
            yield return Ready(PieceKind.Bishop);
            Floor(SwordHurtKind.Sword, Vector3.back * 2f);
            yield return Steps(8);
            Check(me.Pawn.State == PawnState.Ragdoll && Sk.EdgeReady, $"Bishop, knocked down: the slide is ready ({me.Pawn.State}, {Sk.EdgeWhy})");
            Sk.PressE();
            yield return Steps(4);
            Check(Sk.EdgeStage == SfEdge.Aim && me.Pawn.State == PawnState.Ragdoll, $"Bishop, lying there: E shows the diagonals ({Sk.EdgeStage}, {me.Pawn.State})");
            yield return Snap();
            yield return Goes("knocked down", false);

            // Hit while he picks.
            yield return Ready(PieceKind.Bishop);
            Sk.PressE();
            yield return Steps(5);
            Floor(SwordHurtKind.Skill, Vector3.back * 2f);
            yield return Steps(5);
            Check(Sk.EdgeStage == SfEdge.Aim && me.Pawn.State == PawnState.Ragdoll, $"Bishop, hit while he picks: he goes on picking ({Sk.EdgeStage}, {me.Pawn.State})");
            yield return Goes("hit while he picked", false);

            // Hit as he pushes off.
            yield return Ready(PieceKind.Bishop);
            Sk.PressE();
            yield return Steps(5);
            yield return Goes("hit as he pushes off", true);

            // Held by another's skill: no way out.
            yield return Ready(PieceKind.Bishop);
            Floor(SwordHurtKind.Sword, Vector3.zero);
            yield return Steps(4);
            typeof(SwordFightSkills).GetField("seizedLeft", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Sk, .5f);
            Sk.PressE();
            yield return Steps(3);
            Check(Sk.Seized && Sk.EdgeStage == SfEdge.None, $"Bishop, seized: E starts nothing ({Sk.EdgeStage})");
        }

        IEnumerator Goes(string how, bool hit)
        {
            Vector3 a = me.Pawn.Hips.position;
            Sk.PressE();
            yield return Steps(2);
            Check(Sk.EdgeStage == SfEdge.Windup || Sk.EdgeStage == SfEdge.Active, $"Bishop, {how}: E again sends him ({Sk.EdgeStage})");
            if (hit)
            {
                var first = Floor(SwordHurtKind.Sword, Vector3.back * 2f);
                var second = Floor(SwordHurtKind.Skill, Vector3.back * 2f);
                Check(first == SwordLanding.Held && second == SwordLanding.Held, $"Bishop, {how}: he holds against a cut and a skill ({first}, {second})");
            }
            else yield return Snap();
            float low = 9f;
            int steps = 0;
            bool shot = false;
            for (; steps < 200 && Sk.EdgeStage != SfEdge.None; steps++)
            {
                yield return Step;
                low = Mathf.Min(low, me.Pawn.Hips.position.y);
                if (!hit && !shot && steps > 14) { shot = true; yield return Snap(); }
            }
            yield return Steps(15);
            if (!hit) yield return Snap();
            Vector3 way = me.Pawn.Hips.position - a;
            way.y = 0f;
            Check(me.Alive && me.Pawn.State == PawnState.Active && bed.Floor.OnFloor(me.Pawn.Hips.position) && way.magnitude > 2f,
                  $"Bishop, {how}: he slid {way.magnitude:0.0} m and stands ({me.Pawn.State}; {steps * Time.fixedDeltaTime:0.00} s)");
        }

        /// <summary>The other three knocked down: no key does anything, as ever.</summary>
        IEnumerator StruckOther(PieceKind kind)
        {
            yield return Ready(kind);
            Floor(SwordHurtKind.Sword, Vector3.back * 2f);
            yield return Steps(8);
            bool down = me.Pawn.State == PawnState.Ragdoll;
            Sk.PressKey();
            yield return Steps(2);
            Sk.PressE();
            yield return Steps(2);
            Sk.CancelAim();
            yield return Steps(2);
            Check(down && Sk.Stage == SfStage.None && Sk.EdgeStage == SfEdge.None && Sk.ThirdStage == SfThird.None,
                  $"{kind}, knocked down: no skill starts ({Sk.Stage}, {Sk.EdgeStage}, {Sk.ThirdStage})");
        }

        // ---- 2026-12-31 (the user: "왕의 반격은 칼 만 막고 ... 스킬 같은 경우는 반격은 하지 말고 방패로 막게끔 해야 해", "예외는 비숍 땅에서 오는 건 못막는 거지")

        enum Uses { F, E, Third }

        IEnumerator Shields()
        {
            yield return Shielded(PieceKind.Rook, Uses.F, 3.4f, 0.36f, true, false);
            yield return Shielded(PieceKind.Bishop, Uses.F, 3.4f, 0.20f, true, true);
            yield return Shielded(PieceKind.Knight, Uses.F, 3.4f, 0.30f, true, false);
            yield return Shielded(PieceKind.Knight, Uses.F, 2.3f, 0.30f, true, false);   // (right into his place)
            yield return Shielded(PieceKind.Queen, Uses.Third, 3.4f, 0.20f, true, false);
            yield return Shielded(PieceKind.King, Uses.Third, 2.2f, 0.45f, true, false);
            yield return Shielded(PieceKind.Rook, Uses.Third, 2.4f, 1.10f, true, false);
            yield return Shielded(PieceKind.Knight, Uses.Third, 1.4f, 0.90f, true, false);
            yield return Shielded(PieceKind.Bishop, Uses.E, 2.0f, 0.10f, true, false);
            yield return Shielded(PieceKind.Bishop, Uses.Third, 2.4f, 0f, false, false);
        }

        /// <summary>An enemy's own skill, used as a player would, on the king in his guard (raised <paramref name="later"/> s after
        /// its press): his shield stops it (<paramref name="stops"/>), he stands, he does not answer and nothing happens to
        /// the one who struck; with <paramref name="cut"/> another enemy cuts next, and that is answered.</summary>
        IEnumerator Shielded(PieceKind by, Uses key, float away, float later, bool stops, bool cut)
        {
            string name = key == Uses.F ? SwordSkillNames.Skill(by) : key == Uses.E ? SwordSkillNames.Edge(by) : SwordSkillNames.Third(by);
            yield return Ready(PieceKind.King);
            bed.unlimited = false;
            var foes = bed.Ensure(1, 3);
            var foe = foes[0];
            bed.SetPieceNow(foe, by);
            // (The slide goes along the diagonals only.)
            Vector3 way = key == Uses.E ? new Vector3(1f, 0f, 1f).normalized : Vector3.forward, home = new Vector3(0f, 0f, -1f);
            SwordFightSkillBed.Place(me, home, way);
            SwordFightSkillBed.Place(foe, home + way * away / 1.143f, -way);
            if (cut) SwordFightSkillBed.Place(foes[1], home + new Vector3(0.95f, 0f, 0.15f), Vector3.left);
            foe.Scripted = true;
            yield return Steps(45);

            int stopped = 0, answered = 0, mine = me.Pawn.Knockdowns, theirs = foe.Pawn.Knockdowns;
            System.Action<SfFxEvent> hear = e =>
            {
                if (e.by == Sk && e.kind == SfFxKind.KingParry) { if (e.order == (int)SfBlock.Skill) stopped++; else answered++; }
            };
            SwordFightSkills.Fx += hear;
            Vector3 At() => new Vector3(me.Pawn.Hips.position.x, 0f, me.Pawn.Hips.position.z);
            Vector3 To() { var d = At() - foe.Pawn.Hips.position; d.y = 0f; return d.normalized; }
            foe.Skills.OverrideAim(To(), At());
            if (key == Uses.F) { foe.Skills.PressKey(); yield return Step; foe.Skills.Confirm(); }
            else if (key == Uses.E) { foe.Skills.PressEdge(); yield return Steps(2); foe.Skills.OverrideAim(To(), At()); foe.Skills.PressEdge(); }
            else foe.Skills.PressThird();
            bool guard = false, rose = false, inGuard = true, seen = false;
            int since = -1;
            for (int i = 0; i < 480; i++)
            {
                yield return Step;
                float t = i * Time.fixedDeltaTime;
                if (key == Uses.Third && by == PieceKind.Bishop)
                {
                    // Under the board to beneath the king, then up; the guard goes up as he comes.
                    var d = At() - foe.Pawn.Hips.position; d.y = 0f;
                    foe.SetInput(new PawnInput { move = foe.Skills.Submerged && d.magnitude > 0.25f ? d.normalized : Vector3.zero, aim = To() });
                    if (foe.Skills.Submerged && !rose && d.magnitude < 0.35f && t > 0.9f) { rose = true; foe.Skills.PressThird(); later = t + 0.1f; }
                    if (!rose) continue;
                }
                if (!guard && t >= later) { guard = true; Sk.PressKey(); }
                if (!guard) continue;
                if (stopped > 0 && since < 0)
                {
                    since = 0;
                    if (cut) { foes[1].Scripted = true; bed.Cut(foes[1], At()); }
                }
                if (since >= 0)
                {
                    since++;
                    if (since == 2 || since == 7) yield return Snap();
                    if (since < 6) inGuard &= Sk.Stage == SfStage.Windup && me.Pawn.State == PawnState.Active;
                }
                if (!stops && me.Pawn.Knockdowns > mine && !seen) { seen = true; yield return Steps(4); yield return Snap(); break; }
                // By the clock, not by a number of steps (in play one is 1/120 s): his answer comes half a second after the cut.
                if (cut && since > 8 && foes[1].Pawn.State == PawnState.Ragdoll) break;
                // (And past the end of the skill it stopped: two bodies in one place come apart then.)
                if (since * Time.fixedDeltaTime > (cut ? 1.2f : 0.9f) || since < 0 && t > later + 1.6f) break;
            }
            SwordFightSkills.Fx -= hear;
            if (stops)
            {
                Check(stopped > 0 && me.Pawn.Knockdowns == mine && inGuard, $"{by}'s {name} on the king's guard: his shield stops it ({stopped} time(s)), he stands and the guard goes on");
                Check(foe.Pawn.Knockdowns == theirs && foe.Alive && foe.Pawn.State == PawnState.Active && me.Pawn.State == PawnState.Active, $"{by}'s {name}: nothing happens to the one who struck, and both stand after it");
                if (cut) Check(answered == 1 && foes[1].Pawn.State == PawnState.Ragdoll, $"King: the cut after it is blocked and answered ({answered}, {foes[1].Pawn.State})");
                else Check(answered == 0 && !Sk.KingCountered, $"{by}'s {name}: he does not answer it");
            }
            else Check(guard && stopped == 0 && me.Pawn.Knockdowns == mine + 1, $"{by}'s {name} from under the floor: the guard does not stop it ({stopped}, {me.Pawn.Knockdowns - mine})");
            foe.Scripted = false;
            foes[1].Scripted = false;
            foe.Skills.OverrideAim(null);
            foe.Skills.ResetSkill();
        }

        /// <summary>The pictures taken so far, as one sheet of four a row.</summary>
        void Sheet(string name)
        {
            if (snaps.Count == 0) return;
            int rows = (snaps.Count + 3) / 4;
            var sheet = new Texture2D(SnapW * 4, SnapH * rows, TextureFormat.RGB24, false);
            for (int i = 0; i < snaps.Count; i++) sheet.SetPixels(i % 4 * SnapW, (rows - 1 - i / 4) * SnapH, SnapW, SnapH, snaps[i]);
            File.WriteAllBytes($"{Folder}/{name}.png", sheet.EncodeToPNG());
            Destroy(sheet);
            snaps.Clear();
        }

        /// <summary>The piece in the board's middle, everything ready, enemies about it.</summary>
        IEnumerator Ready(PieceKind kind)
        {
            bed.unlimited = true;
            bed.SetPieceNow(me, kind);
            for (int i = 0; i < 400 && !Set(); i++) yield return Step;
            yield return Steps(45);
        }

        bool Set()
        {
            var foes = bed.Ensure(1, 3);
            if (!me.Alive) return false;
            foreach (var f in foes) if (!f.Alive) return false;
            SwordFightSkillBed.Place(me, new Vector3(0f, 0f, -1f), Vector3.forward);
            SwordFightSkillBed.Place(foes[0], new Vector3(0f, 0f, 3.2f), Vector3.back);
            SwordFightSkillBed.Place(foes[1], new Vector3(-5f, 0f, 5f), Vector3.back);
            SwordFightSkillBed.Place(foes[2], new Vector3(5f, 0f, 5f), Vector3.back);
            if (bed.Game.CameraRig != null) bed.Game.CameraRig.yaw = 0f;
            return true;
        }

        /// <summary>The keys as a player's come in, on the board.</summary>
        IEnumerator Keys(PieceKind kind)
        {
            bool swapped = kind == PieceKind.King;
            yield return Ready(kind);
            Check(Sk.KeysSwapped == swapped, $"{kind}: {(swapped ? "the edge skill is on the right click and the third on E" : "the edge skill is on E and the third on the right click")}");
            Sk.PressKey();
            yield return Steps(3);
            Check(Sk.Stage != SfStage.None && Sk.ThirdStage == SfThird.None && Sk.EdgeStage == SfEdge.None, $"{kind}: F is his F ({Sk.Stage})");
            yield return Ready(kind);
            Sk.PressE();
            yield return Steps(3);
            if (swapped) Check(Sk.ThirdStage != SfThird.None && Sk.EdgeStage == SfEdge.None, $"{kind}: E starts {SwordFightSkills.ThirdName(kind)} ({Sk.ThirdStage})");
            else
            {
                bool goes = kind == PieceKind.Queen || kind == PieceKind.Bishop;   // the rook's and the knight's need the edge
                Check((Sk.EdgeStage != SfEdge.None) == goes && Sk.ThirdStage == SfThird.None, $"{kind}: E in the middle {(goes ? "starts" : "does not start")} {SwordFightSkills.EdgeName(kind)} ({Sk.EdgeStage}, {Sk.EdgeWhy})");
            }
            yield return Ready(kind);
            Sk.CancelAim();
            yield return Steps(3);
            if (swapped) Check(Sk.ThirdStage == SfThird.None && Sk.EdgeStage == SfEdge.None, $"{kind}: the right click standing starts nothing ({Sk.EdgeWhy})");
            else Check(Sk.ThirdStage != SfThird.None && Sk.EdgeStage == SfEdge.None, $"{kind}: the right click starts {SwordFightSkills.ThirdName(kind)} ({Sk.ThirdStage})");
        }

        /// <summary>The king knocked off the edge: the right click catches him, E does not.</summary>
        IEnumerator KingFalls(bool click)
        {
            yield return Ready(PieceKind.King);
            var foe = bed.Ensure(1, 3)[0];
            SwordFightSkillBed.Place(me, new Vector3(5.9f, 0f, 0f), Vector3.left);
            SwordFightSkillBed.Place(foe, new Vector3(4.9f, 0f, 0.05f), Vector3.right);
            yield return Steps(20);
            bed.PushOff(foe, me);
            bool lit = false, went = false;
            for (int i = 0; i < 200 && !lit; i++) { yield return Step; lit = Sk.EdgeReady; }
            Check(lit, "King: pushed off, 왕의 귀환 lights up");
            if (click) Sk.CancelAim(); else Sk.PressE();
            for (int i = 0; i < 4 && !went; i++) { yield return Step; went = Sk.EdgeStage != SfEdge.None; }
            Check(went == click && Sk.ThirdStage == SfThird.None, click ? $"King: the right click, falling, is 왕의 귀환 ({Sk.EdgeStage})" : "King: E, falling, is not");
            if (!click) yield break;
            for (int i = 0; i < 250 && Sk.EdgeStage != SfEdge.None; i++) yield return Step;
            yield return Steps(20);
            Check(me.Alive && bed.Floor.OnFloor(me.Pawn.Hips.position), "King: he is back on the board");
        }

        /// <summary>The bishop's slide from a spot: E shows it, E again sends him; the right click calls it off.</summary>
        IEnumerator Slide(Vector3 from, string where)
        {
            yield return Ready(PieceKind.Bishop);
            foreach (var f in bed.Ensure(1, 3)) SwordFightSkillBed.Place(f, new Vector3(-6f, 0f, -6f + 1.6f * (f.Slot % 4)), Vector3.right);
            SwordFightSkillBed.Place(me, from, Vector3.forward);
            yield return Steps(40);
            Check(Sk.EdgeCondition && Sk.EdgeReady, $"Bishop at {where}: the slide is ready ({Sk.EdgeWhy})");
            Check(!Sk.HasEdgeGlow, $"Bishop at {where}: no edge is lit");
            Sk.PressE();
            yield return Steps(3);
            Check(Sk.EdgeStage == SfEdge.Aim, $"Bishop at {where}: E shows the diagonals ({Sk.EdgeStage})");
            Sk.CancelAim();
            yield return Steps(3);
            Check(Sk.EdgeStage == SfEdge.None && Sk.ThirdStage == SfThird.None, $"Bishop at {where}: the right click calls it off and starts nothing");
            yield return Steps(20);
            Sk.PressE();
            yield return Steps(6);
            Vector3 a = me.Pawn.Hips.position;
            Sk.PressE();
            yield return Steps(3);
            Check(Sk.EdgeStage != SfEdge.None && Sk.EdgeStage != SfEdge.Aim, $"Bishop at {where}: E again sends him ({Sk.EdgeStage})");
            for (int i = 0; i < 200 && Sk.EdgeStage != SfEdge.None; i++) yield return Step;
            yield return Steps(15);
            Vector3 way = me.Pawn.Hips.position - a;
            way.y = 0f;
            Check(me.Alive && bed.Floor.OnFloor(me.Pawn.Hips.position) && way.magnitude > 2f, $"Bishop at {where}: he slid {way.magnitude:0.0} m and stands on the board");
        }

        /// <summary>After use: the three skills waiting, the gauge part full.</summary>
        IEnumerator Used(PieceKind kind)
        {
            bed.unlimited = false;
            Sk.ResetSkill();
            foreach (string name in new[] { "StartCooldown", "StartThirdCooldown" })
                typeof(SwordFightSkills).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Sk, null);
            typeof(SwordFightSkills).GetMethod("StartEdgeCooldown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Sk, new object[] { 1f });
            yield return Steps(40);
        }

        /// <summary>The screen's lower right, kept as a tile.</summary>
        IEnumerator Shot()
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (tiles.Count == 0) File.WriteAllBytes(Folder + "/screen.png", shot.EncodeToPNG());
            int w = Mathf.Min(TileW, shot.width), h = Mathf.Min(TileH, shot.height);
            var part = new Texture2D(TileW, TileH, TextureFormat.RGB24, false);
            part.SetPixels(TileW - w, 0, w, h, shot.GetPixels(shot.width - w, 0, w, h));
            tiles.Add(part.GetPixels());
            Destroy(shot);
            Destroy(part);
        }

        void Finish()
        {
            if (tiles.Count > 0)
            {
                int rows = (tiles.Count + 1) / 2;
                var sheet = new Texture2D(TileW * 2, TileH * rows, TextureFormat.RGB24, false);
                for (int i = 0; i < tiles.Count; i++) sheet.SetPixels(i % 2 * TileW, (rows - 1 - i / 2) * TileH, TileW, TileH, tiles[i]);
                File.WriteAllBytes(Folder + "/dock.png", sheet.EncodeToPNG());
                Destroy(sheet);
            }
            Sheet("last");
            Line($"RESULT {Failures} failed, {tiles.Count} pictures");
            File.WriteAllText(Folder + "/report.txt", report.ToString(), new UTF8Encoding(false));
            Done = true;
        }
    }
}
