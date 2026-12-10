using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.VFX;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1038 (사용자 12-09: "나이트 궁극기도 멋있게 바꿔주고 빨간 빛기둥 ai 스러우니 다른 멋있는 걸로 바꿔주고 착지 할 때 멋있는
    /// 연출을 추가 해줘"): the knight's 나이트메어 drawn in Sword Fight (<see cref="SwordLook"/>), as the king's, the rook's, the
    /// queen's and the bishop's were (R1028 - R1033). Every beat and every rule stays (RagdollPawn.Nightmare.cs; the screens'
    /// side rule is R1036's); the look is the knight's own - the bronze #7A3E10 and the amber core #FFD9A8 of its F and E
    /// (KnightVfxBuilder), its E effects (Resources/VfxSets/Knight) - and what read as made by a machine goes: the teal
    /// lightning, the teal square waves, the neon arrow, the red pool of light and, above all, the red pillars of light.
    /// A nightmare steed coming down out of the sky:
    ///
    ///   while it plays   its hooves smoulder: embers and sparks off them, dark smoke wisps, a dark trail behind it in the
    ///                    air; its eye burns bronze (<see cref="NmSwordAura"/>)
    ///   its aim          (its screen) the marks as before in its bronze; the enemy it fastens on lit from above by a real
    ///                    spot light instead of the thin red pillar (<see cref="NmTargetLight"/>)
    ///   the leap         its E2 flash (E_Spring) where its hooves kick off, dust and chips of the board thrown back, hoof
    ///                    sparks, a kick of its own camera (<see cref="NmSwordLeap"/>)
    ///   coming down      no red pool of light, no red beam from the sky at the lock: its shadow darkening on the landing,
    ///                    the fire on it lighting the floor more and more as it comes (a real light), and at the lock its
    ///                    hooves flare and spit sparks down and the air it pushes ahead raises dust round where it lands.
    ///                    The red circle stays: the warning everyone reads (and the warning line names)
    ///   the stomp        its E4 star (E_Kick) on each head it comes down on, a burst of light and hoof sparks; none of the
    ///                    common capture's red marks (UltBrilliantStrike) nor, at the judgement, the red beams (UltJudgeBeams)
    ///   the landing      a flash; two horseshoes branded into the board, glowing amber and cooling through its bronze to
    ///                    char; the board cracked along the knight's moves - burning cracks running out from its square
    ///                    and turning at their ends to the eight squares a knight attacks - chips of the board thrown up,
    ///                    sparks, a dust shock front, embers, smoke, a heavy kick of its own camera (<see cref="NmSwordBlow"/>)
    ///
    /// The HUD, the words, the sounds and the common night and aura are untouched; Pawn Rush draws as before. Nobody has
    /// seen it in Unity yet.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>R1038: the knight's bronze (its F and E, #7A3E10) at full brightness - the light it gives off - and its
        /// warm amber core (#FFD9A8).</summary>
        static readonly Color SwordKnightBronze = new Color(1f, 0.508f, 0.132f);
        static readonly Color SwordKnightAmber = new Color(1f, 0.851f, 0.659f);
        /// <summary>R1038: the board burnt black.</summary>
        static readonly Color NmChar = new Color(0.02f, 0.014f, 0.01f, 1f);

        Texture2D texNmShoe, texNmCrack;
        Material matNmShoeChar, matNmShoeGlow, matNmCrackChar, matNmCrackGlow;

        struct NmCrackPiece
        {
            public Vector3 a, b;
            public float d, w;
        }

        /// <summary>R1038: the knight's 나이트메어 drawn in Sword Fight.</summary>
        bool NmSword(UltShow u) => SwordLook && u != null && u.skill == PawnRushSkillIds.Nightmare;

        // R1038 ③ (사용자 12-09 "나이트 전용 사운드 넣어줘"): the knight's own sounds in Sword Fight, as the king's, queen's,
        // bishop's and rook's (ElevenLabs, ArtSource/SwordFight/UltCommonSfx/prompts.md round 18): the black war horse
        // rearing at the key, its leap, the wind of its plunge ending on the landing, the iron shoe on a head, the landing's
        // slam, a fork's scatter and an empty landing. They take the place of the leap, stomp and chime Pawn Rush plays (and
        // the code-made miss Sword Fight already drops). Pawn Rush plays what it did.

        enum NkSnd { Rear, Leap, Dive, Stomp, Land, Fork, Miss }

        static readonly string[] NkSndFiles =
            { "KnightUltRear", "KnightUltLeap", "KnightUltDive", "KnightUltStomp", "KnightUltLand", "KnightUltFork", "KnightUltMiss" };

        AudioClip[] nkSnd;

        void NkSndLoad()
        {
            if (nkSnd != null) return;
            nkSnd = new AudioClip[NkSndFiles.Length];
            for (int i = 0; i < nkSnd.Length; i++) nkSnd[i] = Resources.Load<AudioClip>(SwordCueFolder + NkSndFiles[i]);
        }

        /// <summary>Whether <paramref name="clip"/> is one of the knight's own (Sword Fight keeps it, SwordKeepsSound).</summary>
        bool NkSndKeeps(AudioClip clip) => clip != null && nkSnd != null && System.Array.IndexOf(nkSnd, clip) >= 0;

        /// <summary>How long the knight's own <paramref name="which"/> lasts (0 when it is missing).</summary>
        float NkSndLength(NkSnd which)
        {
            NkSndLoad();
            var clip = nkSnd[(int)which];
            return clip != null ? clip.length : 0f;
        }

        /// <summary>The knight's own <paramref name="which"/> at <paramref name="level"/> (Sword Fight only).</summary>
        void NkSound(NkSnd which, float level, float pitch = 1f, float delay = 0f)
        {
            if (!SwordLook) return;
            NkSndLoad();
            var clip = nkSnd[(int)which];
            if (clip == null) return;
            UltAudioBuild();
            if (level > 0.001f) UltPlay(clip, level, delay, pitch);
        }

        /// <summary>R1038: its bronze (its amber when <paramref name="pale"/>) in Sword Fight, the other side's red on this
        /// screen; Pawn Rush's teal there.</summary>
        Color NmOwn(UltShow u, Color teal, bool pale = false) =>
            SwordLook ? SwordSide(u.by, pale ? SwordKnightAmber : SwordKnightBronze) : teal;

        /// <summary>Halfway between its hooves.</summary>
        static Vector3 NmHooves(RagdollPawn p) =>
            Vector3.Lerp(p.bodies[(int)BodyId.FootL].position, p.bodies[(int)BodyId.FootR].position, 0.5f);

        /// <summary>R1038: one of the knight's Sword Fight effects (Resources/VfxSets/Knight) turned <paramref name="facing"/>
        /// as its F and E turn them (SwordVfx keeps them flat), its caster's (red on the other side's screens). Null if the
        /// set has no such effect.</summary>
        GameObject NmVfx(UltShow u, string key, Vector3 at, Quaternion facing)
        {
            var set = VfxSet.Load("Knight");
            var go = set != null ? set.Play(key, at, facing, root) : null;
            if (go != null && u.by != null) SwordClaim(u.by, go.transform);
            return go;
        }

        /// <summary>R1038 ② 다듬기 2 (Sword Fight; 사용자 12-09 "판 밖에도 예고가 그려지며 판 안에서만 그려지게"): a shape on a flat
        /// quad of its own, laid as FlatOnFloor lays one (its x along the world's x, its y along z, a square
        /// <c>scale</c> wide), drawn only over the board (<paramref name="zone"/>: Params.qdZone) - cut at the board's edge,
        /// its texture cut with it, not squeezed; nothing when none of it is over the board, the whole quad where there is
        /// no zone (Pawn Rush). Its mesh goes with it.</summary>
        sealed class CutShape : Shape
        {
            readonly Mesh cut;
            readonly System.Func<Rect> zone;
            readonly Vector3[] corners = new Vector3[4];
            readonly Vector2[] uvs = new Vector2[4];
            Rect drawn = new Rect(-0.5f, -0.5f, 1f, 1f);

            public CutShape(Transform parent, string name, Material material, System.Func<Rect> zone)
                : this(parent, name, material, zone, Quad()) { }

            CutShape(Transform parent, string name, Material material, System.Func<Rect> zone, Mesh mesh)
                : base(parent, name, mesh, material)
            {
                cut = mesh;
                cut.MarkDynamic();
                this.zone = zone;
            }

            public override bool Step(float dt, Camera cam)
            {
                bool alive = base.Step(dt, cam);
                if (alive) Cut(zone != null ? zone() : default);
                return alive;
            }

            void Cut(Rect z)
            {
                float x0 = -0.5f, x1 = 0.5f, y0 = -0.5f, y1 = 0.5f;
                if (z.width > 0f && z.height > 0f && scale.x > 1e-4f && scale.y > 1e-4f)
                {
                    x0 = Mathf.Max(x0, (z.xMin - at.x) / scale.x);
                    x1 = Mathf.Min(x1, (z.xMax - at.x) / scale.x);
                    y0 = Mathf.Max(y0, (z.yMin - at.z) / scale.y);
                    y1 = Mathf.Min(y1, (z.yMax - at.z) / scale.y);
                    if (x1 <= x0 || y1 <= y0) x0 = x1 = y0 = y1 = 0f;   // (none of it over the board: no area, nothing drawn)
                }
                var r = new Rect(x0, y0, x1 - x0, y1 - y0);
                if (r == drawn) return;
                drawn = r;
                corners[0] = new Vector3(x0, y0, 0f);
                corners[1] = new Vector3(x1, y0, 0f);
                corners[2] = new Vector3(x1, y1, 0f);
                corners[3] = new Vector3(x0, y1, 0f);
                for (int i = 0; i < 4; i++) uvs[i] = new Vector2(corners[i].x + 0.5f, corners[i].y + 0.5f);
                cut.vertices = corners;
                cut.uv = uvs;
                cut.RecalculateBounds();
            }

            public override void Destroy()
            {
                base.Destroy();
                if (cut != null) Object.Destroy(cut);
            }
        }

        /// <summary>R1038 ② 다듬기 2: the board, for what is cut to it (CutShape); none in Pawn Rush.</summary>
        Rect NmBoardZone() => Params != null ? Params.qdZone : default;

        /// <summary>R1038 ② 다듬기 2: a point off the board (Sword Fight; never in Pawn Rush).</summary>
        static bool NmOffBoard(PawnRushSkillParams s, Vector3 p) =>
            s != null && s.qdZone.width > 0f && s.qdZone.height > 0f && (!s.qdZone.Contains(new Vector2(p.x, p.z)) || RagdollPawn.QdKeptOff(s, p));   // (② 다듬기 3: nor a rook statue's)

        Material NmShadowMat()
        {
            if (matShadow == null) matShadow = Glow(texSoft, opacity: 1f);
            return matShadow;
        }

        /// <summary>R1038: the brand and the cracks' textures and materials, made when first wanted.</summary>
        void NmLookBuild()
        {
            if (texNmShoe != null) return;
            // A horseshoe, its open end down the texture (-v): a band from 0.46 to 0.8 of the half size, cut open over the
            // 70° round straight down, three nail holes down each side, its edges a little uneven as a brand's are.
            texNmShoe = Tex(128, 128, TextureWrapMode.Clamp, (u, v) =>
            {
                float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f * 0.92f + 0.04f;
                float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(x, -y) * Mathf.Rad2Deg;   // 0 straight down, ±180 the top
                float band = Mathf.Clamp01(Mathf.Min((r - 0.46f) / 0.05f, (0.8f - r) / 0.05f));
                float open = Mathf.Clamp01((Mathf.Abs(a) - 35f) / 6f);
                float holes = 1f;
                for (int i = 0; i < 3; i++)
                {
                    float ha = (70f + i * 38f) * Mathf.Deg2Rad;   // 70°, 108° and 146° from straight down, each side
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float hx = Mathf.Sin(ha) * s * 0.63f, hy = -Mathf.Cos(ha) * 0.63f;
                        holes = Mathf.Min(holes, Mathf.Clamp01((Mathf.Sqrt(Sq(x - hx) + Sq(y - hy)) - 0.045f) / 0.025f));
                    }
                }
                return White(band * open * holes * (0.8f + 0.2f * Fbm(u, v, 8, 3)));
            });
            // A crack's cross-section (across v): soft at its edges.
            texNmCrack = Tex(16, 64, TextureWrapMode.Clamp, (u, v) => White(Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v * 2f - 1f)), 1.4f)));
            matNmShoeChar = Glow(texNmShoe, opacity: 1f);
            matNmShoeGlow = Glow(texNmShoe);
            matNmCrackChar = Glow(texNmCrack, opacity: 1f);
            matNmCrackGlow = Glow(texNmCrack);
        }

        /// <summary>The brand and the cracks' textures (their materials go with the others, DestroyParts).</summary>
        void DestroyNightmareLook()
        {
            if (texNmShoe != null) Destroy(texNmShoe);
            if (texNmCrack != null) Destroy(texNmCrack);
            texNmShoe = texNmCrack = null;
            matNmShoeChar = matNmShoeGlow = matNmCrackChar = matNmCrackGlow = null;
        }

        // ---------------------------------------------------------------- while it plays

        /// <summary>R1038, every screen while it plays (in place of the teal lightning): its hooves smoulder - embers and
        /// sparks off them, more as its reach grows and streaming back as it moves, two and a half times as many in the
        /// air - with dark smoke wisps off them on the floor and a dark trail behind it in the air.</summary>
        void NmSwordAura(UltShow u)
        {
            var by = u.by;
            if (by == null) return;
            float embers = 0f, sparkAcc = 0f, smokeAcc = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (!u.Playing || by == null) return false;
                if (dt <= 0f) return true;
                int level = by.PlanNote & RagdollPawn.NmLevelMask;
                bool flying = (by.PlanNote & RagdollPawn.NmFlying) != 0;
                Vector3 vel = by.Hips.linearVelocity, back = vel.sqrMagnitude > 0.25f ? -vel.normalized : Vector3.up;
                float fast = Mathf.Clamp01(vel.magnitude / 12f), boost = flying ? 2.5f : 1f;
                embers += dt * (8f + 5f * level) * boost * (1f + fast);
                while (embers >= 1f)
                {
                    embers -= 1f;
                    Vector3 hoof = by.bodies[Random.value < 0.5f ? (int)BodyId.FootL : (int)BodyId.FootR].position;
                    motes.Emit(hoof + Random.insideUnitSphere * 0.08f,
                        back * (Random.Range(0.5f, 2f) * fast) + Vector3.up * Random.Range(0.3f, 1f) + Random.insideUnitSphere * 0.3f,
                        Random.Range(0.025f, 0.06f), Random.Range(0.35f, 0.8f), Tint(Random.value < 0.35f ? SwordKnightAmber : SwordKnightBronze, Random.value * 0.3f));
                }
                sparkAcc += dt * (2f + 2f * level) * boost * (1f + 2f * fast);
                while (sparkAcc >= 1f)
                {
                    sparkAcc -= 1f;
                    Vector3 hoof = by.bodies[Random.value < 0.5f ? (int)BodyId.FootL : (int)BodyId.FootR].position;
                    sparks.Emit(hoof, (back * 0.8f + Random.insideUnitSphere * 0.5f).normalized * Random.Range(1.5f, 4.5f),
                        Random.Range(0.025f, 0.045f), Random.Range(0.2f, 0.4f), Tint(SwordKnightAmber, Random.value * 0.4f));
                }
                smokeAcc += dt * (flying ? 14f : by.OnTheFloor ? 5f : 0f);
                while (smokeAcc >= 1f)
                {
                    smokeAcc -= 1f;
                    smoke.Emit(NmHooves(by) + Random.insideUnitSphere * 0.15f,
                        back * (flying ? 0.6f : 0f) + new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.25f, 0.6f), Random.Range(-0.2f, 0.2f)),
                        Random.Range(0.3f, 0.6f) * (flying ? 1.3f : 1f), Random.Range(0.8f, 1.4f), (Color32)new Color(0.12f, 0.1f, 0.09f, 0.5f), Random.Range(-40f, 40f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>R1038, its screen (in place of the thin red pillar over the one it is fastened on): that enemy lit from
        /// 7 m above by a real spot light in its amber - its edge the stomp's reach on the floor - with a little dust hanging
        /// in it, while <paramref name="lit"/> holds.</summary>
        void NmTargetLight(UltShow u, RagdollPawn e, System.Func<bool> lit)
        {
            var go = new GameObject("Nm target light");
            go.transform.SetParent(root, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.intensity = 0f;
            light.enabled = false;
            float k = 0f, moteAcc = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (!u.Playing || e == null || light == null) return false;
                k = Mathf.MoveTowards(k, lit() ? 1f : 0f, dt / 0.12f);
                light.enabled = k > 1e-3f;
                if (!light.enabled) return true;
                const float h = 7f;
                float r = Params != null ? Params.nmStomp : 1.5f;
                Vector3 feet = e.FeetPoint;
                light.transform.SetPositionAndRotation(feet + Vector3.up * h, Quaternion.LookRotation(Vector3.down, Vector3.forward));
                light.spotAngle = Mathf.Clamp(2f * Mathf.Atan2(r * 1.15f, h) * Mathf.Rad2Deg, 6f, 150f);
                light.innerSpotAngle = light.spotAngle * 0.7f;
                light.range = h + 3f;
                light.color = NmOwn(u, TealPale, true);
                light.intensity = h * h * 1.3f * k * (0.92f + 0.08f * Mathf.Sin(Clock * 7f));
                moteAcc += dt * 8f * k;
                while (moteAcc >= 1f)
                {
                    moteAcc -= 1f;
                    MoteBurst(feet + Vector3.up * 0.5f, 1, NmOwn(u, TealPale, true) * 0.6f, r * 0.8f, 0.2f, 0.08f, 1.4f, 0.035f);
                }
                return true;
            }, () => { if (go != null) Destroy(go); }));
        }

        // ---------------------------------------------------------------- the leap and the way down

        /// <summary>R1038, every screen as it leaps (in place of the teal square wave and its sparks): its E2 flash where its
        /// hooves kick off (E_Spring, its streaks skimming back over the board as its E's do inside the board), dust thrown
        /// out off the floor, a few chips of the board, hoof sparks thrown back, a warm flash; its own camera kicks.</summary>
        void NmSwordLeap(UltShow u, Vector3 floor, Vector3 dir)
        {
            var by = u.by;
            Vector3 way = Flat(dir);
            if (way.sqrMagnitude < 1e-4f && by != null) way = Flat(by.Facing);
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            Vector3 back = -way;
            Vector3 at = floor;
            if (by != null)
            {
                Vector3 hooves = NmHooves(by);
                at = new Vector3(hooves.x, floor.y, hooves.z);
            }
            // (KnightVfxSpring: the prefab tips its streaks down 40°, KnightVfxBuilder.SpringTip; tipped back up they skim.)
            Vector3 skim = Quaternion.AngleAxis(-40f, Vector3.Cross(Vector3.up, back)) * back;
            NmVfx(u, "E_Spring", at, Quaternion.LookRotation(skim, Vector3.up));
            DustRing(floor, 16, 0.3f, 5f, SwordDust, 0.8f, 1f);
            DustRing(floor, 8, 0.15f, 2.2f, SwordDust * 0.85f, 1.1f, 1.4f);
            QdChips(floor, 0.8f, 6);
            SparkBurst(at + Vector3.up * 0.1f, 16, SwordKnightAmber, back + Vector3.up * 0.4f, 40f, 3f, 9f, 0.5f, 0.04f);
            Flare(at + Vector3.up * 0.6f, SwordKnightAmber, 3.5f, 7f, 0.3f);
            if (Viewer == by && by != null)
            {
                camKickAt = RealClock;
                camKickFov = 4f;
                camRollKick = 0f;
            }
        }

        /// <summary>R1038, every screen while it is in the air (in place of the red pool of light): its shadow on the landing,
        /// growing and darkening as it comes (it follows the landing as the landing follows its enemy), and the fire on it
        /// lighting the floor more and more as it comes down - a warm point light riding it, no shadows, 18 m reach, out as
        /// it lands.</summary>
        void NmSwordDescent(UltShow u, float goAt, float air, float r)
        {
            var by = u.by;
            if (by == null) return;
            var shadowMat = NmShadowMat();
            if (shadowMat != null)
                Add(new CutShape(root, "Nm shadow", shadowMat, NmBoardZone)   // (② 다듬기 2: only over the board)
                {
                    life = air + 0.1f, rotation = FlatOnFloor(),
                    animate = (s, t) =>
                    {
                        float left = goAt + air - Clock;
                        if (by == null || left < -0.02f) { s.bright = 0f; return; }
                        float k = Smooth01(1f - left / Mathf.Max(0.1f, air));
                        float size = r * 2f * Mathf.Lerp(0.45f, 1.05f, k);
                        s.at = by.PlanPoint + Vector3.up * 0.05f;
                        s.scale = new Vector3(size, size, 1f);
                        s.color = new Color(0.02f, 0.015f, 0.012f, 1f);
                        s.bright = 0.25f + 0.6f * k;
                    },
                });
            var go = new GameObject("Nm fall light");
            go.transform.SetParent(root, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.range = 18f;
            light.color = Color.Lerp(SwordKnightBronze, SwordKnightAmber, 0.3f);
            light.intensity = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                float left = goAt + air - Clock;
                if (by == null || go == null || left < 0f) return false;
                float k = Smooth01(1f - left / Mathf.Max(0.1f, air));
                go.transform.position = ChestOf(by) + Vector3.down * 0.4f;
                light.intensity = 24f * (0.25f + 0.75f * k * k) * Random.Range(0.88f, 1f);   // (a fire's flicker)
                return true;
            }, () => { if (go != null) Destroy(go); }) { tick = UltTick.Show });
        }

        /// <summary>R1038, every screen at the lock, 0.5 s before it lands (in place of the red beam standing on the landing,
        /// its red squares and coordinate): its hooves flare and spit sparks down at where it comes, and the air it pushes
        /// ahead of it raises dust off the board round the landing, thicker as it nears.</summary>
        void NmSwordLock(UltShow u, Vector3 land, float r, float lockAt)
        {
            QdDowndraft(land, r * 1.3f, lockAt + 0.05f, false);
            var by = u.by;
            if (by == null) return;
            Vector3 hooves = NmHooves(by);
            SparkBurst(hooves, 18, SwordKnightAmber, Vector3.down, 35f, 4f, 10f, 0.45f, 0.04f);
            MoteBurst(hooves, 10, SwordKnightBronze, 0.3f, -0.5f, 1.2f, 0.6f, 0.05f);
            Vector3 last = ChestOf(by);
            Flare(last, SwordKnightAmber, 4f, 9f, lockAt + 0.1f, () => by != null ? (last = ChestOf(by)) : last);
        }

        // ---------------------------------------------------------------- the stomp and the landing

        /// <summary>R1038, every screen, a head it comes down on (in place of the lightning to the floor and the fork's red
        /// ray): its E4 star (E_Kick) on the head, its +Z the way it is driven - down - a burst of light, hoof sparks
        /// off the head, embers, dust knocked off the shoulders.</summary>
        void NmSwordStomp(UltShow u, RagdollPawn target, Vector3 head, Vector3 dir)
        {
            Vector3 way = Flat(dir).sqrMagnitude > 1e-4f ? Flat(dir).normalized : Vector3.forward;
            NmVfx(u, "E_Kick", head + Vector3.up * 0.1f, Quaternion.LookRotation(Vector3.down, way));
            Flare(head + Vector3.up * 0.3f, Color.Lerp(Color.white, SwordKnightAmber, 0.5f), 4f, 7f, 0.25f);
            SparkBurst(head + Vector3.up * 0.12f, 24, SwordKnightAmber, Vector3.up, 80f, 3f, 9f, 0.5f, 0.04f);
            MoteBurst(head, 10, SwordKnightBronze, 0.3f, 0.8f, 1.6f, 0.9f, 0.06f);
            Vector3 chest = ChestOf(target);
            for (int i = 0; i < 6; i++)
            {
                float a = (i + Random.value * 0.5f) * Mathf.PI * 2f / 6f;
                var out1 = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                smoke.Emit(chest + out1 * 0.3f + Vector3.up * 0.25f, out1 * Random.Range(1f, 2.2f) + Vector3.down * Random.Range(0.3f, 0.8f),
                    Random.Range(0.3f, 0.5f), Random.Range(0.5f, 0.8f), (Color32)SwordDust, Random.Range(-60f, 60f));
            }
        }

        /// <summary>R1038, every screen, a landing that stomped someone (in place of the teal square wave; a fork's popping
        /// squares too): a flash, the hoof brands, the cracks along the knight's moves, chips of the board, a fountain and a
        /// low spray of sparks, dust thrown up and out, the shock front and the scorch, embers rising out of the cracks, an
        /// aftershock of dust; its own camera kicks hard (FOV +8°, a fork's +10°, a 2.5° roll whose side turns each time) and
        /// its picture flares for a frame.</summary>
        void NmSwordBlow(UltShow u, Vector3 floor, bool fork)
        {
            float r = Params != null ? Params.nmStomp : 1.5f;
            Flare(floor + Vector3.up * 1.1f, Color.Lerp(Color.white, SwordKnightAmber, 0.45f), fork ? 11f : 8f, fork ? 16f : 12f, 0.4f);
            NmHoofBrands(u, floor, true);
            NmCracks(u, floor, fork);
            QdChips(floor, r * 1.3f, fork ? 22 : 14);
            SparkBurst(floor + Vector3.up * 0.25f, fork ? 48 : 30, SwordKnightAmber, Vector3.up, 55f, 5f, 14f, 0.9f, 0.045f);
            SparkBurst(floor + Vector3.up * 0.12f, fork ? 30 : 20, SwordKnightAmber, Vector3.up, 86f, 4f, 11f, 0.6f, 0.04f);
            for (int i = 0, n = fork ? 18 : 12; i < n; i++)
            {
                Vector3 off = Random.insideUnitSphere * 0.5f;
                off.y = 0f;
                smoke.Emit(floor + off + Vector3.up * 0.25f, off.normalized * Random.Range(0.4f, 1.4f) + Vector3.up * Random.Range(2f, 5f),
                    Random.Range(0.6f, 1.2f), Random.Range(1.1f, 1.8f), (Color32)(SwordDust * Random.Range(0.8f, 1.1f)), Random.Range(-40f, 40f));
            }
            DustRing(floor, 20, r * 0.3f, r * 2.2f, SwordDust, 0.9f, 1f);
            NmAfter(u, floor, r, fork);
            float embers = 0f;
            bool after = false;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= 1.3f) return false;
                embers += dt * (fork ? 36f : 24f) * (1f - age / 1.3f);
                while (embers >= 1f)
                {
                    embers -= 1f;
                    float a = Random.value * Mathf.PI * 2f, d = Random.Range(0.2f, r * 1.6f);
                    Vector3 at = floor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d + Vector3.up * 0.08f;
                    motes.Emit(at, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.7f, 2f), Random.Range(-0.3f, 0.3f)),
                        Random.Range(0.03f, 0.065f), Random.Range(0.7f, 1.4f), Tint(Random.value < 0.3f ? SwordKnightAmber : SwordKnightBronze, Random.value * 0.3f));
                }
                if (!after && age >= 0.2f)
                {
                    after = true;
                    DustRing(floor, 18, r * 0.5f, r * 1.4f, SwordDust * 0.9f, 1.2f, 1.3f);
                }
                return true;
            }) { tick = UltTick.Show });
            if (Viewer == u.by && u.by != null)
            {
                camKickAt = RealClock;
                camKickFov = fork ? 10f : 8f;
                camRollKick = 2.5f * camRollSign;
                camRollSign = -camRollSign;
                PawnRushSkillBloom.UltPunch = Mathf.Max(PawnRushSkillBloom.UltPunch, 0.6f);
            }
        }

        /// <summary>R1038, every screen, a landing on nobody (in place of the grey square): its hooves only scorch the board,
        /// a few chips and sparks; its own camera a small kick.</summary>
        void NmSwordMiss(UltShow u, Vector3 floor)
        {
            NmHoofBrands(u, floor, false);
            QdChips(floor, 1f, 6);
            SparkBurst(floor + Vector3.up * 0.15f, 10, SwordKnightAmber, Vector3.up, 70f, 2.5f, 7f, 0.5f, 0.035f);
            if (Viewer == u.by && u.by != null)
            {
                camKickAt = RealClock;
                camKickFov = 4f;
                camRollKick = 0f;
            }
        }

        /// <summary>R1038: two horseshoes branded into the board where its hooves came down, their open ends behind it -
        /// <paramref name="hot"/>: glowing amber, cooling through its bronze to char in about 2.5 s, smoking - else only the
        /// scorch; the char gone over the last 1.5 of 5 s.</summary>
        void NmHoofBrands(UltShow u, Vector3 floor, bool hot)
        {
            NmLookBuild();
            Vector3 way = u.by != null ? Flat(u.by.Facing) : Vector3.forward;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            Vector3 side = new Vector3(way.z, 0f, -way.x);
            var turn = Quaternion.LookRotation(way, Vector3.up) * FlatOnFloor();   // (the texture's top along its way)
            const float size = 0.5f, life = 5f;
            var spots = new List<Vector3>(2);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 at = floor + side * (0.21f * s) + way * (0.06f * s);   // (one a little ahead of the other)
                var under = RagdollPawn.DriveFloor(at + Vector3.up, 1.5f, 2.5f);
                if (!under.HasValue || Mathf.Abs(under.Value.y - floor.y) > 0.6f) continue;
                at = under.Value + Vector3.up * 0.03f;
                spots.Add(at);
                var spin = Quaternion.AngleAxis(Random.Range(-8f, 8f), Vector3.up) * turn;
                float dark = hot ? 0.9f : 0.6f;
                Add(new Shape(root, "Nm hoof brand", meshQuad, matNmShoeChar)
                {
                    tick = UltTick.Show, life = life, at = at, rotation = spin, scale = new Vector3(size * 1.12f, size * 1.12f, 1f), color = NmChar,
                    animate = (sh, t) => sh.bright = dark * (1f - Smooth01((sh.Age - (life - 1.5f)) / 1.5f)),
                });
                if (!hot) continue;
                Add(new Shape(root, "Nm hoof brand glow", meshQuad, matNmShoeGlow)
                {
                    tick = UltTick.Show, life = 2.6f, at = at + Vector3.up * 0.004f, rotation = spin, scale = new Vector3(size, size, 1f),
                    animate = (sh, t) =>
                    {
                        sh.color = Color.Lerp(HdrA(SwordKnightAmber, 4f), HdrA(SwordKnightBronze, 1.4f), Smooth01(sh.Age / 1.1f));
                        sh.bright = 1f - Smooth01((sh.Age - 0.4f) / 2.2f);
                    },
                });
            }
            if (spots.Count == 0) return;
            float puffs = 0f, smokeTime = hot ? 2.4f : 1.2f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= smokeTime) return false;
                puffs += dt * (hot ? 9f : 5f) * (1f - age / smokeTime);
                while (puffs >= 1f)
                {
                    puffs -= 1f;
                    Vector3 at = spots[Random.Range(0, spots.Count)] + Random.insideUnitSphere * 0.12f;
                    at.y += 0.05f;
                    smoke.Emit(at, new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.5f, 1.1f), Random.Range(-0.15f, 0.15f)),
                        Random.Range(0.25f, 0.45f), Random.Range(1f, 1.6f), (Color32)new Color(0.25f, 0.24f, 0.23f, 0.6f), Random.Range(-30f, 30f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>
        /// R1038: the board cracked along the knight's moves where it lands - from the middle of its square four cracks run
        /// out two squares each way, and at their ends each turns a square to either side, onto the eight squares a knight
        /// attacks (its F's fork figure, VfxForkGrid, as burnt cracks; no light rising off them). They run out at 30 m/s
        /// burning amber, cool to bronze and go out (in 0.9 s, a fork's 1.7 s); their char stays, gone by 3.2 s. Each of
        /// the eight squares they reach spits sparks and a puff of smoke (a fork's more, with a flash). A crack stops where
        /// the board does.
        /// </summary>
        void NmCracks(UltShow u, Vector3 floor, bool fork)
        {
            NmLookBuild();
            float sq = CellSize;
            Vector3 mid = CellFlat(Cell(floor));
            var midFloor = RagdollPawn.DriveFloor(mid + Vector3.up, 1.5f, 2.5f);
            if (midFloor.HasValue && Mathf.Abs(midFloor.Value.y - floor.y) <= 0.6f) mid.y = midFloor.Value.y + 0.025f;
            else mid = floor + Vector3.up * 0.025f;
            var pieces = new List<NmCrackPiece>(128);
            var ends = new List<Vector3>(8);
            Vector2Int[] arms = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };
            foreach (var arm in arms)
            {
                Vector3 way = new Vector3(arm.x, 0f, arm.y), side = new Vector3(-arm.y, 0f, arm.x);
                Vector3 elbow = mid + way * (2f * sq);
                if (!NmCrackLeg(pieces, mid, elbow, 0f, floor.y, 1f)) continue;
                elbow = pieces[pieces.Count - 1].b;
                for (int s = -1; s <= 1; s += 2)
                    if (NmCrackLeg(pieces, elbow, elbow + side * (s * sq), 2f * sq, floor.y, 0.75f)) ends.Add(pieces[pieces.Count - 1].b);
            }
            if (pieces.Count == 0) return;
            var glow = BrdMesh("Nm cracks", matNmCrackGlow);
            var chars = BrdMesh("Nm cracks char", matNmCrackChar);
            const float speed = 30f, life = 3.2f;
            float burn = fork ? 1.7f : 0.9f, endAt = 3f * sq;
            bool spat = false;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= life) return false;
                float reach = speed * age;
                if (!spat && reach >= endAt)
                {
                    spat = true;
                    foreach (var end in ends)
                    {
                        SparkBurst(end + Vector3.up * 0.05f, fork ? 12 : 7, SwordKnightAmber, Vector3.up, 55f, 2f, fork ? 7f : 4.5f, 0.5f, 0.035f);
                        smoke.Emit(end + Vector3.up * 0.1f, Vector3.up * Random.Range(0.4f, 0.9f), Random.Range(0.35f, 0.55f), Random.Range(0.8f, 1.2f),
                            (Color32)SwordDust, Random.Range(-40f, 40f));
                        if (fork) Flare(end + Vector3.up * 0.4f, SwordKnightBronze, 2.5f, 4f, 0.3f);
                    }
                }
                var cam = ViewCamera;
                glow.Begin(cam);
                chars.Begin(cam);
                Color hot = Color.Lerp(HdrA(SwordKnightAmber, 4.5f), HdrA(SwordKnightBronze, 1.8f), Smooth01(age / 0.7f));
                float glowK = 1f - Smooth01((age - 0.15f) / burn);
                float charK = 0.8f * (1f - Smooth01((age - (life - 1f)) / 1f));
                foreach (var p in pieces)
                {
                    if (p.d > reach) continue;
                    float len = Vector3.Distance(p.a, p.b);
                    Vector3 b = len > 1e-4f ? Vector3.Lerp(p.a, p.b, Mathf.Clamp01((reach - p.d) / len)) : p.b;
                    Vector3 dir = b - p.a;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 1e-6f) continue;
                    Vector3 n = new Vector3(dir.z, 0f, -dir.x).normalized;
                    // The way it runs burns hottest at its front.
                    float front = 1f + 1.5f * Mathf.Clamp01(1f - (reach - p.d) / 1.5f);
                    float wc = 0.09f * p.w, wg = 0.035f * p.w;
                    chars.Corners(p.a - n * wc, b - n * wc, b + n * wc, p.a + n * wc, NmChar, charK, false);
                    if (glowK > 0f)
                    {
                        Vector3 lift = Vector3.up * 0.005f;
                        glow.Corners(p.a - n * wg + lift, b - n * wg + lift, b + n * wg + lift, p.a + n * wg + lift, hot * (front * p.w), glowK, false);
                    }
                }
                chars.End();
                glow.End();
                return true;
            }, () =>
            {
                BrdKill(glow);
                BrdKill(chars);
            }) { tick = UltTick.Show });
        }

        /// <summary>R1038: one straight crack from <paramref name="from"/> to <paramref name="to"/> in jagged pieces of about
        /// 0.3 m on the floor (its ends where given, the points between up to 7 cm off the line), each its distance along the
        /// crack from <paramref name="d0"/> on. False where the board ends under it (the pieces up to there kept).</summary>
        static bool NmCrackLeg(List<NmCrackPiece> into, Vector3 from, Vector3 to, float d0, float floorY, float width)
        {
            Vector3 way = to - from;
            way.y = 0f;
            float len = way.magnitude;
            if (len < 0.05f) return false;
            Vector3 side = new Vector3(-way.z, 0f, way.x) / len;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.3f));
            Vector3 prev = from;
            for (int i = 1; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)n);
                if (i < n) p += side * Random.Range(-0.07f, 0.07f);
                var under = RagdollPawn.DriveFloor(p + Vector3.up, 1.5f, 2.5f);
                if (!under.HasValue || Mathf.Abs(under.Value.y - floorY) > 0.6f) return false;
                p.y = under.Value.y + 0.025f;
                into.Add(new NmCrackPiece { a = prev, b = p, d = d0 + len * (i - 1) / n, w = width * Mathf.Lerp(1.15f, 0.8f, (d0 + len * i / n) / Mathf.Max(0.1f, d0 + len + 1f)) });
                prev = p;
            }
            return true;
        }

        /// <summary>R1038, after the blow where it landed: a shock front running out over the board at 22 m/s (to 2.6 times
        /// the stomp's reach, a fork's 3) kicking up dust where it passes, the board scorched round it (fading over the last
        /// 1.5 of 4 s) with a dull ember glow in it (1.6 s), grey smoke rising off it for 2.6 s.</summary>
        void NmAfter(UltShow u, Vector3 floor, float r, bool fork)
        {
            float reach = r * (fork ? 3f : 2.6f), front = 0f, puffs = 0f, smokeAcc = 0f;
            const float speed = 22f, smokeFor = 2.6f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= smokeFor) return false;
                if (front < reach)
                {
                    front = Mathf.Min(reach, speed * age);
                    puffs += dt * 130f;
                    while (puffs >= 1f)
                    {
                        puffs -= 1f;
                        float a = Random.value * Mathf.PI * 2f;
                        var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var under = RagdollPawn.DriveFloor(floor + dir * front + Vector3.up, 1.5f, 2.5f);
                        if (!under.HasValue || Mathf.Abs(under.Value.y - floor.y) > 0.6f) continue;   // (only over the board)
                        smoke.Emit(under.Value + Vector3.up * 0.1f, dir * Random.Range(1.8f, 4.2f) + Vector3.up * Random.Range(0.5f, 1.3f),
                            Random.Range(0.35f, 0.7f), Random.Range(0.45f, 0.8f), (Color32)(SwordDust * Random.Range(0.9f, 1.15f)), Random.Range(-60f, 60f));
                    }
                }
                smokeAcc += dt * 10f * (1f - age / smokeFor);
                while (smokeAcc >= 1f)
                {
                    smokeAcc -= 1f;
                    Vector3 off = Random.insideUnitSphere * 0.8f;
                    off.y = 0f;
                    smoke.Emit(floor + off + Vector3.up * 0.15f, new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.8f, 1.6f), Random.Range(-0.2f, 0.2f)),
                        Random.Range(0.5f, 0.9f), Random.Range(1.4f, 2.2f), (Color32)new Color(0.27f, 0.26f, 0.25f, 0.7f), Random.Range(-30f, 30f));
                }
                return true;
            }) { tick = UltTick.Show });
            var shadowMat = NmShadowMat();
            if (shadowMat != null)
            {
                float size = (fork ? 1.9f : 1.4f) * 2f;
                Add(new CutShape(root, "Nm scorch", shadowMat, NmBoardZone)   // (② 다듬기 2: only over the board)
                {
                    tick = UltTick.Show, life = 4f, at = floor + Vector3.up * 0.015f, rotation = FlatOnFloor(),
                    scale = new Vector3(size, size, 1f), color = new Color(0.015f, 0.012f, 0.01f, 1f),
                    animate = (s, t) => s.bright = 0.75f * (1f - Smooth01((s.Age - 2.5f) / 1.5f)),
                });
            }
            Flare(floor + Vector3.up * 0.35f, Color.Lerp(SwordEmber, SwordKnightBronze, 0.5f), fork ? 5f : 3.5f, fork ? 6f : 4.5f, 1.6f);
            if (u.by != null) MoteBurst(floor + Vector3.up * 0.1f, 14, SwordKnightBronze, 0.8f, 0.6f, 0.5f, 2f, 0.05f);
        }
    }
}
