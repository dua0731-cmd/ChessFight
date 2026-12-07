using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework: the deep ultimates' pictures (SwordFightSkills.UltDeep.cs, Expansion), drawn on every PC from their
    /// moments only - every position is in the event, and whatever lasts (the king's aura, the rook's walls, the bishop's
    /// portals) is drawn for its known length from the moment that starts it, and goes when the ultimate's end arrives
    /// (UltEnd: a call-off takes everything at once, the natural end lets it fade). The moments' meanings are listed on
    /// SwordFightSkills.UltDeep.cs. Made of the kit's parts as the light ones (SwordFightSkillFx.UltLight.cs), whose helpers
    /// (PaintRing, UltCube, UltHitFx, UltSquaresFlash) are shared. Never raised in Classic or Retouch. Nobody has seen it in
    /// Unity yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        // Each caster's deep beats so far (a picture that lasts "until the next beat" keeps the count it started with), and
        // the rooks whose walls are going down.
        readonly Dictionary<SwordFightSkills, int> deepBeats = new Dictionary<SwordFightSkills, int>();
        readonly HashSet<SwordFightSkills> deepSinking = new HashSet<SwordFightSkills>();
        const float DeepFade = 0.35f;

        /// <summary>A moment of a deep ultimate (OnUltFx sends those whose UltCast had order 1): true = drawn here.</summary>
        bool OnDeepUltFx(SfFxEvent e)
        {
            var by = e.by;
            if (by == null || by.Pawn == null || kit == null) return false;
            int epoch = ultEpoch.TryGetValue(by, out int n) ? n : 0;
            var pal = UltPalette(by.Piece);
            Vector3 dir = e.dir.sqrMagnitude > 1e-4f ? new Vector3(e.dir.x, 0f, e.dir.z).normalized : Vector3.forward;
            switch (e.kind)
            {
                case SfFxKind.UltCast:
                    deepBeats[by] = 0;
                    deepSinking.Remove(by);
                    // The raised sword is not drawn from here: a client's pose comes with the moment itself (NoteUltMoment,
                    // SwordFightSkills.Ult.cs), so it holds on a PC without these effects too (review2 #12).
                    kit.FlashBody(by.Pawn, pal.main);
                    DeepCastFx(e, by, epoch, pal, dir);
                    return true;
                case SfFxKind.UltBeat:
                {
                    deepBeats.TryGetValue(by, out int beats);
                    deepBeats[by] = beats + 1;
                    DeepBeatFx(e, by, epoch, pal, dir);
                    return true;
                }
                case SfFxKind.UltHit:
                    UltHitFx(e);
                    return true;
                case SfFxKind.UltEnd:
                    deepSinking.Remove(by);
                    return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- the cast

        void DeepCastFx(SfFxEvent e, SwordFightSkills by, int epoch, Kit.Palette pal, Vector3 dir)
        {
            switch (by.Piece)
            {
                case PieceKind.King:
                {
                    // The gold ring grows to the shock's reach while his sword is raised (as the light one).
                    float wind = SwordFightSkills.DeepKingWind;
                    var ring = new Kit.Tile(kit, "King deep ring");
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
                    DeepQueenSwordFx(by, epoch, pal, e.at, dir, e.size);
                    break;
                case PieceKind.Rook:
                    DeepRookWallsFx(e, by, epoch, pal, dir);
                    break;
                case PieceKind.Bishop:
                    DeepPortalsFx(e, by, epoch, pal, dir);
                    break;
                case PieceKind.Knight:
                    DeepKnightMarks(by, epoch, pal, e.at, dir, SwordFightSkills.DeepKnightWind + 0.05f);
                    break;
            }
        }

        // ---------------------------------------------------------------- the beats

        void DeepBeatFx(SfFxEvent e, SwordFightSkills by, int epoch, Kit.Palette pal, Vector3 dir)
        {
            switch (by.Piece)
            {
                case PieceKind.King:
                    FloorShock(e.at, 0.6f, e.size, pal, 8, 20, 0.45f);
                    kit.ImpactRing(by.Pawn.bodies[(int)BodyId.Head].position + Vector3.up * 0.4f, Vector3.up, pal, 0.3f, 1.4f, false);
                    SparkLight(e.at + Vector3.up * 1.2f, 2.5f, 0.14f, 7f, pal.light);
                    Shake(by.Pawn, null, 0.22f, 10);
                    HitStop(4, by.Pawn);
                    DeepKingAuraFx(by, epoch, pal, e.at.y);
                    break;
                case PieceKind.Queen:
                    if (e.order > 10) { DeepQueenSwordFx(by, epoch, pal, e.at, dir, e.size); break; }
                    FloorShock(e.at, 0.4f, e.size * 1.3f, pal, 6, 18, 0.4f);
                    kit.ImpactRing(e.at + Vector3.up * 0.3f, Vector3.up, pal, 0.4f, e.size, false);
                    ClashFlash(e.at + Vector3.up * 0.6f, 1.3f);
                    Shake(by.Pawn, null, 0.3f, 12);
                    HitStop(5, by.Pawn);
                    break;
                case PieceKind.Rook:
                {
                    Vector3 side = Vector3.Cross(Vector3.up, dir), mid = e.at + dir * (e.size * 0.5f);
                    Vector3 off = side * (SwordFightSkills.DeepRookGap * 0.5f);
                    if (e.order == 2) { DeepRookPushFx(e, by, epoch, pal, dir); break; }
                    if (e.order == 3) deepSinking.Add(by);
                    FloorShock(mid - off, 0.3f, 1.6f, pal, 6, 14, 0.3f);
                    FloorShock(mid + off, 0.3f, 1.6f, pal, 6, 14, 0.3f);
                    Shake(by.Pawn, null, e.order == 1 ? 0.18f : 0.1f, 8);
                    break;
                }
                case PieceKind.Bishop:
                {
                    Vector3 other = e.at + dir * e.size;
                    if (e.order == 1)
                    {
                        // Both mouths open (the cast's at is the far one, dir/size reach back to his).
                        Vector3 near = e.at - dir * e.size;
                        FloorShock(near, 0.2f, 1.4f, pal, 6, 14, 0.3f);
                        FloorShock(e.at, 0.2f, 1.4f, pal, 6, 14, 0.3f);
                        SparkLight(e.at + Vector3.up, 2f, 0.14f, 6f, pal.light);
                        Shake(by.Pawn, null, 0.12f, 6);
                        break;
                    }
                    // A piece went through: a flash where it went in and where it came out.
                    kit.ImpactRing(e.at + Vector3.up * 0.6f, Vector3.up, pal, 0.2f, 1.1f, false);
                    kit.ImpactRing(other + Vector3.up * 0.6f, Vector3.up, pal, 0.2f, 1.1f, false);
                    FloorShock(other, 0.2f, 1.2f, pal, 5, 12, 0.25f);
                    SparkLight(other + Vector3.up, 1.8f, 0.12f, 5f, pal.light);
                    break;
                }
                case PieceKind.Knight:
                {
                    if (e.order == 1)
                    {
                        // A take-off: a puff where it leaves, and where it will come down held through the flight.
                        Vector3 from = by.Pawn.Hips.position - Vector3.up * by.Pawn.standHeight;
                        FloorShock(from, 0.2f, 1.1f, pal, 5, 12, 0.25f);
                        DeepKnightMarks(by, epoch, pal, e.at, dir, by.KnightTime + 0.1f);
                        break;
                    }
                    float cell = Mathf.Max(0.5f, e.size);
                    FloorShock(e.at, 0.4f, cell * 2.4f, pal, 7, 18, 0.4f);
                    UltSquaresFlash(e, pal, cell);
                    Shake(by.Pawn, null, 0.25f, 10);
                    HitStop(4, by.Pawn);
                    // Not the last landing: the window for Q again shrinks round it until the next take-off.
                    if (e.order < 1 + SwordFightSkills.DeepKnightLeaps) DeepKnightPoise(by, epoch, pal, e.at, cell);
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- king: the aura

        void DeepKingAuraFx(SwordFightSkills by, int epoch, Kit.Palette pal, float floorY)
        {
            float radius = SwordFightSkills.DeepKingAura, length = SwordFightSkills.DeepKingTime;
            var disc = new Kit.Tile(kit, "King deep aura");
            var rim = new Kit.Tile(kit, "King deep aura rim");
            var spin = new Kit.Tile(kit, "King deep aura spin");
            float gone = -1f;
            var f = kit.Run(length + DeepFade + 0.6f, (fx, d) =>
            {
                if (!UltLive(by, epoch) || by.Pawn == null) return false;
                // It goes with the ultimate's end (or its known length, if that moment is late).
                if (gone < 0f && (!ultDeepNow.Contains(by) || fx.age > length + 0.25f)) gone = fx.age;
                float a = gone < 0f ? 1f : 1f - (fx.age - gone) / DeepFade;
                if (a <= 0f) return false;
                Vector3 h = by.Pawn.Hips.position;
                Vector3 c = new Vector3(h.x, floorY, h.z);
                float r = Mathf.Max(0.2f, radius * Kit.EaseOut(Mathf.Clamp01(fx.age / 0.3f)));
                float pulse = 0.5f + 0.5f * Mathf.Sin(fx.age * 4f);
                PaintRing(disc, c, Vector3.forward, r, r, Kit.A(pal.main, (0.08f + 0.05f * pulse) * a), Color.clear, Color.clear);
                PaintRing(rim, c + Vector3.up * 0.006f, Vector3.forward, r, 0.2f, Kit.A(pal.main, 0.7f * a), Kit.A(Color.white, (0.3f + 0.4f * pulse) * a), Kit.A(pal.ink, a));
                Vector3 along = Quaternion.Euler(0f, fx.age * 50f, 0f) * Vector3.forward;
                PaintRing(spin, c + Vector3.up * 0.012f, along, r + 0.18f, 0.1f, Kit.A(pal.light, 0.8f * a), Kit.A(Color.white, 0.6f * a), Kit.A(pal.ink, 0.6f * a), 0.3f);
                return true;
            });
            f.tiles.Add(disc);
            f.tiles.Add(rim);
            f.tiles.Add(spin);
        }

        // ---------------------------------------------------------------- queen: one giant sword

        /// <summary>Everyone sees the circle (to be run from): it fills round while the sword hangs over it, then the sword
        /// drops into the floor (the blow itself is the beat k from the host), stays a moment and fades.</summary>
        void DeepQueenSwordFx(SwordFightSkills by, int epoch, Kit.Palette pal, Vector3 at, Vector3 dir, float radius)
        {
            float wind = SwordFightSkills.DeepQueenWarn, drop = 0.1f, stay = 0.9f, fade = 0.4f;
            var warn = new Kit.Tile(kit, "Queen deep warning");
            var steel = new Kit.Palette { main = new Color(0.86f, 0.88f, 0.93f), light = Color.white, deep = new Color(0.46f, 0.5f, 0.58f), ink = pal.ink };
            var blade = new Kit.Prop(kit, UltCube(), steel, "Queen deep blade");
            var guard = new Kit.Prop(kit, UltCube(), pal, "Queen deep guard");
            var turn = Quaternion.LookRotation(dir, Vector3.up);
            var f = kit.Run(wind + stay + fade, (fx, d) =>
            {
                if (!UltLive(by, epoch)) return false;
                float t = fx.age, k = Mathf.Clamp01(t / wind);
                if (t < wind + 0.12f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(t * 30f);
                    PaintRing(warn, at, dir, radius, radius, Kit.A(pal.main, 0.18f + 0.2f * k + 0.1f * pulse), Kit.A(Color.white, 0.6f * k), Kit.A(pal.ink, 1f), k, k > 0.9f ? 1f : 0f);
                }
                else
                {
                    warn.fade = 0f;
                    warn.Apply();
                }
                float y = t < wind - drop ? Mathf.Lerp(9f, 6.5f, t / (wind - drop))
                        : t < wind ? Mathf.Lerp(6.5f, 1.4f, (t - (wind - drop)) / drop) : 1.4f;
                Vector3 c = at + Vector3.up * y;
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
        }

        // ---------------------------------------------------------------- rook: the walls, the pushing wall

        void DeepRookWallsFx(SfFxEvent e, SwordFightSkills by, int epoch, Kit.Palette pal, Vector3 dir)
        {
            float rise = SwordFightSkills.DeepRookWind, stand = SwordFightSkills.DeepRookTime, sink = SwordFightSkills.DeepRookSink;
            float len = e.size, tall = SwordFightSkills.DeepRookTall, thick = SwordFightSkills.DeepRookThick;
            Vector3 side = Vector3.Cross(Vector3.up, dir), mid = e.at + dir * (len * 0.5f);
            Vector3 off = side * (SwordFightSkills.DeepRookGap * 0.5f);
            var left = new Kit.Prop(kit, UltCube(), pal, "Rook deep wall L");
            var right = new Kit.Prop(kit, UltCube(), pal, "Rook deep wall R");
            var turn = Quaternion.LookRotation(dir, Vector3.up);
            float gone = -1f;
            var f = kit.Run(rise + stand + 2.2f, (fx, d) =>
            {
                if (!UltLive(by, epoch)) return false;
                // They sink with the host's (beat 3), at the ultimate's end, or past their known length (+ a pushing wall).
                if (gone < 0f && (deepSinking.Contains(by) || !ultDeepNow.Contains(by) || fx.age > rise + stand + 1.5f)) gone = fx.age;
                float up = fx.age < rise ? Kit.EaseOut(fx.age / rise) : 1f;
                if (gone >= 0f) up = Mathf.Min(up, 1f - (fx.age - gone) / sink);
                if (up <= 0f) return false;
                float h = Mathf.Max(0.02f, tall * up);
                var scale = new Vector3(thick, h, len);
                left.t.SetPositionAndRotation(mid - off + Vector3.up * (h * 0.5f), turn);
                left.t.localScale = scale;
                right.t.SetPositionAndRotation(mid + off + Vector3.up * (h * 0.5f), turn);
                right.t.localScale = scale;
                left.flash = right.flash = fx.age < 0.06f ? 1f : 0f;
                left.Apply();
                right.Apply();
                return true;
            });
            f.props.Add(left);
            f.props.Add(right);
        }

        void DeepRookPushFx(SfFxEvent e, SwordFightSkills by, int epoch, Kit.Palette pal, Vector3 dir)
        {
            // It goes e.size metres at the host's one speed (less than the corridor when a statue stands in its way).
            float slide = Mathf.Max(0.05f, SwordFightSkills.DeepRookPushTime * Mathf.Clamp01(e.size / SwordFightSkills.DeepRookLength));
            float crumble = 0.35f, tall = SwordFightSkills.DeepRookPushTall;
            float wide = SwordFightSkills.DeepRookGap - SwordFightSkills.DeepRookThick - 0.2f, thick = SwordFightSkills.DeepRookPushThick;
            var wall = new Kit.Prop(kit, UltCube(), pal, "Rook deep pushing wall");
            var turn = Quaternion.LookRotation(dir, Vector3.up);
            bool crashed = false;
            FloorShock(e.at, 0.3f, 1.8f, pal, 6, 14, 0.3f);
            Shake(by.Pawn, null, 0.18f, 8);
            var f = kit.Run(slide + crumble, (fx, d) =>
            {
                if (!UltLive(by, epoch)) return false;
                float t = fx.age;
                float c = t > slide ? Mathf.Clamp01((t - slide) / crumble) : 0f;
                float h = tall * (1f - 0.75f * c);
                Vector3 foot = e.at + dir * (e.size * Mathf.Clamp01(t / slide));
                if (t > slide && !crashed)
                {
                    crashed = true;
                    FloorShock(foot, 0.3f, 1.9f, pal, 5, 12, 0.35f);
                }
                wall.t.SetPositionAndRotation(foot + Vector3.up * (h * 0.5f), turn);
                wall.t.localScale = new Vector3(wide * (1f + 0.2f * c), Mathf.Max(0.02f, h), thick);
                wall.fade = 1f - c;
                wall.flash = t < 0.05f ? 1f : 0f;
                wall.Apply();
                return true;
            });
            f.props.Add(wall);
        }

        // ---------------------------------------------------------------- bishop: the portals

        void DeepPortalsFx(SfFxEvent e, SwordFightSkills by, int epoch, Kit.Palette pal, Vector3 dir)
        {
            float wind = SwordFightSkills.DeepBishopWind, open = SwordFightSkills.DeepBishopTime, mouth = SwordFightSkills.DeepBishopMouth;
            Vector3 far = e.at, near = e.at - dir * e.size;
            var discA = new Kit.Tile(kit, "Bishop deep portal");
            var rimA = new Kit.Tile(kit, "Bishop deep portal rim");
            var spinA = new Kit.Tile(kit, "Bishop deep portal spin");
            var discB = new Kit.Tile(kit, "Bishop deep portal");
            var rimB = new Kit.Tile(kit, "Bishop deep portal rim");
            var spinB = new Kit.Tile(kit, "Bishop deep portal spin");
            var link = new Kit.Tile(kit, "Bishop deep link");
            float gone = -1f;
            var f = kit.Run(wind + open + 1.5f, (fx, d) =>
            {
                if (!UltLive(by, epoch)) return false;
                if (gone < 0f && (!ultDeepNow.Contains(by) || fx.age > wind + open + 1f)) gone = fx.age;
                float a = gone < 0f ? 1f : 1f - (fx.age - gone) / DeepFade;
                if (a <= 0f) return false;
                float r = Mathf.Max(0.1f, mouth * Kit.EaseOut(Mathf.Clamp01(fx.age / wind)));
                float pulse = 0.5f + 0.5f * Mathf.Sin(fx.age * 7f);
                DeepMouthFx(discA, rimA, spinA, near, r, fx.age, pal, a, pulse, 1f);
                DeepMouthFx(discB, rimB, spinB, far, r, fx.age, pal, a, pulse, -1f);
                // The two are one: a lane between them, bright while they open, faint afterwards.
                float la = fx.age < wind ? 0.4f * (fx.age / wind) : Mathf.Max(0.07f, 0.4f * (1f - (fx.age - wind) / 0.6f));
                link.Floor((near + far) * 0.5f + Vector3.up * 0.035f, dir, new Vector2(0.18f, Mathf.Max(0.1f, e.size - 2f * r)));
                link.shape = 0f;
                link.fill = Kit.A(pal.light, la * a);
                link.ink = Kit.A(pal.ink, 0.5f * la * a);
                link.core = Color.clear;
                link.rim = Color.clear;
                link.stripe = Color.clear;
                link.flash = 0f;
                link.fade = 1f;
                link.Apply();
                return true;
            });
            f.tiles.Add(discA);
            f.tiles.Add(rimA);
            f.tiles.Add(spinA);
            f.tiles.Add(discB);
            f.tiles.Add(rimB);
            f.tiles.Add(spinB);
            f.tiles.Add(link);
        }

        /// <summary>One portal's mouth: a dark disc, its rim, and an arc spinning round (the two mouths spin opposite ways).</summary>
        static void DeepMouthFx(Kit.Tile disc, Kit.Tile rim, Kit.Tile spin, Vector3 at, float r, float age, Kit.Palette pal, float a, float pulse, float way)
        {
            PaintRing(disc, at, Vector3.forward, r, r, Kit.A(pal.deep, (0.45f + 0.15f * pulse) * a), Kit.A(Color.white, 0.25f * pulse * a), Color.clear);
            PaintRing(rim, at + Vector3.up * 0.006f, Vector3.forward, r, 0.14f, Kit.A(pal.main, 0.9f * a), Kit.A(Color.white, 0.6f * a), Kit.A(pal.ink, a));
            Vector3 along = Quaternion.Euler(0f, way * age * 220f, 0f) * Vector3.forward;
            PaintRing(spin, at + Vector3.up * 0.012f, along, r * 0.7f, 0.1f, Kit.A(pal.light, 0.9f * a), Kit.A(Color.white, 0.8f * a), Kit.A(pal.ink, 0.5f * a), 0.35f);
        }

        // ---------------------------------------------------------------- knight: where it comes down, the window

        /// <summary>The landing and the eight L squares it will stomp, held for <paramref name="hold"/> seconds.</summary>
        void DeepKnightMarks(SwordFightSkills by, int epoch, Kit.Palette pal, Vector3 at, Vector3 dir, float hold)
        {
            float cell = by.S != null ? by.S.knightCell : 1f;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            var mark = new Kit.Tile(kit, "Knight deep landing");
            var squares = new Kit.Tile[SwordFightSkills.KnightMoves.Length];
            for (int i = 0; i < squares.Length; i++) squares[i] = new Kit.Tile(kit, "Knight deep square");
            var f = kit.Run(hold, (fx, d) =>
            {
                if (!UltLive(by, epoch)) return false;
                float k = Mathf.Clamp01(fx.age / Mathf.Max(0.05f, hold)), pulse = 0.5f + 0.5f * Mathf.Sin(fx.age * 24f);
                PaintRing(mark, at, dir, cell * 0.45f, 0.12f, Kit.A(pal.main, 0.7f), Kit.A(Color.white, 0.5f * pulse), Kit.A(pal.ink, 1f));
                for (int i = 0; i < squares.Length; i++)
                {
                    var m = SwordFightSkills.KnightMoves[i];
                    var sq = squares[i];
                    sq.Floor(at + (right * m.x + dir * m.y) * cell + Vector3.up * 0.04f, dir, Vector2.one * (cell * 0.86f));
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
        }

        /// <summary>After a landing that is not the last: a ring closing in on the knight over the window for the next leap
        /// (gone at the next take-off or at the end).</summary>
        void DeepKnightPoise(SwordFightSkills by, int epoch, Kit.Palette pal, Vector3 at, float cell)
        {
            float window = SwordFightSkills.UltHitHold + SwordFightSkills.DeepKnightWindow;
            deepBeats.TryGetValue(by, out int beat);
            var ring = new Kit.Tile(kit, "Knight deep window");
            var f = kit.Run(window, (fx, d) =>
            {
                if (!UltLive(by, epoch) || !ultDeepNow.Contains(by)) return false;
                if (deepBeats.TryGetValue(by, out int now) && now != beat) return false;
                float k = Mathf.Clamp01(fx.age / window);
                float r = Mathf.Lerp(cell * 1.6f, cell * 0.5f, k);
                PaintRing(ring, at + Vector3.up * 0.01f, Vector3.forward, r, 0.1f, Kit.A(pal.light, 0.75f * (1f - 0.5f * k)), Kit.A(Color.white, 0.5f), Kit.A(pal.ink, 0.8f), 1f - k);
                return true;
            });
            f.tiles.Add(ring);
        }
    }
}
