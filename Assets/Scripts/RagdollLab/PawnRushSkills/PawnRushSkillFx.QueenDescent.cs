using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.VFX;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 여왕 강림 on the screens (JY-skill-lab, 2026-11-22; the rules in RagdollPawn.QueenDescent.cs; the "!!" restyle after the
    /// spec's per-ultimate file): the queen over the board, and the queen sacrifice.
    ///
    ///   the rise         four light posts shoot up from her square to 22 m (the queen leaves the board), a teal crown ring
    ///                    over her head while she flies
    ///   flying           every screen: a teal gaze of light under her and a soft dark disc; the wind. Her screen: chess.com's
    ///                    legal-move dots on her eight lines from the square under her (enemies on them ringed), the dive's
    ///                    aim as a to-square with its coordinate inside its 8 m ring (the squares in it framed, enemies' red), an
    ///                    arrow to it on the floor, a dashed drop line down to it, the aim spot; the sacrifice's faint 16 m ring
    ///   a dive           every screen: her shadow growing, the 8 m ring red with the squares in it rippling red from the
    ///                    middle, a red pool of light, capture rings on everyone in it, the falling whistle; the move typed on
    ///                    the card (Q×f7+, Q×g7+ … a dive on nobody grey). Its blow by the hits (two or more: the blow, three or
    ///                    more slowed after it once), a 7×7 checker stamp, two square waves, a blow light, a flash of her posts
    ///   the sacrifice    the signature, the archetypal brilliant move: a red neon ring round 16 m over a 9×9 red stamp, a red
    ///                    pool, "Q×h7+!!" in the top band, her own screen slowed into it; the blast's frames (the badge stamped,
    ///                    the queen in ink), the floor breaking into floating tiles, a teal light post where she stood and her
    ///                    body bursting into teal square shards; 0.5 s on, the reply "…K×h7" in grey: the sacrifice accepted.
    ///                    Its judgement comes 0.6 s after the blast (UltHit, PawnRushSkillFx.Ult.cs)
    ///
    /// R1030, Sword Fight (<see cref="SwordLook"/>; 사용자 12-08: "킹 베기 궁극기 작업 채팅 읽고 퀸 시작해", after the king's
    /// R1028): the same beats drawn as the queen's F and E are - her amber gold (her scorch's embers) instead of the teal,
    /// the other side's red on this screen, and her own prefabs (Resources/VfxSets/Queen): the scorched ring where she
    /// pushes off into the air (E_Cut), her dark afterimages left behind as she dives (Phantom, as her F's thrust leaves
    /// them), the way she went burnt into the floor from under her to where she lands (E_Blink, as her E's crossing) and
    /// the scorched ring there (E_Cut), her cut on whoever the blow throws (F_Hit). The dive's red warning, the
    /// sacrifice's red and the grey stay as they are (danger for everyone); the sounds and the words are Pawn Rush's still.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>R1030: the queen's amber gold in Sword Fight (her scorch's embers, VFX_Queen_Scorch's 1.4 / 0.92 / 0.26)
        /// and its pale form (her flare halfway to warm white).</summary>
        static readonly Color SwordQueenGold = new Color(1f, 0.66f, 0.19f);
        static readonly Color SwordQueenPale = new Color(1f, 0.84f, 0.52f);

        /// <summary>R1030: the queen's gold in Sword Fight (the other side's red on this screen), Pawn Rush's teal there.</summary>
        Color QdOwn(UltShow u, Color teal, bool pale = false) =>
            SwordLook ? SwordSide(u.by, pale ? SwordQueenPale : SwordQueenGold) : teal;
        /// <summary>Her dives as checks round the black king (Q×f7+, Q×g7+ …), one a dive.</summary>
        static readonly string[] QdDives = { "f7+", "g7+", "e6+", "h6+", "g6+", "f8+" };
        static readonly Vector2Int[] QdLines =
        {
            new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(0, 1), new Vector2Int(-1, 1),
            new Vector2Int(-1, 0), new Vector2Int(-1, -1), new Vector2Int(0, -1), new Vector2Int(1, -1),
        };

        sealed class QdFx
        {
            public Vector3 aim;
            public bool haveAim, blocked, sacrificed, slowed, risen;
            public int dives;
            public float sacWarnAt = -1f, nextRing, nextPhantom;
            public CellMesh zone, zoneRed;
            public Vector3 diveFrom;   // R1030: the floor under her as a dive is committed (her burn line starts there)
            public bool haveDiveFrom;
            // R1030 ② 다듬기 3: the meteor's last place (her fall's way), its ember and spark counts.
            public Vector3 meteorWas;
            public bool meteorHave;
            public float meteorEmbers, meteorSparks;
            public float meteorVapor;   // R1030 ② 다듬기 6: the vapour cone's puff count
            // R1030 ② 다듬기 7: her hologram (from when, solid again from when), her next afterimage and where the last was.
            public float holoAt = -1f, solidAt = -1f, nextGhost, settleMotes;
            public Vector3 ghostWas;
            public bool ghostHave;
        }

        Material matShadow;   // (made with the ultimates' parts: a soft disc that covers what is under it)

        static int QdStageOf(RagdollPawn p) => p != null ? (p.PlanNote >> RagdollPawn.QdStageShift) & 3 : 0;

        static bool QdFlying(UltShow u) => u.Playing && u.by != null && QdStageOf(u.by) != RagdollPawn.QdDown;

        string QdNota(UltShow u, int dive, bool capture)
        {
            string sq = QdDives[(Mathf.Max(1, dive) - 1) % QdDives.Length];
            string nota = capture ? "Q×" + sq : "Q" + sq.TrimEnd('+');
            return u.black ? Mirror(nota) : nota;
        }

        /// <summary>Four light posts (TealPale ×3.2, 22 m) from the corners of a square, shooting up in 0.25 s and gone in 1 s.
        /// R1030 ②, Sword Fight: none (neon) - the air she pushes down off the floor instead (<see cref="QdPushOff"/>).</summary>
        void QdPosts(Vector3 floor, float height = 22f, float fade = 1f)
        {
            if (SwordLook)
            {
                QdPushOff(floor);
                return;
            }
            Vector3 c = CellFlat(Cell(floor));
            c.y = floor.y;
            float h = FamSquare * 0.48f;
            foreach (var d in new[] { new Vector3(h, 0f, h), new Vector3(h, 0f, -h), new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h) })
                LightPost(c + d, height, 0.25f, 0f, fade, true, 1f);
        }

        // ---------------------------------------------------------------- R1030 ② the real look (Sword Fight)
        //
        // 사용자 12-08: "지금 연출이 좋기는 한데 뭔가 특유의 ai 스러운 느낌이 나 좀 더 실사적인 느낌이 났으면 좋겠어 밤 화면이랑
        // 오라는 이제 건들지 말고". The beats stay; what read as made by a machine goes - the light posts, the spinning crown
        // ring, the legal-move dots, the framed squares and their coordinate, the dashed drop line, the arrow, the aim spot,
        // the neon warning ring with its rippling squares and the capture rings, the checker stamps, the square waves, the
        // floating tiles and the square shards - and what a real queen coming down out of the air would do comes in: a real
        // light where her eye falls, the air she pushes down raising dust off the board under her and round where she will
        // land, dust, sparks and embers where she lands, her body bursting into embers and dark afterimages when she is
        // taken. The night and the aura (the king's R1028 ②, common to every piece) are left as they are.

        /// <summary>R1030 ②: dust blown out off the floor where she pushes off into the air (her rise and each rise after a
        /// dive).</summary>
        void QdPushOff(Vector3 floor)
        {
            DustRing(floor, 18, 0.4f, 6f, SwordDust, 0.8f, 1f);
            DustRing(floor, 10, 0.2f, 2.5f, SwordDust * 0.85f, 1.1f, 1.5f);
        }

        /// <summary>R1030 ②, every screen while she flies: the air she pushes down - dust lifted off the floor under her and
        /// blown out, thicker the lower she is (9 a second at 3 m, none past 9 m).</summary>
        void QdHoverDust(UltShow u)
        {
            var by = u.by;
            if (by == null) return;
            float acc = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (!u.Playing || by == null) return false;
                if (!QdFlying(u) || QdStageOf(by) == RagdollPawn.QdDive) return true;
                float y = BrdGroundBelow(by.Hips.position, 12f);
                if (float.IsNaN(y)) return true;
                float h = by.Hips.position.y - y, k = Mathf.Clamp01((9f - h) / 6f);
                acc += dt * 9f * k;
                Vector3 under = new Vector3(by.Hips.position.x, y, by.Hips.position.z);
                while (acc >= 1f)
                {
                    acc -= 1f;
                    float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.3f, 1.4f);
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    smoke.Emit(under + dir * r + Vector3.up * 0.08f, dir * Random.Range(1.2f, 2.6f) + Vector3.up * Random.Range(0.1f, 0.35f),
                        Random.Range(0.4f, 0.75f), Random.Range(0.8f, 1.3f), (Color32)SwordDust, Random.Range(-50f, 50f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>R1030 ②, her screen: where she would come down, lit - a real spot light straight down on it from her height,
        /// its edge the blow's reach, gold dust hanging in it (grey and dim when she could not go there: a roof over it).
        /// In place of the rings, squares, dots, dashes, arrow and aim spot.</summary>
        void QdAimLight(UltShow u, QdFx f, float r)
        {
            var go = new GameObject("Qd aim light");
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
                if (!u.Playing || u.by == null || light == null) return false;
                bool show = f.haveAim && QdStageOf(u.by) == RagdollPawn.QdFly && (u.by.PlanNote & RagdollPawn.QdDivesMask) > 0;
                k = Mathf.MoveTowards(k, show ? (f.blocked ? 0.25f : 1f) : 0f, dt / 0.15f);
                light.enabled = k > 1e-3f;
                if (!light.enabled) return true;
                float h = Mathf.Max(4f, u.by.Hips.position.y - f.aim.y);
                light.transform.SetPositionAndRotation(f.aim + Vector3.up * h, Quaternion.LookRotation(Vector3.down, Vector3.forward));
                light.spotAngle = Mathf.Clamp(2f * Mathf.Atan2(r, h) * Mathf.Rad2Deg, 6f, 150f);
                light.innerSpotAngle = light.spotAngle * 0.78f;
                light.range = h + 3f;
                light.color = f.blocked ? new Color(0.62f, 0.62f, 0.66f) : QdOwn(u, TealPale, true);
                light.intensity = h * h * 1.4f * k * (0.94f + 0.06f * Mathf.Sin(Clock * 5f));
                // Dust hanging in the light.
                if (!f.blocked)
                {
                    moteAcc += dt * 10f * k;
                    while (moteAcc >= 1f)
                    {
                        moteAcc -= 1f;
                        MoteBurst(f.aim + Vector3.up * 0.4f, 1, QdOwn(u, TealPale, true) * 0.6f, r * 0.85f, 0.18f, 0.08f, 1.5f, 0.035f);
                    }
                }
                return true;
            }, () => { if (go != null) Object.Destroy(go); }));
        }

        /// <summary>R1030 ②, every screen while a dive comes: the air she pushes down ahead of her - dust lifted off the floor
        /// between 0.55 and 1 of the blow's reach and blown out, thicker as she nears (the sacrifice's thicker).</summary>
        void QdDowndraft(Vector3 floor, float r, float time, bool sac)
        {
            float acc = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= time) return false;
                float k = Smooth01(age / Mathf.Max(0.05f, time));
                acc += dt * (sac ? 46f : 28f) * (0.25f + 0.75f * k * k);
                while (acc >= 1f)
                {
                    acc -= 1f;
                    float a = Random.value * Mathf.PI * 2f, rr = r * Random.Range(0.55f, 1f);
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    smoke.Emit(floor + dir * rr + Vector3.up * 0.1f, dir * Random.Range(1f, 2.4f) * (0.5f + k) + Vector3.up * Random.Range(0.1f, 0.4f),
                        Random.Range(0.45f, 0.85f) * (sac ? 1.25f : 1f), Random.Range(0.6f, 1.1f), (Color32)SwordDust, Random.Range(-60f, 60f));
                }
                return true;
            }) { tick = UltTick.Game });
        }

        /// <summary>R1030 ②, the sacrificed queen taken: her body bursting into embers and sparks and five dark afterimages
        /// drifting off it, in place of the square shards.</summary>
        void QdTakenBurst(UltShow u, RagdollPawn queen)
        {
            Vector3 c = ChestOf(queen);
            MoteBurst(c, 46, SwordSide(u.by, SwordEmber), 0.7f, 2.2f, 2.4f, 1.6f, 0.08f);
            SparkBurst(c, 30, QdOwn(u, TealPale, true), Vector3.up, 120f, 3f, 9f, 0.8f, 0.045f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f + Random.value * 0.4f;
                QdPhantom(queen, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
            }
            Flare(c, QdOwn(u, TealPale, true), 3.5f, 9f, 0.4f);
        }

        // ---------------------------------------------------------------- R1030 ② 다듬기 3 the dive's blow (Sword Fight)
        //
        // 사용자 12-08: "여왕 강림 하고 상대에게 좌클릭 할 때 뭔가 엄청난 멋있는 이펙트를 만들어줘". Still ②'s real look (no
        // neon): she comes down like a meteor, embers and sparks torn off her and a warm light riding her (QdMeteor); where
        // she lands a white-hot flash, the board split by burning cracks running out from her (her E's burn line), chips of
        // the board thrown up and falling back, a column of dust, sparks up and low along the floor, embers rising out of
        // the cracks and an aftershock of dust; whoever she strikes takes a heavy hit (sparks through them, embers) and
        // trails embers as they fly; a hit holds the picture a moment and the first dive that hits slows her own screen.

        /// <summary>R1030 ② 다듬기 3, every screen while she dives: embers torn off her body and sparks streaming back up her
        /// way, more the faster she falls (30 → 90 embers, 10 → 40 sparks a second).</summary>
        void QdMeteor(UltShow u, QdFx f, float dt)
        {
            var by = u.by;
            Vector3 now = ChestOf(by);
            Vector3 vel = f.meteorHave && dt > 1e-4f ? (now - f.meteorWas) / dt : Vector3.down * 8f;
            f.meteorWas = now;
            f.meteorHave = true;
            Vector3 back = vel.sqrMagnitude > 0.01f ? -vel.normalized : Vector3.up;
            float fast = Mathf.Clamp01(vel.magnitude / 14f);
            Color hot = QdOwn(u, TealPale, true), deep = SwordSide(by, SwordEmber);
            f.meteorEmbers += dt * Mathf.Lerp(30f, 90f, fast);
            while (f.meteorEmbers >= 1f)
            {
                f.meteorEmbers -= 1f;
                Vector3 at = by.bodies[(int)AuraParts[Random.Range(0, AuraParts.Length)]].position + Random.insideUnitSphere * 0.2f;
                motes.Emit(at, back * Random.Range(1f, 3.5f) + Random.insideUnitSphere * 0.8f, Random.Range(0.04f, 0.09f),
                    Random.Range(0.5f, 1.1f), Tint(Random.value < 0.4f ? hot : deep, Random.value * 0.3f));
            }
            f.meteorSparks += dt * Mathf.Lerp(10f, 40f, fast);
            while (f.meteorSparks >= 1f)
            {
                f.meteorSparks -= 1f;
                sparks.Emit(now + Random.insideUnitSphere * 0.3f, (back + Random.insideUnitSphere * 0.35f).normalized * Random.Range(3f, 8f),
                    Random.Range(0.03f, 0.06f), Random.Range(0.25f, 0.5f), Tint(hot, Random.value * 0.4f));
            }
            // R1030 ② 다듬기 6: past half her top speed the air tears round her - a cone of pale vapour, puffs thrown out
            // sideways off a ring just ahead of her and swept back up her way (up to 70 a second, gone in 0.3 - 0.5 s).
            float tear = Mathf.Clamp01((fast - 0.45f) / 0.55f);
            f.meteorVapor += dt * 70f * tear;
            if (f.meteorVapor >= 1f)
            {
                Vector3 way = -back, side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 side2 = Vector3.Cross(way, side);
                while (f.meteorVapor >= 1f)
                {
                    f.meteorVapor -= 1f;
                    float a = Random.value * Mathf.PI * 2f;
                    Vector3 rad = side * Mathf.Cos(a) + side2 * Mathf.Sin(a);
                    smoke.Emit(now + way * 0.5f + rad * 0.45f, rad * Random.Range(2.5f, 4.5f) + back * Random.Range(3f, 6f),
                        Random.Range(0.35f, 0.6f), Random.Range(0.3f, 0.5f), (Color32)new Color(0.86f, 0.85f, 0.83f, 0.55f), Random.Range(-90f, 90f));
                }
            }
        }

        /// <summary>R1030 ② 다듬기 4 (Sword Fight), every screen while a dive comes in: a warm point light riding her (the fire
        /// torn off her as she falls), no shadows, 25 m reach, up to 30 (45 for the sacrifice) in 0.15 s - so the floor where
        /// she lands brightens as she nears it (falling off as the distance squared) and goes out as she lands. In place of
        /// the stage's red pool of light from the sky.</summary>
        void QdFallLight(UltShow u, float until, bool sac)
        {
            var by = u.by;
            if (by == null) return;
            var go = new GameObject("Qd fall light");
            go.transform.SetParent(root, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.range = 25f;
            light.color = Color.Lerp(SwordQueenGold, SwordEmber, 0.45f);
            light.intensity = 0f;
            float peak = sac ? 45f : 30f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (Clock >= until || by == null || go == null) return false;
                go.transform.position = ChestOf(by) + Vector3.down * 0.4f;
                light.intensity = peak * Mathf.Clamp01(age / 0.15f) * Random.Range(0.88f, 1f);   // (a fire's flicker)
                return true;
            }, () => { if (go != null) Destroy(go); }) { tick = UltTick.Show });
        }

        /// <summary>R1030 ② 다듬기 4: the queen's 여왕 강림 drawn in Sword Fight (its captures with none of the stage's red marks:
        /// UltBrilliantStrike, UltJudgeBeams).</summary>
        bool QdSword(UltShow u) => SwordLook && u != null && u.skill == PawnRushSkillIds.QueenDescent;

        /// <summary>R1030 ② 다듬기 3: where a dive lands - see the section. <paramref name="r"/> the blow's reach.</summary>
        void QdBlowReal(UltShow u, Vector3 floor, float r, bool sac)
        {
            var by = u.by;
            Color hot = QdOwn(u, TealPale, true), deep = SwordSide(by, SwordEmber);
            float big = sac ? 1.5f : 1f;
            // The flash: white-hot as she lands, the floor round her lit for a moment.
            Flare(floor + Vector3.up * 1.2f, Color.Lerp(Color.white, hot, 0.4f), 9f * big, 16f * big, 0.45f);
            // The board split by burning cracks running out from her.
            if (by != null) QdCracks(by, floor, r * big, sac ? 9 : 7);
            // Chips of the board thrown up.
            QdChips(floor, r, sac ? 30 : 20);
            QdAfter(by, floor, r * big, sac);   // R1030 ② 다듬기 6: the shock front, the scorch, the afterglow, the smoke
            // Sparks: a fountain up, and a spray low along the floor.
            SparkBurst(floor + Vector3.up * 0.3f, sac ? 70 : 48, hot, Vector3.up, 55f, 6f, 18f, 1f, 0.05f);
            SparkBurst(floor + Vector3.up * 0.15f, sac ? 40 : 28, hot, Vector3.up, 86f, 5f, 14f, 0.7f, 0.04f);
            // A column of dust thrown up where she landed.
            for (int i = 0, n = sac ? 26 : 18; i < n; i++)
            {
                Vector3 off = Random.insideUnitSphere * 0.6f;
                off.y = 0f;
                smoke.Emit(floor + off + Vector3.up * 0.3f, off.normalized * Random.Range(0.4f, 1.6f) + Vector3.up * Random.Range(2.5f, 6.5f),
                    Random.Range(0.8f, 1.5f) * big, Random.Range(1.3f, 2.2f), (Color32)(SwordDust * Random.Range(0.8f, 1.1f)), Random.Range(-40f, 40f));
            }
            // Embers rising out of the cracks for 1.6 s; the aftershock 0.22 s on.
            float embers = 0f;
            bool after = false;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= 1.6f) return false;
                embers += dt * 40f * big * (1f - age / 1.6f);
                while (embers >= 1f)
                {
                    embers -= 1f;
                    float a = Random.value * Mathf.PI * 2f, d = Random.Range(0.3f, r * big);
                    Vector3 at = floor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d + Vector3.up * 0.1f;
                    motes.Emit(at, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.8f, 2.2f), Random.Range(-0.3f, 0.3f)),
                        Random.Range(0.03f, 0.07f), Random.Range(0.8f, 1.6f), Tint(Random.value < 0.3f ? hot : deep, Random.value * 0.3f));
                }
                if (!after && age >= 0.22f)
                {
                    after = true;
                    DustRing(floor, 22, r * 0.6f, r * 1.3f, SwordDust * 0.9f, 1.3f * big, 1.4f);
                    var me = Viewer;
                    float far = me != null ? Flat(me.Hips.position - floor).magnitude : 99f;
                    if (far < r * 3f) Shake(0.12f * (1f - far / (r * 3f)), 0.3f);
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>R1030 ② 다듬기 6 (사용자 "내려 찍을 때 더 멋있게 해줘"), after the blow where she landed: a shock front
        /// running out across the board at 28 m/s for 0.45 s, kicking up dust where it passes; the board scorched black round
        /// her (a 2.2 m disc, fading over its last 1.5 of 4 s) with a dull ember glow in it (a warm light, 1.8 s); grey smoke
        /// rising off the scorch for 3 s.</summary>
        void QdAfter(RagdollPawn by, Vector3 floor, float r, bool sac)
        {
            float reach = r * 2.2f, speed = 28f;
            float front = 0f, puffs = 0f, smokeAcc = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= 3f) return false;
                // The shock front: puffs kicked up off the floor on a growing ring.
                if (front < reach)
                {
                    front = Mathf.Min(reach, speed * age);
                    puffs += dt * 160f;
                    while (puffs >= 1f)
                    {
                        puffs -= 1f;
                        float a = Random.value * Mathf.PI * 2f;
                        var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Vector3 at = floor + dir * front;
                        var under = RagdollPawn.DriveFloor(at + Vector3.up, 1.5f, 2.5f);
                        if (!under.HasValue || Mathf.Abs(under.Value.y - floor.y) > 0.6f) continue;   // (only over the board)
                        smoke.Emit(under.Value + Vector3.up * 0.1f, dir * Random.Range(2f, 5f) + Vector3.up * Random.Range(0.6f, 1.6f),
                            Random.Range(0.4f, 0.8f), Random.Range(0.5f, 0.9f), (Color32)(SwordDust * Random.Range(0.9f, 1.15f)), Random.Range(-60f, 60f));
                    }
                }
                // Smoke off the scorch, thinning out.
                smokeAcc += dt * 14f * (1f - age / 3f);
                while (smokeAcc >= 1f)
                {
                    smokeAcc -= 1f;
                    Vector3 off = Random.insideUnitSphere * 1.1f;
                    off.y = 0f;
                    smoke.Emit(floor + off + Vector3.up * 0.15f, new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.9f, 1.8f), Random.Range(-0.2f, 0.2f)),
                        Random.Range(0.6f, 1.1f), Random.Range(1.6f, 2.6f), (Color32)new Color(0.27f, 0.26f, 0.25f, 0.7f), Random.Range(-30f, 30f));
                }
                return true;
            }) { tick = UltTick.Show });
            // The scorch.
            if (matShadow != null)
            {
                float size = (sac ? 3.2f : 2.2f) * 2f;
                Add(new Shape(root, "Qd scorch", meshQuad, matShadow)
                {
                    tick = UltTick.Show, life = 4f, at = floor + Vector3.up * 0.015f, rotation = FlatOnFloor(),
                    scale = new Vector3(size, size, 1f), color = new Color(0.015f, 0.012f, 0.01f, 1f),
                    animate = (s, t) => s.bright = 0.85f * (1f - Smooth01((s.Age - 2.5f) / 1.5f)),
                });
            }
            // The ember glow left in it.
            Flare(floor + Vector3.up * 0.35f, Color.Lerp(SwordEmber, SwordQueenGold, 0.25f), sac ? 6f : 4f, sac ? 7f : 5f, 1.8f);
            if (by != null) MoteBurst(floor + Vector3.up * 0.1f, 16, SwordSide(by, SwordEmber), 1f, 0.6f, 0.5f, 2.2f, 0.05f);
        }

        /// <summary>R1030 ② 다듬기 3: <paramref name="count"/> cracks burnt into the board, running out from where she landed
        /// (her E's burn line, E_Blink: black char, embers along it), each 0.65 - 1.25 of <paramref name="r"/> long, shorter
        /// where the board ends.</summary>
        void QdCracks(RagdollPawn by, Vector3 floor, float r, int count)
        {
            float spin = Random.value * 360f;
            for (int i = 0; i < count; i++)
            {
                float a = (spin + i * 360f / count + Random.Range(-14f, 14f)) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 from = floor + dir * 0.35f, to = floor + dir * r * Random.Range(0.65f, 1.25f);
                var under = RagdollPawn.DriveFloor(to, 1.5f, 3f);
                if (under.HasValue) to.y = under.Value.y;
                else to = floor + dir * r * 0.45f;   // (past the board's edge: the crack stops short)
                var fx = SwordVfx(by, "Queen", "E_Blink", from, dir);
                var line = fx != null ? fx.GetComponentInChildren<VfxBeam>(true) : null;
                if (line == null) continue;
                line.Reach(to);
                line.Release();
            }
        }

        Material matQdChipDark, matQdChipLight;

        /// <summary>R1030 ② 다듬기 3: <paramref name="count"/> chips of the board (its dark and light wood, lit by the scene)
        /// thrown up and out from where she landed, tumbling, falling back under a heavy gravity, one small bounce and still;
        /// one with no board under it falls on and is gone. They shrink away over their last 0.3 s.</summary>
        void QdChips(Vector3 floor, float r, int count)
        {
            BuildUltParts();
            if (meshCube == null) return;
            if (matQdChipDark == null) materials.Add(matQdChipDark = ChessFight.Game.LitMaterials.NewLit(new Color(0.24f, 0.17f, 0.11f), 0.3f));
            if (matQdChipLight == null) materials.Add(matQdChipLight = ChessFight.Game.LitMaterials.NewLit(new Color(0.78f, 0.7f, 0.58f), 0.35f));
            const float g = 16f;
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 start = floor + dir * Random.Range(0.2f, r * 0.5f) + Vector3.up * 0.1f;
                Vector3 vel = dir * Random.Range(2f, 7f) + Vector3.up * Random.Range(4f, 10f);
                var size = new Vector3(Random.Range(0.08f, 0.22f), Random.Range(0.05f, 0.12f), Random.Range(0.08f, 0.25f));
                if (i % 5 == 0) { size *= 2f; vel *= 0.7f; }   // (R1030 ② 다듬기 6: one in five a heavy chunk, thrown less far)
                Quaternion turn0 = Random.rotationUniform;
                Vector3 spinAxis = Random.onUnitSphere;
                float spinRate = Random.Range(240f, 720f), life = Random.Range(1.6f, 2.4f);
                // Where it comes down (on the board's floor, half its height up), one bounce of 30 %, then still.
                float restY = floor.y + size.y * 0.5f, dy = start.y - restY;
                float land = (vel.y + Mathf.Sqrt(vel.y * vel.y + 2f * g * Mathf.Max(0f, dy))) / g;
                Vector3 landAt = start + new Vector3(vel.x, 0f, vel.z) * land;
                var below = RagdollPawn.DriveFloor(landAt, 1f, 3f);
                bool onBoard = below.HasValue && Mathf.Abs(below.Value.y - floor.y) < 0.6f;
                float bounceV = 0.3f * (g * land - vel.y), bounce = 2f * bounceV / g;
                Add(new Shape(root, "Qd chip", meshCube, Random.value < 0.5f ? matQdChipDark : matQdChipLight)
                {
                    tick = UltTick.Show, life = life, at = start, scale = size, rotation = turn0,
                    animate = (s, t) =>
                    {
                        float age = s.Age, spun = age;
                        if (age < land || !onBoard)
                            s.at = start + vel * age + Vector3.down * (0.5f * g * age * age);
                        else if (age < land + bounce)
                        {
                            float b = age - land;
                            s.at = new Vector3(landAt.x, restY, landAt.z) + new Vector3(vel.x, 0f, vel.z) * (0.35f * b) + Vector3.up * (bounceV * b - 0.5f * g * b * b);
                        }
                        else
                        {
                            s.at = new Vector3(landAt.x, restY, landAt.z) + new Vector3(vel.x, 0f, vel.z) * (0.35f * bounce);
                            spun = land + bounce;
                        }
                        s.rotation = Quaternion.AngleAxis(spinRate * spun, spinAxis) * turn0;
                        s.scale = size * Mathf.Clamp01((life - age) / 0.3f);
                    },
                });
            }
        }

        /// <summary>R1030 ② 다듬기 3: someone she strikes takes a heavy hit - sparks thrown on through them, a burst of embers
        /// - and trails embers as they fly (0.9 s).</summary>
        void QdHitReal(UltShow u, RagdollPawn target, Vector3 at, Vector3 dir)
        {
            Color hot = QdOwn(u, TealPale, true), deep = SwordSide(u.by, SwordEmber);
            SparkBurst(at, 30, hot, dir + Vector3.up * 0.6f, 40f, 6f, 16f, 0.7f, 0.05f);
            MoteBurst(at, 18, deep, 0.4f, 1f, 2.5f, 1f, 0.07f);
            float acc = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= 0.9f || target == null) return false;
                acc += dt * 50f * (1f - age / 0.9f);
                Vector3 c = ChestOf(target);
                while (acc >= 1f)
                {
                    acc -= 1f;
                    motes.Emit(c + Random.insideUnitSphere * 0.25f, Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f,
                        Random.Range(0.04f, 0.08f), Random.Range(0.4f, 0.9f), Tint(Random.value < 0.5f ? hot : deep, Random.value * 0.3f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>R1030: the blow's light (<see cref="UltBlowLight"/>) from her pale gold to her gold (Sword Fight).</summary>
        void QdBlowLight(UltShow u, Vector3 at)
        {
            if (!SwordLook) { UltBlowLight(at); return; }
            StgBuild();
            stgBlow?.Stop();
            stgBlow = new StgFlashAnim(this, at + Vector3.up * 3f, QdOwn(u, TealPale, true), QdOwn(u, Teal), 14f, 12f, 0.35f, StgRankBlow) { tick = UltTick.Show };
            anims.Add(stgBlow);
        }

        /// <summary>R1030: one of her dark afterimages (her Sword Fight Phantom: a dark copy of her body with a gold rim, burning
        /// away), drifting back against <paramref name="way"/>, as her F's thrust leaves them (SwordFightSkillFx.QueenPhantom).</summary>
        void QdPhantom(RagdollPawn queen, Vector3 way)
        {
            var skin = QdSkin(queen);
            if (skin == null) return;
            var fx = SwordVfx(queen, "Queen", "Phantom", queen.Hips.position, way);
            var phantom = fx != null ? fx.GetComponentInChildren<VfxPhantom>(true) : null;
            if (phantom != null) phantom.Take(skin);
        }

        /// <summary>The skin she is drawn with now (as SwordFightSkillFx.DrawnSkin).</summary>
        static SkinnedMeshRenderer QdSkin(RagdollPawn pawn)
        {
            if (pawn == null) return null;
            if (pawn.skin != null && pawn.skin.enabled && pawn.skin.gameObject.activeInHierarchy) return pawn.skin;
            foreach (var s in pawn.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (s.enabled && s.gameObject.activeInHierarchy) return s;
            return pawn.skin;
        }

        void QdCast(UltShow u)
        {
            var f = new QdFx();
            u.state = f;
            if (matShadow == null) matShadow = Glow(texSoft, opacity: 1f);
            BrdBuild();
            var by = u.by;
            // R1030: her gold in Sword Fight (the other side's red on this screen), the teal in Pawn Rush.
            Color own = QdOwn(u, Teal), ownPale = QdOwn(u, TealPale, true);
            // The rise: the queen leaves the board, her four posts shooting up from her square.
            QdPosts(Ground(u.castAt));
            // R1030 (Sword Fight): the scorched ring where she pushes off into the air (her E's E_Cut).
            if (SwordLook && by != null) SwordVfx(by, "Queen", "E_Cut", Ground(u.castAt), u.castDir);
            // R1030 ② (Sword Fight): the air she pushes down while she flies.
            if (SwordLook) QdHoverDust(u);
            // R1030 ③ (Sword Fight): her own launch at the key, and the wind while she flies.
            if (SwordLook && by != null)
            {
                QdSound(QdSnd.Rise, SwordCueLevel(u));
                QdWindLoop(u);
                QdHoloStart(u, f);   // R1030 ② 다듬기 7: she turns into a hologram giant for the whole flight
            }
            // Every screen while she flies: her crown ring, a teal gaze of light under her, a soft dark disc under her, the wind.
            // R1030 ② (Sword Fight): no crown ring (neon).
            if (!SwordLook) Add(new Shape(root, "Qd crown ring", meshQuad, matRing)
            {
                life = 1e9f, rotation = FlatOnFloor(),
                animate = (s, t) =>
                {
                    if (!u.Playing || by == null) { s.life = 0f; return; }
                    bool on = QdFlying(u) && s.Age > 0.3f;
                    s.bright = on ? 1f : 0f;
                    if (!on) return;
                    s.at = HeadOf(by) + Vector3.up * 0.35f;
                    s.rotation = FlatOnFloor() * Quaternion.Euler(0f, 0f, Clock * 40f);
                    float r = 0.9f / 0.86f;
                    s.scale = new Vector3(r, r, 1f);
                    s.color = HdrA(own, SwordLook ? 2.4f : 3f);
                },
            });
            Add(new Shape(root, "Qd dark disc", meshQuad, matShadow)
            {
                life = 1e9f, rotation = FlatOnFloor(), scale = new Vector3(3f, 3f, 1f),
                animate = (s, t) =>
                {
                    if (!u.Playing || by == null) { s.life = 0f; return; }
                    bool on = QdFlying(u) && QdStageOf(by) != RagdollPawn.QdDive;
                    float y = on ? BrdGroundBelow(by.Hips.position, 40f) : float.NaN;
                    s.bright = on && !float.IsNaN(y) ? 1f : 0f;
                    if (s.bright <= 0f) return;
                    s.at = new Vector3(by.Hips.position.x, y + 0.08f, by.Hips.position.z);
                    s.color = new Color(0f, 0f, 0f, 1f);
                    s.paint = 0.35f;
                },
            });
            UltGaze(u, () => QdFlying(u) && QdStageOf(u.by) != RagdollPawn.QdDive, own);
            if (Viewer != u.by) return;
            // Her screen: the dive's aim (its rings, its square with the coordinate, the arrow, the drop line, the aim spot).
            float r = Params != null ? Params.qdRadius : 8f, sac = Params != null ? Params.qdSacRadius : 16f;
            if (SwordLook)
            {
                // R1030 ② (Sword Fight): a real light where she would come down, instead of the marks below.
                QdAimLight(u, f, r);
                return;
            }
            bool Show() => u.Playing && f.haveAim && QdStageOf(u.by) == RagdollPawn.QdFly && (u.by.PlanNote & RagdollPawn.QdDivesMask) > 0;
            Add(new Shape(root, "Qd aim ring", meshQuad, matRing)
            {
                life = 1e9f, rotation = FlatOnFloor(), scale = new Vector3(r * 2f / 0.86f, r * 2f / 0.86f, 1f),
                animate = (s, t) =>
                {
                    if (!u.Playing) { s.life = 0f; return; }
                    bool show = Show();
                    s.bright = show ? 0.8f + 0.2f * Mathf.Sin(Clock * 8f) : 0f;
                    if (!show) return;
                    s.at = f.aim + Vector3.up * 0.08f;
                    s.color = f.blocked ? new Color(0.5f, 0.5f, 0.55f) : HdrA(own, 2.4f);
                },
            });
            Add(new Shape(root, "Qd sacrifice ring", meshQuad, matBrdRingRed)
            {
                life = 1e9f, rotation = FlatOnFloor(), scale = new Vector3(sac * 2f / 0.86f, sac * 2f / 0.86f, 1f),
                animate = (s, t) =>
                {
                    if (!u.Playing) { s.life = 0f; return; }
                    bool show = Show() && !f.blocked;
                    s.bright = show ? 0.25f : 0f;
                    if (!show) return;
                    s.at = f.aim + Vector3.up * 0.07f;
                    s.color = HdrA(Blood, 1.6f);
                },
            });
            Add(new Shape(root, "Qd aim fill", meshQuad, matBrdFill)
            {
                life = 1e9f, rotation = FlatOnFloor(), scale = new Vector3(FamSquare * 0.96f, FamSquare * 0.96f, 1f),
                animate = (s, t) =>
                {
                    if (!u.Playing) { s.life = 0f; return; }
                    bool show = Show();
                    s.bright = show ? 1f : 0f;
                    if (!show) return;
                    s.at = NmCellAt(f.aim) + Vector3.up * 0.035f;
                    s.color = f.blocked ? new Color(0.6f, 0.6f, 0.62f) : HdrA(own, 1.15f);
                    s.paint = 0.42f;
                },
            });
            Add(new Shape(root, "Qd aim frame", meshQuad, matFrame)
            {
                life = 1e9f, rotation = FlatOnFloor(), scale = new Vector3(FamSquare * 0.96f, FamSquare * 0.96f, 1f),
                animate = (s, t) =>
                {
                    if (!u.Playing) { s.life = 0f; return; }
                    bool show = Show();
                    s.bright = show ? 1f : 0f;
                    if (!show) return;
                    s.at = NmCellAt(f.aim) + Vector3.up * 0.045f;
                    s.color = f.blocked ? new Color(0.6f, 0.6f, 0.62f) : HdrA(ownPale, 3.2f);
                },
            });
            // The drop line: twelve dashes from her down to the aim.
            for (int i = 0; i < 12; i++)
            {
                float k0 = i / 12f;
                Add(new Shape(root, "Qd drop dash", meshCylinder, matBrdLine)
                {
                    life = 1e9f,
                    animate = (s, t) =>
                    {
                        if (!u.Playing) { s.life = 0f; return; }
                        bool show = Show() && !f.blocked && by != null;
                        s.bright = show ? 1f : 0f;
                        if (!show) return;
                        Vector3 top = by.Hips.position - Vector3.up * 0.6f, bottom = f.aim + Vector3.up * 0.1f;
                        s.at = Vector3.Lerp(top, bottom, k0);
                        s.rotation = Quaternion.FromToRotation(Vector3.up, (bottom - top).normalized);
                        s.scale = new Vector3(0.04f, (bottom - top).magnitude / 12f * 0.55f, 0.04f);
                        s.color = HdrA(ownPale, 2f);
                    },
                });
            }
            UltArrow(() => by != null ? NmFromCell(u) : u.castAt, () => NmCellAt(f.aim), own, 0.8f, false, 1e9f, () => Show() && !f.blocked);
            UltAimSpot(u, () => Show() ? NmCellAt(f.aim) : (Vector3?)null, () => f.blocked ? new Color(0.5f, 0.5f, 0.5f) : own);
            // The queen's rays: chess.com's legal-move dots on her eight lines from the square under her.
            BoardDots(u, () => by != null ? Cell(by.Hips.position) : u.fromCell, QdLines, 7, own, 1.6f, () => Show());
        }

        void QdStep(UltShow u, float dt, Camera cam)
        {
            if (!(u.state is QdFx f) || u.by == null || Params == null) return;
            if (QdFlying(u)) UltBed(UltClipId.Wind, 0.25f * UltAudience(u, u.by.Hips.position));
            // R1030 (Sword Fight), every screen: her dark afterimages left behind as she comes down (one every 0.05 s, as her
            // F's thrust leaves one every third frame), drifting back up the way she came.
            // (R1030 ② 다듬기 7: none while she is a hologram - QdHolo leaves her hologram afterimages instead.)
            if (SwordLook) QdHolo(u, f, dt);
            if (SwordLook && f.holoAt < 0f && u.Playing && QdStageOf(u.by) == RagdollPawn.QdDive && Clock >= f.nextPhantom)
            {
                f.nextPhantom = Clock + 0.05f;
                QdPhantom(u.by, u.by.PlanPoint - u.by.Hips.position);
            }
            // R1030 ② 다듬기 3 (Sword Fight), every screen: she comes down like a meteor - embers and sparks torn off her.
            if (SwordLook && u.Playing && QdStageOf(u.by) == RagdollPawn.QdDive) QdMeteor(u, f, dt);
            else f.meteorHave = false;
            if (Viewer != u.by || cam == null) return;
            if (QdStageOf(u.by) != RagdollPawn.QdFly || !u.Playing)
            {
                f.zone?.Hide();
                f.zoneRed?.Hide();
                return;
            }
            // (R1030 ② 다듬기 2: on the board in Sword Fight, as the dive itself)
            f.aim = RagdollPawn.QdZoneAim(Params, RagdollPawn.DriveAimPoint(u.by, ViewAim(cam), Params.qdReach, out _));
            f.blocked = !RagdollPawn.SkyOver(f.aim, Mathf.Max(4f, u.by.Hips.position.y - f.aim.y - 3f));
            f.haveAim = true;
            // The squares inside the dive's ring framed (×1.0), an enemy's red (×2.4).
            if (f.zone == null) f.zone = BrdMesh("Qd dive squares", matFrame);
            if (f.zoneRed == null) f.zoneRed = BrdMesh("Qd dive squares red", matBrdFrameRed);
            f.zone.Begin(cam);
            f.zoneRed.Begin(cam);
            float r = Params.qdRadius;
            qdTaken.Clear();
            foreach (var e in RagdollPawn.All)
                if (e != null && e != u.by && Teams.AreEnemies(e.Team, u.by.Team) && e.State == PawnState.Active) qdTaken.Add(Cell(e.Hips.position));
            if (!f.blocked && (u.by.PlanNote & RagdollPawn.QdDivesMask) > 0)
            {
                Vector2Int c0 = Cell(f.aim);
                int n = Mathf.CeilToInt(r / FamSquare);
                for (int dx = -n; dx <= n; dx++)
                    for (int dz = -n; dz <= n; dz++)
                    {
                        var c = c0 + new Vector2Int(dx, dz);
                        Vector3 p = CellFlat(c);
                        if (Flat(p - f.aim).magnitude > r) continue;
                        float fy = BoardFloor(u, c, f.aim.y);
                        if (float.IsNaN(fy)) continue;
                        p.y = fy + 0.05f;
                        if (qdTaken.Contains(c)) f.zoneRed.Quad(p, FamSquare * 0.96f, BrdTimes(Blood, 2.4f), 1f);
                        else f.zone.Quad(p, FamSquare * 0.96f, BrdTimes(QdOwn(u, Teal), 1f), 1f);
                    }
            }
            f.zone.End();
            f.zoneRed.End();
            // Enemies on her rays: a capture ring (refreshed four times a second).
            if (Clock >= f.nextRing)
            {
                f.nextRing = Clock + 0.25f;
                Vector2Int me = Cell(u.by.Hips.position);
                foreach (var e in RagdollPawn.All)
                {
                    if (e == null || e == u.by || !Teams.AreEnemies(e.Team, u.by.Team) || e.State != PawnState.Active) continue;
                    Vector2Int d = Cell(e.Hips.position) - me;
                    int ax = Mathf.Abs(d.x), az = Mathf.Abs(d.y);
                    if ((ax == 0 || az == 0 || ax == az) && Mathf.Max(ax, az) <= 7 && (ax | az) != 0) CaptureRing(e, 0.3f);
                }
            }
        }

        readonly HashSet<Vector2Int> qdTaken = new HashSet<Vector2Int>();

        void QdClear(QdFx f)
        {
            BrdKill(f.zone);
            BrdKill(f.zoneRed);
            f.zone = f.zoneRed = null;
        }

        /// <summary>A dive (count 1) or the sacrifice (count 2) committed, on every screen: her shadow growing for the second she
        /// comes down; its ring red with the squares inside rippling red from the middle, a red pool of light, a capture ring on
        /// everyone in it, the falling whistle; the dive's move on the card. The sacrifice: a red neon ring round 16 m over a
        /// 9×9 red checker stamp, "Q×h7+!!" in the top band, her own screen slowed into the blast from 0.58 s.</summary>
        void QdWarnFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is QdFx f)) return;
            bool sac = e.count == 2;
            float r = Mathf.Max(2f, e.size), time = Params != null ? Params.qdDiveTime : 1f;
            Vector3 floor = Ground(e.at), at = floor + Vector3.up * 0.09f;
            // R1030: the floor under her now, where her burn line will start (Sword Fight).
            if (u.by != null)
            {
                f.diveFrom = Ground(u.by.Hips.position);
                f.haveDiveFrom = true;
            }
            f.nextPhantom = Clock;
            Add(new Shape(root, "Qd shadow", meshQuad, matShadow)
            {
                life = time + 0.05f, at = at, rotation = FlatOnFloor(),
                animate = (s, t) =>
                {
                    float k = Smooth01(s.Age / time);
                    float size = r * 2f * Mathf.Lerp(0.35f, 1.05f, k);
                    s.scale = new Vector3(size, size, 1f);
                    s.color = new Color(0.02f, 0.02f, 0.03f, 1f);
                    // R1030 ② (Sword Fight): with the neon ring gone her shadow is the mark - a little darker.
                    s.bright = SwordLook ? 0.3f + 0.65f * k : 0.25f + 0.6f * k;
                },
            });
            float until = Clock + time + 0.1f;
            if (SwordLook)
            {
                // R1030 ② (Sword Fight): no neon ring, rippling squares, capture rings or coordinate square - the air she
                // pushes down ahead of her raising dust round where she will land.
                // R1030 ② 다듬기 4 (사용자 "내려 찍을 때 빨간 기둥 ai 가 티나는 거 같아"): no red pool of light from the sky
                // either - the fire on her lights the floor more and more as she comes down (QdFallLight).
                QdDowndraft(floor, r, time, sac);
                QdFallLight(u, until, sac);
            }
            else
            {
                Add(new Shape(root, "Qd ring", meshQuad, matBrdRingRed)
                {
                    life = time + 0.05f, at = at + Vector3.up * 0.01f, rotation = FlatOnFloor(),
                    animate = (s, t) =>
                    {
                        float k = Smooth01(s.Age / time), size = r * 2f / 0.86f * Mathf.Lerp(1.2f, 1f, k);
                        s.scale = new Vector3(size, size, 1f);
                        s.color = HdrA(Blood, sac ? 3f : 2.6f);
                        s.bright = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Clock * (sac ? 16f : 10f)));
                    },
                });
                QdRipple(u, floor, r, time, sac);
                UltWarnPool(u, () => floor, r, time, sac ? 140f : 70f, () => Clock < until, sac ? 10f : 7f);
                foreach (var p in RagdollPawn.All)
                    if (p != null && u.by != null && p != u.by && Teams.AreEnemies(p.Team, u.by.Team) && p.State == PawnState.Active && Flat(p.Hips.position - floor).magnitude <= r)
                        CaptureRing(p, time + 0.2f, true);
                var cell = Cell(floor);
                SquareMark(u, cell, Blood, 0f, 0f, Blood, 2.6f, UltCoord(u, cell), time + 0.15f, null, floor.y);
            }
            UltAudioBuild();
            var me = Viewer;
            bool inside = me != null && Flat(me.Hips.position - floor).magnitude <= r + 1f;
            UltPlay(sfxWhistle, inside ? 0.9f : 0.8f * UltAudience(u, floor), 0f, sac ? 0.85f : 1f);
            QdSound(QdSnd.Dive, inside ? 0.95f : 0.85f * UltAudience(u, floor), sac ? 0.9f : 1f);   // R1030 ③: her meteor's roar (its 1 s = the dive)
            if (sac)
            {
                f.sacrificed = true;
                f.sacWarnAt = Clock;
                if (!SwordLook) BoardStamp(floor, 4, 0.04f, time + 0.4f, Blood, 1.4f, 1.1f);   // (R1030 ②: no checker stamp)
                UltTopWord(QdSacNota(u) + "!!", HdrA(Teal, 1.2f), 56, 1.2f);
                float slowAt = Clock + 0.58f;
                anims.Add(new Ongoing((age, dt) =>
                {
                    if (Clock < slowAt) return u.Playing || u.hitAt >= 0f;
                    UltSlow(u, UltSlowKind.SigAnticipate);
                    return false;
                }));
            }
            else
            {
                f.dives++;
                int dive = f.dives;
                f.risen = false;
                // The move is typed now; a dive on nobody turns grey at its landing.
                qdPending[u] = dive;
            }
        }

        readonly Dictionary<UltShow, int> qdPending = new Dictionary<UltShow, int>();

        string QdSacNota(UltShow u) => u.black ? Mirror("Q×h7+") : "Q×h7+";

        /// <summary>The squares inside a dive's ring rippling red from the middle out (0.04 s a ring; fill ×1.1, frames ×2.6).</summary>
        void QdRipple(UltShow u, Vector3 floor, float r, float life, bool sac)
        {
            var frames = BrdMesh("Qd ripple", matBrdFrameRed);
            var fills = BrdMesh("Qd ripple fill", matBrdFillRed);
            Vector2Int c0 = Cell(floor);
            int n = Mathf.Min(7, Mathf.CeilToInt(r / FamSquare));
            var floors = new Dictionary<Vector2Int, float>();
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= life + 0.1f) return false;
                var cam = ViewCamera;
                frames.Begin(cam);
                fills.Begin(cam);
                for (int ring = 0; ring <= n; ring++)
                {
                    float a = age - ring * 0.04f;
                    if (a < 0f) break;
                    for (int dx = -ring; dx <= ring; dx++)
                        for (int dz = -ring; dz <= ring; dz++)
                        {
                            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring) continue;
                            var c = c0 + new Vector2Int(dx, dz);
                            Vector3 p = CellFlat(c);
                            if (Flat(p - floor).magnitude > r) continue;
                            if (!floors.TryGetValue(c, out float fy))
                            {
                                if (!BrdCastAllowed()) continue;
                                fy = BrdCastFloor(c, floor.y);
                                floors[c] = fy;
                            }
                            if (float.IsNaN(fy)) continue;
                            p.y = fy;
                            float k = Mathf.Clamp01(a / 0.06f);
                            frames.Quad(p + Vector3.up * 0.05f, FamSquare * 0.96f * BrdPop(a), BrdTimes(Blood, 2.6f), k);
                            BrdFillColour(Blood, 1.1f, sac ? 0.32f : 0.26f, k, out var rgb, out var alpha);
                            fills.Quad(p + Vector3.up * 0.035f, FamSquare * 0.96f, rgb, alpha);
                        }
                }
                frames.End();
                fills.End();
                return true;
            }, () =>
            {
                BrdKill(frames);
                BrdKill(fills);
            }));
        }

        /// <summary>The blow (DriveLand), on every screen: by the hits - two or more the blow (three or more slowed after it once),
        /// one a capture, none a punch; a 7×7 checker stamp, a teal square wave to 10 m and a white one to 15 m, dust, white
        /// sparks, a blow light, the dive's move on the card, a flash of her posts as she rises. The sacrifice: its blast - the
        /// frames (the badge stamped, the queen in ink), the floor in floating tiles, a teal light post where she stood, her
        /// body bursting into teal square shards, and 0.5 s on the reply "…K×h7".</summary>
        void QdLandFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is QdFx f)) return;
            Vector3 floor = Ground(e.at);
            float r = Mathf.Max(3f, e.size);
            int hits = e.count;
            bool sac = f.sacrificed || (u.by != null && (u.by.PlanNote & RagdollPawn.QdSacrifice) != 0) || r > 12f;
            Vector3 anchor = floor + Vector3.up * 1.5f;
            float lvl = UltAudience(u, floor);
            if (sac)
            {
                UltBlow(u, ImpactSeq.Sacrifice, anchor);
                UltSlowImpact();
                if (SwordLook)
                {
                    // R1030 ② (Sword Fight): no floating tiles, light post or square shards - the board throws up a thick wall
                    // of dust and she bursts into embers and dark afterimages.
                    DustRing(floor, 30, r * 0.3f, r * 1.1f, SwordDust, 1.6f, 1.8f);
                    if (u.by != null) QdTakenBurst(u, u.by);
                }
                else
                {
                    UltShatter(floor, r * 0.8f, true);
                    if (u.by != null)
                    {
                        LightPost(Ground(u.by.Hips.position), 20f, 0.2f, 0.4f, 1f, true, 1.2f);
                        QdShards(u.by);
                    }
                }
                Vector3 replyAt = floor;
                float replyTime = Clock + 0.5f;
                anims.Add(new Ongoing((age, dt) =>
                {
                    if (Clock < replyTime) return true;
                    string reply = u.black ? Mirror("…K×h7") : "…K×h7";
                    UltMove(u, reply, replyAt, true);
                    UltTopWord(reply, MissGreyTone, 40, 1f);
                    UltClip(UltClipId.Capture, 0.7f * UltAudience(u, replyAt));
                    return false;
                }));
            }
            else
            {
                if (hits >= 2)
                {
                    UltBlow(u, ImpactSeq.Blow, anchor);
                    if (hits >= 3) UltSlow(u, UltSlowKind.SigAftermath);
                }
                else if (hits == 0) UltBlow(u, ImpactSeq.Punch, anchor);
                if (qdPending.TryGetValue(u, out int dive))
                {
                    UltMove(u, QdNota(u, dive, hits > 0), floor, hits == 0);
                    qdPending.Remove(u);
                }
                // (she rises again through a flash of her posts; R1030 ②, Sword Fight: the landing's dust is her push-off)
                if (!SwordLook) QdPosts(floor, 22f, 0.6f);
            }
            Color ownPale = QdOwn(u, Color.white, true);
            if (SwordLook)
            {
                // R1030 ② (Sword Fight): no checker stamp or square waves - what a real blow does to a board: the air thrown
                // out flat in a fast ring of dust and a slow heavy one, sparks off the stone falling back, embers hanging.
                DustRing(floor, 28, r * 0.25f, r * 1.6f, SwordDust, 1f, 1f);
                DustRing(floor, 16, r * 0.15f, r * 0.55f, SwordDust * 0.85f, 1.5f, 1.9f);
                MoteBurst(floor + Vector3.up * 0.4f, 22, SwordSide(u.by, SwordEmber), r * 0.5f, 1.4f, 1.6f, 1.4f, 0.065f);
                // R1030 ② 다듬기 3: the flash, burning cracks, chips of the board, a column of dust, embers, an aftershock.
                QdBlowReal(u, floor, r, sac);
                if (Viewer == u.by)
                {
                    // R1030 ② 다듬기 6: her own camera kicks with the blow (FOV +7°, harder +9° when she hits, a 2.5° roll
                    // whose side turns each dive) and the picture flares for a frame as the light goes white.
                    camKickAt = RealClock;
                    camKickFov = hits > 0 || sac ? 9f : 7f;
                    camRollKick = 2.5f * camRollSign;
                    camRollSign = -camRollSign;
                    PawnRushSkillBloom.UltPunch = Mathf.Max(PawnRushSkillBloom.UltPunch, 0.6f);
                }
            }
            else
            {
                BoardStamp(floor, sac ? 4 : 3, 0.05f, 2f, sac ? Blood : Teal, 3f, 0f, sac);
                UltSquareWave(floor, FamSquare * 0.5f, 10f, 0.8f, sac ? Blood : Teal, 3f);
                UltSquareWave(floor, FamSquare * 0.5f, 15f, 1.1f, Color.white, 1.2f, 0.08f);
            }
            DustRing(floor, 24, 1.6f, r * 0.75f, new Color(0.5f, 0.5f, 0.52f), 1.1f, 1.2f);
            SparkBurst(floor + Vector3.up * 0.5f, SwordLook ? 26 : 40, ownPale, Vector3.up, 60f, 6f, 16f, 0.9f, 0.045f);
            QdBlowLight(u, floor + Vector3.up * 3f);
            if (SwordLook && u.by != null)
            {
                // R1030 (Sword Fight): the way she went burnt into the floor, from under her as she committed to where she
                // lands (her E's crossing, E_Blink, all at once), and the scorched ring where she lands (E_Cut).
                Vector3 way = Flat(floor - f.diveFrom);
                if (f.haveDiveFrom && way.magnitude > 1f)
                {
                    var burn = SwordVfx(u.by, "Queen", "E_Blink", f.diveFrom, way);
                    var line = burn != null ? burn.GetComponentInChildren<VfxBeam>(true) : null;
                    if (line != null)
                    {
                        line.Reach(floor);
                        line.Release();
                    }
                }
                SwordVfx(u.by, "Queen", "E_Cut", floor, way.sqrMagnitude > 1e-4f ? way : u.by.Facing);
            }
            f.haveDiveFrom = false;
            UltClip(UltClipId.Crack, 0.9f * lvl);
            // R1030 ③ (Sword Fight): her own blow (the sacrifice its own blast), and her push-off back up after the hold.
            QdSound(sac ? QdSnd.Sacrifice : QdSnd.Impact, lvl);
            if (!sac) QdSound(QdSnd.Lift, 0.7f * lvl, 1f, Params != null ? Mathf.Max(0f, Params.qdLandHold) : 0f);
            UltPlay(sfxImpactLow, 1f * lvl);
            UltPlay(sfxBoom, 0.7f * lvl);
            UltClip(UltClipId.SubDrop, 0.9f * lvl);
            var cam = ViewCamera;
            float near = cam != null ? Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, floor) / 45f) : 0.5f;
            float kick = SwordLook && (hits > 0 || sac) ? 1.3f : 1f;   // R1030 ② 다듬기 3: a blow that lands shakes harder
            Shake((Viewer == u.by ? 0.3f : (sac ? 0.32f : 0.22f) * near) * kick, sac ? 0.9f : 0.6f);
        }

        /// <summary>The sacrificed queen's body bursting into 24 teal-edged square shards (0.3 m) that rise and fade over 1.2 s.
        /// (R1030 ②, Sword Fight: <see cref="QdTakenBurst"/> instead.)</summary>
        void QdShards(RagdollPawn queen)
        {
            Vector3 c = ChestOf(queen);
            Color edge = HdrA(Teal, 2.6f);
            for (int i = 0; i < 24; i++)
            {
                Vector3 start = c + Random.insideUnitSphere * 0.6f, vel = Random.onUnitSphere * Random.Range(1f, 3f) + Vector3.up * Random.Range(2f, 4f);
                var spin = Random.rotationUniform;
                float turn = Random.Range(-360f, 360f);
                Add(new Shape(root, "Qd shard", meshQuad, matFrame)
                {
                    tick = UltTick.Show, life = 1.2f, scale = new Vector3(0.3f, 0.3f, 1f),
                    animate = (s, t) =>
                    {
                        float a = s.Age;
                        s.at = start + vel * a + Vector3.up * (0.5f * a * a);
                        s.rotation = spin * Quaternion.Euler(0f, turn * a, turn * 0.5f * a);
                        s.color = edge;
                        s.bright = 1f - Smooth01((t - 0.4f) / 0.6f);
                    },
                });
            }
        }

        void QdStrikeFx(UltShow u, SkillFxEvent e)
        {
            if (e.target == null) return;
            if (SwordLook && u.by != null)
            {
                // R1030 (Sword Fight): her cut on whoever the blow throws (F_Hit), hung on their chest so it goes with them,
                // and a pale gold flash.
                Vector3 at = ChestOf(e.target);
                var cut = SwordVfx(u.by, "Queen", "F_Hit", at, e.dir);
                if (cut != null) cut.transform.SetParent(e.target.bodies[(int)BodyId.Chest].transform, true);
                Flare(at, QdOwn(u, TealPale, true), 2f, 6f, 0.25f);
                QdHitReal(u, e.target, at, e.dir);   // R1030 ② 다듬기 3: a heavy hit, embers trailing them as they fly
            }
            // R1030 ③ 이어서 (사용자 12-09 "소리 교체 해주고"): in Sword Fight her own hit only, not the knight's stomp under it.
            if (!QdSword(u)) UltSound(UltSfx.Stomp, ChestOf(e.target), e.count);
            QdSound(QdSnd.Hit, 0.85f * UltAudience(u, ChestOf(e.target)), Random.Range(0.95f, 1.05f));   // R1030 ③
            UltScreenStrike(u, e);
        }

        /// <summary>She comes down at the end (QdDown): dust, a teal square wave; and a flash of her posts as she rises after
        /// each dive.</summary>
        void QdStateFx(UltShow u, SkillFxEvent e)
        {
            if (e.count != RagdollPawn.QdDown) return;
            Vector3 floor = Ground(e.at);
            DustRing(floor, 14, 0.8f, 4f, new Color(0.55f, 0.55f, 0.57f), 0.8f, 0.8f);
            // R1030 ② (Sword Fight): no square wave - a slower ring of dust as her weight settles.
            if (SwordLook) DustRing(floor, 10, 0.3f, 1.8f, SwordDust, 1.1f, 1.4f);
            else UltSquareWave(floor, FamSquare * 0.5f, 6f, 0.5f, Teal, 3f);
            UltClip(UltClipId.Tock, 0.6f * UltAudience(u, floor));
            QdSound(QdSnd.Down, 0.75f * UltAudience(u, floor));   // R1030 ③
        }

        string QdHint(UltShow u)
        {
            if (u.by == null) return null;
            int stage = QdStageOf(u.by), dives = u.by.PlanNote & RagdollPawn.QdDivesMask;
            if (stage == RagdollPawn.QdDive) return (u.by.PlanNote & RagdollPawn.QdSacrifice) != 0 ? "퀸 희생!!" : "내리꽂기!";
            if (stage == RagdollPawn.QdRise) return "솟는 중…";
            if (stage == RagdollPawn.QdDown) return "내려서는 중";
            if (u.state is QdFx f && f.blocked) return "지붕 밑에는 못 내리꽂아요 — 다른 데를 봐요";
            return dives > 0 ? "이동 키 = 날기  ·  좌클릭 = 보는 곳에 내리꽂기  ·  우클릭 = 퀸 희생 (16 m, 퀸은 잡혀요)" : "내리꽂기를 다 썼어요";
        }

        string QdLine(UltShow u) => $"내리꽂기 {(u.by != null ? u.by.PlanNote & RagdollPawn.QdDivesMask : 0)}번  ·  날린 적 {u.struckSet.Count}";

        string QdWarning(UltShow u, RagdollPawn me)
        {
            if (u.by == null || me == null || QdStageOf(u.by) != RagdollPawn.QdDive || Params == null) return null;
            float r = (u.by.PlanNote & RagdollPawn.QdSacrifice) != 0 ? Params.qdSacRadius : Params.qdRadius;
            return Flat(me.Hips.position - u.by.PlanPoint).magnitude <= r + 1f ? "퀸이 내리꽂아요 — 그림자에서 흩어져요!" : null;
        }

        /// <summary>Before the key: the enemies within the dive's reach under open sky, on the queen's screen.</summary>
        void QdPreview(RagdollPawn me, PawnRushSkillParams s, HashSet<RagdollPawn> wanted)
        {
            foreach (var e in RagdollPawn.All)
            {
                if (e == null || e == me || !Teams.AreEnemies(e.Team, me.Team) || e.State != PawnState.Active || e.SkillUntargetable) continue;
                if (Flat(e.Hips.position - me.Hips.position).magnitude > s.qdReach) continue;
                if (!RagdollPawn.SkyOver(e.FeetPoint, 8f)) continue;
                wanted.Add(e);
            }
        }

        /// <summary>The sacrifice's judgement comes 0.6 s after the blast (the spec's §10: the host graded it in the blast's own
        /// frame; the reply is seen first).</summary>
        bool QdJudgeLater(UltShow u) => u.skill == PawnRushSkillIds.QueenDescent && u.state is QdFx f && f.sacrificed;

        // ---------------------------------------------------------------- R1030 ③ the queen's own ultimate sounds

        // 사용자 12-09: "퀸 사운드 넣어" (the order's ③). Sword Fight only, as the king's (R1028 ③): ElevenLabs takes
        // (ArtSource/SwordFight/UltCommonSfx/prompts.md round 12, process_board.py; take 1 of each until the user picks) for
        // her launch at the key, the wind while she flies (a loop), each dive's meteor roar (its 1 s is the dive's), its blow,
        // the sacrifice's blast, whoever she strikes, her push-off back up after the hold, and her coming down at the end.
        // Levels by the viewer's side and the distance (UltAudience); Pawn Rush keeps its own.

        // ---------------------------------------------------------------- R1030 ② 다듬기 7: the hologram giant (Sword Fight)
        //
        // 사용자 12-09: "퀸도 마찬가지로 궁극기를 쓰면 킹 처럼 홀로그램 자이언트가 됐다가 돌아오는 대신에 날아다니면서 잔상은
        // 남아 있는 형태로 만들어줘 그에 따른 사운드도 추가해주고". Drawing only (WantGiant: her body, hits, dives and numbers
        // are the same). At the key she flicks between herself and a hologram for 0.15 s, then is all hologram (the king's
        // ChessFight/Skill Holo in her gold; the other side's red on this screen), grown QdHoloGrow times round her own feet
        // (a tenth past it at first), projector motes rising off her feet for 0.9 s. Unlike the king she stays so the whole
        // flight, and as she moves she leaves copies of herself in the hologram's light where she was, fading (one every
        // 0.06 s once she has gone 0.5 m; one every 0.035 s as she dives, in place of her dark afterimages). Once she comes
        // down (QdDown) she shrinks back over 0.55 s and turns solid from the feet up under a bright band, as the king.

        /// <summary>How big her hologram is drawn, how long she takes to turn solid again (s).</summary>
        const float QdHoloGrow = 1.5f, QdHoloSettle = 0.55f;

        Material matQdHolo, matQdHoloFoe, matQdHoloShell, matQdHoloShellFoe, matQdGhost, matQdGhostFoe;
        MaterialPropertyBlock qdGhostProps;

        /// <summary>Her hologram's materials: <paramref name="kind"/> 0 her body, 1 the band's shell as she turns solid, 2 an
        /// afterimage.</summary>
        Material QdHoloMat(bool foe, int kind)
        {
            if (matQdHolo == null)
            {
                var sh = Shader.Find("ChessFight/Skill Holo");
                if (sh == null) sh = Resources.Load<Shader>("PawnRushSkillFx/SkillHolo");
                if (sh == null) return null;
                Material Make(Color c, float fill, float glitch)
                {
                    var m = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    m.SetColor("_Color", HdrA(c, 1.6f));
                    m.SetFloat("_Fill", fill);
                    m.SetFloat("_Glitch", glitch);
                    materials.Add(m);
                    return m;
                }
                matQdHolo = Make(SwordQueenGold, 0.22f, 0.06f);
                matQdHoloFoe = Make(SkillTeamTint.Red(SwordQueenGold), 0.22f, 0.06f);
                matQdHoloShell = Make(SwordQueenPale, 0.06f, 0.03f);
                matQdHoloShellFoe = Make(SkillTeamTint.Red(SwordQueenPale), 0.06f, 0.03f);
                matQdGhost = Make(SwordQueenPale, 0.12f, 0f);
                matQdGhostFoe = Make(SkillTeamTint.Red(SwordQueenPale), 0.12f, 0f);
            }
            return kind switch
            {
                1 => foe ? matQdHoloShellFoe : matQdHoloShell,
                2 => foe ? matQdGhostFoe : matQdGhost,
                _ => foe ? matQdHoloFoe : matQdHolo,
            };
        }

        /// <summary>Her own feet (the giant grows round them, not round the floor far under her).</summary>
        static Vector3 QdFeet(RagdollPawn by) => by.Hips.position - Vector3.up * by.standHeight;

        /// <summary>At the key: the hologram starts (QdHolo draws it each frame) with its flash, its projector motes and its
        /// sounds (the switch on, the hum while she flies).</summary>
        void QdHoloStart(UltShow u, QdFx f)
        {
            var by = u.by;
            if (f == null || by == null) return;
            f.holoAt = Clock;
            f.solidAt = -1f;
            f.nextGhost = Clock + 0.2f;
            f.ghostHave = false;
            Color gold = QdOwn(u, Teal), pale = QdOwn(u, TealPale, true);
            Flare(HeadOf(by) + Vector3.up * 0.5f, pale, 3f, 9f, 0.3f);
            float start = Clock, rise = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (by == null || u.gone || !u.Playing || Clock - start >= 0.9f) return false;
                // Projector motes: rising off a ring at her feet, 45 a second.
                float g = Mathf.Max(1f, GiantScaleOf(by));
                Vector3 feet = QdFeet(by);
                rise += dt * 45f;
                while (rise >= 1f)
                {
                    rise -= 1f;
                    float a = Random.value * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    motes.Emit(feet + d * Random.Range(0.3f, 0.7f) * g + Vector3.up * 0.05f, Vector3.up * Random.Range(1.5f, 3.5f) * g + d * 0.2f,
                        Random.Range(0.025f, 0.05f) * g, Random.Range(0.5f, 0.9f), Tint(Random.value < 0.5f ? pale : gold, Random.value * 0.4f));
                }
                return true;
            }) { tick = UltTick.Show });
            QdSound(QdSnd.Holo, SwordCueLevel(u));
            QdHumLoop(u);
        }

        /// <summary>Each frame (QdStep, every screen): her hologram giant while she flies and its afterimages; once she comes
        /// down, her turning solid again.</summary>
        void QdHolo(UltShow u, QdFx f, float dt)
        {
            var by = u.by;
            if (f.holoAt < 0f || by == null) return;
            bool foe = SwordFoe(by);
            Vector3 feet = QdFeet(by);
            if (QdFlying(u))
            {
                float t = Clock - f.holoAt;
                float swell = t < 0.3f ? Smooth01(t / 0.3f) : 1f - Smooth01((t - 0.3f) / 0.45f);
                bool holo = t >= 0.15f || (Mathf.FloorToInt(t * 40f) & 1) == 0;
                var body = QdHoloMat(foe, 0);
                if (body != null) body.SetFloat("_Glitch", t < 0.3f ? 0.14f : 0.06f);
                WantGiant(by, QdHoloGrow * (1f + 0.1f * swell), 1f / 0.12f, holo ? body : null);
                WantGiantFeet(by, feet);
                QdGhosts(u, f, by, foe, feet);
                return;
            }
            // Down (or the show over): back to her size and solid from the feet up, the hologram over what the band has not
            // reached, motes thrown off the band.
            if (f.solidAt < 0f)
            {
                f.solidAt = Clock;
                if (u.Playing) QdSound(QdSnd.Solid, 0.8f * UltAudience(u, by.Hips.position));
            }
            float k = Mathf.Clamp01((Clock - f.solidAt) / QdHoloSettle);
            if (k >= 1f)
            {
                f.holoAt = -1f;
                return;
            }
            WantGiant(by, Mathf.Lerp(QdHoloGrow, 1f, Smooth01(k)), 1f / 0.12f);
            WantGiantFeet(by, feet);
            var shell = QdHoloMat(foe, 1);
            if (shell == null) return;
            float y = feet.y + KwHoloTall(by) * k;
            shell.SetFloat("_Cut", y);
            shell.SetFloat("_Band", 3f * (1f - 0.5f * k));
            WantOutline(by, shell);
            float g = Mathf.Max(1f, GiantScaleOf(by));
            Vector3 hips = by.Hips.position;
            Color pale = QdOwn(u, TealPale, true);
            f.settleMotes += dt * 50f;
            while (f.settleMotes >= 1f)
            {
                f.settleMotes -= 1f;
                float a = Random.value * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                motes.Emit(new Vector3(hips.x, y, hips.z) + d * 0.45f * g, d * Random.Range(0.6f, 1.4f), Random.Range(0.025f, 0.05f) * g,
                    Random.Range(0.4f, 0.7f), Tint(pale, Random.value * 0.4f));
            }
        }

        /// <summary>Her afterimages while she flies: one every 0.06 s once she has moved 0.5 m from the last (none while she
        /// hangs still, so they never pile up on her), one every 0.035 s as she dives.</summary>
        void QdGhosts(UltShow u, QdFx f, RagdollPawn by, bool foe, Vector3 feet)
        {
            if (Clock < f.nextGhost || Clock - f.holoAt < 0.3f) return;
            bool diving = QdStageOf(by) == RagdollPawn.QdDive;
            Vector3 hips = by.Hips.position;
            if (f.ghostHave && (hips - f.ghostWas).sqrMagnitude < 0.25f) return;
            f.nextGhost = Clock + (diving ? 0.035f : 0.06f);
            f.ghostWas = hips;
            f.ghostHave = true;
            QdGhost(by, foe, feet, diving ? 0.5f : 0.75f);
        }

        /// <summary>One afterimage: her body as it is now, at her hologram's size, in the hologram's light, fading out over
        /// <paramref name="life"/> s where it was left.</summary>
        void QdGhost(RagdollPawn by, bool foe, Vector3 feet, float life)
        {
            var skin = by.skin;
            var mat = QdHoloMat(foe, 2);
            if (skin == null || mat == null || !skin.enabled) return;
            var mesh = new Mesh { name = "Qd afterimage", hideFlags = HideFlags.HideAndDontSave };
            BakeSkin(skin, mesh);
            float s = GiantScaleOf(by);
            Matrix4x4 at = Matrix4x4.Translate(feet) * Matrix4x4.Scale(Vector3.one * s) * Matrix4x4.Translate(-feet)
                * Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            int layer = skin.gameObject.layer;
            uint mask = skin.renderingLayerMask;
            var bounds = new Bounds(feet + Vector3.up * 3f * s, Vector3.one * 8f * s);
            if (qdGhostProps == null) qdGhostProps = new MaterialPropertyBlock();
            anims.Add(new Ongoing((age, dt) =>
            {
                float k = age / life;
                if (k >= 1f || mesh == null) return false;
                // (Graphics.RenderMesh copies the block as it is called, so one block serves them all.)
                qdGhostProps.SetFloat("_Alpha", 0.6f * (1f - k) * (1f - k));
                var rp = new RenderParams(mat)
                {
                    shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                    receiveShadows = false,
                    layer = layer,
                    renderingLayerMask = mask,
                    worldBounds = bounds,
                    matProps = qdGhostProps,
                };
                for (int i = 0; i < mesh.subMeshCount; i++) Graphics.RenderMesh(rp, mesh, i, at);
                return true;
            }, () => { if (mesh != null) Destroy(mesh); }) { tick = UltTick.Show });
        }

        /// <summary>R1030 ② 다듬기 7, every screen while she is a hologram in the air: its hum, looping - 0.22 of the viewer's
        /// level (0.32 as she dives), easing in over 0.3 s and out over 0.5 s once she is down or the show ends.</summary>
        void QdHumLoop(UltShow u)
        {
            QdSndLoad();
            var clip = qdSnd[(int)QdSnd.Hum];
            if (clip == null || u.by == null) return;
            var src = root.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = true;
            src.clip = clip;
            src.volume = 0f;
            src.time = Random.Range(0f, clip.length * 0.9f);
            src.Play();
            float now = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (src == null) return false;
                bool flying = QdFlying(u);
                float want = flying ? (QdStageOf(u.by) == RagdollPawn.QdDive ? 0.32f : 0.22f) * UltAudience(u, u.by.Hips.position) : 0f;
                now = Mathf.MoveTowards(now, want, dt / (want > now ? 0.3f : 0.5f));
                src.volume = Mathf.Clamp01(now * ChessFight.Game.GameSettings.Effects);
                return flying || now > 0.001f;
            }, () => { if (src != null) Destroy(src); }) { tick = UltTick.Real });
        }

        enum QdSnd { Rise, Wind, Dive, Impact, Hit, Lift, Sacrifice, Down, Holo, Hum, Solid }

        static readonly string[] QdSndFiles =
        {
            "QueenUltRise", "QueenUltWind", "QueenUltDive", "QueenUltImpact", "QueenUltHit", "QueenUltLift", "QueenUltSacrifice", "QueenUltDown",
            "QueenUltHolo", "QueenUltHoloHum", "QueenUltSolid",   // (R1030 ② 다듬기 7)
        };

        AudioClip[] qdSnd;

        void QdSndLoad()
        {
            if (qdSnd != null) return;
            qdSnd = new AudioClip[QdSndFiles.Length];
            for (int i = 0; i < qdSnd.Length; i++) qdSnd[i] = Resources.Load<AudioClip>(SwordCueFolder + QdSndFiles[i]);
        }

        /// <summary>Whether <paramref name="clip"/> is one of the queen's own (Sword Fight keeps it, SwordKeepsSound).</summary>
        bool QdSndKeeps(AudioClip clip) => clip != null && qdSnd != null && System.Array.IndexOf(qdSnd, clip) >= 0;

        /// <summary>The queen's own <paramref name="which"/> at <paramref name="level"/> (Sword Fight only).</summary>
        void QdSound(QdSnd which, float level, float pitch = 1f, float delay = 0f)
        {
            if (!SwordLook) return;
            QdSndLoad();
            var clip = qdSnd[(int)which];
            if (clip == null) return;
            UltAudioBuild();
            if (level > 0.001f) UltPlay(clip, level, delay, pitch);
        }

        /// <summary>R1030 ③, every screen while she flies: the wind round her, looping - 0.35 of the viewer's level (louder
        /// as she dives, 0.5), easing in over 0.3 s and out over 0.4 s once she is down or the show ends.</summary>
        void QdWindLoop(UltShow u)
        {
            QdSndLoad();
            var clip = qdSnd[(int)QdSnd.Wind];
            if (clip == null || u.by == null) return;
            var src = root.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = true;
            src.clip = clip;
            src.volume = 0f;
            src.time = Random.Range(0f, clip.length * 0.9f);
            src.Play();
            float now = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (src == null) return false;
                bool flying = QdFlying(u);
                float want = flying ? (QdStageOf(u.by) == RagdollPawn.QdDive ? 0.5f : 0.35f) * UltAudience(u, u.by.Hips.position) : 0f;
                now = Mathf.MoveTowards(now, want, dt / (want > now ? 0.3f : 0.4f));
                src.volume = Mathf.Clamp01(now * ChessFight.Game.GameSettings.Effects);
                return flying || now > 0.001f;
            }, () => { if (src != null) Destroy(src); }) { tick = UltTick.Real });
        }
    }
}
