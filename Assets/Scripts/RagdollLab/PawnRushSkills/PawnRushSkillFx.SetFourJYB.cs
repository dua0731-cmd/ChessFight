using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The user's own skills on every screen (USER_SKILLS 5장), bundle 2: the bishop's three and 멈춤's look (5.4). Not
    /// seen in Unity yet.
    ///
    ///   성검 던지기  gold gathering in the hand into a big holy sword; thrown, a windmill on its arc with a gold disc of
    ///              its turning and a red cell where it will come down; hit: a beam from the sky, then the cross slams down,
    ///              squashes and wobbles like jelly, dust and gold cracks, two light chains to the ankles; teammates see it
    ///              half clear; blinking its last second and blowing away into gold dust from the top; a miss shivers in
    ///              the floor and is gone
    ///   케틀 궁     an orb growing on the staff, a red dotted line to the leader and a target turning over its head, beeps
    ///              quickening; the shot kicks the bishop back; a gold comet homing on, a gold ripple where it passes a
    ///              wall; the target jumping to whoever takes it ("퍽"), or bursting on the leader ("쾅!") who spins away on a
    ///              gold trail; a puff blown off the staff after
    ///   핀!         a white point on the staff; the beam out in 0.1 s (white core, gold glow) over a row of diamond cells;
    ///              "찰칵!" and the shutter; a light thread between two caught on one line
    ///   멈춤        grey with a thick white edge, a big ⏸ over the head with its time running round, turning ▶ and blinking
    ///              the last half second; dust and sweat hanging in the air with it; "째깍" each half second; colour and
    ///              all back with "뿅"
    /// </summary>
    public partial class PawnRushSkillFx
    {
        static readonly Kit.Palette CmHoly = new Kit.Palette("#FFF8E8", "#FFFFFF", "#D9D2C2", "#B8901C");

        Material jyGrey, jyOutline;

        Mesh jyPauseBar, jyPlay;

        void SetFourJYBFx(SkillFxEvent e, float lvl)
        {
            switch (e.kind)
            {
                case SkillFxKind.JySword: JySwordFx(e, lvl); break;
                case SkillFxKind.JyBow: JyBowFx(e, lvl); break;
                case SkillFxKind.JyBeam: JyBeamFx(e, lvl); break;
                default: SetFourJYCFx(e, lvl); break;   // the rook's (PawnRushSkillFx.SetFourJYC.cs)
            }
        }

        // ---------------------------------------------------------------- 성검 던지기

        // (2026-11-27: held, aimed, thrown out on a diagonal and curving in; the struck one bound among tilted X crosses.)
        sealed class JySwordLook { public int phase; public float at, dur; public Vector3 hand, ctrl, end; }
        readonly Dictionary<RagdollPawn, JySwordLook> jySwords = new Dictionary<RagdollPawn, JySwordLook>();

        void JySwordFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            switch (e.count)
            {
                case 0:
                {
                    // Summoned into the hand, and held there until it is thrown or put away.
                    if (by == null) return;
                    if (jySwords.TryGetValue(by, out var old)) old.phase = 2;
                    var look = new JySwordLook { phase = 0, at = Clock };
                    jySwords[by] = look;
                    UltClip(UltClipId.Shimmer, 0.7f * lvl, 1.3f);   // ("샤랑")
                    JySwordFlight(by, look, Mathf.Max(0.1f, e.size), lvl);
                    break;
                }
                case 1:
                {
                    if (by == null || !jySwords.TryGetValue(by, out var l)) return;
                    float bend = Params != null ? Params.jySwordBend : 0.6f;
                    l.phase = 1;
                    l.at = Clock;
                    l.hand = e.at;
                    l.end = e.normal;
                    l.ctrl = RagdollPawn.JySwordControl(e.at, e.normal, FlatDirOr(e.dir), bend);
                    l.dur = Mathf.Max(0.1f, e.size);
                    kit.AddSquash(by, Kit.SquashKind.Spring);
                    SayBubble(by, "하앗!", 0.6f);
                    UltClip(UltClipId.Whoosh, 0.8f * lvl, 1.2f);
                    break;
                }
                case 2:
                    JyXCrossesFx(e, lvl);
                    break;
                case 3:
                {
                    // At the end of its way: gone in a shower of gold.
                    if (by != null && jySwords.TryGetValue(by, out var l3)) l3.phase = 2;
                    CmFlash(e.at, 0.45f, 8, CmGold);
                    CmPoof(e.at, CmGold, 8, 0.6f, 0.14f, 0.6f, 0.6f);
                    UltClip(UltClipId.Shimmer, 0.5f * S3Heard(e.at), 1.7f);   // ("샤라락")
                    break;
                }
                case 4:
                {
                    // Struck: a bright clang where it bites, the sword gone into the light.
                    if (by != null && jySwords.TryGetValue(by, out var l4)) l4.phase = 2;
                    CmFlash(e.at, 0.7f, 8, CmGold);
                    CmPoof(e.at, CmGold, 6, 0.5f, 0.14f, 0.45f, 0.5f);
                    JyWord("챙!", e.at + Vector3.up * 0.3f, JyWordGold, e.target);
                    UltClip(UltClipId.Crack, 0.7f * lvl, 1.6f);
                    UltClip(UltClipId.Tick, 0.5f * lvl, 1.9f, 0.03f);
                    break;
                }
                case 5:
                {
                    // Put away: back into light at the hand.
                    if (by == null) return;
                    if (jySwords.TryGetValue(by, out var l5)) l5.phase = 2;
                    CmPoof(by.bodies[(int)BodyId.HandR].position, CmGold, 4, 0.25f, 0.1f, 0.35f, 0.3f);
                    UltClip(UltClipId.Tap, 0.4f * lvl, 2.2f);
                    break;
                }
            }
        }

        /// <summary>The sword: gathered in gold at the hand, held (point up; laid back over the shoulder while aiming), then
        /// thrown - a windmill on its curve with a gold trail behind it - until it is gone or strikes.</summary>
        void JySwordFlight(RagdollPawn by, JySwordLook look, float summon, float lvl)
        {
            var blade = CmProp(CmBladeMesh(), CmHoly, "Holy sword", 0.018f);
            var hilt = CmProp(CmHiltMesh(), CmGold, "Holy sword hilt", 0.016f);
            var trail = new Kit.Strip(kit, CmGold) { core = Color.white, coreShare = 0.5f, inkShare = 0.12f };
            var trailPts = new List<Vector3>(16);
            var path = new List<Vector3>(16);
            float lastWhoosh = -1f, lastSeenHeld = Clock;
            var f = kit.Run(60f, (fx, d) =>
            {
                if (by == null || look.phase >= 2) return false;
                if (look.phase == 0)
                {
                    // Held: no skill held any more (the moment of its end lost) ends it too.
                    if (by.PlanSkill == PawnRushSkillIds.SwordThrow) lastSeenHeld = Clock;
                    else if (Clock - lastSeenHeld > 0.4f) return false;
                    float k = Mathf.Clamp01((Clock - look.at) / summon);
                    Vector3 hand = by.bodies[(int)BodyId.HandR].position;
                    Vector3 face = FlatDir(by.Facing);
                    float back = by.JySwordAiming ? 1f : 0f;
                    Quaternion r = Quaternion.LookRotation(face, Vector3.up) * Quaternion.Euler(-20f - 95f * back, 0f, 0f);
                    CmPlace(blade, hand, r, new Vector3(1.8f, 1.1f, 1.1f) * Kit.EaseOutBack(k));
                    CmPlace(hilt, hand, r, Vector3.one * (1.1f * Kit.EaseOutBack(k)));
                    trail.Hide();
                    if ((k < 1f && Random.value < 0.5f) || Random.value < 0.06f)
                        CmPoof(hand + Random.onUnitSphere * (k < 1f ? 0.5f : 0.25f), CmGold, 1, 0.1f, 0.07f, 0.3f, k < 1f ? -0.2f : 0.3f);
                    return true;
                }
                // Thrown: along its curve, turning like a windmill about the way across it.
                float t = Mathf.Clamp01((Clock - look.at) / look.dur);
                Vector3 pos = RagdollPawn.JySwordCurve(look.hand, look.ctrl, look.end, t);
                Vector3 ahead = RagdollPawn.JySwordCurve(look.hand, look.ctrl, look.end, Mathf.Min(1f, t + 0.02f)) - pos;
                Vector3 way = ahead.sqrMagnitude > 1e-6f ? ahead.normalized : FlatDirOr(look.end - look.hand);
                Vector3 side = Vector3.Cross(Vector3.up, way);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                Quaternion spin = Quaternion.AngleAxis((Clock - look.at) * 1100f, side.normalized) * Quaternion.LookRotation(way, Vector3.up);
                CmPlace(blade, pos - spin * Vector3.up * 0.45f, spin, new Vector3(1.8f, 1.1f, 1.1f));
                CmPlace(hilt, pos - spin * Vector3.up * 0.45f, spin, Vector3.one * 1.1f);
                // The trail: the curve it has just come along.
                trailPts.Clear();
                for (int i = 0; i <= 10; i++)
                {
                    float u = Mathf.Max(0f, t - 0.25f + 0.025f * i);
                    trailPts.Add(RagdollPawn.JySwordCurve(look.hand, look.ctrl, look.end, u));
                }
                trail.Build(trailPts, i => 0.02f + 0.1f * i / 10f, kit.Eye);
                trail.fade = 0.85f;
                trail.Apply();
                if (Clock - lastWhoosh > 0.14f)
                {
                    lastWhoosh = Clock;
                    UltClip(UltClipId.Whoosh, 0.35f * S3Heard(pos), 1.5f);   // ("휭, 휭, 휭")
                }
                return t < 1f || Clock - look.at < look.dur + 0.5f;
            });
            f.props.Add(blade);
            f.props.Add(hilt);
            f.strips.Add(trail);
        }

        /// <summary>The crosses round the one struck (2026-11-27: "거대한 x자 십자가가 여러개 소환되어 그 중앙에 5초동안 꽁꽁
        /// 묶이며, 십자가는 살짝 비스듬한 모양"): jyCrossCount X crosses of white stone edged in gold, 3 m, each from a beam out
        /// of the sky, slamming down one after another round it on the diagonals, leaning out a little and turned a little
        /// each its own way, faces to the middle; bands of gold light from each one's crossing to the one bound, a ring of
        /// light turning round its waist; its last second blinking, then each blown away into gold dust from the top. A
        /// picture: nothing to stand on or bump.</summary>
        void JyXCrossesFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            var who = e.target;
            float seconds = Mathf.Max(0.5f, e.size), high = Params != null ? Params.jyCrossHigh : 3f;
            int count = Mathf.Clamp(Params != null ? Params.jyCrossCount : 4, 2, 6);
            Vector3 foot = e.at, way = FlatDirOr(e.dir);
            bool ally = Viewer != null && by != null && Viewer.Team == by.Team && by.Team != Teams.None;
            var legA = new Kit.Prop[count];
            var legB = new Kit.Prop[count];
            var knot = new Kit.Prop[count];
            var beams = new Kit.Strip[count];
            var bands = new Kit.Strip[count];
            var spots = new Vector3[count];
            var lean = new Quaternion[count];
            var landed = new bool[count];
            var landAt = new float[count];
            for (int i = 0; i < count; i++)
            {
                legA[i] = CmProp(kit.RoundBox(new Vector3(0.42f, high, 0.42f), 0.06f), CmCrossStone, "X cross leg", 0.04f);
                legB[i] = CmProp(kit.RoundBox(new Vector3(0.42f, high, 0.42f), 0.06f), CmCrossStone, "X cross leg", 0.04f);
                knot[i] = CmProp(kit.RoundBox(new Vector3(0.56f, 0.56f, 0.5f), 0.08f), CmGold, "X cross knot", 0.016f);
                beams[i] = new Kit.Strip(kit, CmGold) { core = Color.white, coreShare = 0.5f, inkShare = 0.1f };
                bands[i] = new Kit.Strip(kit, CmGold) { core = CmGold.light, coreShare = 0.45f, inkShare = 0.2f };
                float a = 45f + i * 360f / count + Random.Range(-8f, 8f);
                Vector3 out_ = Quaternion.AngleAxis(a, Vector3.up) * way;
                spots[i] = Ground(foot + out_ * 1.2f + Vector3.up * 1.5f);
                // Facing the middle; leaning out 10-14° and turned 6-12° its own way.
                Quaternion face = Quaternion.LookRotation(-out_, Vector3.up);
                lean[i] = Quaternion.AngleAxis(Random.Range(10f, 14f), Vector3.Cross(Vector3.up, -out_)) * face
                          * Quaternion.Euler(0f, 0f, Random.Range(6f, 12f) * (i % 2 == 0 ? 1f : -1f));
            }
            var ring = new Kit.Strip(kit, CmGold) { core = Color.white, coreShare = 0.45f, inkShare = 0.15f };
            var pts = new List<Vector3>(26);
            UltClip(UltClipId.Riser, 0.5f * lvl, 1.6f);
            var f = kit.Run(seconds + 0.8f, (fx, d) =>
            {
                float t = fx.age;
                bool anyLanded = false;
                Vector3 middle = who != null ? who.bodies[(int)BodyId.Chest].position : foot + Vector3.up * 0.9f;
                for (int i = 0; i < count; i++)
                {
                    float t0 = i * 0.09f, ti = t - t0;
                    // The beam from the sky (0.2 s), then down it slams.
                    if (ti >= 0f && ti < 0.35f)
                    {
                        pts.Clear();
                        pts.Add(spots[i] + Vector3.up * 14f);
                        pts.Add(spots[i] + Vector3.up * 0.1f);
                        beams[i].Build(pts, j => 0.28f * (1f - Mathf.Clamp01((ti - 0.2f) / 0.15f)), kit.Eye);
                        beams[i].Apply();
                    }
                    else beams[i].Hide();
                    float drop = Mathf.Clamp01((ti - 0.2f) / 0.12f);
                    if (!landed[i] && drop >= 1f)
                    {
                        landed[i] = true;
                        landAt[i] = Clock;
                        kit.DustRing(spots[i] + Vector3.up * 0.05f, 10, 1.4f, CmDust, 0.35f, 0.45f);
                        kit.FlashRing(spots[i] + Vector3.up * 0.03f, 0.4f, CmGold);
                        UltClip(UltClipId.SubDrop, 0.6f * lvl, 0.75f + 0.08f * i);
                        if (i == 0)
                        {
                            JyWord("쿠웅!", foot + Vector3.up * 1.8f, JyWordGold);
                            UltClip(UltClipId.Castle, 0.7f * lvl, 0.55f);   // (a low bell, the nearest)
                            UltClip(UltClipId.Capture, 0.5f * lvl, 1.2f, 0.25f);   // ("철컥": the bands)
                        }
                    }
                    anyLanded |= landed[i];
                    float since = landed[i] ? Clock - landAt[i] : 0f;
                    float jelly = landed[i] ? 1f - 0.25f * Mathf.Exp(-since * 6f) * Mathf.Cos(since * 22f) : 1f;
                    float gone = Mathf.Clamp01((t - seconds - i * 0.06f) / 0.4f);
                    bool blink = t > seconds - 1f && t < seconds && Mathf.Repeat((t - (seconds - 1f)) * 3f, 1f) > 0.7f;
                    float fall = (1f - drop) * 1.8f;
                    float sy = jelly * (1f - 0.85f * gone);
                    Vector3 at = spots[i] + Vector3.up * fall;
                    // The X: two legs crossing at the middle, 32° each side of upright, in the cross's own (leaning) frame.
                    Quaternion qa = lean[i] * Quaternion.Euler(0f, 0f, 32f), qb = lean[i] * Quaternion.Euler(0f, 0f, -32f);
                    Vector3 mid = at + lean[i] * Vector3.up * (high * 0.5f * sy);
                    CmPlace(legA[i], mid, qa, new Vector3(1f, Mathf.Max(0.02f, sy), 1f));
                    CmPlace(legB[i], mid, qb, new Vector3(1f, Mathf.Max(0.02f, sy), 1f));
                    CmPlace(knot[i], mid, lean[i] * Quaternion.Euler(0f, 0f, 45f), Vector3.one * (1f - gone));
                    float fadeTo = ally ? 0.7f : 1f;
                    float fade = ti < 0.2f ? 0f : blink ? 0.15f : fadeTo * (1f - gone);
                    legA[i].fade = legB[i].fade = knot[i].fade = fade;
                    if (gone > 0f && gone < 1f && Random.value < 0.5f)
                        CmPoof(at + lean[i] * Vector3.up * (high * (1f - gone) * Random.Range(0.6f, 1f)), CmGold, 1, 0.3f, 0.14f, 0.5f, 0.8f);
                    // The band of light from its crossing to the one bound.
                    if (who != null && landed[i] && t < seconds)
                    {
                        pts.Clear();
                        for (int j = 0; j <= 6; j++)
                        {
                            float u = j / 6f;
                            pts.Add(Vector3.Lerp(mid, middle, u) + Vector3.up * (0.15f * Mathf.Sin(u * Mathf.PI)) * Mathf.Sin(Clock * 6f + i));
                        }
                        bands[i].Build(pts, j => 0.06f + 0.02f * Mathf.Sin(Clock * 9f + j), kit.Eye);
                        bands[i].Apply();
                    }
                    else bands[i].Hide();
                }
                // A ring of light turning round the waist of the one bound.
                if (who != null && anyLanded && t < seconds)
                {
                    pts.Clear();
                    Vector3 waist = who.Hips.position + Vector3.up * 0.15f;
                    float spinA = Clock * 140f;
                    for (int j = 0; j <= 24; j++)
                    {
                        float a = (spinA + j * 15f) * Mathf.Deg2Rad;
                        pts.Add(waist + new Vector3(Mathf.Cos(a), 0.06f * Mathf.Sin(a * 3f), Mathf.Sin(a)) * 0.45f);
                    }
                    ring.Build(pts, j => 0.05f, kit.Eye);
                    ring.Apply();
                }
                else ring.Hide();
                return t < seconds + 0.6f;
            });
            for (int i = 0; i < count; i++)
            {
                f.props.Add(legA[i]);
                f.props.Add(legB[i]);
                f.props.Add(knot[i]);
                f.strips.Add(beams[i]);
                f.strips.Add(bands[i]);
            }
            f.strips.Add(ring);
            f.end = () => UltClip(UltClipId.Shimmer, 0.4f * S3Heard(foot), 1.6f);   // ("샤라락")
        }

        // ---------------------------------------------------------------- 케틀 궁

        /// <summary>The cross's stone: white, edged in gold (STAGING_REVIEW 3.1).</summary>
        static readonly Kit.Palette CmCrossStone = new Kit.Palette("#F6F1E6", "#FFFFFF", "#D8CDB6", "#B8862A");

        sealed class JyBowLook { public int phase; public float at; public Vector3 head; public RagdollPawn target, aimed; public float speed; }
        readonly Dictionary<RagdollPawn, JyBowLook> jyBows = new Dictionary<RagdollPawn, JyBowLook>();

        void JyBowFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            switch (e.count)
            {
                case 0:
                {
                    if (by == null) return;
                    var look = new JyBowLook { phase = 0, at = Clock, target = e.target, aimed = e.target };
                    jyBows[by] = look;
                    JyBowAimFx(by, look, Mathf.Max(0.2f, e.size), lvl);
                    break;
                }
                case 1:
                    if (by == null || !jyBows.TryGetValue(by, out var l)) return;
                    l.phase = 1;
                    l.at = Clock;
                    l.head = e.at;
                    l.speed = Mathf.Max(5f, e.size);
                    kit.AddSquash(by, Kit.SquashKind.Bump);
                    CmFlash(e.at, 0.6f, 6, CmGold);
                    UltClip(UltClipId.Whoosh, lvl, 2.1f);   // ("뿅—!")
                    break;
                case 2:
                {
                    if (by != null && jyBows.TryGetValue(by, out var l2))
                    {
                        l2.phase = 2;
                        l2.aimed = e.target;
                    }
                    if (by != null && jyBows.TryGetValue(by, out var taken)) taken.at = Clock;   // (the target jumps onto the taker)
                    JyHit(e.target, e.at, 2, CmGold);
                    JyWord("퍽!", e.at, JyWordWood, e.target);
                    UltClip(UltClipId.Tap, 0.8f * lvl, 0.8f);
                    break;
                }
                case 3:
                {
                    if (by != null && jyBows.TryGetValue(by, out var l3)) l3.phase = 2;
                    // The leader: the target bursts, it spins away on a gold trail.
                    CmPoof(e.at, CmGold, 6, 1f, 0.36f, 0.45f, 0.3f);
                    JyHit(e.target, e.at, 3, CmGold);
                    JyWord("쾅!", e.at, JyWordRed, e.target);
                    UltClip(UltClipId.Crack, lvl, 0.6f);
                    UltClip(UltClipId.SubDrop, 0.7f * lvl, 0.9f);
                    if (e.target != null)
                    {
                        CmStreak(e.target, CmGold, 1.1f, 0.3f, 0.25f);
                        var who = e.target;
                        kit.Run(0.9f, (fx, d) =>
                        {
                            if (who == null) return false;
                            WantPose(who, Quaternion.AngleAxis(fx.age * 900f, Vector3.up), true);
                            return true;
                        });
                    }
                    break;
                }
                case 4:
                {
                    // The smoke blown off the staff: "후".
                    if (by == null) return;
                    if (jyBows.TryGetValue(by, out var l4)) l4.phase = 3;
                    var who = by;
                    kit.Run(0.6f, (fx, d) =>
                    {
                        if (who == null) return false;
                        if (Random.value < 0.35f) CmPoof(who.bodies[(int)BodyId.HandR].position + FlatDir(who.Facing) * 0.35f + Vector3.up * 0.2f, CmSteam, 1, 0.12f, 0.12f, 0.5f, 0.5f);
                        return true;
                    });
                    UltClip(UltClipId.Wind, 0.4f * lvl, 1.4f, 0.15f);
                    break;
                }
            }
        }

        /// <summary>The aim and the shot: the orb growing on the staff, the red dotted line, the target turning over the
        /// leader's head, beeps quickening; then the gold comet homing on, rippling where it passes a wall.</summary>
        void JyBowAimFx(RagdollPawn by, JyBowLook look, float aim, float lvl)
        {
            var orb = CmProp(kit.meshBall, CmGold, "Bow orb", 0.014f);
            var comet = CmProp(kit.meshBall, CmGold, "Bow comet", 0.016f);
            var line = new Kit.Strip(kit, CmRed) { core = CmRed.light, coreShare = 0.4f, inkShare = 0.2f };
            var tail = new Kit.Strip(kit, CmGold) { core = Color.white, coreShare = 0.5f, inkShare = 0.15f };
            var ringA = new Kit.Strip(kit, CmRed) { core = Color.white, coreShare = 0.25f, inkShare = 0.3f };
            var ringB = new Kit.Strip(kit, CmRed) { core = Color.white, coreShare = 0.25f, inkShare = 0.3f };
            var board = new Kit.Tile[3];
            for (int i = 0; i < board.Length; i++) board[i] = new Kit.Tile(kit, "Bow target " + i);
            var pts = new List<Vector3>(32);
            var trail = new List<Vector3>(12);
            var dots = new Kit.Prop[8];
            for (int i = 0; i < dots.Length; i++) dots[i] = CmProp(kit.meshBall, CmRed, "Aim dot", 0.008f);
            float nextBeep = 0f;
            Vector3 lastHead = Vector3.zero;
            var f = kit.Run(8f, (fx, d) =>
            {
                if (by == null || look.phase >= 3) return false;
                var target = look.aimed;
                Vector3 staff = by.bodies[(int)BodyId.HandR].position + FlatDir(by.Facing) * 0.35f + Vector3.up * 0.25f;
                if (look.phase == 0)
                {
                    float k = Mathf.Clamp01((Clock - look.at) / aim);
                    CmPlace(orb, staff, Quaternion.identity, Vector3.one * Mathf.Lerp(0.2f, 0.6f, k));
                    if (target != null)
                    {
                        // The red line of light (5 cm), dots flowing along it toward the leader.
                        Vector3 to = target.bodies[(int)BodyId.Head].position + Vector3.up * 0.2f;
                        pts.Clear();
                        pts.Add(staff);
                        pts.Add(to);
                        line.Build(pts, i => 0.08f, kit.Eye);   // (STAGING_REVIEW 공1: everyone must see it)
                        line.fade = 0.9f;
                        line.Apply();
                        for (int i = 0; i < dots.Length; i++)
                        {
                            float u = Mathf.Repeat(fx.age * 0.8f + i / (float)dots.Length, 1f);
                            CmPlace(dots[i], Vector3.Lerp(staff, to, u), Quaternion.identity, Vector3.one * 0.12f);
                        }
                        JyTarget(board, target, fx.age, Mathf.Lerp(1.4f, 1f, Mathf.Clamp01(fx.age)));
                        ringA.Hide();
                        ringB.Hide();
                    }
                    if (fx.age >= nextBeep)
                    {
                        nextBeep = fx.age + Mathf.Lerp(0.3f, 0.08f, k);
                        UltClip(UltClipId.Tick, 0.5f * lvl, 2.2f);   // ("삐, 삐, 삐", quickening)
                    }
                    comet.Show(false);
                    tail.Hide();
                    return true;
                }
                orb.Show(false);
                line.Hide();
                foreach (var dot in dots) dot.Show(false);
                if (look.phase == 1)
                {
                    // The comet, homing on the leader's chest.
                    var aimAt = look.target != null ? ChestOf(look.target) : look.head + Vector3.forward;
                    Vector3 to = aimAt - look.head;
                    float step = look.speed * d;
                    Vector3 next = look.head + (to.magnitude > step ? to.normalized * step : to);
                    if (Physics.Linecast(look.head, next, out var wall, ~0, QueryTriggerInteraction.Ignore) && wall.collider.attachedRigidbody == null)
                        kit.FlashRing(wall.point + wall.normal * 0.05f, 0.7f, CmGold);   // (through a wall: a gold ripple)
                    lastHead = look.head;
                    look.head = next;
                    CmPlace(comet, look.head, Quaternion.identity, Vector3.one * 0.5f);
                    trail.Insert(0, look.head);
                    if (trail.Count > 10) trail.RemoveAt(trail.Count - 1);
                    if (trail.Count >= 2)
                    {
                        tail.Build(trail, i => 0.32f * (1f - i / (float)trail.Count), kit.Eye);
                        tail.Apply();
                    }
                    if (target != null) JyTarget(board, target, fx.age, 1f);
                    return fx.age < 7f;
                }
                // Hit or taken: the target on the one it hit, popping big, then gone.
                comet.Show(false);
                tail.Hide();
                ringA.Hide();
                ringB.Hide();
                if (look.phase == 2 && look.aimed != null && Clock - look.at < 0.6f)
                {
                    float popK = 1f + 0.6f * Kit.EaseOut(Mathf.Clamp01((Clock - look.at) / 0.25f));
                    JyTarget(board, look.aimed, fx.age, popK);
                }
                else foreach (var t in board) { t.fade = 0f; t.Apply(); }
                return true;
            });
            f.props.Add(orb);
            f.props.Add(comet);
            foreach (var dot in dots) f.props.Add(dot);
            f.strips.Add(line);
            f.strips.Add(tail);
            f.strips.Add(ringA);
            f.strips.Add(ringB);
            foreach (var t in board) f.tiles.Add(t);
        }

        /// <summary>The target over a head: red, white and red rings 1 m across at <paramref name="size"/> 1, facing the
        /// camera (STAGING_REVIEW 3.1).</summary>
        void JyTarget(Kit.Tile[] board, RagdollPawn who, float age, float size)
        {
            var cam = ViewCamera;
            if (cam == null || who == null) return;
            Vector3 c = DrawnHead(who) + Vector3.up * (0.8f * GiantScaleOf(who));
            Vector3 n = -cam.transform.forward;
            for (int i = 0; i < board.Length; i++)
            {
                var t = board[i];
                float r = size * (i == 0 ? 1f : i == 1 ? 0.66f : 0.33f);
                t.Facing(c + n * (0.01f * i), n, Vector2.one * r, cam.transform.up);
                t.shape = 1f;
                t.inner = 0f;
                t.fill = i == 1 ? Kit.A(Color.white, 0.95f) : Kit.A(CmRed.main, 0.95f);
                t.ink = Kit.A(CmRed.ink, 1f);
                t.inkWidth = 0.03f;
                t.core = Color.clear;
                t.rim = Color.clear;
                t.stripe = Color.clear;
                t.fade = 1f;
                t.Apply();
            }
        }

        /// <summary>A dashed line as point pairs a strip draws as separate dashes (every other gap empty).</summary>
        static List<Vector3> DashPoints(Vector3 a, Vector3 b, int dashes, float phase, List<Vector3> into)
        {
            into.Clear();
            float off = Mathf.Repeat(phase, 1f);
            for (int i = 0; i < dashes; i++)
            {
                float u0 = (i + off) / dashes, u1 = (i + off + 0.5f) / dashes;
                if (u0 > 1f) break;
                into.Add(Vector3.Lerp(a, b, u0));
                into.Add(Vector3.Lerp(a, b, Mathf.Min(1f, u1)));
            }
            if (into.Count < 2)
            {
                into.Add(a);
                into.Add(b);
            }
            return into;
        }

        /// <summary>The big target over a head (1 m, tightening as <paramref name="size"/> falls), turning.</summary>
        void JyReticle(Kit.Strip outer, Kit.Strip inner, RagdollPawn who, float age, float size)
        {
            var cam = ViewCamera;
            if (cam == null || who == null) return;
            Vector3 c = DrawnHead(who) + Vector3.up * (0.75f * GiantScaleOf(who));
            Vector3 right = cam.transform.right, up = cam.transform.up;
            var pts = new List<Vector3>(26);
            for (int i = 0; i <= 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f + age * 2f;
                pts.Add(c + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * (0.5f * size));
            }
            outer.Build(pts, i => 0.06f, kit.Eye);
            outer.Apply();
            pts.Clear();
            float s = 0.32f * size;
            Vector3 r = Quaternion.AngleAxis(age * 90f, cam.transform.forward) * right, u = Quaternion.AngleAxis(age * 90f, cam.transform.forward) * up;
            pts.Add(c - r * s);
            pts.Add(c + r * s);
            pts.Add(c - u * s);
            pts.Add(c + u * s);
            inner.Build(pts, i => 0.04f, kit.Eye);
            inner.Apply();
        }

        // ---------------------------------------------------------------- 핀!

        readonly Dictionary<RagdollPawn, RagdollPawn> jyBeamFirst = new Dictionary<RagdollPawn, RagdollPawn>();

        void JyBeamFx(SkillFxEvent e, float lvl)
        {
            if (FunBeamFx(e, lvl)) return;   // (12-05 fun test: the rubber pin's moments and the prep's line, PawnRushSkillFx.FunPin.cs)
            var by = e.by;
            switch (e.count)
            {
                case 0:
                {
                    if (by == null) return;
                    // A white point on the staff.
                    var dot = CmProp(kit.meshBall, CmWhite, "Beam point", 0.006f);
                    float prep = Mathf.Max(0.05f, e.size);
                    var f = kit.Run(prep, (fx, d) =>
                    {
                        if (by == null) return false;
                        Vector3 tip = by.bodies[(int)BodyId.HandR].position + FlatDir(by.Facing) * 0.4f + Vector3.up * 0.2f;
                        CmPlace(dot, tip, Quaternion.identity, Vector3.one * (0.08f + 0.12f * fx.age / prep));
                        return true;
                    });
                    f.props.Add(dot);
                    UltClip(UltClipId.Tick, 0.5f * lvl, 2.6f);   // ("삐—")
                    if (by != null) jyBeamFirst.Remove(by);
                    break;
                }
                case 1:
                {
                    // The beam: out in 0.1 s, a white core in a gold glow, 0.25 s; diamond cells along the floor under it.
                    Vector3 from = e.at, dir = FlatDirOr(e.dir);
                    Vector3 full = e.dir.sqrMagnitude > 1e-6f ? e.dir.normalized : dir;
                    // R1138 (S24): as long as it was (0.5 m at least before: through the wall a bishop stood at); that short, no cells.
                    float len = Mathf.Max(0.05f, e.size);
                    // R996: the beam's core and the diamond cells in the bishop's team (white, ebony core; ivory cells
                    // with a silver line, ebony with a gold one - a moment, not a warning: the same on every screen),
                    // a twinkle in its metal where it ends.
                    bool dressed = Dress(by) != null;
                    var glow = new Kit.Strip(kit, CmGold) { core = TeamCore(by, Color.white), coreShare = 0.35f, inkShare = 0.05f };
                    var pts = new List<Vector3>(2);
                    var cells = new List<Kit.Tile>();
                    int n = len < 0.5f ? 0 : Mathf.Clamp(Mathf.FloorToInt(len / 1.6f), 1, 20);
                    for (int i = 0; i < n; i++) cells.Add(new Kit.Tile(kit, "Beam cell"));
                    if (dressed) kit.Glint(from + full * len, 0.42f, TeamMetal(by, BGold), 0.1f);
                    UltClip(UltClipId.Whoosh, 0.8f * lvl, 2.6f);   // ("피융!")
                    var f = kit.Run(0.5f, (fx, d) =>
                    {
                        float grow = Mathf.Clamp01(fx.age / 0.1f), outk = Mathf.Clamp01((fx.age - 0.35f) / 0.15f);
                        pts.Clear();
                        pts.Add(from);
                        pts.Add(from + full * (len * grow));
                        glow.Build(pts, i => 0.5f * (1f - outk), kit.Eye);
                        glow.Apply();
                        for (int i = 0; i < cells.Count; i++)
                        {
                            float along = (i + 0.5f) * len / cells.Count;
                            float lit = Mathf.Clamp01((len * grow - along) * 2f) * (1f - outk);
                            var c = cells[i];
                            c.Floor(Ground(from + full * along + Vector3.up * 1f) + Vector3.up * 0.02f, Quaternion.AngleAxis(45f, Vector3.up) * dir, Vector2.one * 0.75f);
                            c.shape = 0f;
                            c.fade = lit;
                            if (TeamPlain(c, by, 0.9f))
                            {
                                c.Apply();
                                continue;
                            }
                            c.fill = Kit.A(CmGold.light, 0.55f);
                            c.ink = Kit.A(CmGold.ink, 0.8f);
                            c.inkWidth = 0.03f;
                            c.core = Color.clear;
                            c.rim = Color.clear;
                            c.stripe = Color.clear;
                            c.Apply();
                        }
                        return true;
                    });
                    f.strips.Add(glow);
                    foreach (var c in cells) f.tiles.Add(c);
                    break;
                }
                default:
                {
                    // Caught: "찰칵!" and the shutter; two on one line: a light thread between them while frozen.
                    var who = e.target;
                    if (who == null) return;
                    float seconds = Mathf.Max(0.3f, e.size);
                    if (e.count == 2)
                    {
                        JyWord("찰칵!", ChestOf(who), JyWordWhite, who);
                        UltClip(UltClipId.Tap, 0.9f * lvl, 2.2f);
                        UltClip(UltClipId.Tick, 0.7f * lvl, 1.4f, 0.04f);   // (the shutter's two clicks)
                        if (by != null) jyBeamFirst[by] = who;
                    }
                    else if (by != null && jyBeamFirst.TryGetValue(by, out var first) && first != null)
                    {
                        // R996: a thread of the bishop's team metal (silver, gold).
                        var threadPal = TeamMetal(by, CmGold);
                        var thread = new Kit.Strip(kit, threadPal) { core = Dress(by) != null ? threadPal.light : Color.white, coreShare = 0.6f, inkShare = 0.1f };
                        var pts = new List<Vector3>(2);
                        var f = kit.Run(seconds, (fx, d) =>
                        {
                            if (first == null || who == null) return false;
                            pts.Clear();
                            pts.Add(ChestOf(first));
                            pts.Add(ChestOf(who));
                            thread.Build(pts, i => 0.04f, kit.Eye);
                            thread.fade = 0.8f;
                            thread.Apply();
                            return true;
                        });
                        f.strips.Add(thread);
                    }
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- 멈춤 (5.4)

        /// <summary>Frozen: grey with a white edge, ⏸ over the head with its time running round (▶ blinking the last half
        /// second), dust and sweat hanging in the air; "째깍" each half second; everything back with "뿅".</summary>
        void CcFrozenLook(CcLook look, float lvl)
        {
            var who = look.who;
            if (who == null) return;
            if (look.by != null && look.by.QueenBladeStep > 0) return;   // R1252: held in the queen's silence, they stay as they were
            var grey = JyGreyMaterial();
            var edge = JyOutlineMaterial();
            var barL = CmProp(JyPauseBar(), CmWhite, "Pause bar", 0.012f);
            var barR = CmProp(JyPauseBar(), CmWhite, "Pause bar", 0.012f);
            var play = CmProp(JyPlayMesh(), CmWhite, "Play", 0.012f);
            var ring = new Kit.Strip(kit, CmWhite) { core = Color.white, coreShare = 0.4f, inkShare = 0.35f };
            // Dust and sweat hung round it.
            var bits = new List<(Kit.Prop p, Vector3 off, bool drop)>();
            Vector3 hips = who.Hips.position;
            for (int i = 0; i < 6; i++)
            {
                bool drop = i >= 4;
                var p = CmProp(kit.meshBall, drop ? CmSweat : CmDust, drop ? "Frozen sweat" : "Frozen dust", 0.008f);
                bits.Add((p, Random.insideUnitSphere * 0.55f + Vector3.up * (drop ? 0.6f : -0.3f), drop));
            }
            float total = Mathf.Max(0.2f, look.until - Clock), born = Clock, nextTick = 0.5f;
            var pts = new List<Vector3>(26);
            var f = kit.Run(total + 0.6f, (fx, d) =>
            {
                if (who == null) return false;
                float left = look.until - Clock;
                var cam = ViewCamera;
                if (left > 0f)
                {
                    if (grey != null) WantGiant(who, 1f, 60f, grey);
                    if (edge != null) WantOutline(who, edge);
                    CcUnderShape(look);   // (R1034: small or flat under the freeze, as it was - PawnRushSkillFx.SetFour.cs)
                    float k = GiantScaleOf(who);
                    Vector3 c = DrawnHead(who) + Vector3.up * (0.75f * k);
                    Quaternion q = cam != null ? Quaternion.LookRotation(cam.transform.forward, Vector3.up) : Quaternion.identity;
                    Vector3 right = cam != null ? cam.transform.right : Vector3.right;
                    bool last = left < 0.5f, on = !last || Mathf.Repeat(left * 6f, 1f) > 0.4f;
                    CmPlace(barL, c - right * 0.1f, q, Vector3.one * (on && !last ? 1f : 0.01f));
                    CmPlace(barR, c + right * 0.1f, q, Vector3.one * (on && !last ? 1f : 0.01f));
                    CmPlace(play, c, q, Vector3.one * (on && last ? 1f : 0.01f));
                    // Its time running round.
                    float share = Mathf.Clamp01(left / total);
                    pts.Clear();
                    Vector3 up = cam != null ? cam.transform.up : Vector3.up;
                    int n = Mathf.Max(2, Mathf.RoundToInt(24 * share));
                    for (int i = 0; i <= n; i++)
                    {
                        float a = Mathf.PI * 0.5f - i * Mathf.PI * 2f * share / n;
                        pts.Add(c + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * 0.36f);
                    }
                    ring.Build(pts, i => 0.045f, kit.Eye);
                    ring.Apply();
                    foreach (var b in bits) CmPlace(b.p, hips + b.off, Quaternion.identity, Vector3.one * (b.drop ? 0.07f : 0.13f));
                    if (Clock - born >= nextTick)
                    {
                        nextTick += 0.5f;
                        UltClip(UltClipId.Tock, 0.4f * S3Heard(ChestOf(who)), 1.5f);   // ("째깍")
                    }
                    return true;
                }
                // Free: the bits move on again (dust drifting up, sweat falling), the marks gone.
                float t = -left;
                barL.Show(false);
                barR.Show(false);
                play.Show(false);
                ring.Hide();
                foreach (var b in bits)
                {
                    Vector3 at = hips + b.off + (b.drop ? Vector3.down * (4.9f * t * t) : Vector3.up * (0.6f * t));
                    CmPlace(b.p, at, Quaternion.identity, Vector3.one * (b.drop ? 0.07f : 0.13f) * (1f - Mathf.Clamp01(t / 0.6f)));
                }
                return true;
            });
            foreach (var b in bits) f.props.Add(b.p);
            f.props.Add(barL);
            f.props.Add(barR);
            f.props.Add(play);
            f.strips.Add(ring);
            f.end = () =>
            {
                if (who == null) return;
                CmPoof(ChestOf(who), CmWhite, 3, 0.5f, 0.22f, 0.35f, 0.3f);
                UltClip(UltClipId.Swell, 0.5f * S3Heard(ChestOf(who)), 1.8f);   // ("뿅")
            };
        }

        Material JyGreyMaterial()
        {
            if (jyGrey != null || LitMaterials.Lit == null) return jyGrey;
            jyGrey = LitMaterials.NewLit(new Color(0.66f, 0.66f, 0.68f), 0.15f, 0f);
            jyGrey.hideFlags = HideFlags.HideAndDontSave;
            return jyGrey;
        }

        Material JyOutlineMaterial()
        {
            if (jyOutline != null) return jyOutline;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            jyOutline = new Material(sh) { name = "Frozen outline", hideFlags = HideFlags.HideAndDontSave };
            if (jyOutline.HasProperty("_BaseColor")) jyOutline.SetColor("_BaseColor", Color.white);
            jyOutline.color = Color.white;
            if (jyOutline.HasProperty("_Cull")) jyOutline.SetFloat("_Cull", 1f);   // (front faces off: the inside of a bigger copy)
            return jyOutline;
        }

        Mesh JyPauseBar() => jyPauseBar != null ? jyPauseBar : jyPauseBar = kit.RoundBox(new Vector3(0.12f, 0.4f, 0.06f), 0.04f);

        /// <summary>▶: a flat rounded triangle pointing right (+X), facing -Z.</summary>
        Mesh JyPlayMesh()
        {
            if (jyPlay != null) return jyPlay;
            return jyPlay = CmExtrude(new[] { new Vector2(-0.15f, -0.2f), new Vector2(0.22f, 0f), new Vector2(-0.15f, 0.2f) }, 0.06f, "Play sign");
        }

        void DestroySetFourJYB()
        {
            jySwords.Clear();
            jyBows.Clear();
            jyBeamFirst.Clear();
            foreach (var m in new UnityEngine.Object[] { jyGrey, jyOutline, jyPauseBar, jyPlay })
                if (m != null) Destroy(m);
            jyGrey = jyOutline = null;
            jyPauseBar = jyPlay = null;
            DestroySetFourJYC();
        }
    }
}
