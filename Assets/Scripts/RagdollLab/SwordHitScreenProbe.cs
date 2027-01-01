using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2027-01-01 (R1229; the user: "이제 상대방 화면에 맞으면 그려지는 드로우 콜이랑 타격감 넣어줘 … 기존 우리 편 상대편 스킬 색 구분 해주는 것도 적용 시켜줘
    /// 새 스킬에"): the skill test on the match's board plays every skill of the reworked Sword Fight on one enemy and takes that
    /// enemy's own screen (SwordRivalView, SwordHitView) after each blow. Three rounds: in the skills' own colours; as a foe's
    /// (red, what a real opponent's PC shows), with the skill itself on its way too; and an enemy using some of them on the player,
    /// taken through the player's own camera.
    /// Logs/SwordHitScreen: own_*.png, foe_*.png, cast_*.png, mine.png (a row a blow, 1, 3, 6, 11, 18, 27 frames after it), report.txt.
    /// SwordHitScreenCheck plays it, Tools/Run-SwordHitScreen.ps1 on the test copy. Pictures and counts, not a play test and not online.
    /// </summary>
    [DefaultExecutionOrder(-79)]   // after the match (-90) and the bed (-80), before the skills (-75) and the swords (-60)
    public sealed class SwordHitScreenProbe : MonoBehaviour
    {
        public const string Folder = "Logs/SwordHitScreen";
        public static bool Done { get; private set; }
        public static int Failures { get; private set; }

        enum Move
        {
            KingGuard, KingReturn, KingDecree, QueenCrown, QueenDark, QueenChain, RookWave, RookKeep,
            BishopThrow, BishopSlide, BishopShade, KnightFork, KnightFlip, KnightMoon,
        }

        static readonly (Move move, SfFxKind[] lands)[] All =
        {
            (Move.KingGuard, new[] { SfFxKind.KingCounterHit }), (Move.KingReturn, new[] { SfFxKind.KingLandHit }),
            (Move.KingDecree, new[] { SfFxKind.KingDecreeDown, SfFxKind.KingDecreeHit }),
            (Move.QueenCrown, new[] { SfFxKind.QueenCrownParry, SfFxKind.QueenCrownHit }), (Move.QueenDark, new[] { SfFxKind.QueenDarkHit }),
            (Move.QueenChain, new[] { SfFxKind.QueenChainCatch, SfFxKind.QueenChainHit }),
            (Move.RookWave, new[] { SfFxKind.RookHit }), (Move.RookKeep, new[] { SfFxKind.RookKeepHit }),
            (Move.BishopThrow, new[] { SfFxKind.BishopHit }), (Move.BishopSlide, new[] { SfFxKind.BishopSlideHit }), (Move.BishopShade, new[] { SfFxKind.BishopShadeHit }),
            (Move.KnightFork, new[] { SfFxKind.KnightHit }), (Move.KnightFlip, new[] { SfFxKind.KnightKickHit }), (Move.KnightMoon, new[] { SfFxKind.KnightMoonHit }),
        };

        static readonly int[] After = { 1, 3, 6, 11, 18, 27 };
        static readonly float[] CastAt = { 0.14f, 0.32f, 0.55f, 0.85f, 1.25f, 1.75f };
        const int TileW = 320, TileH = 180, Rows = 6, Take = 540;   // (each picture is taken 960 x 540, its tile a third)

        enum Round { Own, Foe, Mine }

        sealed class Sheet
        {
            public string name;
            public Texture2D page;
            public int row = -1, pages;
            public readonly List<string> rows = new List<string>();
        }

        readonly StringBuilder report = new StringBuilder();
        readonly Dictionary<SfFxKind, int> since = new Dictionary<SfFxKind, int>();
        readonly Dictionary<SfFxKind, int> rowOf = new Dictionary<SfFxKind, int>();
        readonly Dictionary<SfFxKind, Color32[][]> shots = new Dictionary<SfFxKind, Color32[][]>();
        SwordFightSkillBed bed;
        SwordFightPawn me, foe, user, struck;
        Round round;
        int at = -1, settle, castNext, wrongScreen, marked, red;
        bool ready, running, pressed, opened, dropped, cut;
        float clock, quiet, waited;
        Vector3 way;
        Sheet hits, casts;
        Texture2D high;
        RenderTexture mine;
        Color32[][] castShots;
        string only = "";
        double began;

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        static SwordFightThirdParams T => SwordFightSkills.Third;

        void Start()
        {
            Done = false;
            Failures = 0;
            began = Time.realtimeSinceStartupAsDouble;
            Application.runInBackground = true;
            Directory.CreateDirectory(Folder);
            var given = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < given.Length; i++) if (given[i] == "-swordhit") only = given[i + 1];
            if (only.Length == 0) foreach (var old in Directory.GetFiles(Folder, "*.png")) File.Delete(old);
            SwordFightSkills.Fx += OnFx;
            gameObject.AddComponent<SwordHitScreenEye>().Seen = Look;
        }

        void OnDestroy()
        {
            SwordFightSkills.Fx -= OnFx;
            Time.captureDeltaTime = 0f;
            if (high != null) Destroy(high);
            if (mine != null) { mine.Release(); Destroy(mine); }
        }

        bool Ready()
        {
            if (ready) return true;
            if (bed == null) bed = FindFirstObjectByType<SwordFightSkillBed>();
            if (bed == null || bed.Local == null || bed.Local.Skills == null || bed.Floor == null || !bed.Floor.Find() || bed.Game.CameraRig == null) return false;
            if (FindFirstObjectByType<SwordFightArenaStage>() != null && bed.Floor.Snap <= 0f) return false;
            if (Time.fixedTime < 1f || SwordReworkNow.Settings == null || SwordReworkNow.Settings.Variant != SwordVariant.Trio) return false;
            me = bed.Local;
            foe = bed.Ensure(1, 1)[0];
            if (foe.Skills == null) return false;
            foreach (var other in new List<SwordFightPawn>(bed.Game.Fighters.Values)) if (other != me && other != foe) bed.Game.Remove(other.Id);
            foe.Scripted = true;
            bed.unlimited = false;
            SwordFightSkillBed.Scripted = true;
            Time.captureDeltaTime = 1f / 60f;
            high = new Texture2D(Take * 16 / 9, Take, TextureFormat.RGBA32, false);
            bed.RivalView.PixelsHigh = Take;
            ready = true;
            NewRound(Round.Own);
            return true;
        }

        void NewRound(Round to)
        {
            round = to;
            at = -1;
            hits = new Sheet { name = to == Round.Own ? "own" : to == Round.Foe ? "foe" : "mine" };
            casts = to == Round.Foe ? new Sheet { name = "cast" } : null;
            bed.RivalView.Choose(to == Round.Own ? SwordRivalView.Size.Small : to == Round.Foe ? SwordRivalView.Size.Full : SwordRivalView.Size.Off);
            user = to == Round.Mine ? foe : me;
            struck = to == Round.Mine ? me : foe;
        }

        static PieceKind PieceOf(Move m) => m <= Move.KingDecree ? PieceKind.King : m <= Move.QueenChain ? PieceKind.Queen : m <= Move.RookKeep ? PieceKind.Rook
            : m <= Move.BishopShade ? PieceKind.Bishop : PieceKind.Knight;

        bool Wanted(int i)
        {
            if (only.Length > 0 && !only.Contains(All[i].move.ToString())) return false;
            var m = All[i].move;
            return round != Round.Mine || m == Move.KingDecree || m == Move.RookKeep || m == Move.QueenChain || m == Move.BishopShade || m == Move.KnightMoon;
        }

        void Put(SwordFightPawn f, Vector3 where, Vector3 looks)
        {
            f.Pawn.Teleport(new Vector3(where.x, bed.Floor.Top + f.Pawn.standHeight + 0.02f, where.z), looks);
            f.StopCombat();
            f.SetInput(new PawnInput { aim = looks, ability2 = true });
            f.Skills.ResetSkill();
            f.EndProtection();
            f.AdoptHurt(0f);
        }

        void Begin()
        {
            var m = All[at].move;
            if (bed.Floor.Collapses.Count > 0) bed.Floor.ClearAll();
            if (user.Pawn.Piece != PieceOf(m)) bed.SetPieceNow(user, PieceOf(m));
            var other = PieceOf(m) == PieceKind.Rook ? PieceKind.Knight : PieceKind.Rook;
            if (struck.Pawn.Piece != other) bed.SetPieceNow(struck, other);
            float e = -bed.Floor.Area.width * 0.5f;
            Vector3 a = new Vector3(-0.813f, 0f, -0.813f), b = -a;
            if (m == Move.KingGuard) { a = new Vector3(-0.354f, 0f, -0.354f); b = -a; }
            else if (m == Move.QueenCrown) { a = new Vector3(-0.56f, 0f, -0.56f); b = -a; }   // (near enough for a sword of her crown)
            else if (m == Move.KnightFlip) { a = new Vector3(e + 2.4f, 0f, e + 0.8f); b = new Vector3(e + 0.8f, 0f, e + 2.4f); }
            else if (m == Move.KingReturn) { a = new Vector3(6f, 0f, 6f); b = new Vector3(-1.9f, 0f, e + 1.3f); }
            way = Flat(b - a).normalized;
            Put(user, a, way);
            // (It looks across her way a little: the blow comes from its left front, so the arc and the way of the cut can be told.)
            Put(struck, b, m == Move.KingGuard ? -way : Quaternion.AngleAxis(m == Move.KingReturn ? 0f : 40f, Vector3.up) * -way);
            settle = 30;
            clock = 0f;
            running = pressed = opened = dropped = cut = false;
            castNext = 0;
            quiet = 0f;
            since.Clear();
            shots.Clear();
            castShots = new Color32[CastAt.Length][];
        }

        void FixedUpdate()
        {
            if (Done || !Ready()) return;
            if (!running && at >= 0 && at < All.Length && (!me.Alive || !foe.Alive))
            {
                waited += Time.fixedDeltaTime;
                if (waited > 20f) { Say(false, "a piece never came back"); Finish(); }
                return;
            }
            waited = 0f;
            if (at < 0) { Next(); return; }
            if (!running)
            {
                user.SetInput(new PawnInput { aim = way, ability2 = true });
                if (--settle > 0) return;
                running = true;
                clock = 0f;
            }
            Drive();
            clock += Time.fixedDeltaTime;
        }

        void Drive()
        {
            if (!user.Alive || !struck.Alive) return;
            var k = user.Skills;
            var m = All[at].move;
            Vector3 there = struck.Pawn.Hips.position;
            Vector3 d = Flat(there - user.Pawn.Hips.position);
            if (d.magnitude > 0.2f) way = d.normalized;
            k.OverrideAim(way, new Vector3(there.x, bed.Floor.Top, there.z));
            var input = new PawnInput { aim = way, ability2 = true };
            const float press = 0.12f;
            bool now = !pressed && clock >= press, open = !opened && clock >= press - 2.5f * Time.fixedDeltaTime;
            switch (m)
            {
                case Move.RookWave: case Move.BishopThrow: case Move.KnightFork:
                    if (open) { opened = true; k.PressKey(); }
                    if (now) k.Confirm();
                    break;
                case Move.KingGuard:
                    if (now) k.PressKey();
                    if (!cut && clock >= press + 0.08f) { cut = true; struck.SetInput(new PawnInput { aim = -way, ability2 = true, shove = true, shoveHeld = true }); }
                    else struck.SetInput(new PawnInput { aim = -way, ability2 = true });
                    break;
                case Move.QueenCrown:
                    if (now) k.PressKey();
                    break;
                case Move.BishopSlide:
                    if (open) { opened = true; k.PressEdge(); }
                    if (now) k.PressEdge();
                    break;
                case Move.KnightFlip:
                    if (now) k.PressEdge();
                    break;
                case Move.KingReturn:
                    if (!dropped)
                    {
                        dropped = true;
                        user.Pawn.Teleport(new Vector3(-3f, bed.Floor.Top + user.Pawn.standHeight - 0.1f, -bed.Floor.Area.width * 0.5f - 0.45f), Vector3.forward);
                    }
                    if (now) k.PressEdge();
                    break;
                case Move.QueenDark:
                    if (now) k.PressEdge();
                    else if (k.DarkOn && k.EdgeTime >= T.darkLeast)
                    {
                        if (d.magnitude < T.darkRadius - 0.2f) k.PressEdge(); else input.move = way;
                    }
                    break;
                case Move.BishopShade:
                    if (now) k.PressThird();
                    else if (k.ShadeBelow)
                    {
                        if (d.magnitude > 0.3f) input.move = way;
                        else if (k.ThirdTime >= T.bishopLeast) k.PressThird();
                    }
                    break;
                default:
                    if (now) k.PressThird();
                    break;
            }
            if (now) pressed = true;
            user.SetInput(input);
        }

        void OnFx(SfFxEvent e)
        {
            if (!running || at < 0 || at >= All.Length || e.target != struck.Pawn || Array.IndexOf(All[at].lands, e.kind) < 0 || since.ContainsKey(e.kind)) return;
            since[e.kind] = 0;
            shots[e.kind] = new Color32[After.Length][];
        }

        // ---------------------------------------------------------------- the pictures (after everything has moved)

        void Look()
        {
            if (Done || !ready || !running || at < 0 || at >= All.Length) return;
            var view = round == Round.Mine ? bed.FxLayer.HitView : bed.RivalView.Hit;
            if (round != Round.Mine && bed.FxLayer.HitView.On) wrongScreen++;
            Color32[] taken = null;
            bool going = false;
            foreach (var kind in new List<SfFxKind>(since.Keys))
            {
                int n = ++since[kind];
                if (n == 1 && view.On) red++;
                if (n == 1 && view.Marked) marked++;
                int slot = Array.IndexOf(After, n);
                if (slot >= 0) shots[kind][slot] = taken ??= Picture();
                going |= n < 60;
            }
            if (casts != null && pressed && castNext < CastAt.Length && clock - 0.12f >= CastAt[castNext]) castShots[castNext++] = taken ??= Picture();
            bool all = since.Count == All[at].lands.Length;
            if (all && !going) quiet += 1f / 60f;
            bool timeUp = clock > 6f;
            if (!timeUp && (!all || going || casts != null && castNext < CastAt.Length && clock < 2.2f)) return;
            foreach (var kind in All[at].lands)
            {
                if (!since.ContainsKey(kind)) { Say(false, $"{round}: {All[at].move} never landed ({kind})"); continue; }
                Row(hits, $"{kind}", shots[kind]);
                if (view.On) Say(false, $"{round}: {kind} is still on the screen a second later");
            }
            if (casts != null) Row(casts, All[at].move.ToString(), castShots);
            Next();
        }

        /// <summary>That screen now, 960 x 540: the world through its camera (what struck is drawn in it), and the dark over it.</summary>
        Color32[] Picture()
        {
            var eye = round == Round.Mine ? bed.Game.CameraRig.Cam : bed.RivalView.Eye;
            if (eye == null) return null;
            RenderTexture from;
            if (round == Round.Mine)
            {
                if (mine == null) mine = new RenderTexture(high.width, high.height, 24, RenderTextureFormat.ARGB32);
                var was = eye.targetTexture;
                eye.targetTexture = mine;
                eye.Render();
                eye.targetTexture = was;
                from = mine;
            }
            else { eye.Render(); from = bed.RivalView.Seen; }
            var px = Read(from);
            var over = round == Round.Mine ? null : bed.RivalView.Over;
            if (over == null) return px;
            var top = Read(over);
            for (int i = 0; i < px.Length; i++)
            {
                float a = top[i].a / 255f;
                px[i] = new Color32((byte)(px[i].r * (1f - a) + top[i].r * a), (byte)(px[i].g * (1f - a) + top[i].g * a), (byte)(px[i].b * (1f - a) + top[i].b * a), 255);
            }
            return px;
        }

        Color32[] Read(RenderTexture from)
        {
            var was = RenderTexture.active;
            RenderTexture.active = from;
            high.ReadPixels(new Rect(0, 0, high.width, high.height), 0, 0, false);
            RenderTexture.active = was;
            return high.GetPixels32();
        }

        void Row(Sheet s, string name, Color32[][] pictures)
        {
            if (s.page == null || ++s.row >= Rows)
            {
                Save(s);
                s.page = new Texture2D(TileW * 6, TileH * Rows, TextureFormat.RGB24, false);
                s.page.SetPixels32(new Color32[s.page.width * s.page.height]);
                s.row = 0;
            }
            s.rows.Add(name);
            for (int c = 0; c < pictures.Length; c++)
            {
                if (pictures[c] == null) continue;
                if (round == Round.Own && s == hits && (c == 1 || c == 3)) Large($"{s.name}_{name}_{After[c]:00}", pictures[c]);
                if (round == Round.Foe && s == hits && c == 1) Large($"{s.name}_{name}_{After[c]:00}", pictures[c]);
                var tile = new Color32[TileW * TileH];
                for (int y = 0; y < TileH; y++)
                    for (int x = 0; x < TileW; x++)
                    {
                        int r = 0, g = 0, b = 0;
                        for (int j = 0; j < 3; j++)
                            for (int i = 0; i < 3; i++)
                            {
                                var q = pictures[c][(y * 3 + j) * high.width + x * 3 + i];
                                r += q.r; g += q.g; b += q.b;
                            }
                        tile[y * TileW + x] = new Color32((byte)(r / 9), (byte)(g / 9), (byte)(b / 9), 255);
                    }
                s.page.SetPixels32(c * TileW, (Rows - 1 - s.row) * TileH, TileW, TileH, tile);
            }
        }

        void Large(string name, Color32[] px)
        {
            var t = new Texture2D(high.width, high.height, TextureFormat.RGB24, false);
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            t.SetPixels32(px);
            File.WriteAllBytes($"{Folder}/{name}.jpg", t.EncodeToJPG(90));
            Destroy(t);
        }

        void Save(Sheet s)
        {
            if (s == null || s.page == null) return;
            File.WriteAllBytes($"{Folder}/{s.name}_{s.pages}.png", s.page.EncodeToPNG());
            report.AppendLine($"  {s.name}_{s.pages}.png: {string.Join(", ", s.rows)}");
            s.rows.Clear();
            s.pages++;
            Destroy(s.page);
            s.page = null;
        }

        // ---------------------------------------------------------------- the round

        void Next()
        {
            running = false;
            if (at >= 0) bed.Game.ResetRound();
            while (++at < All.Length && !Wanted(at)) { }
            if (at < All.Length) { Begin(); return; }
            Save(hits);
            Save(casts);
            int want = 0;
            for (int i = 0; i < All.Length; i++) if (Wanted(i)) want += All[i].lands.Length;
            Say(red == want && marked == want, $"{round}: {want} blows, the struck one's screen red at {red} and with the skill's own mark at {marked}");
            if (round != Round.Mine) Say(wrongScreen == 0, $"{round}: nothing on the screen of the one who struck ({wrongScreen} frames)");
            red = marked = wrongScreen = 0;
            if (round == Round.Mine) { Finish(); return; }
            NewRound(round + 1);
        }

        void Say(bool good, string line)
        {
            if (!good) Failures++;
            report.AppendLine((good ? "OK   " : "FAIL ") + line);
            Debug.Log("[SwordHitScreen] " + (good ? "OK   " : "FAIL ") + line);
        }

        void Finish()
        {
            Time.captureDeltaTime = 0f;
            report.AppendLine($"RESULT {Failures} failed, {Time.realtimeSinceStartupAsDouble - began:0} s");
            File.WriteAllText(Folder + "/report.txt", report.ToString(), new UTF8Encoding(false));
            Done = true;
        }
    }

    /// <summary>The probe's look at the end of each frame, after the effects and the rival's view have taken their places.</summary>
    [DefaultExecutionOrder(400)]
    public sealed class SwordHitScreenEye : MonoBehaviour
    {
        public Action Seen;
        void LateUpdate() => Seen?.Invoke();
    }
}
