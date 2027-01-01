using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 왕의 반격 (the king's F) as it is seen in the 개편판 since 2026-12-31 (the user: "킹 왕의 반격 이펙트가 약간 밋밋해", then
    /// of the first, larger one: "좀 과한 것 같아 그 칸 안에서만 하면 돼", "체스 판 칸 안에 테두리에 맞춰야 돼 1칸", "바닥 이펙트를" - so all
    /// that is on the floor is the one board square he stands on, to its border (as the user had it since 10-28), and the cut
    /// is a low, thin one over the reach it has).
    /// <list type="bullet">
    /// <item>the guard: the board square he stands on lights up, border to border, with the time he has left running down
    /// round it, a shield of light stands
    /// before him;</item>
    /// <item>the block: the blow rings through the shield and splits it, and a wave goes out through his square to its border;</item>
    /// <item>the beat before the cut: the shield breaks and its pieces are drawn into his raised blade, which lights up;</item>
    /// <item>the cut: a thin, low crescent of gold as wide and as far as it strikes, from his right to his left; the border it
    /// passes over glows and cools;</item>
    /// <item>nobody struck: the shield crumbles and the square goes out;</item>
    /// <item>a skill's blow (the user, the same day: "반격은 하지 말고 방패로 막게끔"): it rings over the shield and out through his
    /// square to its border, the shield gives a little and holds, and the guard goes on.</item>
    /// </list>
    /// The blow's own flash, the lens, the air and the shakes are as they were (SwordFightSkillFx.Real.cs), and so are the rules:
    /// the crescent's reach and arc are the ones that count (kingCounterRadius, kingCounterArc). Drawn from the skill's state and
    /// its clock, which every screen has (SwordWire). Shader: ChessFight/Sword Counter. His pieces are the crown's parts
    /// (CrownPart) in his own colours. No sounds yet. Not seen in Unity by the user yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        static readonly int CounterPartsId = Shader.PropertyToID("_Parts"), CounterBlowId = Shader.PropertyToID("_Blow"), CounterHitId = Shader.PropertyToID("_Hit");

        /// <summary>The shield: how far before him, half its width, its foot over the floor, its height (m).</summary>
        const float ShieldOut = 0.66f, ShieldHalf = 0.50f, ShieldFoot = 0.08f, ShieldHigh = 1.12f;
        /// <summary>The cut leans: his right end high, his left low (degrees), its middle this high over the floor (m).</summary>
        const float CounterLean = 5f, CounterHeight = 0.32f;
        /// <summary>How far its edge curls up (a share of its reach), and its reach within the rules' own (a share): inside the ground that counts.</summary>
        const float ArcCurl = 0.03f, ArcWithin = 0.97f;
        /// <summary>How long the crescent hangs after it has swept, and burns; how long the square stays lit from the cut on (s).</summary>
        const float ArcHang = 0.04f, ArcBurn = 0.18f, ScarLife = 0.4f;
        /// <summary>He keeps the square he is on until he is this far over the edge of another; his square goes after him over this long (m, s).</summary>
        const float SquareEdge = 0.12f, SquareStep = 0.08f;

        Material matCounterFloor, matCounterShield, matCounterArc, matCounterSteel;
        Mesh meshCounterShield, meshCounterArc;
        bool counterLooked;

        /// <summary>Where the blow he took met his shield (its uv), told by the moment of the block.</summary>
        readonly Dictionary<SwordFightSkills, Vector3> counterHits = new Dictionary<SwordFightSkills, Vector3>();
        /// <summary>The last skill his shield stopped: where on it (its uv), and when (z, the effects' clock).</summary>
        readonly Dictionary<SwordFightSkills, Vector3> shieldStops = new Dictionary<SwordFightSkills, Vector3>();
        /// <summary>How long the shield rings after a skill it has stopped (s).</summary>
        const float ShieldRings = 0.6f;

        /// <summary>The reworked version's king: drawn here.</summary>
        bool KingNew => Real(PieceKind.King) && SwordReworkNow.Has(SwordFeature.Third) && CounterReady();

        bool CounterReady()
        {
            if (counterLooked) return matCounterFloor != null;
            counterLooked = true;
            var shader = Shader.Find("ChessFight/Sword Counter");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordCounter");
            if (shader == null || !shader.isSupported || !CrownReady()) return false;
            Material Made(string look, int over)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword counter " + look };
                m.EnableKeyword(look);
                m.renderQueue = (int)RenderQueue.Transparent + over;
                return m;
            }
            matCounterShield = Made("COUNTER_SHIELD", 13);
            matCounterArc = Made("COUNTER_ARC", 14);
            matCounterSteel = Made("COUNTER_STEEL", 15);
            meshCounterShield = CounterShieldMesh();
            meshCounterArc = CounterArcMesh();
            matCounterFloor = Made("COUNTER_FLOOR", 11);
            return true;
        }

        void WarmCounter(System.Action<Material, Mesh> pair)
        {
            if (!CounterReady()) return;
            pair(matCounterFloor, kit.meshQuad);
            pair(matCounterShield, meshCounterShield);
            pair(matCounterArc, meshCounterArc);
            pair(matCounterSteel, meshCrownSword);
        }

        void DestroyCounterParts()
        {
            foreach (var m in new[] { matCounterFloor, matCounterShield, matCounterArc, matCounterSteel }) if (m != null) Destroy(m);
            foreach (var m in new[] { meshCounterShield, meshCounterArc }) if (m != null) Destroy(m);
        }

        /// <summary>His colours, a little calmer than the queen's.</summary>
        Kit.Palette CounterColors => PieceColors(PieceKind.King);

        // ---------------------------------------------------------------- the meshes

        /// <summary>A place on the shield: uv.x -1..1 (to his right), uv.y 0 foot .. 1 top; from the middle of him on the floor,
        /// +z ahead.</summary>
        static Vector3 OnShield(float x, float y)
        {
            float a = x * ShieldHalf / ShieldOut;
            // Bowed: out in the middle of its height, in at the foot.
            float r = ShieldOut * (0.93f + 0.10f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(y * 0.85f + 0.1f)));
            return new Vector3(Mathf.Sin(a) * r, ShieldFoot + y * ShieldHigh, Mathf.Cos(a) * r);
        }

        static Mesh CounterShieldMesh()
        {
            const int W = 20, H = 12;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j <= H; j++)
                for (int i = 0; i <= W; i++)
                {
                    float x = i * 2f / W - 1f, y = j / (float)H;
                    Vector3 p = OnShield(x, y);
                    v.Add(p); n.Add(new Vector3(p.x, 0f, p.z).normalized); uv.Add(new Vector2(x, y));
                    if (i == W || j == H) continue;
                    int k = j * (W + 1) + i;
                    t.AddRange(new[] { k, k + W + 1, k + 1, k + 1, k + W + 1, k + W + 2 });
                }
            var m = new Mesh { name = "King counter shield", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The crescent, for a reach of 1 and the rules' own arc: thin at both ends, broader before him. uv.x 0 at his right .. 1 at his left.</summary>
        static Mesh CounterArcMesh()
        {
            const int Round = 72;
            const float Half = 75f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const int rows = 8;
            for (int i = 0; i <= Round; i++)
            {
                float u = i / (float)Round, a = Mathf.Lerp(Half, -Half, u) * Mathf.Deg2Rad;
                var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float swell = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(u, 0.0001f, 0.9999f)), 0.62f);
                for (int j = 0; j <= rows; j++)
                {
                    float y = j / (float)rows;
                    v.Add(way * Mathf.Lerp(Mathf.Lerp(0.985f, 0.77f, swell), 1f, y) + Vector3.up * (ArcCurl * swell * y * y));
                    n.Add(Vector3.up);
                    uv.Add(new Vector2(u, y));
                }
                if (i == Round) break;
                for (int j = 0; j < rows; j++)
                {
                    int k = i * (rows + 1) + j;
                    t.AddRange(new[] { k, k + 1, k + rows + 1, k + rows + 1, k + 1, k + rows + 2 });
                }
            }
            var m = new Mesh { name = "King counter crescent", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        // ---------------------------------------------------------------- the whole of it

        void KingCounterMarks(SwordFightSkills s)
        {
            if (s.Pawn == null || !KingInCounter(s)) return;
            kit.Keep(s, "king counter", () => NewCounter(s));
        }

        static bool KingInCounter(SwordFightSkills s) => s.Stage == SfStage.Windup || s.Stage == SfStage.Active && s.KingCountered;

        /// <summary>How far the cut has swept over its arc (0..1, past 1 once it is through) this long after it began: at the
        /// middle, whoever he blocked, as the hits land.</summary>
        static float CounterFront(float since, float cut)
        {
            float k = since / Mathf.Max(0.05f, cut), at = SwordFightSkills.KingStrikeAt;
            if (k <= 0f) return 0f;
            return k < at ? 0.5f * (k / at) * (k / at) : 0.5f + 0.62f * Kit.EaseOut((k - at) / 0.42f);
        }

        enum CounterPhase { Guard, Answer, Idle, Lost }

        Kit.Fx NewCounter(SwordFightSkills owner)
        {
            var f = new Kit.Fx();
            var pal = CounterColors;
            var ground = new CrownPart(kit, matCounterFloor, kit.meshQuad, "King counter (floor)") { Wear = pal };
            var shield = new CrownPart(kit, matCounterShield, meshCounterShield, "King counter (shield)") { Wear = pal };
            var arc = new CrownPart(kit, matCounterArc, meshCounterArc, "King counter (cut)") { Wear = pal };
            var glow = new CrownPart(kit, matCrownHalo, kit.meshQuad, "King counter (his blade)") { Wear = pal };
            CrownPart steelLit = null; // light over his own sword, as it is drawn (made once it is there to be lit)
            MeshFilter steel = null;
            var lampGo = new GameObject("King counter (lamp)");
            lampGo.transform.SetParent(kit.root, false);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.range = 1.6f;
            lamp.intensity = 0f;

            var phase = CounterPhase.Guard;
            float guard = 0f, act = 0f, gone = 0f, heat = 0f, grew = 0f;
            bool broken = false;
            Vector3 dir = Kit.FlatDir(owner.Dir, owner.Pawn.Facing), hips = owner.Pawn.Hips.position, floorAt = Kit.FloorUnder(hips, 1.5f), cutFrom = floorAt;
            Vector3 hitAt = new Vector3(0f, 0.55f, 0f);
            counterHits.Remove(owner);
            shieldStops.Remove(owner);
            // His square: the board's own (its middle, its side, its axes); where there is no board, the one the grid measured.
            var arena = FindFirstObjectByType<SwordFightArena>();
            float side = (owner.S ?? S)?.knightCell ?? 1.25f, stepped = 1f;
            Vector3 square = floorAt, squareWas, squareWay = dir;
            if (arena != null && arena.SquareAt(floorAt, out var middle, out float its))
            {
                square = middle;
                side = its;
                squareWay = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? Vector3.right * Mathf.Sign(dir.x) : Vector3.forward * Mathf.Sign(dir.z);
            }
            else arena = null;
            squareWas = square;
            f.end = () =>
            {
                ground.Destroy(); shield.Destroy(); arc.Destroy(); glow.Destroy(); steelLit?.Destroy();
                if (lampGo != null) Destroy(lampGo);
            };
            f.step = (x, d) =>
            {
                var P = owner != null && owner.S != null ? owner.S : S;
                float beat = P != null ? P.kingCounterBeat : 0.16f, cut = P != null ? P.kingCounterTime : 0.34f, guardFor = P != null ? P.kingGuard : 0.9f;
                float reach = P != null ? P.kingCounterRadius : 2.5f, half = (P != null ? P.kingCounterArc : 150f) * 0.5f * Mathf.Deg2Rad;
                bool there = owner != null && owner.Pawn != null, held = there && kit.Held(x) && KingInCounter(owner);
                if (held && owner.Stage == SfStage.Windup && phase != CounterPhase.Guard) return false;   // raised anew: another of these
                if (phase == CounterPhase.Guard)
                {
                    if (held && owner.Stage == SfStage.Active) { phase = CounterPhase.Answer; act = owner.StageTime; }
                    else if (!held) phase = there && owner.Stage == SfStage.Recovery ? CounterPhase.Idle : CounterPhase.Lost;
                    else guard = Mathf.Max(guard, owner.StageTime);
                }
                if (phase == CounterPhase.Answer)
                {
                    act = held && owner.Stage == SfStage.Active ? Mathf.Max(act, owner.StageTime) : act + d;
                    if (!held && act < beat) phase = CounterPhase.Lost;   // struck out of it before he could answer
                }
                if (phase == CounterPhase.Idle || phase == CounterPhase.Lost) gone += d;
                if (there && (phase == CounterPhase.Guard || act < beat))
                {
                    dir = Kit.FlatDir(owner.Dir, dir);
                    hips = owner.Pawn.Hips.position;
                    floorAt = Kit.FloorUnder(hips, 1.5f);
                }
                float since = act - beat, front = phase == CounterPhase.Answer ? CounterFront(since, cut) : 0f;
                float scar = Mathf.Clamp01((since - cut * SwordFightSkills.KingStrikeAt) / ScarLife);
                float off = phase == CounterPhase.Idle ? Mathf.Clamp01(gone / 0.34f) : phase == CounterPhase.Lost ? Mathf.Clamp01(gone / 0.12f) : 0f;
                if (off >= 1f || scar >= 1f) return false;

                grew = Mathf.MoveTowards(grew, 1f, d / 0.15f);
                float formed = Kit.EaseOut(grew), answer = phase == CounterPhase.Answer ? 1f : 0f;
                // A skill it has stopped while it is up: the same ring as a cut's, but it holds.
                float took = ShieldRings;
                if (phase == CounterPhase.Guard && shieldStops.TryGetValue(owner, out var stop))
                {
                    took = kit.Clock - stop.z;
                    hitAt = stop;
                }
                float rang = took < ShieldRings ? 1f : 0f, blow = answer > 0f ? act : took, struck = Mathf.Max(answer, rang);
                float leftOfIt = Mathf.Clamp01(1f - guard / Mathf.Max(0.1f, guardFor));
                float late = phase == CounterPhase.Guard && leftOfIt < 0.28f ? 0.84f + 0.16f * Mathf.Cos(guard * 48f) : 1f;   // running out: it flickers
                var ahead = Quaternion.LookRotation(dir, Vector3.up);

                // ---- the floor: the one square he stands on
                if (there && (phase == CounterPhase.Guard || act < beat))
                {
                    Vector3 over = floorAt - square;
                    float most = side * 0.5f + SquareEdge;
                    if (Mathf.Abs(Vector3.Dot(over, squareWay)) > most || Mathf.Abs(Vector3.Dot(over, Vector3.Cross(Vector3.up, squareWay))) > most)
                    {
                        Vector3 next = floorAt;
                        if (arena == null || arena.SquareAt(floorAt, out next, out side)) { squareWas = square; square = next; stepped = 0f; }
                    }
                    square.y = floorAt.y;
                }
                stepped = Mathf.MoveTowards(stepped, 1f, d / SquareStep);
                float lit = (1f - off) * (1f - Mathf.Clamp01((scar - 0.25f) / 0.75f)), wave = struck * Mathf.Exp(-blow / 0.10f) * (blow < 0.4f ? 1f : 0f);
                if (since < 0f) cutFrom = floorAt;
                Vector3 right = Vector3.Cross(Vector3.up, squareWay);
                ground.Block.SetVector(CrownSizeId, new Vector4(side * 0.5f, side * 0.5f, 0f, 0f));
                ground.Block.SetVector(CounterPartsId, new Vector4(lit * late * Mathf.Clamp01(grew * 3f), formed, front, 0f));
                ground.Block.SetVector(CounterBlowId, new Vector4(scar, 0.2f + 7f * blow, wave, 0f));
                ground.Block.SetVector(CounterHitId, new Vector4(-Vector3.Dot(dir, right), Vector3.Dot(dir, squareWay), half, 0f));
                ground.Level(Vector3.Lerp(squareWas, square, Kit.EaseOut(stepped)) + Vector3.up * ThirdLift, squareWay, side * 0.5f);
                ground.Paint(1f, answer > 0f ? 1f : leftOfIt, 0f, answer * Mathf.Exp(-act / 0.12f), x.age);

                // ---- the shield: raised, struck, broken up into his blade
                if (counterHits.TryGetValue(owner, out var told)) hitAt = told;
                float undone = phase == CounterPhase.Answer ? DarkEase(0.07f, 0.145f, act) : phase == CounterPhase.Idle ? off * 0.98f : 0f;
                shield.Block.SetVector(CrownSizeId, new Vector4(ShieldHalf, ShieldHigh, 0f, 0f));
                shield.Block.SetVector(CounterHitId, new Vector4(hitAt.x, hitAt.y, blow, struck));
                shield.Block.SetVector(CounterBlowId, new Vector4(0f, 0f, 0f, answer > 0f ? 0f : 1f));   // it splits at a cut's blow only
                float knocked = answer * Mathf.Exp(-act / 0.035f) + rang * Mathf.Exp(-took / 0.05f);
                shield.Set(floorAt - dir * (0.10f * knocked), ahead, Vector3.one * (1f - 0.03f * knocked));
                shield.Paint((undone < 1f ? 1f : 0f) * (phase == CounterPhase.Lost ? 1f - off : 1f) * late, grew >= 1f ? 1f : Mathf.Max(0.02f, formed), undone, struck * Mathf.Exp(-blow / 0.10f), x.age);
                if (answer > 0f && !broken && act >= 0.06f)
                {
                    broken = true;
                    ShieldToBlade(owner, floorAt, ahead, hitAt, Mathf.Max(0.05f, beat - act));
                }
                if (phase == CounterPhase.Idle && !broken)
                {
                    broken = true;
                    ShieldFalls(floorAt, ahead);
                }

                // ---- his blade, alight with what it took
                float hot = answer * DarkEase(0.07f, beat, act) * (1f - DarkEase(0.10f, 0.26f, since));
                heat = Mathf.MoveTowards(heat, hot, d * 14f);
                var fighter = there ? owner.Fighter : null;
                if (fighter != null && fighter.SwordBody != null)
                {
                    Vector3 hilt = fighter.BladeRoot, tip = fighter.DrawnTip, blade = tip - hilt;
                    glow.Face((hilt + tip) * 0.5f, blade.normalized, ViewCamera, 0.20f, blade.magnitude * 0.5f + 0.12f);
                    glow.Paint(heat * 0.6f, 1f, 0f, 0.7f, x.age);
                    // Light over the steel: it runs up from the hilt as the pieces reach it, and flakes off after the cut.
                    float up = DarkEase(0.06f, beat + 0.01f, act), flaked = Mathf.Clamp01((since - cut * 0.55f) / 0.22f);
                    bool shines = answer > 0f && up > 0.02f && flaked < 1f;
                    if (shines && steel == null)
                    {
                        steel = fighter.SwordModel != null ? fighter.SwordModel.GetComponentInChildren<MeshFilter>() : null;
                        if (steel != null && steel.sharedMesh != null && steelLit == null)
                            steelLit = new CrownPart(kit, matCounterSteel, steel.sharedMesh, "King counter (his blade, alight)") { Wear = pal };
                    }
                    if (steelLit != null && steel != null)
                    {
                        var on = steel.transform;
                        steelLit.Block.SetVector(CrownSizeId, new Vector4(on.InverseTransformPoint(hilt).y, steel.sharedMesh.bounds.max.y, 0f, 0f));
                        steelLit.Set(on.position, on.rotation, on.lossyScale);
                        steelLit.Paint(shines ? 1f : 0f, up >= 1f ? 1f : up, flaked, heat, x.age);
                    }
                }
                else { glow.Paint(0f, 1f, 0f, 0f, x.age); steelLit?.Paint(0f, 1f, 0f, 0f, x.age); }

                // ---- the cut
                float burnt = Mathf.Clamp01((since - cut * SwordFightSkills.KingStrikeAt - ArcHang - 0.05f) / ArcBurn);
                if (answer > 0f && since > 0f && burnt < 1f)
                {
                    arc.Set(cutFrom + Vector3.up * CounterHeight, ahead * Quaternion.AngleAxis(CounterLean, Vector3.forward), Vector3.one * (reach * ArcWithin));
                    arc.Paint(1f, front, burnt, 0f, x.age);
                }
                else arc.Paint(0f, 0f, 0f, 0f, x.age);

                if (lamp != null)
                {
                    lamp.color = pal.main;
                    lampGo.transform.position = hips + dir * 0.55f + Vector3.up * 0.25f;
                    lamp.intensity = (0.15f * formed * (1f - answer) * (1f - off) + 0.4f * struck * Mathf.Exp(-blow / 0.10f) + 0.25f * heat) * GameSettings.FlashScale;
                }
                return true;
            };
            return f;
        }

        // ---------------------------------------------------------------- the moments

        /// <summary>The block (host's word): where on the shield the blow met it.</summary>
        void KingCounterTold(SfFxEvent e)
        {
            var s = e.by;
            if (s == null || s.Pawn == null) return;
            Vector3 dir = Kit.FlatDir(e.dir, s.Pawn.Facing), floorAt = Kit.FloorUnder(s.Pawn.Hips.position, 1.5f);
            Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(dir, Vector3.up)) * (OnBlade(s.Fighter, e.at) - floorAt);
            float across = Mathf.Atan2(local.x, Mathf.Max(0.05f, local.z)) * ShieldOut / ShieldHalf;
            counterHits[s] = new Vector3(Mathf.Clamp(across, -0.55f, 0.55f), Mathf.Clamp((local.y - ShieldFoot) / ShieldHigh, 0.35f, 0.8f), 0f);
        }

        /// <summary>2026-12-31 (the user: "반격은 하지 말고 방패로 막게끔"): a skill's blow stopped on his raised shield. The shield and his
        /// square ring with it (NewCounter); here the flash where it landed, the air thrown back and a short, light beat: half
        /// a cut's, for the guard goes on and nothing is answered.</summary>
        void KingShieldStops(SfFxEvent e)
        {
            var s = e.by;
            var king = s.Pawn;
            Vector3 toward = Kit.FlatDir(e.dir, king.Facing), floorAt = Kit.FloorUnder(king.Hips.position, 1.5f);
            var ahead = Quaternion.LookRotation(toward, Vector3.up);
            Vector3 local = Quaternion.Inverse(ahead) * (e.at - floorAt);
            float across = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(0.05f, local.z)) * ShieldOut / ShieldHalf, -0.55f, 0.55f);
            float up = Mathf.Clamp((local.y - ShieldFoot) / ShieldHigh, 0.35f, 0.8f);
            shieldStops[s] = new Vector3(across, up, kit.Clock);
            Vector3 at = floorAt + ahead * OnShield(across, up);
            if (KingNew) CrownFlash(at + toward * 0.03f, Vector3.up, 0.42f, 0.16f, CounterColors);
            Air.Kick(at, toward, 1.2f, null, 0.05f, 1.8f, 1.2f);
            SparkLight(at, 1.1f, 0.18f, 1.5f, KingGold);
            LensShock(king, e.target, 0.4f, 0.14f);
            HitStop(3, king, e.target);
            Shake(king, e.target, 0.06f, 6);
        }

        /// <summary>The shield's pieces: knocked off it, then drawn into his raised blade by the time he cuts.</summary>
        void ShieldToBlade(SwordFightSkills owner, Vector3 floorAt, Quaternion ahead, Vector3 hitAt, float seconds)
        {
            const int Count = 9;
            var pal = CounterColors;
            var parts = new CrownPart[Count];
            var at = new Vector3[Count]; var v = new Vector3[Count]; var turn = new Quaternion[Count]; var spin = new Vector3[Count];
            var size = new float[Count]; var on = new float[Count]; var wait = new float[Count];
            for (int i = 0; i < Count; i++)
            {
                parts[i] = new CrownPart(kit, matCrownBlade, meshCrownShard, "King counter (piece of the shield)") { Wear = pal };
                float y = Random.Range(0.16f, 0.92f), wide = 1f - Mathf.Pow(Mathf.Clamp01((0.52f - y) / 0.52f), 2.1f), u = Random.Range(-0.95f, 0.95f) * wide;
                Vector3 local = OnShield(u, y);
                at[i] = floorAt + ahead * local;
                Vector3 out_ = ahead * new Vector3(local.x, 0f, local.z).normalized;
                v[i] = out_ * Random.Range(0.5f, 1.1f) + ahead * new Vector3((u - hitAt.x) * 1.0f, (y - hitAt.y) * 1.2f, 0f) + Random.insideUnitSphere * 0.3f;
                turn[i] = ahead * Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(-40f, 40f), Random.Range(0f, 360f));
                spin[i] = Random.onUnitSphere * Random.Range(200f, 620f);
                size[i] = Random.Range(0.10f, 0.18f);
                on[i] = Random.Range(0.12f, 0.95f);
                wait[i] = Random.Range(0.12f, 0.38f);
            }
            float t = 0f;
            var fx = kit.Run(3f, (x, d) =>
            {
                // On the skill's own clock where it can be read, so a held blow holds them in the air too.
                t += d;
                var fighter = owner != null ? owner.Fighter : null;
                bool blade = fighter != null && fighter.SwordBody != null;
                float k = t / Mathf.Max(0.03f, seconds);
                if (k >= 1f) return false;
                for (int i = 0; i < Count; i++)
                {
                    v[i] *= Mathf.Exp(-9f * d);
                    at[i] += v[i] * d;
                    turn[i] = Quaternion.AngleAxis(spin[i].magnitude * d, spin[i].normalized) * turn[i];
                    float pulled = Mathf.Clamp01((k - wait[i]) / (0.98f - wait[i]));
                    pulled = pulled * pulled * pulled;
                    Vector3 to = blade ? Vector3.Lerp(fighter.BladeRoot, fighter.BladeTip, on[i]) : at[i];
                    Vector3 now = Vector3.Lerp(at[i], to, pulled);
                    parts[i].Set(now, turn[i], new Vector3(0.6f, 1f, 0.6f) * (size[i] * (1f - 0.75f * pulled)));
                    parts[i].Paint(1f, 1f, 0f, 0.4f + 1.4f * pulled, x.age);
                }
                return true;
            });
            fx.end = () => { foreach (var p in parts) p.Destroy(); };
        }

        /// <summary>Nobody struck him: a few pieces of the shield drop and go out.</summary>
        void ShieldFalls(Vector3 floorAt, Quaternion ahead)
        {
            var pal = CounterColors;
            for (int i = 0; i < 3; i++)
            {
                Vector3 local = OnShield(-0.6f + 0.6f * i, 0.45f);
                CrownBreak(floorAt + ahead * local, ahead * Quaternion.Euler(0f, 0f, 90f), Vector3.up * 0.1f, 2, pal, 0.45f);
            }
        }

        /// <summary>Whoever the cut reached: the light's own flash on them, over the gold cut they already show.</summary>
        void KingCounterHitFx(SfFxEvent e)
        {
            if (e.target == null) return;
            var pal = CounterColors;
            Vector3 way = Kit.FlatDir(e.dir, Vector3.forward), at = e.target.bodies[(int)BodyId.Chest].transform.position - way * 0.22f;
            Vector3 across = Vector3.Cross(Vector3.up, way);   // to his right: the cut goes the other way, and down
            CrownFlash(at, (-across + Vector3.down * 0.25f).normalized, 0.45f, 0.16f, pal);
        }
    }
}
