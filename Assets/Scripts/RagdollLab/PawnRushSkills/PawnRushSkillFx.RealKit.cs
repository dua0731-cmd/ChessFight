using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227 (the user 2026-12-28: "폰 러쉬 스킬 이펙트를 … 기존 만화풍에서 바꿔줘 스킬 테스트 씬에만 넣어주고", then "아니 색이 왜 다 퀸 색이야 기존 색에서
    /// 이펙트만 좀 바꿔달라는 건데" and "너무 퀸 쉐이더 같은 느낌이잖아 각자 기물보다 만화풍에서 좀더 실사풍 느낌이 나게 해달라는 거였어"): each skill keeps its own
    /// show - the same things, places, times, sizes, colours and sounds as its old look - and only what they are made of
    /// changes: inked clouds are dust, inked ribbons soft streaks of it, painted squares stone let into the floor, painted
    /// horseshoes, stars and bottles are metal and glass. None of the queen's 팔방 밀치기 in them: no glowing squares, no
    /// shafts of light, no bent air, no flashes. No words, ink, bumps or googly eyes.
    /// The pictures only: nothing sent. <see cref="RealSet"/> is on in every Pawn Rush scene (PawnRushCourseSkills, the
    /// skill test scene) and the lobby's 기물 도감 since 2026-12-29; Sword Fight keeps its own looks. The bishop's cross rope keeps its own look on
    /// either side of the switch (the user: "비숍 교차밧줄도 실사 느낌이니 건드리지 말고").
    /// This file: the switch and the parts the skills share, then the hits and the hindrances' looks.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        bool realSet;

        /// <summary>No aim marks on the floor - the pawn's two squares, the ring the knight comes down in, the square under the one
        /// the rook can lift: the codex shows the skill alone (the user 2026-12-29: "기물도감은 조준 표시 안해도 돼").</summary>
        public bool NoAim;

        /// <summary>The equipped skills drawn for real. Off by default (Sword Fight).</summary>
        public bool RealSet
        {
            get => realSet;
            set
            {
                realSet = value;
                if (value) SkSoundsLoad();   // (PawnRushSkillFx.RealSound.cs)
            }
        }

        /// <summary>What <paramref name="by"/> does is drawn for real: any piece but the pawn, whose two skills, its hits and the
        /// hindrances they leave keep their comic looks (the user 2026-12-28: "폰은 전 버전이 나은 것 같아 만화풍이").</summary>
        bool RealFor(RagdollPawn by) => RealSet && (by == null || by.Piece != PieceKind.Pawn);

        Material realGlassMat, realWaterMat, realPolishMat, realWispMat, realGustMat, realCleanWispMat, realCleanGustMat;

        void DestroyRealSet()
        {
            foreach (var m in new[] { realGlassMat, realWaterMat, realPolishMat, realWispMat, realGustMat, realCleanWispMat, realCleanGustMat, realMetalMat, realInsideMat, realClothMat, realSpiritMat, realInlayMat })
                if (m != null) Destroy(m);
            realGlassMat = realWaterMat = realPolishMat = realWispMat = realGustMat = realCleanWispMat = realCleanGustMat = realMetalMat = realInsideMat = realClothMat = realSpiritMat = realInlayMat = null;
            if (realTowerMesh != null) Destroy(realTowerMesh);
            realTowerMesh = null;
        }

        /// <summary>The floor under a spot. (Ground stops at the first thing on its way: over a piece the capture's "x" was laid
        /// in the air by its hips.)</summary>
        static Vector3 RealGround(Vector3 at) => Kit.FloorUnder(at, 0.5f);

        // ---------------------------------------------------------------- dust

        /// <summary>
        /// CmPoof's clouds as dust (the same numbers: <paramref name="n"/> of them <paramref name="size"/> across thrown
        /// <paramref name="radius"/> out over <paramref name="life"/>): soft sunlit billows (SkillDust) that spread, thin and
        /// hang a moment. (Kit.NoPuffs, 10-25's no cartoon puffs, does not hold here: these stand where the skills' own clouds
        /// were.) <paramref name="tint"/>: how much of the palette's own colour the dust takes (a coloured puff
        /// nearly all of it).
        /// </summary>
        void RealPuff(Vector3 at, Kit.Palette p, int n, float radius, float size, float life = 0.45f, float up = 0.35f, Vector3 bias = default,
                      float tint = 0.75f, float density = 0.56f)
        {
            var dust = kit != null ? kit.realDust : null;
            if (dust == null || hush || n <= 0) return;
            SkillDust.Tint(Color.Lerp(p.main, p.light, 0.25f), p.deep, out var lit, out var shade, tint);
            float floor = SkillDust.FloorY(at + Vector3.up * 0.25f, 0.8f);
            int count = Mathf.Clamp(Mathf.RoundToInt(n * 1.7f), 1, 16);
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value * 0.8f) / count * Mathf.PI * 2f;
                Vector3 dir = (new Vector3(Mathf.Cos(a), up * (0.3f + Random.value), Mathf.Sin(a)) + bias).normalized;
                float s = size * Random.Range(0.36f, 0.58f);
                dust.Emit(at + dir * (s * 0.35f), dir * (radius * Random.Range(0.55f, 1.1f) * 4.5f), s, life * Random.Range(1.5f, 2.2f), lit, shade,
                          Random.Range(1.1f, 1.6f), Random.Range(0.12f, 0.3f), density * Random.Range(0.85f, 1.1f), floor);
            }
        }

        /// <summary>Dust rolling out over the floor round something heavy that came down, chips of that floor with it.</summary>
        void RealThud(Vector3 floor, float radius, int n, float size, int chips)
        {
            if (kit == null || hush) return;
            RealDustRing(floor, n, radius, size);
            if (chips > 0) RealChips(floor + Vector3.up * 0.06f, Vector3.up, FloorColor(floor), chips, 3f);
        }

        /// <summary>SkillDust.Ring's dust (the same ways, reach and time) in wider, thinner billows that run into each other: single
        /// thick ones stand on a dark floor as balls of cotton.</summary>
        void RealDustRing(Vector3 at, int n, float radius, float size)
        {
            var dust = kit != null ? kit.realDust : null;
            if (dust == null || hush || n <= 0) return;
            SkillDust.Tint(ToneDust.main, ToneDust.deep, out var lit, out var shade, 0.75f);
            float floor = SkillDust.FloorY(at + Vector3.up * 0.2f);
            if (float.IsNegativeInfinity(floor)) floor = at.y;
            int count = Mathf.Clamp(n * 3, 8, 20);
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                Vector3 way = Quaternion.Euler(0f, start + (i + Random.Range(-0.35f, 0.35f)) * 360f / count, 0f) * Vector3.forward;
                float s = size * Random.Range(0.8f, 1.25f);
                dust.Emit(new Vector3(at.x, floor + s * 0.35f, at.z) + way * (s * 0.4f), way * (radius * Random.Range(0.75f, 1.1f) * 4.2f) + Vector3.up * Random.Range(0.1f, 0.4f),
                          s, Random.Range(0.7f, 0.95f), lit, shade, Random.Range(1.3f, 1.8f), Random.Range(0.05f, 0.16f), Random.Range(0.26f, 0.4f), floor);
            }
        }

        /// <summary>A ring of dust blown out all round <paramref name="axis"/> (where a comic ring burst off a hit).</summary>
        void RealBlowRing(Vector3 at, Vector3 axis, float radius, float size, Color tone)
        {
            var dust = kit != null ? kit.realDust : null;
            if (dust == null || hush) return;
            SkillDust.Tint(Color.Lerp(ToneDust.main, tone, 0.3f), Color.Lerp(ToneDust.deep, tone * 0.55f, 0.3f), out var lit, out var shade, 0.85f);
            float floor = SkillDust.FloorY(at + Vector3.up * 0.25f, 1.5f), start = Random.Range(0f, 360f);
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
            const int Around = 18;
            for (int i = 0; i < Around; i++)
            {
                Vector3 way = Quaternion.AngleAxis(start + (i + Random.Range(-0.3f, 0.3f)) * 360f / Around, axis) * up;
                float s = size * Random.Range(0.8f, 1.2f);
                dust.Emit(at + way * (radius * 0.3f), way * (radius * 0.75f * Random.Range(0.92f, 1.08f) * 4.5f), s, Random.Range(0.4f, 0.55f), lit, shade,
                          Random.Range(0.7f, 1.1f), 0.05f, Random.Range(0.36f, 0.5f), floor);
            }
        }

        // ---------------------------------------------------------------- streaks

        /// <param name="both">thinning out at both its ends (an arc), not frayed toward its tail</param>
        /// <param name="clean">one smooth sheet of air, no threads in it</param>
        Material RealWispMaterial(bool both, bool clean = false)
        {
            int kind = (both ? 1 : 0) + (clean ? 2 : 0);
            ref Material m = ref realWispMat;
            if (kind == 1) m = ref realGustMat;
            else if (kind == 2) m = ref realCleanWispMat;
            else if (kind == 3) m = ref realCleanGustMat;
            if (m != null) return m;
            var shader = Shader.Find("ChessFight/Skill Wisp") ?? Resources.Load<Shader>("PawnRushSkillFx/SkillWisp");
            if (shader == null) return null;
            m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = both ? "Skill gust" : "Skill wisp" };
            m.SetFloat("_Both", both ? 1f : 0f);
            m.SetFloat("_Clean", clean ? 1f : 0f);
            return m;
        }

        /// <summary>A ribbon with no edge or ink (Skill Wisp) of these colours.</summary>
        Kit.Strip WispStrip(Color main, Color core, bool both = false, bool clean = false) => new Kit.Strip(kit, RealPalette(main), RealWispMaterial(both, clean)) { core = core };

        /// <summary>A soft arc in the air: <paramref name="half"/> degrees either way of <paramref name="mid"/> round
        /// <paramref name="axis"/>, <paramref name="r"/> out; <paramref name="thin"/>: running out to nothing at both ends.</summary>
        void RealArc(Kit.Strip strip, Vector3 c, Vector3 mid, Vector3 axis, float r, float half, float width, float opacity, bool thin = false)
        {
            if (r < 0.02f || opacity <= 0.004f)
            {
                strip.Hide();
                return;
            }
            int n = Mathf.Clamp(Mathf.RoundToInt(half / 7f) * 2, 8, 48);
            arcPoints.Clear();
            for (int i = 0; i <= n; i++) arcPoints.Add(c + Quaternion.AngleAxis(Mathf.Lerp(-half, half, i / (float)n), axis) * mid * r);
            strip.Build(arcPoints, i => thin ? width * Mathf.Sin(Mathf.PI * (i + 0.3f) / (n + 0.6f)) : width, kit.Eye);
            strip.opacity = opacity;
            strip.Apply();
        }

        readonly List<Vector3> arcPoints = new List<Vector3>(49);

        /// <summary>CmStreak without its ink: a soft streak behind <paramref name="who"/> for <paramref name="seconds"/>, the last
        /// <paramref name="tail"/> seconds of its way.</summary>
        void RealStreak(RagdollPawn who, Color main, Color core, float seconds, float width, float tail, float opacity = 0.7f, bool clean = false)
        {
            if (kit == null || who == null) return;
            float until = Clock + seconds;
            // (Moved air with the piece's colour in it, not a ribbon of that colour.)
            var strip = WispStrip(Color.Lerp(main, core, 0.5f), core, false, clean);
            opacity *= 0.72f;
            var pts = new List<Vector3>();
            var times = new List<float>();
            var f = kit.Run(seconds + tail + 0.1f, (fx, d) =>
            {
                bool on = who != null && Clock < until;
                if (on)
                {
                    pts.Add(who.Hips.position);
                    times.Add(fx.age);
                }
                while (times.Count > 0 && fx.age - times[0] > tail)
                {
                    pts.RemoveAt(0);
                    times.RemoveAt(0);
                }
                int n = pts.Count;
                if (n < 3)
                {
                    strip.Hide();
                    return on;
                }
                strip.Build(pts, i => width * Mathf.Lerp(0.55f, 1.6f, i / (n - 1f)), kit.Eye);
                strip.opacity = opacity;
                strip.Apply();
                return true;
            });
            f.strips.Add(strip);
        }

        // ---------------------------------------------------------------- marks set in the floor

        /// <summary>The old looks' painted squares (Kit.Tile in its team's dress) as slabs let into the floor (Skill Inlay).</summary>
        sealed class FloorMarks
        {
            readonly PawnRushSkillFx owner;
            readonly Transform[] tile;
            readonly MeshRenderer[] tileR;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly RagdollPawn by;
            /// <summary>A warning: the red line round it on the screens it is aimed at.</summary>
            public bool warns;
            public float arrow;
            /// <summary>An enemy is in it, 0 .. 1 (<see cref="Taken"/>).</summary>
            public float taken;

            public FloorMarks(PawnRushSkillFx owner, Kit.Fx fx, int n, RagdollPawn by)
            {
                this.owner = owner;
                this.by = by;
                tile = new Transform[n];
                tileR = new MeshRenderer[n];
                var stuff = owner.RealInlayMaterial();
                for (int i = 0; i < n; i++) (tile[i], tileR[i]) = owner.RealQuad("Floor mark", stuff);
                var before = fx.end;
                fx.end = () =>
                {
                    before?.Invoke();
                    foreach (var t in tile)
                        if (t != null) Object.Destroy(t.gameObject);
                };
            }

            public void Hide(int i) => tileR[i].enabled = false;

            /// <param name="cover">how solid it is (a faint square, one filled)</param>
            /// <param name="beat">0 .. 1: the red line's beat</param>
            public void Draw(int i, Vector3 floor, Vector3 fwd, float size, float cover, float fade, float beat = 1f, Vector3 up = default)
            {
                if (tileR[i].sharedMaterial == null || fade <= 0.002f)
                {
                    Hide(i);
                    return;
                }
                bool red = warns && owner.kit.Threat(by);
                owner.RealInlay(tile[i], tileR[i], block, by, floor, fwd, size * 0.5f, 0f, cover, red ? Mathf.Lerp(0.6f, 1f, beat) : 0f, arrow, fade, false, up, taken);
            }
        }

        (Transform, MeshRenderer) RealQuad(string name, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = kit.meshQuad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return (go.transform, r);
        }

        // ---------------------------------------------------------------- any hit

        readonly Dictionary<RagdollPawn, float> realStruck = new Dictionary<RagdollPawn, float>();

        /// <summary>
        /// JyHit and CmHit for real: <paramref name="who"/> struck at <paramref name="at"/>, knocked along <paramref name="away"/> -
        /// dust off the spot, chips off its body, a soft streak behind it in the striker's colour, a hold. A hit told twice in
        /// the same moment (a skill's own and the shove's) is drawn once.
        /// </summary>
        /// <param name="strength">1 .. 3, as JyHit's</param>
        bool RealStrike(RagdollPawn who, Vector3 at, Vector3 away, int strength, RagdollPawn by, float hold)
        {
            if (kit == null) return false;
            if (who != null)
            {
                if (realStruck.TryGetValue(who, out float was) && Clock >= was && Clock - was < 0.15f) return false;
                realStruck[who] = Clock;
            }
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
            RealPuff(at, ToneDust, 2 + strength, 0.5f + 0.25f * strength, 0.42f + 0.1f * strength, 0.5f, 0.35f, away * 0.5f, 0.75f, 0.44f);
            RealChips(at, away + Vector3.up * 0.6f, BodyColor(who), 5 + 4 * strength, 4.5f);
            var p = S3Colors(by);
            RealStreak(who, p.main, p.light, 0.45f, 0.2f, 0.17f, 0.6f);
            if (hold > 0f) HitStop(hold);
            return true;
        }

        /// <summary>The moments every hit shares: S3Hit (count 2 and 3 harder) and the pawn's own (count 1 a knockdown).</summary>
        void RealHitFx(SkillFxEvent e, int strength, int hold)
        {
            if (e.target == null) return;
            Vector3 at = e.kind == SkillFxKind.PawnHit ? ChestOf(e.target) : e.at;
            RealStrike(e.target, at, FlatDirOr(e.dir), strength, e.by, hold * Frame);
        }

        // ---------------------------------------------------------------- the hindrances

        /// <summary>The fork's tie only: the bishop's cross rope (and any other rope) ties with the same hindrance and keeps its
        /// rope.</summary>
        bool RealShackled(CcLook look) => RealSet && look.kind == Cc4.BoundRoot && look.by != null && look.by.Piece == PieceKind.Knight;

        bool RealCcLook(CcLook look, float lvl)
        {
            if (!RealFor(look.by)) return false;
            switch (look.kind)
            {
                case Cc4.Flop: RealFlop(look, lvl); return true;
                case Cc4.Dizzy:
                    SkSay("CcDizzy", lvl);
                    RealStars(look, 3, 0.28f, 0.7f);
                    return true;
                case Cc4.Tired: RealTired(look, lvl); return true;
                case Cc4.Tiny: RealTiny(look, lvl); return true;
                case Cc4.BoundRoot:
                    if (!RealShackled(look)) return false;
                    SkSay("KnShackle", lvl);
                    return true;   // (the horseshoe shut on its ankles is the whole of it: RealShackle)
            }
            return false;
        }

        void RealFlop(CcLook look, float lvl)
        {
            var who = look.who;
            if (!S4cHidden(who)) RealThud(FloorUnder(who), 1.1f, 6, 0.34f, 6);
            Shake(0.05f, 8f * Frame);
            SkSay("CcFlop", lvl);
            RealStars(look, 4, 0.34f, 0.5f);
        }

        /// <summary>CcStars in metal: the same little gold stars going round its head, cast and polished, lit as the pieces are.</summary>
        void RealStars(CcLook look, int n, float radius, float turn)
        {
            var who = look.who;
            var stars = new Kit.Prop[n];
            for (int i = 0; i < n; i++) stars[i] = RealMetal(S4StarMesh(), new Color(1f, 0.7f, 0.2f), "Real star");
            var f = kit.Run(Mathf.Max(0.3f, look.until - Clock) + 0.4f, (fx, d) =>
            {
                if (who == null) return false;
                float left = look.until - Clock, gone = left < 0f ? Mathf.Clamp01(-left / 0.18f) : 0f;
                if (gone >= 1f || look.held && left < 0f) return false;
                bool hidden = S4cHidden(who);
                float k = GiantScaleOf(who);
                Vector3 head = DrawnHead(who);
                for (int i = 0; i < n; i++)
                {
                    if (hidden)
                    {
                        stars[i].Show(false);
                        continue;
                    }
                    float a = fx.age / turn * Mathf.PI * 2f + i * Mathf.PI * 2f / n;
                    float size = Kit.EaseOut(Mathf.Clamp01((fx.age - i * 0.04f) / 0.12f)) * (1f - gone);
                    stars[i].t.SetPositionAndRotation(head + Vector3.up * ((0.32f + 0.03f * Mathf.Sin(fx.age * 6f + i * 2f)) * k) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * k),
                                                      Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, fx.age * 160f + i * 40f));
                    stars[i].t.localScale = Vector3.one * (0.105f * k * Mathf.Max(0.01f, size));
                    stars[i].Apply();
                }
                return true;
            });
            foreach (var s in stars) f.props.Add(s);
        }

        /// <summary>Spent: bowed over and heaving, sweat running off the head, its breath steaming before its face.</summary>
        void RealTired(CcLook look, float lvl)
        {
            var who = look.who;
            float nextDrop = 0.05f, nextBreath = 0.3f;
            kit.Run(Mathf.Max(0.3f, look.until - Clock) + 0.1f, (fx, d) =>
            {
                if (who == null || Clock > look.until) return false;
                if (S4cHidden(who)) return true;
                Vector3 face = FlatDir(who.Facing), right = Vector3.Cross(Vector3.up, face);
                float on = Mathf.Clamp01(fx.age / 0.25f);
                if (who.State == PawnState.Active) WantPose(who, Quaternion.AngleAxis((13f + 4f * Mathf.Sin(fx.age * 5f)) * on, right), false);
                Vector3 head = DrawnHead(who);
                if (fx.age >= nextDrop)
                {
                    nextDrop = fx.age + Random.Range(0.1f, 0.2f);
                    Vector3 off = right * (Random.Range(-1f, 1f) * 0.15f) + face * Random.Range(0.02f, 0.16f);
                    RealDrops(head + off * GiantScaleOf(who) + Vector3.up * 0.02f, off + Vector3.up * 0.35f, 1, 1f, 0.028f, RealSweat);
                }
                if (fx.age >= nextBreath)
                {
                    nextBreath = fx.age + 0.75f;
                    RealPuff(head + face * 0.24f - Vector3.up * 0.06f, CmSteam, 1, 0.32f, 0.16f, 0.45f, 0.1f, face * 1.6f, 0.9f, 0.34f);
                }
                return true;
            });
        }

        static readonly Color RealSweat = new Color(0.62f, 0.78f, 0.86f, 0.75f);

        /// <summary>Shrunk: gone small in a cloud of pink powder (CmBump, as its puffs were), another as it grows back.</summary>
        void RealTiny(CcLook look, float lvl)
        {
            var who = look.who;
            float scale = TinyDrawScale;
            RealPuff(who.Hips.position, CmBump, 8, 0.8f, 0.38f, 0.45f, 0.4f, default, 0.92f, 0.45f);
            SkSay("CcTiny", lvl);
            bool ended = false;
            kit.Run(Mathf.Max(0.3f, look.until - Clock) + 0.3f, (fx, d) =>
            {
                if (who == null) return false;
                if (Clock > look.until)
                {
                    if (!ended && !look.held)   // (R1034: a freeze over it keeps it small)
                    {
                        ended = true;
                        RealPuff(who.Hips.position, CmBump, 6, 0.7f, 0.33f, 0.4f, 0.4f, default, 0.92f, 0.42f);
                        SkSay("KnUnflat", 0.8f * S3Heard(who.Hips.position));
                    }
                    return false;
                }
                WantTiny(who, scale);
                return true;
            });
        }

        // ---------------------------------------------------------------- stuff

        Material realMetalMat;

        /// <summary>Bare metal, lit.</summary>
        Material RealMetalMaterial()
        {
            if (realMetalMat != null) return realMetalMat;
            realMetalMat = LitMaterials.NewLit(Color.white, 0.5f, 0.65f);
            realMetalMat.hideFlags = HideFlags.HideAndDontSave;
            realMetalMat.name = "Real metal";
            return realMetalMat;
        }

        /// <summary>Something solid with a little polish (ivory, ebony, wood), lit; its colour from its palette.</summary>
        Material RealPolishMaterial()
        {
            if (realPolishMat != null) return realPolishMat;
            realPolishMat = LitMaterials.NewLit(Color.white, 0.5f);
            realPolishMat.hideFlags = HideFlags.HideAndDontSave;
            realPolishMat.name = "Real polish";
            return realPolishMat;
        }

        Kit.Prop RealMetal(Mesh mesh, Color c, string name) => RealThing(mesh, c, name, RealMetalMaterial());

        Kit.Prop RealSolid(Mesh mesh, Color c, string name) => RealThing(mesh, c, name, RealPolishMaterial());

        Kit.Prop RealThing(Mesh mesh, Color c, string name, Material m)
        {
            var prop = new Kit.Prop(kit, mesh, RealPalette(c), name, null, m) { inkWidth = 0f };
            // (Things this small shade their own bevels in dots.)
            var r = prop.t.GetComponent<MeshRenderer>();
            if (r != null) r.receiveShadows = false;
            return prop;
        }

        // ---------------------------------------------------------------- glass and water

        /// <summary>Clear stuff (a bottle, its shards, drops of water): URP's Lit, see-through, very smooth; its colour and how
        /// see-through it is come from the palette's main colour.</summary>
        Material RealGlassMaterial()
        {
            if (realGlassMat != null) return realGlassMat;
            realGlassMat = LitMaterials.NewLit(Color.white, 0.96f);
            LitMaterials.MakeTransparent(realGlassMat);
            realGlassMat.hideFlags = HideFlags.HideAndDontSave;
            realGlassMat.name = "Real glass";
            return realGlassMat;
        }

        static Kit.Palette RealPalette(Color c) =>
            new Kit.Palette { main = c, light = Color.Lerp(c, Color.white, 0.3f), deep = c * 0.62f, ink = c * 0.3f };

        /// <summary><paramref name="n"/> drops of water thrown from <paramref name="at"/> along <paramref name="dir"/>: drawn out
        /// along their way as they fly, gone where they meet the floor.</summary>
        void RealDrops(Vector3 at, Vector3 dir, int n, float speed, float size, Color color, float spread = 0.5f)
        {
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
            var pal = RealPalette(color);
            float floorY = Kit.FloorUnder(at + Vector3.up * 0.2f, 3f).y;
            for (int i = 0; i < n; i++)
            {
                var drop = new Kit.Prop(kit, kit.meshBall, pal, "Water drop", null, RealGlassMaterial()) { inkWidth = 0f };
                Vector3 v = (dir + Random.insideUnitSphere * spread).normalized * speed * Random.Range(0.55f, 1.15f), p = at;
                float s = size * Random.Range(0.6f, 1.25f);
                var f = kit.Run(1.6f, (fx, d) =>
                {
                    v += Physics.gravity * d;
                    p += v * d;
                    if (p.y <= floorY) return false;
                    float stretch = Mathf.Clamp(v.magnitude * 0.16f, 0f, 1.3f);
                    drop.t.SetPositionAndRotation(p, v.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(v) : Quaternion.identity);
                    drop.t.localScale = new Vector3(s, s, s * (1f + stretch));
                    drop.Apply();
                    return true;
                });
                f.props.Add(drop);
            }
        }

        // ---------------------------------------------------------------- the name over a head

        /// <summary>A hindrance's name, as before (what it is has to be read), in its own colour, set quietly: small, a thin line under
        /// it running down with the time.</summary>
        void RealLabel(CcLook look, float seconds)
        {
            var who = look.who;
            Color c = CcColor(look.kind);
            var text = new Text3D(root, font, RagdollPawn.CcName(look.kind), c, 0.24f);
            float total = Mathf.Max(0.2f, seconds);
            var pts = new List<Vector3>(2);
            var bar = LightStrip(CcColor(look.kind));
            var f = kit.Run(total + 0.5f, (fx, d) =>
            {
                if (who == null) return false;
                float left = look.until - Clock;
                float outk = left < 0f ? Mathf.Clamp01(-left / 0.15f) : 0f;
                if (outk >= 1f) return false;
                var cam = ViewCamera;
                if (cam == null) return true;
                float s = Mathf.Max(0.01f, Kit.EaseOut(Mathf.Clamp01(fx.age / 0.16f)) * (1f - outk)) * PawnRushCcTuning.LabelScale;
                Vector3 at = DrawnHead(who) + Vector3.up * (0.7f + 0.34f * PawnRushCcTuning.LabelScale * CcLabelRank(who));
                if (look.kind == Cc4.Flat && Clock < look.occupiedUntil)
                {
                    float side = cam.WorldToViewportPoint(at).x > 0.78f ? -1f : 1f;
                    at += cam.transform.right * (side * (0.58f + 0.5f * PawnRushCcTuning.LabelScale)) - Vector3.up * 0.55f;
                }
                if (S4cHidden(who) || JyWordNear(at, 2.5f) || CcNamePopUp(who)) s = 0.01f;
                text.Place(at, cam, s, 1f);
                Vector3 right = cam.transform.right, up = cam.transform.up;
                float half = 0.36f * s;
                Vector3 l = at - up * (0.2f * s) - right * half;
                pts.Clear();
                pts.Add(l);
                pts.Add(l + right * (2f * half * Mathf.Max(0.03f, Mathf.Clamp01(left / total))));
                bar.Build(pts, i => 0.045f * s, kit.Eye);
                bar.taper = 0f;
                bar.opacity = 0.95f;
                bar.Apply();
                return true;
            });
            f.strips.Add(bar);
            f.end = () =>
            {
                text.Destroy();
                if (who != null) ccLabelled.Remove(who);
            };
        }
    }
}
