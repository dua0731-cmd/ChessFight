using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1033 ⑧ (2027-01-01, the user's plan for the ultimates, ② 성검 소환: "기준은 그림자 비숍 … 은색과 먹색"): the bishop's
    /// ultimate in Sword Fight drawn as his 그림자 비숍 is - ink and silver - in place of the gold chains, the winch, the clouds, the
    /// gate of light and the hologram (PawnRushSkillFx.HolyDescent.cs keeps those for anyone else):
    /// <list type="number">
    /// <item>holes of ink open under the enemies' feet (exactly as wide as the rule takes: RagdollPawn.HdHole) and chains of real
    /// silver links rear up out of them; whoever is still in one when they strike is wound in them;</item>
    /// <item>the chains wind onto a ball of silver chain over a hole in the middle, heave by heave, and the dragged tear a groove into
    /// the board;</item>
    /// <item>his own sword, giant, plain steel with its grain and its thickness, comes down out of a hole of ink overhead;</item>
    /// <item>where it lands the board splits in an X: boards heave up along both arms, splinters, silver and threads go straight up;</item>
    /// <item>the sword turns to ink from the board up and runs down into it, and only the X stays a moment.</item>
    /// </list>
    /// The sounds and the beats' times are as they were.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class HdInkHole
        {
            public RagdollPawn who;
            public Vector3 at;
            public float born, lead, caughtAt = -1f, shutAt = -1f, turn;
            public BreakPart pool;
        }

        sealed class HdBreakFx
        {
            public readonly List<HdInkHole> holes = new List<HdInkHole>();
            public BreakPart mouth, sky, core;
            public readonly List<BreakRibbon> air = new List<BreakRibbon>();
            public readonly Dictionary<RagdollPawn, BreakTrail> drags = new Dictionary<RagdollPawn, BreakTrail>();
            public readonly Dictionary<RagdollPawn, float> dragged = new Dictionary<RagdollPawn, float>();
            public Material blade;
            public Transform shade;
            public float ball = 0.2f, ballY, spin, dust;
            public bool up, broken, plunged;
            public Vector3 ballAt;
        }

        static readonly int BladeFootId = Shader.PropertyToID("_Foot"), BladeAcrossId = Shader.PropertyToID("_Across"), BladeRoofId = Shader.PropertyToID("_Roof"),
            BladeInkId = Shader.PropertyToID("_Ink"), BladeMeltId = Shader.PropertyToID("_Melt");

        /// <summary>The ball of chain: how big it is (m) as the chains start and once they are in, how high its middle hangs.</summary>
        const float HdBallSmall = 0.24f, HdBallBig = 0.50f, HdBallHigh = 0.92f;
        /// <summary>After the blow: the sword stands, then is ink all the way up, then is gone into the board (s).</summary>
        const float HdBladeStands = 0.55f, HdBladeInk = 1.05f, HdBladeGone = 2.7f;

        Shader hdBladeShader;

        void HdBreakPrewarm(System.Action<Material, Mesh> draw)
        {
            if (hdBladeShader == null) hdBladeShader = Resources.Load<Shader>("SwordFightSkillFx/SwordUltBlade");
            if (hdBladeShader == null) return;
            var m = new Material(hdBladeShader) { name = "Ult break blade", hideFlags = HideFlags.HideAndDontSave };
            materials.Add(m);
            draw(m, meshBreakShards[0]);
        }

        // ---------------------------------------------------------------- the key

        void HdBreakCast(UltShow u, HdFx f)
        {
            BreakBuild();
            var ink = BreakBishop;
            var k = f.broke = new HdBreakFx();
            // (Silver, lit: the skills' links. Not all metal - the show's dark leaves it nothing to mirror.)
            f.chainMat = LitMaterials.NewLit(new Color(0.80f, 0.83f, 0.88f), 0.72f, 0.65f);
            LitMaterials.SetEmission(f.chainMat, HdrA(new Color(0.86f, 0.90f, 1f), 0.40f));
            f.chainMat.enableInstancing = true;
            f.made.Add(f.chainMat);
            for (int i = 0; i < 3; i++) k.air.Add(new BreakRibbon(this, ink, "bishop thread", matBreakRibbon));
            var by = u.by;
            if (by == null) return;
            HdSound(HdSnd.Rise, SwordCueLevel(u));
            Vector3 feet = FloorUnder(by);
            BreakDust(feet, 16, 0.4f, 4f, Vector3.zero, 0.9f);
            float wind = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (u.gone || !ults.Contains(u) || by == null) return false;
                if (f.stage >= RagdollPawn.HdBlow || !u.Playing) return age < 0.1f;
                wind += dt * 16f;
                while (wind >= 1f)
                {
                    wind -= 1f;
                    float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.45f, 0.9f);
                    Vector3 at = by.Hips.position + new Vector3(Mathf.Cos(a) * r, Random.Range(-0.9f, 0.4f), Mathf.Sin(a) * r);
                    Vector3 swirl = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Random.Range(0.6f, 1.2f) + Vector3.up * Random.Range(0.5f, 1.3f);
                    motes.Emit(at, swirl, Random.Range(0.02f, 0.04f), Random.Range(0.8f, 1.4f), Tint(SwordSide(by, ink.mote), Random.value * 0.4f));
                }
                return true;
            }));
        }

        /// <summary>The hole in the middle and the ball that comes up out of it, as soon as the middle is known (when the winch did).</summary>
        void HdBallBegin(UltShow u, HdFx f)
        {
            var k = f.broke;
            if (k.core != null) return;
            f.winchAt = Clock;
            HdSound(HdSnd.Winch, 0.8f * UltAudience(u, f.mid));
            k.mouth = BreakPoolMake("bishop mouth", BreakBishop, BreakOf(u));
            k.core = BreakMake("bishop ball", meshSphere, matBreakMetal, BreakBishop);
            k.ball = HdBallSmall;
        }

        // ---------------------------------------------------------------- 1: the holes

        /// <summary>A hole under one of them (RagdollPawn.HdHole; <paramref name="e"/>.at its middle, .size s until the chains).</summary>
        void HdHoleFx(UltShow u, HdFx f, SkillFxEvent e)
        {
            var k = f.broke;
            if (k == null) return;
            var b = BreakOf(u);
            var h = new HdInkHole { who = e.target, at = e.at, born = Clock, lead = Mathf.Max(0.1f, e.size), turn = Random.value * 360f };
            if (b != null) h.at.y = b.y;
            h.pool = BreakPoolMake("bishop hole", BreakBishop, b);
            k.holes.Add(h);
            BreakStrike(b, h.at, HdHoleWide * 1.5f, 0.7f, 0.35f, h.lead + 0.6f, 1.2f);
            BreakDust(h.at, 5, HdHoleWide, 1.2f, Vector3.zero, 0.6f);
            HdSound(HdSnd.Chain, 0.28f * UltAudience(u, h.at), Random.Range(0.70f, 0.78f), Random.Range(0f, 0.05f));
        }

        float HdHoleWide => Params != null && Params.hdHoleR > 0f ? Params.hdHoleR : 1f;

        /// <summary>The holes each frame: open at once to their whole width (that is how far one has to get), the chains rearing up out
        /// of them higher and higher until they strike; shut once whoever it was is dragged off, or has got away.</summary>
        void HdHolesStep(UltShow u, HdFx f, float dt)
        {
            var k = f.broke;
            float now = Clock, wide = HdHoleWide;
            for (int i = k.holes.Count - 1; i >= 0; i--)
            {
                var h = k.holes[i];
                float age = now - h.born;
                if (h.shutAt < 0f)
                {
                    if (!u.Playing) h.shutAt = now;
                    else if (f.stage == RagdollPawn.HdBind && h.caughtAt < 0f && now - f.bindAt > 0.05f) h.shutAt = now;
                    else if (f.stage > RagdollPawn.HdBind) h.shutAt = now;
                    else if (age > h.lead + 1.5f) h.shutAt = now;
                }
                float shut = h.shutAt < 0f ? 0f : Mathf.Clamp01((now - h.shutAt) / 0.38f);
                if (shut >= 1f)
                {
                    h.pool.Free();
                    k.holes.RemoveAt(i);
                    continue;
                }
                float near = Mathf.Clamp01(age / h.lead), fill = BreakEase(age / 0.26f) * (1f - shut * shut);
                BreakPoolLay(h.pool, h.at + Vector3.up * 0.036f, wide * 1.03f, fill, 1f, 0.46f + 0.40f * near);
                if (Random.value < dt * (6f + 16f * near) && shut <= 0f)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    motes.Emit(h.at + way * wide * Random.Range(0.5f, 1f) + Vector3.up * 0.05f, Vector3.up * Random.Range(0.6f, 1.6f) - way * 0.3f, Random.Range(0.02f, 0.045f),
                        Random.Range(0.5f, 0.9f), Tint(SwordSide(u.by, BreakBishop.mote), 0.3f));
                }
                // The three chains: out of the hole's own dark, rearing like snakes, their heads bent in over whoever stands there.
                float missed = h.caughtAt < 0f && h.shutAt >= 0f ? Smooth01((now - h.shutAt) / 0.3f) : 0f;
                float rise = Smooth01((age - 0.16f) / (h.lead - 0.22f)) * (1f - missed);
                float snap = h.caughtAt < 0f ? 0f : BreakEase((now - h.caughtAt) / 0.13f);
                if (h.caughtAt >= 0f && shut > 0f) continue;   // (torn out of the hole: HdBoundStep has them round the body)
                for (int c = 0; c < 3; c++) HdSnake(h, c, rise, snap, wide, now);
            }
        }

        /// <summary>One chain of a hole: rearing (<paramref name="rise"/>), then struck home round the body (<paramref name="snap"/>).</summary>
        void HdSnake(HdInkHole h, int c, float rise, float snap, float wide, float now)
        {
            if (rise <= 0.02f && snap <= 0f) return;
            float ang = (h.turn + c * 120f + 24f * Mathf.Sin(now * 1.3f + c)) * Mathf.Deg2Rad;
            var way = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            var side = new Vector3(-way.z, 0f, way.x);
            hdPath.Clear();
            const int N = 22;
            Vector3 low = Vector3.zero, axis = Vector3.up, left = Vector3.right, other = Vector3.forward;
            if (snap > 0f && h.who != null) HdRound(h.who, out low, out axis, out left, out other);
            float tall = 1.55f * rise;
            for (int i = 0; i < N; i++)
            {
                float t = i / (N - 1f);
                float lean = Mathf.Lerp(0.70f, 0.98f, Mathf.Sin(t * Mathf.PI * 0.62f)) - 0.95f * Mathf.Pow(t, 3.2f) * rise;
                Vector3 p = h.at + way * (wide * lean) + side * (0.13f * Mathf.Sin(t * 6.5f - now * 5f + c * 2f) * t) + Vector3.up * (-0.30f + (tall + 0.30f) * t);
                if (snap > 0f)
                {
                    Vector3 root = h.at + way * (wide * 0.62f) + Vector3.down * 0.3f, q;
                    if (t < 0.35f) q = Vector3.Lerp(root, HdCoil(low, axis, left, other, c, 0f), t / 0.35f);
                    else q = HdCoil(low, axis, left, other, c, (t - 0.35f) / 0.65f);
                    p = Vector3.Lerp(p, q, snap);
                }
                hdPath.Add(p);
            }
            HdLay(hdPath, 0.19f);
        }

        /// <summary>A body to wind a chain round: its foot, its own up (as long as it is), two ways across it.</summary>
        static void HdRound(RagdollPawn p, out Vector3 low, out Vector3 axis, out Vector3 left, out Vector3 other)
        {
            Vector3 hips = p.Hips.position, chest = ChestOf(p);
            axis = chest - hips;
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.up * 0.4f;
            Vector3 up = axis.normalized;
            low = hips - up * 0.22f;
            axis = up * (axis.magnitude + 0.42f);
            left = Vector3.Cross(up, Vector3.forward);
            if (left.sqrMagnitude < 1e-3f) left = Vector3.Cross(up, Vector3.right);
            left.Normalize();
            other = Vector3.Cross(up, left);
        }

        /// <summary>Along chain <paramref name="c"/> of the three round a body (0..1): a turn and a quarter each, crossing one another.</summary>
        static Vector3 HdCoil(Vector3 low, Vector3 axis, Vector3 left, Vector3 other, int c, float t)
        {
            float a = (c * 120f + (c == 1 ? -1f : 1f) * t * 450f) * Mathf.Deg2Rad;
            float h = Mathf.Clamp01(0.06f + 0.30f * c + (c == 1 ? -1f : 1f) * 0.26f * (t - 0.5f) + 0.10f);
            return low + axis * h + (left * Mathf.Cos(a) + other * Mathf.Sin(a)) * (0.37f - 0.05f * h);
        }

        /// <summary>The chains strike (HdWarnFx, for each one they hold).</summary>
        void HdBreakCaught(UltShow u, HdFx f, SkillFxEvent e)
        {
            var k = f.broke;
            var b = BreakOf(u);
            foreach (var h in k.holes) if (h.who == e.target) h.caughtAt = Clock;
            Vector3 at = Ground(e.at);
            BreakStrike(b, at, 1.3f, 0.95f, 0.8f, 2.4f, 1.6f);
            BreakChips(b, at, 5, Vector3.zero, 2.8f);
            BreakDust(at, 8, 0.5f, 2.6f, Vector3.zero, 0.7f);
            SparkBurst(ChestOf(e.target), 12, BreakSpark(u), Vector3.up, 80f, 2f, 6f, 0.35f, 0.03f);
            f.chains.Add(new HdChain { p = e.target, square = Mathf.Clamp(e.count, 0, 3), born = Clock, flight = Mathf.Max(0.12f, e.size * 0.55f), wraps = true, size = 1f });
        }

        // ---------------------------------------------------------------- 2: the ball of chain, the drag

        void HdBallStep(UltShow u, HdFx f, float dt)
        {
            var k = f.broke;
            if (k.core == null) return;
            float now = Clock, since = now - f.stageAt;
            float up = Mathf.Clamp01((now - f.winchAt - 0.15f) / 0.75f), over = up - 1f;
            float rise = up >= 1f ? 1f : 1f + 1.6f * over * over * over + 0.6f * over * over;
            float sink = f.blowAt >= 0f || u.Playing ? 0f : Smooth01((now - u.endAt) / 0.5f);
            if (f.stage == RagdollPawn.HdDown && f.blowAt < 0f) sink = Mathf.Max(sink, Smooth01(since / 0.4f));   // (nobody held: it goes back down)
            // The hole under it: open with it; wide again for the sword to run down into.
            float a = f.blowAt >= 0f ? now - f.blowAt : -1f;
            float mouth = 0.62f + 0.35f * Mathf.InverseLerp(HdBallSmall, HdBallBig, k.ball);
            if (a >= 0f) mouth = Mathf.Lerp(mouth, 2.1f, Smooth01((a - 0.35f) / 1.2f));
            float open = BreakEase((now - f.winchAt) / 0.3f) * (1f - sink) * (a >= 0f ? 1f - Smooth01((a - HdBladeGone + 0.15f) / 0.5f) : 1f);
            BreakPoolLay(k.mouth, f.mid + Vector3.up * 0.040f, mouth, open, 1f, 0.42f);   // (ink: its torn lip only catches the light)
            if (k.broken)
            {
                k.core.Show(false);
                return;
            }
            if (up >= 1f && !k.up)
            {
                k.up = true;
                SparkBurst(f.mid + Vector3.up * 0.1f, 12, BreakSpark(u), Vector3.up, 70f, 1.5f, 5f, 0.5f, 0.03f);
                BreakDust(f.mid, 10, 0.6f, 2.4f, Vector3.zero, 0.7f);
            }
            if (f.stage == RagdollPawn.HdBind)
            {
                // Paying out: it spins back and shrinks as the chain leaves it.
                k.spin -= 900f * (1f - Mathf.Clamp01(since / Mathf.Max(0.05f, f.stageLen))) * dt;
                k.ball = Mathf.MoveTowards(k.ball, HdBallSmall * 0.8f, dt * 0.3f);
            }
            else if (f.stage == RagdollPawn.HdDrag)
            {
                // Winding in as the host reels them (RagdollPawn.HdReel), a jolt on each heave.
                float uu = Mathf.Clamp01(since / Mathf.Max(0.05f, f.stageLen)), kk = RagdollPawn.HdReel(uu);
                k.spin += (kk - f.drumK) * 1500f;
                f.drumK = kk;
                k.ball = Mathf.Lerp(HdBallSmall * 0.8f, HdBallBig, kk);
                int pull = Mathf.FloorToInt(uu * RagdollPawn.HdPulls);
                if (uu < 1f && pull > f.heave)
                {
                    f.heave = pull;
                    f.heaveAt = now;
                    SparkBurst(k.ballAt, 12, BreakSpark(u), Vector3.up, 80f, 2f, 6f, 0.35f, 0.03f);
                    BreakDust(f.mid, 8, 0.8f, 2.6f, Vector3.zero, 0.6f);
                    BreakStrike(BreakOf(u), f.mid, 1.4f + 0.25f * pull, 0.75f, 0.6f, 1.6f, 1.4f);
                    var me = Viewer;
                    if (me != null && Vector3.Distance(me.Hips.position, f.mid) < 14f) Shake(0.035f, 0.14f);
                    HdSound(HdSnd.Heave, 0.85f * UltAudience(u, f.mid), 0.95f + 0.025f * pull);
                }
            }
            else k.spin += dt * 24f;
            float come = f.stage == RagdollPawn.HdSword ? Mathf.Clamp01(since / f.stageLen) : 0f;
            float dip = f.heaveAt >= 0f ? 0.10f * Mathf.Exp(-(now - f.heaveAt) * 9f) : 0f;
            k.ballAt = f.mid + Vector3.up * (Mathf.Lerp(-0.6f, HdBallHigh + 0.04f * Mathf.Sin(now * 1.9f) - dip, rise) * (1f - sink) - 0.7f * sink)
                + new Vector3(Mathf.Sin(now * 53f), 0f, Mathf.Cos(now * 47f)) * (0.012f * come);
            if (k.ballAt.y < f.mid.y - k.ball) { k.core.Show(false); return; }
            var turn = Quaternion.Euler(9f * Mathf.Sin(now * 1.1f), k.spin, 7f);
            // Its middle: dark steel, so that no light shows through the links.
            k.core.tf.SetPositionAndRotation(k.ballAt, turn);
            k.core.tf.localScale = Vector3.one * (k.ball * 1.86f);
            BreakPaint(k.core, 0.45f);
            k.core.block.SetFloat(BreakHeatId, 0.15f + 0.4f * come);
            k.core.block.SetFloat(BreakFlareId, 0f);
            k.core.Show(true);
            k.core.Apply();
            // Wound every way, as thread is: great circles, each turned from the last.
            int rounds = 6 + Mathf.RoundToInt(6f * Mathf.InverseLerp(HdBallSmall, HdBallBig, k.ball));
            for (int j = 0; j < rounds; j++)
            {
                var q = turn * Quaternion.AngleAxis(j * 137.5f, Vector3.up) * Quaternion.AngleAxis(34f + j * 53f % 71f, Vector3.right);
                float r = k.ball * (0.97f + 0.05f * (j % 3));
                hdPath.Clear();
                for (int i = 0; i <= 18; i++)
                {
                    float an = i / 18f * Mathf.PI * 2f;
                    hdPath.Add(k.ballAt + q * new Vector3(Mathf.Cos(an) * r, 0f, Mathf.Sin(an) * r));
                }
                HdLay(hdPath, 0.15f);
            }
        }

        /// <summary>Those held: the three chains round each body, and the one from the ball that has hold of them, taut on each
        /// heave; what each tears into the board as it is dragged.</summary>
        void HdBoundStep(UltShow u, HdFx f, float dt)
        {
            var k = f.broke;
            float now = Clock;
            bool reeling = f.stage == RagdollPawn.HdDrag && now - f.stageAt < f.stageLen;
            float heave = reeling && f.heaveAt >= 0f ? Mathf.Exp(-(now - f.heaveAt) * 7f) : 0f;
            var b = BreakOf(u);
            foreach (var c in f.chains)
            {
                if (c.broken || c.p == null || !c.p.gameObject.activeInHierarchy) continue;
                HdRound(c.p, out var low, out var axis, out var left, out var other);
                if (f.stage > RagdollPawn.HdBind)
                    for (int i = 0; i < 3; i++)
                    {
                        hdPath.Clear();
                        for (int j = 0; j <= 16; j++) hdPath.Add(HdCoil(low, axis, left, other, i, j / 16f));
                        HdLay(hdPath, 0.19f);
                    }
                // From the ball: out as they are caught, hanging a little between heaves, straight on each.
                float sIn = Mathf.Clamp01((now - c.born) / c.flight);
                Vector3 to = low + axis * 0.45f, way = Flat(to - k.ballAt);
                way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
                Vector3 from = k.ballAt + (way + Vector3.up * 0.25f).normalized * (k.ball * 0.95f), at = to - way * 0.33f;
                float dist = (at - from).magnitude, sag = f.stage == RagdollPawn.HdBind ? 0.10f : reeling ? 0.07f * (1f - heave) : 0.03f;
                Vector3 ctrl = Vector3.Lerp(from, at, 0.5f) + Vector3.up * (sIn < 1f ? 0.16f * dist + 0.4f : -sag * dist);
                float shake = reeling ? 0.012f + 0.05f * heave : f.stage == RagdollPawn.HdSword ? 0.02f + 0.05f * Mathf.Clamp01((now - f.stageAt) / f.stageLen) : 0f;
                ctrl += new Vector3(Mathf.Sin(now * 43f + c.square), Mathf.Sin(now * 31f), Mathf.Cos(now * 37f + c.square)) * shake;
                float reach = 1f - Mathf.Pow(1f - sIn, 2.2f);
                hdPath.Clear();
                for (int i = 0; i <= 20; i++)
                {
                    float t = reach * i / 20f, w = 1f - t;
                    hdPath.Add(w * w * from + 2f * w * t * ctrl + t * t * at);
                }
                HdLay(hdPath, 0.22f);
                if (heave > 0.6f && Random.value < 0.25f)
                    sparks.Emit(hdPath[Random.Range(0, hdPath.Count)], Random.insideUnitSphere * 1.6f, 0.025f, 0.25f, Tint(BreakSpark(u), 0.3f));
                // The groove it tears, and the board giving under it.
                if (b == null) continue;
                Vector3 feet = c.p.FeetPoint;
                if (reeling)
                {
                    if (!k.drags.TryGetValue(c.p, out var trail))
                    {
                        k.drags[c.p] = trail = BreakTrailMake(BreakBishop, b.y + 0.027f, 0.115f, 6.5f, 0.85f, 0.7f);
                        k.dragged[c.p] = 0f;
                    }
                    var p = new Vector3(feet.x, b.y, feet.z);
                    if (BreakTrailTo(trail, p))
                    {
                        if (trail.longs - k.dragged[c.p] > 0.55f)
                        {
                            k.dragged[c.p] = trail.longs;
                            BreakStrike(b, p, 0.62f, 0.66f, 0.45f, 2.2f, 2f);
                        }
                        if (Random.value < 0.14f) BreakChips(b, p, 1, Flat(f.mid - p).normalized * -1.2f, 2f);
                        if (Random.value < 0.4f) BreakDust(p, 1, 0.25f, 1.2f, p - f.mid, 0.6f);
                    }
                }
                else if (k.drags.TryGetValue(c.p, out var trail) && !trail.done && f.stage > RagdollPawn.HdDrag) trail.done = true;
            }
        }

        // ---------------------------------------------------------------- the four middle squares

        /// <summary>Where it will strike (the same four squares at the same time): their edges red-hot, hotter as the sword comes.</summary>
        void HdBreakSquares(UltShow u, HdFx f)
        {
            float side = FamSquare * 0.5f - 0.02f;
            for (int i = 0; i < 4; i++)
            {
                var p = Params;
                Vector3 at = p != null ? RagdollPawn.HdSquarePoint(p, f.mid, i) : f.mid;
                at.y = (BreakOf(u) != null ? BreakOf(u).y : f.mid.y) + 0.030f;
                BreakRimHeld(u, at, side, age =>
                {
                    float gone = f.blowAt >= 0f ? Clock - f.blowAt : !u.Playing || u.gone ? 1f : -1f;
                    if (gone > 0.7f) return -1f;
                    float come = f.stage == RagdollPawn.HdSword ? Mathf.Clamp01((Clock - f.stageAt) / f.stageLen) : 0f;
                    float beat = 0.5f + 0.5f * Mathf.Sin(Clock * Mathf.Lerp(4f, 11f, come));
                    float h = Mathf.Clamp01(age / 0.3f) * Mathf.Lerp(0.72f + 0.12f * beat, 1.35f + 0.2f * beat, come);
                    return gone < 0f ? h : 1.3f * (1f - gone / 0.7f);
                });
            }
        }

        // ---------------------------------------------------------------- 3: the sword

        /// <summary>His own sword leaves his hip for the hole overhead; the giant is the same model in plain steel.</summary>
        void HdBladeBegin(UltShow u, HdFx f)
        {
            var by = u.by;
            var k = f.broke;
            if (by == null || f.giant != null) return;
            var fighter = by.GetComponent<SwordFightPawn>();
            f.real = fighter != null ? fighter.SwordModel : null;
            GameObject source = f.real != null ? f.real.gameObject : Resources.Load<GameObject>("SwordFightSwords/" + PieceKind.Bishop);
            if (source == null) return;
            if (f.real != null)
            {
                foreach (var r in f.real.GetComponentsInChildren<Renderer>())
                    if (r != null && !r.forceRenderingOff)
                    {
                        r.forceRenderingOff = true;
                        f.hidden.Add(r);
                    }
                var fly = Object.Instantiate(source, root, false);
                fly.name = "Hd flying sword";
                fly.SetActive(true);
                fly.transform.SetPositionAndRotation(f.real.position, f.real.rotation);
                fly.transform.localScale = f.real.lossyScale;
                foreach (var r in fly.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
                f.flyer = fly.transform;
                f.flyFrom = f.real.position;
                f.flyFromRot = f.real.rotation;
                f.made.Add(fly);
            }
            k.sky = BreakPoolMake("bishop sky", BreakBishop, null);
            if (hdBladeShader == null) hdBladeShader = Resources.Load<Shader>("SwordFightSkillFx/SwordUltBlade");
            if (hdBladeShader == null) return;
            k.blade = new Material(hdBladeShader) { name = "Hd blade", hideFlags = HideFlags.HideAndDontSave };
            k.blade.SetColor(BreakEdgeId, BreakBishop.edge);
            k.blade.SetColor(BreakLipId, BreakBishop.lip);
            k.blade.SetColor(BreakDeepId, BreakBishop.deep);
            f.made.Add(k.blade);
            var giant = Object.Instantiate(source, root, false);
            giant.name = "Hd holy sword";
            SwordSelfSided(giant.transform);   // (steel, whoever looks: as every solid thing of an ultimate)
            giant.transform.localPosition = Vector3.zero;
            giant.transform.localRotation = Quaternion.identity;
            giant.transform.localScale = Vector3.one;
            Bounds box = HdLocalBounds(giant.transform);
            f.giantLen = HdSwordSquares * FamSquare;
            f.giantK = f.giantLen / Mathf.Max(0.2f, box.size.y);
            f.tipLocal = new Vector3(box.center.x, box.max.y, box.center.z);
            foreach (var c in giant.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            // Its shadow: the same model as it was made, seen by the light only.
            var shade = Object.Instantiate(giant, giant.transform, false);
            shade.name = "shadow";
            shade.transform.localPosition = Vector3.zero;
            shade.transform.localRotation = Quaternion.identity;
            shade.transform.localScale = Vector3.one;
            k.shade = shade.transform;
            foreach (var r in giant.GetComponentsInChildren<Renderer>(true))
            {
                r.forceRenderingOff = false;
                r.enabled = true;
                if (r.transform.IsChildOf(shade.transform))
                {
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    continue;
                }
                var mats = r.sharedMaterials;
                Texture paint = mats.Length > 0 && mats[0] != null && mats[0].HasProperty("_BaseMap") ? mats[0].GetTexture("_BaseMap") : mats.Length > 0 && mats[0] != null ? mats[0].mainTexture : null;
                if (paint != null) k.blade.mainTexture = paint;
                for (int i = 0; i < mats.Length; i++) mats[i] = k.blade;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            f.giant = giant.transform;
            f.giantSpin = Random.Range(0f, 360f);
            giant.SetActive(false);
            f.made.Add(giant);
            var go = new GameObject("Hd sky light");
            go.transform.SetParent(root, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = SwordSide(by, BreakBishop.key);
            l.spotAngle = 56f;
            l.innerSpotAngle = 26f;
            l.intensity = 0f;
            l.shadows = LightShadows.Soft;
            l.renderMode = LightRenderMode.ForcePixel;
            f.gateLight = l;
            f.made.Add(go);
        }

        void HdBladeStep(UltShow u, HdFx f, Camera cam)
        {
            var k = f.broke;
            if (!f.haveMid || f.stage < RagdollPawn.HdSword || f.stage == RagdollPawn.HdDown && f.blowAt < 0f) { k.sky?.Show(false); return; }
            var s = Params;
            float plunge = s != null ? s.hdPlunge : 0.22f, roof = HdGateY(f), now = Clock;
            var over = new Vector3(f.mid.x, roof, f.mid.z);
            float since = f.stage == RagdollPawn.HdSword ? now - f.stageAt : 1e3f, len = f.stage == RagdollPawn.HdSword ? f.stageLen : (s != null ? s.hdDescend : 3.2f);
            float a = f.blowAt >= 0f ? now - f.blowAt : -1f;
            // The hole overhead.
            if (k.sky != null)
                BreakPoolLay(k.sky, over, 0.19f * f.giantLen, BreakEase(since / 0.45f) * (a >= 0f ? 1f - Smooth01(a / 0.45f) : 1f), 1f, 1.1f);
            // His own sword up into it.
            if (f.flyer != null && f.flyer.gameObject.activeSelf)
            {
                float t = Mathf.Clamp01(since / 0.5f);
                if (t >= 1f || f.stage != RagdollPawn.HdSword) f.flyer.gameObject.SetActive(false);
                else
                {
                    float e = t * t * (3f - 2f * t), w = 1f - e;
                    Vector3 c = Vector3.Lerp(f.flyFrom, over, 0.5f) + Vector3.up * 2f;
                    f.flyer.position = w * w * f.flyFrom + 2f * w * e * c + e * e * over;
                    f.flyer.rotation = Quaternion.AngleAxis(t * 900f, Vector3.up) * Quaternion.Slerp(f.flyFromRot, Quaternion.LookRotation(Vector3.forward, Vector3.down), t);
                    if (Random.value < 0.6f) motes.Emit(f.flyer.position, Random.insideUnitSphere * 0.4f, 0.035f, 0.6f, Tint(SwordSide(u.by, BreakBishop.mote), 0.3f));
                }
            }
            if (f.giant == null || k.blade == null) return;
            const float From = 0.4f;
            if (since < From || a > HdBladeGone) { f.giant.gameObject.SetActive(false); return; }
            float downEnd = Mathf.Max(From + 0.6f, len - plunge - 0.35f), plungeAt = len - plunge, hang = f.mid.y + HdHangUp, bury = f.mid.y - HdBury;
            float tipY, tremble = 0f;
            if (a >= 0f)
            {
                // Stuck, ringing; then running down into the hole it stands in.
                float run = Mathf.Clamp01((a - HdBladeStands - 0.35f) / (HdBladeGone - HdBladeStands - 0.35f));
                tipY = bury - f.giantLen * 1.03f * run * run * (1.6f - 0.6f * run);
                tremble = 0.05f * Mathf.Exp(-a * 5f);
            }
            else if (since < downEnd) tipY = Mathf.Lerp(roof, hang, Smooth01((since - From) / (downEnd - From)));
            else if (since < plungeAt)
            {
                float t = Smooth01((since - downEnd) / Mathf.Max(0.05f, plungeAt - downEnd));
                tipY = hang + 0.35f * Mathf.Sin(t * Mathf.PI * 0.5f);
                tremble = 0.012f + 0.02f * t;
            }
            else
            {
                float t = Mathf.Clamp01((since - plungeAt) / Mathf.Max(0.02f, plunge));
                tipY = Mathf.Lerp(hang + 0.35f, bury, t * t * t);
            }
            Vector3 face = cam != null ? Flat(cam.transform.position - f.mid) : u.castDir;
            if (face.sqrMagnitude < 1e-4f) face = Vector3.forward;
            // (Half turned from this screen, so that its flat, its ridge and its edge are all seen: a blade, not a cut-out.)
            float turn = 24f + (a >= 0f || since >= plungeAt ? 0f : 16f * Mathf.Clamp01((plungeAt - since) / Mathf.Max(0.1f, plungeAt)) * Mathf.Sin(since * 0.8f));
            if (a < 0f || f.giantGlow == null) k.dust = Quaternion.LookRotation(face).eulerAngles.y;   // (it stands still once it is in)
            f.giantGlow = a >= 0f ? f.giant : null;
            Quaternion rot = Quaternion.LookRotation(Quaternion.Euler(0f, k.dust + turn, 0f) * Vector3.forward, Vector3.down);
            Vector3 tip = new Vector3(f.mid.x, tipY, f.mid.z) + new Vector3(Mathf.Sin(now * 53f), 0f, Mathf.Cos(now * 47f)) * tremble;
            f.giant.SetPositionAndRotation(tip - rot * (f.tipLocal * f.giantK), rot);
            f.giant.localScale = Vector3.one * f.giantK;
            if (!f.giant.gameObject.activeSelf) f.giant.gameObject.SetActive(true);
            float come = since < downEnd ? 0f : Mathf.Clamp01((since - downEnd) / Mathf.Max(0.05f, len - downEnd));
            Vector3 across = rot * Vector3.right;
            var m = k.blade;
            float floor = BreakOf(u) != null ? BreakOf(u).y : f.mid.y;
            m.SetVector(BladeFootId, new Vector4(f.mid.x, floor, f.mid.z, 0f));
            m.SetVector(BladeAcrossId, new Vector4(across.x, across.z, tipY, f.giantLen));
            m.SetFloat(BladeRoofId, a >= 0f ? 10000f : roof);
            m.SetFloat(BladeInkId, a < HdBladeStands ? -10f : Mathf.Lerp(-0.6f, f.giantLen + 2f, Mathf.Pow(Mathf.Clamp01((a - HdBladeStands) / HdBladeInk), 1.5f)));
            m.SetFloat(BladeMeltId, a < HdBladeStands ? 0f : Mathf.Clamp01((a - HdBladeStands - 0.15f) / 0.8f));
            m.SetFloat(BreakHeatId, a >= 0f ? 1.6f * Mathf.Exp(-a / 0.8f) : 0.25f + 0.7f * come);
            m.SetFloat(BreakFlareId, a >= 0f ? GameSettings.FlashScale * 0.9f * Mathf.Exp(-a / 0.11f) : 0f);
            m.SetFloat(BreakClockId, RealClock % 600f);
            // The air it pushes before it.
            if (a < 0f && tipY - f.mid.y < 4f && Random.value < 0.5f)
            {
                float an = Random.value * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an));
                BreakDust(f.mid + way * Random.Range(0.6f, 1.6f) * FamSquare, 1, 0.3f, 2.2f, way, 0.8f);
            }
            if (since >= plungeAt && !k.plunged && a < 0f)
            {
                k.plunged = true;
                Shake(0.08f, 0.25f);
            }
            // Ink off it as it runs down.
            if (a > HdBladeStands && a < HdBladeGone - 0.3f && Random.value < 0.8f)
            {
                float h = Random.value * Random.value * Mathf.Max(0.5f, tipY + f.giantLen - floor), an = Random.value * Mathf.PI * 2f;
                var c = (Color32)new Color(0.045f, 0.047f, 0.056f, 0.75f);
                smoke.Emit(new Vector3(f.mid.x, floor + h, f.mid.z) + across * Random.Range(-0.05f, 0.05f) * f.giantLen, new Vector3(Mathf.Cos(an), -1.2f, Mathf.Sin(an)) * Random.Range(0.3f, 0.9f),
                    Random.Range(0.22f, 0.5f), Random.Range(0.5f, 0.9f), c, Random.Range(-60f, 60f));
            }
        }

        // ---------------------------------------------------------------- 4: the blow

        /// <summary>The blow's picture (HdLandFx has made its sounds, its stop and its shake).</summary>
        void HdBreakLand(UltShow u, HdFx f, SkillFxEvent e)
        {
            var k = f.broke;
            var b = BreakOf(u);
            float sq = FamSquare;
            Vector3 mid = e.at;
            if (b != null) mid.y = b.y;
            Flare(mid + Vector3.up * 2.2f, SwordSide(u.by, BreakBishop.key), 7f, 20f, 0.45f);
            // The chains burst, and the ball with them.
            foreach (var c in f.chains)
            {
                if (c.broken) continue;
                c.broken = true;
                if (c.p != null) HdLinksFly(u, ChestOf(c.p), 7, 0.19f, mid.y, Flat(ChestOf(c.p) - mid).normalized * 2f);
            }
            if (!k.broken)
            {
                k.broken = true;
                HdLinksFly(u, k.ballAt, 34, 0.17f, mid.y, Vector3.zero);
            }
            foreach (var t in k.drags.Values) t.done = true;
            // The X: along the four ways they are thrown. The splits, the gash itself, the boards standing up on both sides of it.
            Vector3 one = new Vector3(1f, 0f, 1f).normalized, two = new Vector3(1f, 0f, -1f).normalized;
            float far = 4.9f * sq;
            foreach (var way in new[] { one, two })
            {
                BreakStrike(b, mid - way * far * 0.62f, 1.4f, 1f, 0.22f, 3.1f, 1.7f, mid + way * far * 0.62f);
                BreakStrike(b, mid - way * far, 0.8f, 0.8f, 0.14f, 3.1f, 1.7f, mid + way * far);
            }
            BreakStrike(b, mid, 3.2f, 1f, 0.35f, 3.1f, 1.7f);
            HdScar(u, b, mid, sq);
            for (int arm = 0; arm < 4; arm++)
            {
                Vector3 way = Quaternion.Euler(0f, 45f + 90f * arm, 0f) * Vector3.forward, across = new Vector3(way.z, 0f, -way.x);
                for (int j = 0; j < 7; j++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float d = 0.75f + j * 0.92f + Random.Range(-0.2f, 0.2f), near = 1f - j / 7f;
                        Vector3 at = mid + way * d + across * (s * (0.34f + 0.12f * near + Random.Range(0f, 0.12f)));
                        BreakHeave(b, at, across * -s + way * Random.Range(-0.35f, 0.15f), Mathf.Lerp(17f, 58f, near * near) * Random.Range(0.8f, 1.15f), Mathf.Lerp(0.62f, 1.05f, near) * Random.Range(0.85f, 1.15f),
                            0.012f * d, Random.Range(2.6f, 3.3f));
                    }
                BreakDust(mid + way * 1.4f, 9, 1f, 7f, way, 1.2f);
                BreakDust(mid + way * 4.2f, 6, 1.2f, 4f, way, 1.1f);
            }
            BreakDust(mid, 34, 1f, 9f, Vector3.zero, 1.5f);
            BreakChips(b, mid, 30, Vector3.zero, 9.5f);
            // Straight up round the blade: splinters, silver, and threads drawn up after them.
            for (int i = 0; i < 16; i++)
            {
                float an = Random.value * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an));
                BreakFling("silver", meshBreakShards[Random.Range(0, meshBreakShards.Length)], matBreakMetal, mid + way * 0.5f + Vector3.up * 0.2f,
                    way * Random.Range(0.8f, 3f) + Vector3.up * Random.Range(8f, 17f), Random.Range(0.35f, 0.75f), Random.Range(1.3f, 2f), mid.y, false, u);
            }
            SparkBurst(mid + Vector3.up * 0.2f, 80, BreakSpark(u), Vector3.up, 16f, 9f, 26f, 0.9f, 0.05f);
            SparkBurst(mid + Vector3.up * 0.15f, 60, BreakSpark(u, true), Vector3.up, 80f, 4f, 15f, 0.8f, 0.045f);
            for (int i = 0; i < 26; i++)
            {
                float an = Random.value * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an));
                smoke.Emit(mid + way * Random.Range(0.2f, 0.9f) + Vector3.up * 0.2f, way * Random.Range(0.3f, 1.5f) + Vector3.up * Random.Range(3f, 13f), Random.Range(0.7f, 1.4f),
                    Random.Range(1.1f, 2f), (Color32)Color.Lerp(SwordDust * 0.75f, SwordDust, Random.value), Random.Range(-60f, 60f));
            }
            HdThreadsUp(u, mid);
            // The end: the squares lift off the X outward, and the night parts along it.
            if (b == null) return;
            b.cutSet = b.cut2Set = true;
            b.fanAt = mid;
            Vector3 lift = Vector3.up * 1.2f;
            b.cutA = mid - one * far * 0.8f + lift; b.cutB = mid + one * far * 0.8f + lift;
            b.cut2A = mid - two * far * 0.8f + lift; b.cut2B = mid + two * far * 0.8f + lift;
            b.order = c =>
            {
                Vector3 off = Flat(c - mid);
                float x = Mathf.Abs(off.x), z = Mathf.Abs(off.z);
                return Mathf.Max(x, z) / 20f + Mathf.Abs(x - z) * 0.03f;
            };
        }

        /// <summary>Loose links thrown from <paramref name="at"/>.</summary>
        void HdLinksFly(UltShow u, Vector3 at, int count, float size, float floor, Vector3 push)
        {
            for (int i = 0; i < count; i++)
            {
                var way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.9f + 0.15f;
                BreakFling("link", hdLinkMesh, matBreakMetal, at + way * 0.3f, way * Random.Range(3f, 9f) + push, size * Random.Range(0.9f, 1.25f), Random.Range(1.2f, 2f), floor, false, u);
            }
        }

        /// <summary>The X itself: the one the skills' 그림자 비숍 leaves (SHADE_SCAR), as big as this sword; hot, then cold, then shut.
        /// It stays after everything else of the show is gone.</summary>
        void HdScar(UltShow u, BreakBoard b, Vector3 mid, float square)
        {
            var part = BreakMake("bishop scar", meshBreakFlat, matBreakScar, BreakBishop);
            float half = 3.3f * square;
            part.tf.position = mid + Vector3.up * 0.032f;
            part.tf.localScale = new Vector3(half * 2f, 1f, half * 2f);
            part.block.SetVector(BreakRoomId, BreakRoomOf(b));
            part.block.SetFloat(BreakSeedId, Random.Range(0f, 40f));
            part.block.SetFloat(BreakTopId, 2.4f);
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age > 5.4f) return false;
                BreakPaint(part, Mathf.Lerp(0.5f, 1f, Mathf.Exp(-age / 0.22f)));
                part.block.SetFloat(BreakReachId, 0.97f);
                part.block.SetFloat(BreakFillId, BreakEase(age / 0.17f));
                part.block.SetFloat(BreakHeatId, 0.72f * Mathf.Exp(-age / 0.15f) + 0.26f * Mathf.Exp(-age / 1.3f));
                part.block.SetFloat(BreakAlphaId, 1f - Smooth01((age - 4.1f) / 1.3f));
                part.block.SetFloat(BreakClockId, RealClock % 600f);
                part.Show(true);
                part.Apply();
                return true;
            }, part.Free));
        }

        /// <summary>Threads of silver and ink thrown up round the blade as it goes in (as round him when he comes out of the shadow).</summary>
        void HdThreadsUp(UltShow u, Vector3 mid)
        {
            var all = new List<BreakRibbon>();
            for (int i = 0; i < 8; i++) all.Add(new BreakRibbon(this, BreakBishop, "bishop burst", matBreakRibbon));
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age > 1.15f) return false;
                var cam = ViewCamera;
                Vector3 eye = cam != null ? cam.transform.position : mid + Vector3.up * 9f;
                for (int i = 0; i < all.Count; i++)
                {
                    var r = all[i];
                    float vary = r.seed, own = i * 137.5f * Mathf.Deg2Rad, tall = (3.6f + 5.4f * vary) * BreakEase(age / 0.26f), far = 0.35f + 0.8f * vary;
                    for (int j = 0; j < BreakRibbon.Points; j++)
                    {
                        float t = j / (BreakRibbon.Points - 1f), an = own + (0.9f + 0.9f * vary) * t + age * 1.6f, o = Mathf.Lerp(1.15f, far, Mathf.Sqrt(t)) + 0.13f * Mathf.Sin(age * 7f + t * 9f + i);
                        r.p[j] = mid + new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an)) * o + Vector3.up * (0.03f + tall * t);
                    }
                    r.Lay(this, 0.10f + 0.13f * vary, eye, 0.92f, Smooth01((age - 0.16f) / 0.75f) * 1.2f, 0.85f);
                }
                return true;
            }, () => { foreach (var r in all) r.Free(); }));
        }

        /// <summary>Each one thrown: the links left on it burst, dust behind it.</summary>
        void HdBreakThrown(UltShow u, HdFx f, SkillFxEvent e)
        {
            var t = e.target;
            SparkBurst(ChestOf(t), 14, BreakSpark(u), e.dir + Vector3.up * 0.4f, 60f, 3f, 9f, 0.35f, 0.035f);
            float puff = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (t == null || age > 1.1f) return false;
                puff += dt * 34f * (1f - age / 1.1f);
                while (puff >= 1f)
                {
                    puff -= 1f;
                    smoke.Emit(t.Hips.position + Random.insideUnitSphere * 0.2f, Random.insideUnitSphere * 0.4f, Random.Range(0.3f, 0.55f), Random.Range(0.6f, 1.1f),
                        (Color32)(Random.value < 0.4f ? new Color(0.06f, 0.062f, 0.075f, 0.7f) : SwordDust), Random.Range(-60f, 60f));
                }
                return true;
            }));
        }

        // ---------------------------------------------------------------- his air, the lights, every frame

        /// <summary>The bishop's air: long thin threads of silver drifting round him while he hangs there.</summary>
        void HdAirStep(UltShow u, HdFx f, Vector3 eye)
        {
            var k = f.broke;
            var by = u.by;
            float since = RealClock - u.t0Real, on = by == null || !u.Playing ? 0f : Smooth01((since - 0.75f) / 0.7f) * (f.goneAt >= 0f ? 1f - Smooth01((Clock - f.goneAt) / 0.4f) : 1f);
            for (int i = 0; i < k.air.Count; i++)
            {
                var r = k.air[i];
                if (on <= 0.01f) { r.part?.Show(false); continue; }
                Vector3 c = by.Hips.position + Vector3.down * 0.55f;
                float t0 = Clock * (0.75f + 0.2f * r.seed) + i * 1.571f, tall = 1.1f + 0.5f * r.seed;
                for (int j = 0; j < BreakRibbon.Points; j++)
                {
                    float t = j / (BreakRibbon.Points - 1f), an = t0 - t * (2.2f + r.seed), o = 0.36f + 0.10f * r.seed + 0.06f * t + 0.05f * Mathf.Sin(Clock * 1.7f + t * 7f + i);
                    r.p[j] = c + new Vector3(Mathf.Cos(an) * o, -0.35f + tall * (0.25f + 0.75f * t) + 0.14f * Mathf.Sin(Clock * 1.3f + t * 5f + i * 2f), Mathf.Sin(an) * o);
                }
                r.Lay(this, 0.011f, eye, on * 0.6f, 0.10f, 1.1f, 0.15f, 0.3f);
            }
        }

        void HdBreakLights(UltShow u, HdFx f)
        {
            var l = f.gateLight;
            if (l == null) return;
            float roof = HdGateY(f), h = roof - f.mid.y, since = f.stage == RagdollPawn.HdSword ? Clock - f.stageAt : 99f;
            float open = f.stage < RagdollPawn.HdSword ? 0f : Smooth01((since - 0.3f) / 0.6f);
            if (f.blowAt >= 0f) open *= 1f - Smooth01((Clock - f.blowAt - 0.4f) / 1.6f);
            float come = f.stage == RagdollPawn.HdSword ? Mathf.Clamp01(since / f.stageLen) : 1f, level = open * (20f + 14f * come);
            if (f.blowAt >= 0f) level += 26f * GameSettings.FlashScale * Mathf.Exp(-(Clock - f.blowAt) * 6f);
            l.range = h + 6f;
            l.transform.SetPositionAndRotation(new Vector3(f.mid.x, roof, f.mid.z), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            l.intensity = level * (h / 6f) * (h / 6f) * 0.5f;
            l.enabled = l.intensity > 1e-3f;
        }

        void HdBreakStep(UltShow u, HdFx f, float dt, Camera cam)
        {
            var k = f.broke;
            Vector3 eye = cam != null ? cam.transform.position : f.mid + Vector3.up * 10f;
            hdLinks.Clear();
            if (f.haveMid)
            {
                HdBallBegin(u, f);
                HdHolesStep(u, f, dt);
                HdBallStep(u, f, dt);
                HdBoundStep(u, f, dt);
                HdBladeStep(u, f, cam);
                HdBreakLights(u, f);
            }
            HdAirStep(u, f, eye);
            for (int i = 0; i < hdLinks.Count; i += hdBatch.Length)
            {
                int n = Mathf.Min(hdBatch.Length, hdLinks.Count - i);
                hdLinks.CopyTo(i, hdBatch, 0, n);
                Graphics.DrawMeshInstanced(hdLinkMesh, 0, f.chainMat, hdBatch, n, null, ShadowCastingMode.On, false);
            }
        }

        void HdBreakClear(HdFx f)
        {
            var k = f.broke;
            if (k == null) return;
            foreach (var h in k.holes) h.pool?.Free();
            k.holes.Clear();
            k.mouth?.Free();
            k.sky?.Free();
            k.core?.Free();
            foreach (var r in k.air) r.Free();
            k.air.Clear();
            foreach (var t in k.drags.Values) t.done = true;
            k.drags.Clear();
            f.broke = null;
        }
    }
}
