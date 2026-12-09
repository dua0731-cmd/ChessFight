using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    // JY-sword-rework (2026-12-05, Expansion's charged cut, SwordFightPawn.Rework.cs): its pictures and sounds on every screen,
    // from the moments the host raises (SfFxKind.ChargeStart, ChargeLevel, ChargeRelease, ChargedHit; a client gets them
    // through LabNetLink in step with the bodies) and from this fighter's own state - the blade glowing more with each
    // level, a ring at the feet that closes as the levels come, a flash and an arc on the release with the piece's shape
    // drawn on the floor (the rook's shockwave, the queen's fan wave, the knight's spin, the king's shout, the bishop's
    // wave bending onto its diagonal), a ring where a charged hit lands. The parts are the skills' ink kit (SkillInkKit),
    // one kit for every fighter, made only once a new version plays and gone with the last fighter. Classic makes none
    // of it.
    public sealed partial class SwordFightPawn
    {
        /// <summary>The charge glow drawn on this screen: -1 none, else the level reached (0 while it builds).</summary>
        int glowLevel = -1;
        float glowAt;
        bool chargeHooked;
        static Kit chargeKit;
        static int chargeKitFrame = -1;

        static Kit ChargeKit()
        {
            if (chargeKit != null && chargeKit.root != null) return chargeKit;
            chargeKit?.Destroy();   // its parts went with a scene
            chargeKit = new Kit(null, () => SwordFightSkillSfx.ViewerPawn, EyeNow) { NoPuffs = true };
            return chargeKit;
        }

        /// <summary>R1052: the charge's kit, made now as the first charge of the match would make it, for SwordFightPrewarm to
        /// draw once under the loading screen - only when this match charges and a fighter stands (the kit goes with the
        /// last one, ChargeFxGone: one made before them could outlive its scene); null otherwise.</summary>
        internal static Kit PrewarmChargeKit() => everyone.Count > 0 && SwordReworkNow.Has(SwordFeature.Charge) ? ChargeKit() : null;

        static Vector3 EyeNow()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.up * 5f;
        }

        /// <summary>LateUpdate, a new version playing: the moments heard, the shared kit stepped once a frame, a glow that
        /// lost its piece (down, gone) or its end (a moment lost) put out.</summary>
        void ChargeFxFrame()
        {
            if (!chargeHooked) { SwordFightSkills.Fx += OnChargeMoment; chargeHooked = true; }
            if (chargeKit != null && chargeKitFrame != Time.frameCount)
            {
                chargeKitFrame = Time.frameCount;
                if (chargeKit.root != null) chargeKit.Step(Time.deltaTime);
            }
            if (glowLevel >= 0 && (!Alive || Pawn.State != PawnState.Active || Time.time - glowAt > SwordReworkNow.Tune.ChargeHold + 1.5f))
                glowLevel = -1;
        }

        /// <summary>OnDestroy: the moments no longer heard; the kit goes with the last fighter (statics outlive a scene).</summary>
        void ChargeFxGone()
        {
            if (chargeHooked) { SwordFightSkills.Fx -= OnChargeMoment; chargeHooked = false; }
            if (everyone.Count == 0 && chargeKit != null)
            {
                chargeKit.Destroy();
                chargeKit = null;
                chargeKitFrame = -1;
            }
        }

        void OnChargeMoment(SfFxEvent e)
        {
            if (e.by == null || e.by.Fighter != this || Pawn == null) return;
            switch (e.kind)
            {
                case SfFxKind.ChargeStart:
                    glowLevel = 0; glowAt = Time.time;
                    FeetRing();
                    break;
                case SfFxKind.ChargeLevel:
                    if (glowLevel < 0) { glowAt = Time.time; FeetRing(); }
                    glowLevel = Mathf.Clamp(e.order, 1, 2);
                    LevelPicture(e.order);
                    break;
                case SfFxKind.ChargeRelease:
                    glowLevel = -1;
                    if (e.order > 0) ReleasePicture(e);
                    break;
                case SfFxKind.ChargedHit:
                    HitPicture(e);
                    break;
            }
        }

        // When the host's charge in its match text first differed from the glow the moments drew (-1: they agree).
        float glowOddSince = -1f;
        /// <summary>How long the text may differ before it wins: the moments are drawn a playback delay (70..160 ms) behind
        /// the text, which comes ten times a second.</summary>
        const float GlowOddGrace = .5f;

        /// <summary>A client, each match text of a new version (SwordFightMatch.ViewRework): the host's charge level (0 is
        /// both "none" and "still building"). The glow stays the moments' while they agree with it, or soon will; a
        /// difference that lasts past GlowOddGrace is a moment never heard (a late join, a lost packet) and the text's
        /// level is drawn instead (review #11).</summary>
        internal void ViewCharge(int charge)
        {
            if (Pawn == null || !Alive) { glowOddSince = -1f; return; }
            int want = charge >= 1 ? Mathf.Min(charge, 2) : -1;
            // A glow still building is left to its moments until the host's charge would have reached level 1.
            if (want < 0 && glowLevel == 0 && Time.time - glowAt < SwordReworkNow.Tune.Charge1 + GlowOddGrace) want = 0;
            if (want == glowLevel) { glowOddSince = -1f; return; }
            if (glowOddSince < 0f) { glowOddSince = Time.time; return; }
            if (Time.time - glowOddSince < GlowOddGrace) return;
            glowOddSince = -1f;
            bool ring = glowLevel < 0 && want >= 0;
            glowLevel = want;
            glowAt = Time.time;
            if (ring) FeetRing();
        }

        /// <summary>The charging blade's colour over its own (LateUpdate, after the sword's colours are set): warm while it
        /// builds, orange at level 1, white-hot and quick at level 2.</summary>
        void ChargeGlow()
        {
            float pulse = .5f + .5f * Mathf.Sin(Time.time * (glowLevel >= 2 ? 30f : 16f));
            Color c = glowLevel >= 2 ? Color.Lerp(new Color(1f, .78f, .35f), Color.white, pulse)
                : glowLevel == 1 ? Color.Lerp(new Color(1f, .55f, .12f), new Color(1f, .8f, .4f), pulse) : new Color(1f, .84f, .55f);
            float k = glowLevel >= 2 ? .9f : glowLevel == 1 ? .7f : .4f;
            bladeMaterial.color = Color.Lerp(bladeMaterial.color, c, k);
            if (modelMaterial != null) modelMaterial.color = Color.Lerp(modelMaterial.color, c, k * .8f);
        }

        /// <summary>The colours of a piece's charged cut (the pawn's in gold: its skill grey is too dull for a strong cut).</summary>
        static Kit.Palette ChargeColors(PieceKind piece) => piece == PieceKind.Pawn ? Kit.Queen : SwordFightSkills.Colors(piece);

        /// <summary>The ring at the feet while the charge lasts, in the team's colour for this screen (an enemy charging
        /// reads red): an open arc while it builds, wider at level 1, a closed ring at level 2.</summary>
        void FeetRing()
        {
            var kit = ChargeKit();
            var me = SwordFightSkillSfx.ViewerPawn;
            var pal = me != null && me.Team != Pawn.Team ? Kit.TeamEnemy : Kit.TeamAlly;
            var ring = new Kit.Tile(kit, "Charge ring");
            var fx = kit.Run(SwordReworkNow.Tune.ChargeHold + 2f, (x, d) =>
            {
                if (this == null || Pawn == null || glowLevel < 0 || !Alive) return false;
                int level = glowLevel;
                float r = level >= 2 ? 1f : level == 1 ? .8f : .6f;
                r *= 1f + .05f * Mathf.Sin(x.age * 14f);
                ring.Floor(FeetOf(Pawn) + Vector3.up * .03f, Quaternion.AngleAxis(x.age * 300f, Vector3.up) * Vector3.forward,
                    Vector2.one * (2f * r) * Kit.Pop(x.age, 1.1f, .6f));
                Kit.Horseshoe(ring, pal, .95f, level >= 2 ? 0f : level == 1 ? 90f : 200f);
                ring.inner = .8f;
                ring.flash = level >= 2 && ((int)(x.age / Kit.F) & 4) == 0 ? 1f : 0f;
                ring.fade = 1f;
                ring.Apply();
                return true;
            });
            fx.tiles.Add(ring);
        }

        /// <summary>A level reached: a flash ring at the feet and a ring of steel.</summary>
        void LevelPicture(int level)
        {
            var kit = ChargeKit();
            Vector3 feet = FeetOf(Pawn) + Vector3.up * .03f;
            kit.FlashRing(feet, level >= 2 ? 1.1f : .85f, ChargeColors(Pawn.Piece));
            Vector3 hand = Pawn.bodies[(int)BodyId.HandR].position;
            SwordFightSkillSfx.Moment("SwordBlocked", hand, Skills, level >= 2 ? 1.45f : 1.22f,
                .7f * SwordFightSkillSfx.Heard(hand, SwordFightSkillSfx.Viewer(Pawn)));
        }

        /// <summary>The charged cut let go (its blade starting): a flash at the feet, an arc flung along the cut and the
        /// piece's shape on the floor (ChargeRelease: at = the feet, dir = the way, size = the reach, order = the level).</summary>
        void ReleasePicture(SfFxEvent e)
        {
            var kit = ChargeKit();
            var pal = ChargeColors(Pawn.Piece);
            int level = Mathf.Clamp(e.order, 1, 2);
            Vector3 feet = e.at + Vector3.up * .03f, way = FlatWay(e.dir);
            kit.FlashRing(feet, .8f + .3f * level, pal);
            kit.HalfRing(Pawn.bodies[(int)BodyId.Chest].position, way, pal, .9f + .35f * level, .2f + .06f * level);
            switch (Pawn.Piece)
            {
                case PieceKind.Rook:
                    Travel(feet, way, e.size, RookSlamHalf * 2f, .16f, pal, false);
                    kit.ImpactRing(feet + way * e.size + Vector3.up * .3f, way, pal, .4f, 1.3f);
                    break;
                case PieceKind.Queen:
                    FanWave(feet, way, e.size, level, pal);
                    break;
                case PieceKind.Knight:
                    SpinRing(feet, way, e.size, pal);
                    break;
                case PieceKind.King:
                    kit.FlashRing(feet, e.size, pal);
                    kit.ImpactRing(Pawn.bodies[(int)BodyId.Head].position + Vector3.up * .3f, Vector3.up, pal, .5f, 1.6f, false);
                    break;
                case PieceKind.Bishop:
                    Travel(feet, way, e.size, BishopWaveHalf * 2f, WaveSeconds, pal, true);
                    break;
            }
            // A deep blow under the cut's own whoosh (SwingSound), at the level of a cut for this screen's own player.
            SwordFightSkillSfx.Moment("SwordHitBody", feet, e.by, level >= 2 ? .5f : .6f,
                SwordFightSkillSfx.Heard(feet, SwordFightSkillSfx.Viewer(Pawn)));
        }

        /// <summary>A charged hit: a ring standing at the blow, bigger at level 2 (the hit's sound is the cut flash's).</summary>
        void HitPicture(SfFxEvent e)
        {
            var kit = ChargeKit();
            var pal = ChargeColors(Pawn.Piece);
            int level = Mathf.Clamp(e.order, 1, 2);
            kit.ImpactRing(e.at, e.dir, pal, .25f + .1f * level, .75f + .25f * level);
            if (level >= 2 && e.target != null) kit.FlashRing(FeetOf(e.target) + Vector3.up * .03f, .9f, pal);
        }

        /// <summary>A bar of the piece's colour running over the floor from <paramref name="from"/>: straight along
        /// <paramref name="way"/>, or (the bishop's wave) by WavePoint's bend, at the host's speed.</summary>
        void Travel(Vector3 from, Vector3 way, float length, float width, float seconds, Kit.Palette pal, bool wave)
        {
            var kit = ChargeKit();
            var bar = new Kit.Tile(kit, "Charge travel");
            var fx = kit.Run(seconds + .2f, (x, d) =>
            {
                float k = Mathf.Clamp01(x.age / Mathf.Max(.01f, seconds));
                float travel = length * (wave ? k : Kit.EaseOut(k));
                Vector3 along = way, at;
                if (wave) at = WavePoint(from, way, travel, out along) + Vector3.up * from.y;
                else at = from + way * travel;
                bar.Floor(at, along, new Vector2(width, .7f));
                bar.shape = 0f;
                bar.round = .3f;
                bar.fill = Kit.A(pal.main, .85f);
                bar.metal = pal.metal;
                bar.core = Kit.A(Color.white, 1f);
                bar.coreWidth = .05f;
                bar.ink = Kit.A(pal.ink, 1f);
                bar.inkWidth = .03f;
                bar.rim = Color.clear;
                bar.stripe = Color.clear;
                bar.fade = x.age <= seconds ? 1f : 1f - (x.age - seconds) / .2f;
                bar.Apply();
                return true;
            });
            fx.tiles.Add(bar);
        }

        /// <summary>The fan wave's flight out to its reach and its fade after it (s); how many points draw its arc.</summary>
        const float FanSeconds = .16f, FanFade = .22f;
        const int FanPoints = 12;

        /// <summary>JY-sword-rework (round5 intent-6): the queen's 왕관참, JY's plan's "넓은 부채꼴 검기": a crescent of her
        /// colour flung over the floor from her feet out to <paramref name="length"/> (the fan's reach, the moment's size),
        /// as wide as her fan (QueenFanHalf either side of <paramref name="way"/>) and thickening as it goes, then fading.
        /// The host's fan hit everyone in it as the blade started (ShapeFan); this is its picture, out to its reach in the
        /// rook's shockwave's time. A ribbon, not a tile: a tile under the whole fan would be a quad twice its reach across,
        /// laid over the floor again (SkillInkKit.FloorDrape) every frame it grows.</summary>
        void FanWave(Vector3 feet, Vector3 way, float length, int level, Kit.Palette pal)
        {
            var kit = ChargeKit();
            var wave = new Kit.Strip(kit, pal) { core = Color.white, coreShare = .45f, inkShare = .2f };
            var points = new Vector3[FanPoints + 1];
            // A ribbon lies where it is put (only the tiles are draped): just over the floor under the feet.
            Vector3 ground = Kit.FloorUnder(feet, 1f) + Vector3.up * .04f;
            float widest = level >= 2 ? .6f : .48f;
            var fx = kit.Run(FanSeconds + FanFade, (x, d) =>
            {
                float k = Mathf.Clamp01(x.age / FanSeconds), r = Mathf.Lerp(.5f, length, Kit.EaseOut(k));
                float band = widest * Mathf.Lerp(.45f, 1f, k);
                for (int i = 0; i <= FanPoints; i++)
                    points[i] = ground + Quaternion.AngleAxis(Mathf.Lerp(-QueenFanHalf, QueenFanHalf, i / (float)FanPoints), Vector3.up) * way * r;
                // Fullest in the middle, thinning to its tips.
                wave.Build(points, i => band * (.3f + .7f * Mathf.Sin(Mathf.PI * Mathf.Lerp(.05f, .95f, i / (float)FanPoints))), kit.Eye, true);
                wave.core = x.age < 2f * Kit.F ? Color.white : pal.light;
                wave.fade = x.age <= FanSeconds ? 1f : 1f - (x.age - FanSeconds) / FanFade;
                wave.Apply();
                return true;
            });
            fx.strips.Add(wave);
        }

        /// <summary>The knight's spin: a ring swept once round at the spin's reach.</summary>
        void SpinRing(Vector3 feet, Vector3 way, float radius, Kit.Palette pal)
        {
            var kit = ChargeKit();
            var ring = new Kit.Tile(kit, "Charge spin");
            var fx = kit.Run(.4f, (x, d) =>
            {
                float k = Mathf.Clamp01(x.age / .18f);
                ring.Floor(feet, way, Vector2.one * (2f * radius) * (.6f + .4f * Kit.EaseOut(k)));
                Kit.Horseshoe(ring, pal, .95f, 0f);
                ring.inner = .86f;
                ring.arc = k;
                ring.fade = x.age <= .22f ? 1f : 1f - (x.age - .22f) / .18f;
                ring.Apply();
                return true;
            });
            fx.tiles.Add(ring);
        }
    }
}
