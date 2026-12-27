using ChessFight.Gameplay;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R996 (사용자 12-03: "확인 유니티에 적용 시켜주고 스킬 그래픽도 기존 만화풍을 유지한 채 스킬 그래픽을 더 좋게 해줘";
    /// Docs/Skills/PAWN_RUSH_SKILL_TEAM_TEXTURES_v0.1.md, its four picks taken as recommended): the R965 skills' things in
    /// their caster's team dress on every screen - the white team's ivory paint and polished silver, the black team's ebony
    /// paint and polished gold (with a gold line round it, so it reads on a dark floor) - and only a warning aimed at the
    /// person at this PC wears the red rim and the sliding red stripes on top (a spectator and the caster's team mates never
    /// see them). Two things keep a colour of their own on both teams (§3-4): the holy water is blue (dawn-light water with
    /// white ripples for white, night-blue water with gold for black) and the procession carpet is reddish (rose ivory
    /// silk for white, wine-dark ebony velvet for black), never the danger red. Three moves that had no warning get one on
    /// the screens they are aimed at (§6 3): the toppling rook's strip, the pig's pull, the carpet's roll. Only colours and
    /// marks change: every shape, size, time and hit stays as it was, and a piece of no team (the test bed's dummies)
    /// keeps the look it had (the tutorial and the practice yard play on teams: dressed too). Polish in the same cartoon
    /// look: the teams' metal twinkles
    /// (four-point glints), the carpet has a sheen, a border and the team's pawn crest, the holy water a halo, a sheen and
    /// sparkles.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        // ---------------------------------------------------------------- the procession carpet (§3-4)

        /// <summary>The white team's rose ivory silk and the black team's wine-dark ebony velvet: as props (the roll, a
        /// rolled-up piece) inked in the team's ink (navy; gold).</summary>
        static readonly Kit.Palette CarpetRose = new Kit.Palette("#E0A39B", "#F1CFC8", "#BB7D74", "#24242F");
        static readonly Kit.Palette CarpetWine = new Kit.Palette("#5A2329", "#7C3B41", "#34141A", "#D9A83A");
        static readonly Color CarpetRoseNap = Kit.Hex("#D3928A"), CarpetWineNap = Kit.Hex("#4A1B21");
        /// <summary>The trims: polished silver with a deep rose line inside, polished gold with a dark gold line inside.</summary>
        static readonly Kit.Palette CarpetTrimSilver = new Kit.Palette("#C2C9D3", "#FAFBFD", "#7B8491", "#B97066", 1f);
        static readonly Kit.Palette CarpetTrimGold = new Kit.Palette("#E9B23C", "#FFF1B8", "#9E6914", "#9E6914", 1f);

        /// <summary>The carpet a queen rolls out: her team's (rose, wine), or the old red one (no team).</summary>
        Kit.Palette CarpetOf(RagdollPawn queen) => Dress(queen) == null ? CmCarpet : queen.Team == Teams.Black ? CarpetWine : CarpetRose;

        // ---------------------------------------------------------------- the holy water (§3-4)

        /// <summary>The holy water on one team: blue on both, the team told by how light it is and by its trims.</summary>
        struct HolyWater
        {
            /// <summary>The pool (its main colour, inked navy) and its middle (a smaller, lighter pool on top of it).</summary>
            public Kit.Palette pool, middle;
            /// <summary>The bottle (its glass with the water in it) and its cork (the team's metal; no cross: no religious
            /// signs on a team's things, §3-4).</summary>
            public Kit.Palette flask, cork;
            /// <summary>The four-point sparkles popping on the water.</summary>
            public Kit.Palette sparkle;
            /// <summary>A ripple's line and the shade round it, the sheen across the water and the halo round the pool.</summary>
            public Color ripple, rippleShade, sheen, halo;
            /// <summary>The line round the pool's edge (none on the dawn water).</summary>
            public Kit.Palette? edge;
        }

        // (Literal colours only: a static of another part of this class may not be set yet while these are made.)

        /// <summary>The white team's dawn-light holy water: clear sky blue, white ripples over a sky-blue shade, white
        /// sparkles, a sky-blue halo; the bottle clear glass with sky-blue water and a silver cork.</summary>
        static readonly HolyWater HolyDawn = new HolyWater
        {
            // A lying pool shows mostly its light (Skill Gloss: the sun from above, the sky in it): these light colours are
            // what the eye sees, a touch deeper than the design's #BFE3F6 (a paler middle) so it holds on a white floor.
            pool = new Kit.Palette("#9AD3F2", "#B8E1F7", "#5FA8D8", "#24242F", 0.6f),
            middle = new Kit.Palette("#CDEAFA", "#DDF1FC", "#A9D8F1", "#24242F", 0.6f),
            flask = new Kit.Palette("#9FD3F0", "#F4FBFF", "#6DB4DE", "#24242F", 0.6f),
            cork = new Kit.Palette("#C2C9D3", "#FAFBFD", "#7B8491", "#24242F", 1f),
            sparkle = new Kit.Palette("#FFFFFF", "#FFFFFF", "#7FBFE3", "#24242F"),
            ripple = Color.white,
            rippleShade = Kit.Hex("#7FBFE3"),
            sheen = Color.white,
            halo = Kit.Hex("#9ED4F2"),
            edge = null,
        };

        /// <summary>The black team's night-blue holy water: deep navy, gold ripples and sparkles, a gold line round its edge,
        /// a blue halo; the bottle dark navy glass with navy water (inked gold) and a gold cork.</summary>
        static readonly HolyWater HolyNight = new HolyWater
        {
            pool = new Kit.Palette("#22396E", "#2C4884", "#111C3A", "#24242F", 0.6f),
            middle = new Kit.Palette("#3A5A94", "#4A6DB0", "#26407A", "#24242F", 0.6f),
            flask = new Kit.Palette("#3D5F99", "#5A7FC8", "#2A3550", "#D9A83A", 0.6f),
            cork = new Kit.Palette("#E9B23C", "#FFF1B8", "#9E6914", "#24242F", 1f),
            sparkle = new Kit.Palette("#E9B23C", "#FFF1B8", "#9E6914", "#24242F"),
            ripple = Kit.Hex("#E9B23C"),
            rippleShade = Kit.Hex("#9E6914"),
            sheen = Kit.Hex("#9DB8EE"),
            halo = Kit.Hex("#5A7FC8"),
            edge = new Kit.Palette("#D9A83A", "#E6BC55", "#9E6914", "#24242F", 0.6f),
        };

        /// <summary>The holy water <paramref name="bishop"/>'s team throws, or null (no team: the old water).</summary>
        HolyWater? HolyOf(RagdollPawn bishop) => Dress(bishop) == null ? (HolyWater?)null : bishop.Team == Teams.Black ? HolyNight : HolyDawn;

        /// <summary>The cork alone (the dressed bottles have no cross on their belly), its foot where the flask's neck ends.</summary>
        Mesh CmCorkMesh()
        {
            if (cmCork != null) return cmCork;
            var box = kit.RoundBox(new Vector3(0.1f, 0.08f, 0.1f), 0.025f);
            cmCork = new Mesh { name = "Comic cork", hideFlags = HideFlags.HideAndDontSave };
            cmCork.CombineMeshes(new[] { new CombineInstance { mesh = box, transform = Matrix4x4.Translate(new Vector3(0f, 0.5f, 0f)) } }, true, true);
            cmCork.RecalculateNormals();
            cmCork.RecalculateBounds();
            Destroy(box);
            return cmCork;
        }

        /// <summary>A ripple on the holy water: a thin ring of <paramref name="line"/> edged in <paramref name="shade"/>,
        /// spreading from a third of <paramref name="radius"/> to all of it and fading in its second half.</summary>
        void HolyRipple(Vector3 at, float radius, Color line, Color shade)
        {
            var ring = new Kit.Tile(kit, "Holy ripple");
            const float life = 0.75f;
            var f = kit.Run(life, (fx, d) =>
            {
                float k = Mathf.Clamp01(fx.age / life);
                float r = Mathf.Max(0.05f, radius * Mathf.Lerp(0.3f, 1f, Kit.EaseOut(k)));
                ring.Floor(at, Vector3.forward, Vector2.one * (2f * r));
                ring.thick = 0f;
                ring.shadow = 0f;
                ring.shape = 1f;
                ring.inner = 1f - Mathf.Clamp(0.05f / r, 0.04f, 0.3f);   // a line about 5 cm wide
                ring.arc = 1f;
                ring.fill = Kit.A(line, 1f);
                ring.ink = Kit.A(shade, 1f);
                ring.inkWidth = 0.016f;
                ring.metal = 0f;
                ring.core = Color.clear;
                ring.rim = Color.clear;
                ring.stripe = Color.clear;
                ring.bevel = Color.clear;
                ring.chevron = Color.clear;
                ring.glow = Color.clear;
                ring.charge = -1f;
                ring.fade = k < 0.5f ? 1f : 1f - (k - 0.5f) / 0.5f;
                ring.Apply();
                return true;
            });
            f.tiles.Add(ring);
        }

        /// <summary>A flat disc of soft light lying on the floor (the holy water's halo): <paramref name="c"/> at
        /// <paramref name="alpha"/>, no ink.</summary>
        static void LayGlow(Kit.Tile t, Vector3 at, float radius, Color c, float alpha)
        {
            t.Floor(at, Vector3.forward, Vector2.one * (2f * Mathf.Max(0.01f, radius)));
            t.thick = 0f;
            t.shadow = 0f;
            t.shape = 2f;
            t.fill = Kit.A(c, alpha);
            t.ink = Color.clear;
            t.inkWidth = 0f;
            t.metal = 0f;
            t.core = Color.clear;
            t.rim = Color.clear;
            t.stripe = Color.clear;
            t.bevel = Color.clear;
            t.chevron = Color.clear;
            t.glow = Color.clear;
            t.charge = -1f;
            t.fade = 1f;
            t.Apply();
        }

        /// <summary>
        /// R996 (§3-4): a team's holy water puddle, the old one's sizes and times. The bottle breaks in a splash of its
        /// water and a few twinkles; the pool spreads in its blue with a lighter middle, a halo round it in two soft steps
        /// that breathe, a sheen across it, ripples of its line spreading and four-point sparkles popping on it (the night
        /// water with a gold line round its edge). Aimed at this screen, a ring of the red rim and stripes where it catches.
        /// </summary>
        void HolyPuddle(RagdollPawn by, HolyWater holy, Vector3 at, float radius, float seconds)
        {
            if (!hush)
            {
                kit.Drops(at + Vector3.up * 0.3f, Vector3.up, holy.flask, 6, 6f);
                CmFlash(at + Vector3.up * 0.3f, 0.55f, 8, holy.middle);
                CmPoof(at + Vector3.up * 0.1f, holy.flask, 7, radius * 0.75f, 0.36f, 0.42f, 0.5f);
            }
            for (int i = 0; i < 3 && !hush; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius * 0.5f;
                kit.Glint(at + new Vector3(r.x, 0.35f + 0.2f * i, r.y), 0.34f, holy.sparkle, 0.05f * i);
            }
            // Lying flat, the water takes almost none of the sun's crisp highlight: from some angles all of it would catch
            // it at once and go white (the sheen stroke below is its highlight, a cartoon's).
            var pool = CmProp(CmPuddleMesh(), holy.pool, "Holy puddle", 0.006f);
            pool.spec = 0.05f;
            pool.onFloor = true;
            var middle = CmProp(CmPuddleMesh(), holy.middle, "Holy puddle middle", 0f);
            middle.spec = 0.05f;
            middle.onFloor = true;
            Kit.Prop edge = null;
            if (holy.edge is Kit.Palette trim)
            {
                edge = CmProp(CmPuddleMesh(), trim, "Holy puddle edge", 0f);
                edge.spec = 0.1f;
                edge.onFloor = true;
            }
            var haloOut = new Kit.Tile(kit, "Holy halo");
            var haloIn = new Kit.Tile(kit, "Holy halo inner");
            var sheen = new Kit.Tile(kit, "Holy sheen");
            var warn = new Kit.Tile(kit, "Holy water warning");
            float nextRipple = 0.25f, nextGlint = 0.12f, spin = Random.Range(0f, 360f), spin2 = spin + Random.Range(50f, 130f);
            const float SheenArc = 0.16f;
            var f = kit.Run(seconds + 0.4f, (fx, d) =>
            {
                float grow = Kit.EaseOutBack(Mathf.Clamp01(fx.age / 0.25f)), shrink = Mathf.Clamp01((fx.age - seconds) / 0.4f);
                float s = radius * 2f * grow * (1f - shrink);
                if (s < 0.02f)
                {
                    pool.Show(false);
                    middle.Show(false);
                    edge?.Show(false);
                    haloOut.Hide();
                    haloIn.Hide();
                    sheen.Hide();
                    warn.Hide();
                    return true;
                }
                float pr = s * 0.5f;   // the pool's radius now
                CmPlace(pool, at, Quaternion.Euler(0f, spin, 0f), new Vector3(s, 1f, s));
                CmPlace(middle, at + Vector3.up * 0.004f, Quaternion.Euler(0f, spin2, 0f), new Vector3(s * 0.55f, 1f, s * 0.55f));
                if (edge != null) CmPlace(edge, at - Vector3.up * 0.008f, Quaternion.Euler(0f, spin, 0f), new Vector3(s * 1.05f, 0.6f, s * 1.05f));
                // The halo: two soft discs (a cartoon's stepped glow), breathing a little.
                float breathe = 0.85f + 0.15f * Mathf.Sin(fx.age * 3f);
                LayGlow(haloOut, at - Vector3.up * 0.008f, pr * 1.45f, holy.halo, 0.16f * breathe);
                LayGlow(haloIn, at - Vector3.up * 0.007f, pr * 1.2f, holy.halo, 0.26f * breathe);
                // The sheen: one stroke of light on the water's far left, as the eye sees it.
                Vector3 look = FlatDir(at - kit.Eye);
                if (look.sqrMagnitude < 1e-4f) look = Vector3.forward;
                sheen.Floor(at + Vector3.up * 0.03f, Quaternion.AngleAxis(SheenArc * 180f - 40f, Vector3.up) * look, Vector2.one * (2f * pr * 0.68f));
                sheen.thick = 0f;
                sheen.shadow = 0f;
                sheen.shape = 1f;
                sheen.inner = 0.8f;
                sheen.arc = SheenArc;
                sheen.fill = Kit.A(holy.sheen, 0.85f);
                sheen.ink = Color.clear;
                sheen.inkWidth = 0f;
                sheen.metal = 0f;
                sheen.core = Color.clear;
                sheen.rim = Color.clear;
                sheen.stripe = Color.clear;
                sheen.bevel = Color.clear;
                sheen.chevron = Color.clear;
                sheen.glow = Color.clear;
                sheen.charge = -1f;
                sheen.fade = 1f;
                sheen.Apply();
                // Where it catches (its radius), red only on a screen it is aimed at.
                warn.Floor(at + Vector3.up * 0.032f, Vector3.forward, Vector2.one * (2f * radius * Mathf.Min(1f, grow) * (1f - shrink)));
                warn.shape = 1f;
                warn.inner = 0.88f;
                warn.arc = 1f;
                ThreatBand(warn, by);
                if (shrink <= 0f && fx.age >= nextRipple)
                {
                    nextRipple = fx.age + 0.7f;
                    HolyRipple(at + Vector3.up * 0.03f, radius * 0.85f, holy.ripple, holy.rippleShade);
                }
                if (shrink <= 0f && fx.age >= nextGlint)
                {
                    nextGlint = fx.age + 0.22f;
                    Vector2 r = Random.insideUnitCircle * radius * 0.75f;
                    kit.Glint(at + new Vector3(r.x, 0.08f, r.y), Random.Range(0.2f, 0.3f), holy.sparkle);
                }
                return true;
            });
            f.props.Add(pool);
            f.props.Add(middle);
            if (edge != null) f.props.Add(edge);
            f.tiles.Add(haloOut);
            f.tiles.Add(haloIn);
            f.tiles.Add(sheen);
            f.tiles.Add(warn);
        }

        // ---------------------------------------------------------------- the rook's stone (§4-4)

        /// <summary>The white team's ivory limestone and the black team's black basalt (inked gold), as props: the corner
        /// towers, the bricks a tumbling wall throws (PawnRushKitWall bakes its own bricks in the same two stones).</summary>
        static readonly Kit.Palette StoneLime = new Kit.Palette("#ECE2CE", "#FFF8EC", "#BFAF92", "#24242F");
        static readonly Kit.Palette StoneBasalt = new Kit.Palette("#45403F", "#6A6461", "#262224", "#D9A83A");

        /// <summary>A rook's stone (limestone, basalt), or <paramref name="fallback"/> (no team).</summary>
        Kit.Palette TeamStone(RagdollPawn p, Kit.Palette fallback) =>
            Dress(p) == null ? fallback : p.Team == Teams.Black ? StoneBasalt : StoneLime;

        /// <summary>The pig's gate leaves (design §4-4): the white team's maple, the black team's ebony (inked gold).</summary>
        static readonly Kit.Palette GateMaple = new Kit.Palette("#D9B98A", "#F1DDB8", "#A8875A", "#24242F");
        static readonly Kit.Palette GateEbony = new Kit.Palette("#3A2C25", "#5E4A3E", "#1C1411", "#D9A83A");

        /// <summary>A gate leaf in <paramref name="by"/>'s team's wood (maple, ebony), or <paramref name="fallback"/>.</summary>
        Kit.Palette GateWood(RagdollPawn by, Kit.Palette fallback) =>
            Dress(by) == null ? fallback : by.Team == Teams.Black ? GateEbony : GateMaple;

        /// <summary>Two straps of <paramref name="by"/>'s team's metal round a gate leaf (a 0.3 x 0.66 m board), riding with
        /// it as its child; nothing for a piece of no team.</summary>
        void StrapLeaf(Kit.Prop leaf, RagdollPawn by)
        {
            var d = Dress(by);
            if (d == null || leaf == null) return;
            if (cmHinge == null)
            {
                var strap = kit.RoundBox(new Vector3(0.33f, 0.07f, 0.075f), 0.018f);
                cmHinge = new Mesh { name = "Gate leaf straps", hideFlags = HideFlags.HideAndDontSave };
                cmHinge.CombineMeshes(new[]
                {
                    new CombineInstance { mesh = strap, transform = Matrix4x4.Translate(new Vector3(0f, 0.2f, 0f)) },
                    new CombineInstance { mesh = strap, transform = Matrix4x4.Translate(new Vector3(0f, -0.2f, 0f)) },
                }, true, true);
                cmHinge.RecalculateNormals();
                cmHinge.RecalculateBounds();
                Destroy(strap);
            }
            leaf.child = new Kit.Prop(kit, cmHinge, d.Value.metal, "Gate leaf straps", leaf.t) { inkWidth = 0.008f };
        }

        /// <summary>The core of a ribbon drawn in the team's own paint (the rook's timer ring, its throw's trail): white
        /// in the ivory, gold in the ebony; null for a piece of no team (the ribbon keeps its old core).</summary>
        Color? PaintCore(RagdollPawn p)
        {
            var d = Dress(p);
            if (d == null) return null;
            return p.Team == Teams.Black ? d.Value.metal.main : Color.white;
        }

        /// <summary>A team's pawn crest standing on a face (a flag): <paramref name="normal"/> out of it, its head toward
        /// <paramref name="up"/>, <paramref name="height"/> tall, <paramref name="fill"/> with an <paramref name="ink"/>
        /// edge.</summary>
        static void PinCrest(Kit.Tile t, Vector3 at, Vector3 normal, Vector3 up, float height, Color fill, Color ink, float metal)
        {
            t.Facing(at, normal, new Vector2(height * 0.66f, height), up);
            t.shape = 6f;
            t.thick = 0f;
            t.shadow = 0f;
            t.fill = fill;
            t.ink = ink;
            t.inkWidth = Mathf.Max(0.008f, height * 0.035f);
            t.metal = metal;
            t.core = Color.clear;
            t.rim = Color.clear;
            t.stripe = Color.clear;
            t.bevel = Color.clear;
            t.chevron = Color.clear;
            t.glow = Color.clear;
            t.charge = -1f;
            t.Apply();
        }

        // ---------------------------------------------------------------- the ropes (§3-1, §3-2)

        /// <summary>The white team's bleached three-strand hemp and the black team's tarred black rope, its ink the gold
        /// thread: as paint for props (light, fibre, groove, rim).</summary>
        internal static readonly Kit.Palette RopeWhite = new Kit.Palette("#EFE6D2", "#FFF8EA", "#9C9384", "#4A4438");
        internal static readonly Kit.Palette RopeBlack = new Kit.Palette("#4A403A", "#6B5F55", "#15110F", "#D9A83A");

        /// <summary>A rope in <paramref name="by"/>'s team (bleached hemp, tarred black), or <paramref name="fallback"/>.</summary>
        Kit.Palette TeamRope(RagdollPawn by, Kit.Palette fallback) =>
            Dress(by) == null ? fallback : by.Team == Teams.Black ? RopeBlack : RopeWhite;

        // ---------------------------------------------------------------- the teams' helpers

        /// <summary>The colour a hit body flashes after its white (design §4-6): the palette's, but the black team's ebony
        /// flashes its gold (an almost black flash reads as a shadow, not a hit).</summary>
        static Color FlashOf(Kit.Palette p) => p.main == TEbony.main ? BGold.main : p.main;

        /// <summary>A ribbon's core (design §2, "띠 · 꼬리 규칙": the ribbon keeps the piece's colour, only its core is the
        /// team's): the black team's ebony; the white team's and a piece of no team's the one it had
        /// (<paramref name="current"/>: white, or the palette's light).</summary>
        Color TeamCore(RagdollPawn p, Color current)
        {
            var d = Dress(p);
            return d != null && p.Team == Teams.Black ? d.Value.core : current;
        }

        /// <summary>The caster's team paint (ivory, ebony), or <paramref name="fallback"/>.</summary>
        Kit.Palette TeamPaint(RagdollPawn p, Kit.Palette fallback)
        {
            var d = Dress(p);
            return d != null ? d.Value.paint : fallback;
        }

        /// <summary>The caster's team metal (polished silver, polished gold), or <paramref name="fallback"/>.</summary>
        Kit.Palette TeamMetal(RagdollPawn p, Kit.Palette fallback)
        {
            var d = Dress(p);
            return d != null ? d.Value.metal : fallback;
        }

        /// <summary>
        /// Paint a floor mark (placed and shaped by the caller) in <paramref name="owner"/>'s dress: its paint at
        /// <paramref name="cover"/>, a band of it and a line of its metal round the edge, its ink; aimed at this screen, the
        /// red rim and stripes over it. False (nothing painted) if the owner wears no dress.
        /// </summary>
        bool TeamMark(Kit.Tile t, RagdollPawn owner, float strength = 1f, float cover = 0.55f)
        {
            var d = Dress(owner);
            if (d == null) return false;
            kit.TeamPad(t, d.Value, cover);
            kit.BoardSide(t, owner, strength);
            t.glow = Color.clear;
            t.charge = -1f;
            return true;
        }

        /// <summary>A floor mark in <paramref name="owner"/>'s dress that is a moment, never a warning: its paint at
        /// <paramref name="cover"/>, a band of it and a line of its metal round the edge, the same on every screen. False
        /// (nothing painted) if the owner wears no dress.</summary>
        bool TeamPlain(Kit.Tile t, RagdollPawn owner, float cover = 0.55f)
        {
            var d = Dress(owner);
            if (d == null) return false;
            kit.TeamPad(t, d.Value, cover);
            t.baseColor = d.Value.paint.deep;
            t.rim = Kit.A(d.Value.band, 1f);
            t.rimWidth = 0.07f;
            t.stripe = Color.clear;
            t.glow = Color.clear;
            t.charge = -1f;
            return true;
        }

        /// <summary>
        /// R996 (§6 3, the recommended "셋 다 깐다"): a warning laid where a move that had none will catch, drawn only on the
        /// screen of a player it is aimed at - the owner's dress under the red rim and stripes - and hidden on every other
        /// one. The caller places and shapes the tile first. Returns whether it shows.
        /// </summary>
        bool ThreatBand(Kit.Tile t, RagdollPawn owner, float strength = 1f, float fade = 1f, float cover = 0.9f)
        {
            if (kit == null || !kit.Threat(owner))
            {
                t.Hide();
                return false;
            }
            // (cover: a lying box is see-through glass and thins its own fill; another shape shows the fill as it is)
            TeamMark(t, owner, strength, cover);
            t.thick = 0f;
            t.shadow = 0f;
            t.fade = fade;
            t.Apply();
            return true;
        }

        /// <summary>
        /// A ring flashing on the floor in <paramref name="owner"/>'s dress (ivory and silver, ebony and gold; the red rim and
        /// stripes on a screen it is aimed at), growing a little and fading in fourteen frames; the kit's white flash ring
        /// in <paramref name="fallback"/>'s ink for a piece of no team.
        /// </summary>
        void TeamFlashRing(Vector3 at, float radius, RagdollPawn owner, Kit.Palette fallback)
        {
            if (Dress(owner) == null)
            {
                kit.FlashRing(at, radius, fallback);
                return;
            }
            var ring = new Kit.Tile(kit, "Team flash ring");
            var f = kit.Run(14f * Frame, (fx, d) =>
            {
                float k = fx.age / fx.life;
                ring.Floor(at, Vector3.forward, Vector2.one * (2f * radius) * (1f + 0.25f * Kit.EaseOut(k)));
                ring.thick = 0f;
                ring.shadow = 0f;
                ring.shape = 1f;
                ring.inner = 0.84f;
                TeamMark(ring, owner, 1f, 0.92f);
                ring.flash = fx.age < 2f * Frame ? 1f : 0f;
                ring.fade = fx.age < 4f * Frame ? 1f : 1f - (fx.age - 4f * Frame) / (10f * Frame);
                ring.Apply();
                return true;
            });
            f.tiles.Add(ring);
        }

        /// <summary>A team's pawn crest (Skill Tile Board's pawn shape) lying at <paramref name="at"/>, its head along
        /// <paramref name="along"/>, <paramref name="height"/> tall: <paramref name="fill"/> with an
        /// <paramref name="ink"/> edge, polished if <paramref name="metal"/>.</summary>
        static void LayCrest(Kit.Tile t, Vector3 at, Vector3 along, float height, Color fill, Color ink, float metal, Vector3? up = null)
        {
            // (R1208: with an up of its own it lies on a slope, the carpet's on a stair or a ramp.)
            if (up.HasValue) t.Laid(at, along, up.Value, new Vector2(height * 0.66f, height));
            else t.Floor(at, along, new Vector2(height * 0.66f, height));
            t.shape = 6f;
            t.thick = 0f;
            t.shadow = 0f;
            t.fill = fill;
            t.ink = ink;
            t.inkWidth = Mathf.Max(0.012f, height * 0.028f);
            t.metal = metal;
            t.core = Color.clear;
            t.rim = Color.clear;
            t.stripe = Color.clear;
            t.bevel = Color.clear;
            t.chevron = Color.clear;
            t.glow = Color.clear;
            t.charge = -1f;
            t.Apply();
        }
    }
}
