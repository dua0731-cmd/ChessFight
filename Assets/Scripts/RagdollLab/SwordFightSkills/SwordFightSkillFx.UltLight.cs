using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework: the light ultimates' pictures (SwordFightSkills.UltLight.cs), drawn from their moments only - every
    /// position is in the event, so a client draws what the host does when its bodies get there: UltCast starts the whole
    /// picture of the ultimate (the king's gold ring growing, the queen's warning circle under her giant sword, the rook's
    /// wall rising and sliding, the bishop's diagonal charging, the knight's landing squares), UltBeat is its blow (shock
    /// rings, a flash, a shake, a short hit stop - online only the pictures hold), UltHit marks each piece thrown, UltEnd
    /// order 1 (called off) takes everything of it away at once. Made of the kit's parts (tiles, rings, props on a cube).
    /// Never raised in Classic. Nobody has seen it in Unity yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        // Each caster's ultimate pictures belong to its latest cast: a new cast or a call-off ends the older ones.
        readonly Dictionary<SwordFightSkills, int> ultEpoch = new Dictionary<SwordFightSkills, int>();
        readonly HashSet<SwordFightSkills> ultDeepNow = new HashSet<SwordFightSkills>();
        static Mesh ultCube;

        /// <summary>An ultimate's moment: true when it was one (drawn here or by the deep pictures).</summary>
        bool OnUltFx(SfFxEvent e)
        {
            if (e.kind < SfFxKind.UltCast || e.kind > SfFxKind.UltEnd) return false;
            var by = e.by;
            if (e.kind == SfFxKind.UltCast)
            {
                NextUltEpoch(by);
                if (e.order == 1) ultDeepNow.Add(by); else ultDeepNow.Remove(by);
            }
            bool deep = ultDeepNow.Contains(by);
            if (e.kind == SfFxKind.UltEnd)
            {
                ultDeepNow.Remove(by);
                if (e.order == 1) NextUltEpoch(by);   // called off: its pictures go now
            }
            if (deep && OnDeepUltFx(e)) return true;
            switch (e.kind)
            {
                case SfFxKind.UltCast: UltCastFx(e); break;
                case SfFxKind.UltBeat: UltBeatFx(e); break;
                case SfFxKind.UltHit: UltHitFx(e); break;
                case SfFxKind.UltEnd: UltEndFx(e); break;
            }
            return true;
        }

        int NextUltEpoch(SwordFightSkills by)
        {
            ultEpoch.TryGetValue(by, out int n);
            ultEpoch[by] = ++n;
            return n;
        }

        /// <summary>Whether a picture started for cast <paramref name="epoch"/> may go on.</summary>
        bool UltLive(SwordFightSkills by, int epoch) => by != null && ultEpoch.TryGetValue(by, out int n) && n == epoch;

        Kit.Palette UltPalette(PieceKind kind) => kind switch
        {
            PieceKind.King => kit.king,
            PieceKind.Queen => kit.queen,
            PieceKind.Rook => kit.rook,
            PieceKind.Bishop => kit.bishop,
            PieceKind.Knight => kit.knight,
            _ => kit.grey,
        };

        static Mesh UltCube()
        {
            if (ultCube != null) return ultCube;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ultCube = probe.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(probe.GetComponent<Collider>());
            Destroy(probe);
            return ultCube;
        }

        /// <summary>A flat ring (or a disc with <paramref name="band"/> at its radius) painted on the floor.</summary>
        static void PaintRing(Kit.Tile t, Vector3 at, Vector3 along, float radius, float band, Color fill, Color core, Color ink, float arc = 1f, float flash = 0f)
        {
            t.Floor(at + Vector3.up * 0.04f, along, Vector2.one * (2f * Mathf.Max(0.05f, radius)));
            t.shape = 1f;
            t.inner = Mathf.Clamp01(1f - band / Mathf.Max(0.05f, radius));
            t.fill = fill;
            t.core = core;
            t.coreWidth = 0.03f;
            t.ink = ink;
            t.inkWidth = 0.03f;
            t.rim = Color.clear;
            t.stripe = Color.clear;
            t.arc = arc;
            t.flash = flash;
            t.fade = 1f;
            t.Apply();
        }

        // ---------------------------------------------------------------- the cast: the whole picture of it

        void UltCastFx(SfFxEvent e)
        {
            var by = e.by;
            if (by.Pawn == null) return;
            var pal = UltPalette(by.Piece);
            int epoch = ultEpoch.TryGetValue(by, out int n) ? n : 0;
            Vector3 dir = e.dir.sqrMagnitude > 1e-4f ? new Vector3(e.dir.x, 0f, e.dir.z).normalized : Vector3.forward;
            kit.FlashBody(by.Pawn, pal.main);
            switch (by.Piece)
            {
                case PieceKind.King:
                {
                    // The gold ring grows from his feet to the shout's reach while his sword is raised.
                    float wind = SwordFightSkills.KingUltWind;
                    var ring = new Kit.Tile(kit, "King ultimate ring");
                    var f = kit.Run(wind + 0.08f, (fx, d) =>
                    {
                        if (!UltLive(by, epoch)) return false;
                        float k = Mathf.Clamp01(fx.age / wind);
                        float r = Mathf.Lerp(0.6f, e.size, Kit.EaseOut(k));
                        PaintRing(ring, e.at, Vector3.forward, r, 0.22f, Kit.A(pal.main, 0.5f + 0.5f * k), Kit.A(Color.white, k), Kit.A(pal.ink, 1f), 1f, k > 0.92f ? 1f : 0f);
                        return true;
                    });
                    f.tiles.Add(ring);
                    break;
                }
                case PieceKind.Queen:
                {
                    // Everyone sees the circle (it is to be run from): it fills round while her sword hangs over it, then
                    // the sword drops into the floor, stays a moment and fades.
                    float wind = SwordFightSkills.QueenUltWind, drop = 0.1f, stay = 0.9f, fade = 0.4f;
                    var warn = new Kit.Tile(kit, "Queen ultimate warning");
                    var steel = new Kit.Palette { main = new Color(0.86f, 0.88f, 0.93f), light = Color.white, deep = new Color(0.46f, 0.5f, 0.58f), ink = pal.ink };
                    var blade = new Kit.Prop(kit, UltCube(), steel, "Queen ultimate blade");
                    var guard = new Kit.Prop(kit, UltCube(), pal, "Queen ultimate guard");
                    var turn = Quaternion.LookRotation(dir, Vector3.up);
                    var f = kit.Run(wind + stay + fade, (fx, d) =>
                    {
                        if (!UltLive(by, epoch)) return false;
                        float t = fx.age, k = Mathf.Clamp01(t / wind);
                        if (t < wind + 0.12f)
                        {
                            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 30f);
                            PaintRing(warn, e.at, dir, e.size, e.size, Kit.A(pal.main, 0.18f + 0.2f * k + 0.1f * pulse), Kit.A(Color.white, 0.6f * k), Kit.A(pal.ink, 1f), k, k > 0.9f ? 1f : 0f);
                        }
                        else
                        {
                            warn.fade = 0f;
                            warn.Apply();
                        }
                        float y = t < wind - drop ? Mathf.Lerp(9f, 6.5f, t / (wind - drop))
                                : t < wind ? Mathf.Lerp(6.5f, 1.4f, (t - (wind - drop)) / drop) : 1.4f;
                        Vector3 c = e.at + Vector3.up * y;
                        blade.t.SetPositionAndRotation(c, turn);
                        blade.t.localScale = new Vector3(0.34f, 3.4f, 0.09f);
                        guard.t.SetPositionAndRotation(c + Vector3.up * 1.75f, turn);
                        guard.t.localScale = new Vector3(1.3f, 0.22f, 0.24f);
                        float a = t < wind + stay ? 1f : 1f - (t - wind - stay) / fade;
                        blade.fade = guard.fade = a;
                        blade.flash = guard.flash = t >= wind && t < wind + 0.06f ? 1f : 0f;
                        blade.Apply();
                        guard.Apply();
                        return true;
                    });
                    f.tiles.Add(warn);
                    f.props.Add(blade);
                    f.props.Add(guard);
                    break;
                }
                case PieceKind.Rook:
                {
                    // The wall rises out of the floor, slides its way, and crumbles where it stops (the host's body does
                    // the same with the same numbers). JY-sword-rework (round5 runtime-4): it slides e.size metres (less
                    // than RookUltSlide short of a statue in its way) at the host's one speed, so for less time - as the
                    // deep pushing wall's picture (DeepRookPushFx) - in step with the host's body on every screen.
                    float rise = SwordFightSkills.RookUltWind, crumble = SwordFightSkills.RookUltCrumble;
                    float slide = Mathf.Max(0.05f, SwordFightSkills.RookUltSlideTime * Mathf.Clamp01(e.size / SwordFightSkills.RookUltSlide));
                    float wide = SwordFightSkills.RookUltWidth, tall = SwordFightSkills.RookUltHeight, thick = SwordFightSkills.RookUltThick;
                    var wall = new Kit.Prop(kit, UltCube(), pal, "Rook ultimate wall");
                    var turn = Quaternion.LookRotation(dir, Vector3.up);
                    var f = kit.Run(rise + slide + crumble, (fx, d) =>
                    {
                        if (!UltLive(by, epoch)) return false;
                        float t = fx.age;
                        float h = t < rise ? tall * Kit.EaseOut(t / rise) : tall;
                        float along = t < rise ? 0f : e.size * Mathf.Clamp01((t - rise) / slide);
                        float c = t > rise + slide ? Mathf.Clamp01((t - rise - slide) / crumble) : 0f;
                        h *= 1f - 0.75f * c;
                        Vector3 foot = e.at + dir * along;
                        wall.t.SetPositionAndRotation(foot + Vector3.up * (h * 0.5f), turn);
                        wall.t.localScale = new Vector3(wide * (1f + 0.2f * c), Mathf.Max(0.02f, h), thick);
                        wall.fade = 1f - c;
                        wall.flash = t < 0.05f ? 1f : 0f;
                        wall.Apply();
                        return true;
                    });
                    f.props.Add(wall);
                    break;
                }
                case PieceKind.Bishop:
                {
                    // The diagonal charges (a lane filling in), then the beam: a white-hot bar along it, fading.
                    float wind = SwordFightSkills.BishopUltWind, burn = 0.5f, width = SwordFightSkills.BishopUltWidth;
                    var lane = new Kit.Tile(kit, "Bishop ultimate lane");
                    var beam = new Kit.Prop(kit, UltCube(), new Kit.Palette { main = pal.light, light = Color.white, deep = pal.main, ink = pal.ink }, "Bishop ultimate beam");
                    var turn = Quaternion.LookRotation(dir, Vector3.up);
                    Vector3 mid = e.at + dir * (e.size * 0.5f);
                    var f = kit.Run(wind + burn, (fx, d) =>
                    {
                        if (!UltLive(by, epoch)) return false;
                        float t = fx.age;
                        lane.Floor(mid + Vector3.up * 0.04f, dir, new Vector2(width, e.size));
                        lane.shape = 0f;
                        lane.rim = Color.clear;
                        lane.stripe = Color.clear;
                        lane.core = Color.clear;
                        lane.ink = Kit.A(pal.ink, 0.9f);
                        if (t < wind)
                        {
                            float k = t / wind;
                            lane.fill = Kit.A(pal.main, 0.15f + 0.4f * k);
                            lane.flash = 0f;
                            lane.fade = 1f;
                            beam.Show(false);
                        }
                        else
                        {
                            float k = Mathf.Clamp01((t - wind) / burn);
                            lane.fill = Kit.A(Color.Lerp(Color.white, pal.light, k), 1f - k);
                            lane.flash = k < 0.15f ? 1f : 0f;
                            lane.fade = 1f - k;
                            beam.Show(true);
                            float r = Mathf.Lerp(0.55f, 0.1f, k);
                            beam.t.SetPositionAndRotation(mid + Vector3.up * 0.8f, turn);
                            beam.t.localScale = new Vector3(r, r, e.size);
                            beam.fade = 1f - k;
                            beam.flash = k < 0.2f ? 1f : 0f;
                            beam.Apply();
                        }
                        lane.Apply();
                        return true;
                    });
                    f.tiles.Add(lane);
                    f.props.Add(beam);
                    break;
                }
                case PieceKind.Knight:
                {
                    // Where it will come down and the eight L squares it will stomp, held through the gather and the leap.
                    float hold = by.UltWindup(PieceKind.Knight) + 0.1f;
                    float cell = by.S != null ? by.S.knightCell : 1f;
                    Vector3 right = Vector3.Cross(Vector3.up, dir);
                    var mark = new Kit.Tile(kit, "Knight ultimate landing");
                    var squares = new Kit.Tile[SwordFightSkills.KnightMoves.Length];
                    for (int i = 0; i < squares.Length; i++) squares[i] = new Kit.Tile(kit, "Knight ultimate square");
                    var f = kit.Run(hold, (fx, d) =>
                    {
                        if (!UltLive(by, epoch)) return false;
                        float k = Mathf.Clamp01(fx.age / hold), pulse = 0.5f + 0.5f * Mathf.Sin(fx.age * 24f);
                        PaintRing(mark, e.at, dir, cell * 0.45f, 0.12f, Kit.A(pal.main, 0.7f), Kit.A(Color.white, 0.5f * pulse), Kit.A(pal.ink, 1f));
                        for (int i = 0; i < squares.Length; i++)
                        {
                            var m = SwordFightSkills.KnightMoves[i];
                            Vector3 p = e.at + (right * m.x + dir * m.y) * cell;
                            var sq = squares[i];
                            sq.Floor(p + Vector3.up * 0.04f, dir, Vector2.one * (cell * 0.86f));
                            sq.shape = 0f;
                            sq.fill = Kit.A(pal.main, 0.12f + 0.3f * k + 0.08f * pulse);
                            sq.ink = Kit.A(pal.ink, 0.8f);
                            sq.core = Color.clear;
                            sq.rim = Color.clear;
                            sq.stripe = Color.clear;
                            sq.flash = 0f;
                            sq.fade = 1f;
                            sq.Apply();
                        }
                        return true;
                    });
                    f.tiles.Add(mark);
                    f.tiles.AddRange(squares);
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- the blow

        void UltBeatFx(SfFxEvent e)
        {
            var by = e.by;
            if (by.Pawn == null) return;
            var pal = UltPalette(by.Piece);
            switch (by.Piece)
            {
                case PieceKind.King:
                    FloorShock(e.at, 0.6f, e.size, pal, 8, 20, 0.45f);
                    kit.ImpactRing(by.Pawn.bodies[(int)BodyId.Head].position + Vector3.up * 0.4f, Vector3.up, pal, 0.3f, 1.4f, false);
                    SparkLight(e.at + Vector3.up * 1.2f, 2.5f, 0.14f, 7f, pal.light);
                    Shake(by.Pawn, null, 0.22f, 10);
                    HitStop(4, by.Pawn);
                    break;
                case PieceKind.Queen:
                    FloorShock(e.at, 0.4f, e.size * 1.3f, pal, 6, 18, 0.4f);
                    kit.ImpactRing(e.at + Vector3.up * 0.3f, Vector3.up, pal, 0.4f, e.size, false);
                    ClashFlash(e.at + Vector3.up * 0.6f, 1.3f);
                    Shake(by.Pawn, null, 0.3f, 12);
                    HitStop(5, by.Pawn);
                    break;
                case PieceKind.Rook:
                    FloorShock(e.at, 0.3f, 1.8f, pal, 6, 14, 0.3f);
                    Shake(by.Pawn, null, 0.15f, 8);
                    break;
                case PieceKind.Bishop:
                    kit.ImpactRing(e.at + Vector3.up * 0.8f, e.dir, pal, 0.3f, 1.2f);
                    SparkLight(e.at + e.dir * (e.size * 0.5f) + Vector3.up, 2.2f, 0.16f, 9f, pal.light);
                    Shake(by.Pawn, null, 0.18f, 8);
                    HitStop(3, by.Pawn);
                    break;
                case PieceKind.Knight:
                    if (e.order >= 2)
                    {
                        float cell = Mathf.Max(0.5f, e.size);
                        FloorShock(e.at, 0.4f, cell * 2.4f, pal, 7, 18, 0.4f);
                        UltSquaresFlash(e, pal, cell);
                        Shake(by.Pawn, null, 0.25f, 10);
                        HitStop(4, by.Pawn);
                    }
                    else FloorShock(e.at, 0.2f, 1.1f, pal, 5, 12, 0.25f);
                    break;
            }
        }

        /// <summary>The knight's eight L squares flash as it lands.</summary>
        void UltSquaresFlash(SfFxEvent e, Kit.Palette pal, float cell)
        {
            Vector3 dir = e.dir.sqrMagnitude > 1e-4f ? new Vector3(e.dir.x, 0f, e.dir.z).normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            var squares = new Kit.Tile[SwordFightSkills.KnightMoves.Length];
            for (int i = 0; i < squares.Length; i++) squares[i] = new Kit.Tile(kit, "Knight ultimate stomp");
            var f = kit.Run(0.4f, (fx, d) =>
            {
                float k = Mathf.Clamp01(fx.age / 0.4f);
                for (int i = 0; i < squares.Length; i++)
                {
                    var m = SwordFightSkills.KnightMoves[i];
                    var sq = squares[i];
                    sq.Floor(e.at + (right * m.x + dir * m.y) * cell + Vector3.up * 0.05f, dir, Vector2.one * (cell * 0.9f));
                    sq.shape = 0f;
                    sq.fill = Kit.A(Color.Lerp(Color.white, pal.main, k), 1f - k);
                    sq.ink = Kit.A(pal.ink, 1f - k);
                    sq.core = Color.clear;
                    sq.rim = Color.clear;
                    sq.stripe = Color.clear;
                    sq.flash = k < 0.15f ? 1f : 0f;
                    sq.fade = 1f - k;
                    sq.Apply();
                }
                return true;
            });
            f.tiles.AddRange(squares);
        }

        // ---------------------------------------------------------------- a piece thrown, the end

        void UltHitFx(SfFxEvent e)
        {
            if (e.by.Pawn == null || e.target == null) return;
            var pal = UltPalette(e.by.Piece);
            kit.ImpactRing(e.at, e.dir.sqrMagnitude > 1e-4f ? e.dir : Vector3.up, pal, 0.2f, 0.95f);
            kit.FlashBody(e.target, pal.main);
            HitStop(3, e.by.Pawn, e.target);
        }

        void UltEndFx(SfFxEvent e)
        {
            // The rook's wall breaks up where it stopped (the picture itself has sunk into the floor by now).
            if (e.order == 0 && e.by.Piece == PieceKind.Rook && e.by.Pawn != null)
            {
                Vector3 dir = e.dir.sqrMagnitude > 1e-4f ? new Vector3(e.dir.x, 0f, e.dir.z).normalized : Vector3.forward;
                FloorShock(e.at + dir * e.size, 0.3f, 1.9f, UltPalette(PieceKind.Rook), 5, 12, 0.35f);
            }
        }
    }
}
