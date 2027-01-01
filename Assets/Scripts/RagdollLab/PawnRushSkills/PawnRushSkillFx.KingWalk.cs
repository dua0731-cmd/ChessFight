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
    /// 킹 워크 on the screens (JY-skill-lab, 2026-11-22; the rules in RagdollPawn.KingWalk.cs).
    ///
    ///   the king      drawn 1.5x his size (1.8x once the majority walks with him), a fanfare at the key
    ///   the carpet    a red carpet with pale edges unrolling 100 m behind him in 0.7 s, laid the way the host lays it,
    ///                 then following his walk; rolled away at the end
    ///   the train     a teammate on the carpet: a teal ring and a streak while it is pulled in, "합류!" and a chime up
    ///                 the scale for each; four of six: "과반!" and the king grows; one knocked out of it: a grey puff
    ///   the crown     its 0.4 s warning a fan on the floor ahead (red for the other team, teal for his); the shock wave
    ///                 an arc of light running out over the fan, a burst at the king
    ///
    /// R1028, Sword Fight (<see cref="SwordLook"/>): the same beats drawn as the king's F and E are - his gold instead of
    /// the teal (the other side's red on this screen), his own prefabs (Resources/VfxSets/King): the landing seal at his
    /// feet as he starts the walk and again at the majority (E_Land), the block's star at his crown for each shock wave
    /// (F_Block), the counter's gold cut on whoever it throws (F_Hit); the warning fan calmer. R1028: no carpet drawn
    /// (the host still lays it for the train). The sounds and the words are Pawn Rush's still.
    /// 2027-01-01: those prefabs, the fan, the walls of light and the hologram are gone - the board breaks under him instead,
    /// and a crescent and 왕명's crown are his wave (PawnRushSkillFx.UltBreak.King.cs), and the shove breaks the board too (KwBreakShove).
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class KwFx
        {
            public readonly List<Vector3> carpet = new List<Vector3>();
            public GameObject carpetObject;
            public Mesh carpetMesh;
            public float laidAt, endAt = -1f;
            /// <summary>R1028 (Sword Fight): who walks in his train on this screen (the moments' joins and falls), and the
            /// clocks of the road's dust, the train's embers and the march's beat.</summary>
            public readonly HashSet<RagdollPawn> train = new HashSet<RagdollPawn>();
            public float road, embers, beat;
            /// <summary>R1028 (2027-01-01, PawnRushSkillFx.UltBreak.King.cs): when he began to grow and from what size, how hot his
            /// seams are over their usual, his steps, his sword arm, the wave being gathered, the last crown, the sword's scratch
            /// (x, z, m along, when; m below 0: lifted).</summary>
            public float grewAt, grewFrom = 1f, heat, stride, warnAt = -1f, scratchLong;
            public int step, heardSteps;
            public float heardAt = -9f;   // (when a step of his was last heard: KwFootSound)
            public bool thud, armLooked;
            public KwArm arm;
            public KwCrown crown;
            public BreakPart groove;
            public Mesh grooveMesh;
            public readonly List<Vector4> scratch = new List<Vector4>();
        }

        Material matCarpet, matCarpetEdge, matFan;
        Mesh meshFan;

        /// <summary>R1028: the king's gold in Sword Fight (the other side's red on this screen), Pawn Rush's teal there.</summary>
        Color KwOwn(UltShow u, Color teal, bool pale = false) =>
            SwordLook ? SwordSide(u.by, pale ? SwordKingPale : SwordKingGold) : teal;

        void KwCast(UltShow u)
        {
            var f = new KwFx { laidAt = Clock, grewAt = Clock };
            u.state = f;
            var s = Params;
            RagdollPawn.KwLayCarpet(u.castAt, u.castDir, s != null ? s.kwCarpet : 100f, f.carpet);
            // R1028 (Sword Fight, 사용자 "빨간색 카펫 지워주고"): no carpet drawn there - the host still lays it (the train
            // follows it), only its picture is gone; KwStep and KwBuildCarpet do nothing without the mesh.
            if (!SwordLook)
            {
                if (matCarpet == null) matCarpet = LitMaterials.NewLit(new Color(0.58f, 0.04f, 0.07f), 0.35f);
                if (matCarpetEdge == null) matCarpetEdge = LitMaterials.NewLit(new Color(0.95f, 0.9f, 0.82f), 0.5f);
                f.carpetObject = new GameObject("King's carpet");
                f.carpetObject.transform.SetParent(root, false);
                f.carpetMesh = new Mesh { name = "King's carpet", hideFlags = HideFlags.HideAndDontSave };
                f.carpetMesh.MarkDynamic();
                f.carpetObject.AddComponent<MeshFilter>().sharedMesh = f.carpetMesh;
                var mr = f.carpetObject.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { matCarpet, matCarpetEdge };
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // The fanfare: a brass chord climbing (G, C, E, G).
            UltAudioBuild();
            UltPlay(sfxFanfare, 0.9f);
            if (SwordLook && u.by != null) KwSound(KwSnd.Rise, SwordCueLevel(u));   // R1028 ③: his own rise
        }

        void KwStep(UltShow u, float dt, Camera cam)
        {
            if (!(u.state is KwFx f) || u.by == null) return;
            var s = Params;
            bool on = u.Playing && s != null;
            if (on)
            {
                RagdollPawn.KwExtendCarpet(f.carpet, FloorUnder(u.by), s.kwCarpet);
                bool grown = (u.by.PlanNote & RagdollPawn.KwGrown) != 0;
                float want = grown ? s.kwGrowBig : s.kwGrow;
                if (SwordLook)
                {
                    KwBreakWalk(u, f, s, want, dt);   // (PawnRushSkillFx.UltBreak.King.cs)
                    KwSwordTrain(u, f, s, dt);
                }
                else WantGiant(u.by, want, 1f / 0.35f);
            }
            else if (f.endAt < 0f)
            {
                f.endAt = Clock;
                f.arm?.Free();   // (his own sword is back in his hand)
                if (SwordLook && u.by != null && giants.TryGetValue(u.by, out var giant)) giant.rate = 1f / 0.35f;   // (back to his size as ever)
                f.arm = null;
            }
            // The carpet: unrolled in 0.7 s; rolled up again (from its far end) in 0.8 s once it is over.
            float shown = (s != null ? s.kwCarpet : 100f) * Smooth01((Clock - f.laidAt) / 0.7f);
            if (f.endAt >= 0f) shown *= 1f - Smooth01((Clock - f.endAt) / 0.8f);
            KwBuildCarpet(f, shown, s != null ? s.kwHalfWidth : 1.6f);
            if (f.endAt >= 0f && Clock - f.endAt > 0.85f && f.carpetObject != null)
            {
                Destroy(f.carpetObject);
                Destroy(f.carpetMesh);
                f.carpetObject = null;
            }
        }

        /// <summary>The carpet's ribbon (and its two pale edges) along the first <paramref name="length"/> m of it.</summary>
        void KwBuildCarpet(KwFx f, float length, float half)
        {
            if (f.carpetMesh == null) return;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var cloth = new List<int>();
            var edge = new List<int>();
            float run = 0f;
            int count = f.carpet.Count;
            for (int i = 0; i < count && run <= length; i++)
            {
                Vector3 p = f.carpet[i];
                if (i > 0) run += Vector3.Distance(f.carpet[i - 1], p);
                if (run > length && i > 0)
                {
                    float over = run - length, seg = Vector3.Distance(f.carpet[i - 1], p);
                    p = Vector3.Lerp(p, f.carpet[i - 1], seg > 1e-4f ? over / seg : 0f);
                }
                Vector3 a = i + 1 < count ? f.carpet[i + 1] : p, b = i > 0 ? f.carpet[i - 1] : p;
                Vector3 along = Flat(b - a);
                along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.forward;
                // R1211: 6 cm up, its outer edges down on the floor (it was a sheet 3.5 cm up, under a map's own carpet).
                Vector3 side = new Vector3(along.z, 0f, -along.x), up = p + Vector3.up * 0.06f, hem = p + Vector3.up * 0.012f;
                // Five across: the left edge, the cloth's left, its right, the right edge's inside and out.
                v.Add(hem - side * (half + 0.18f));
                v.Add(up - side * half);
                v.Add(up + side * half);
                v.Add(hem + side * (half + 0.18f));
                for (int k = 0; k < 4; k++) n.Add(Vector3.up);
                float w = run / 2.2f;
                uv.Add(new Vector2(0f, w)); uv.Add(new Vector2(0.1f, w)); uv.Add(new Vector2(0.9f, w)); uv.Add(new Vector2(1f, w));
                if (i == 0) continue;
                int c = v.Count - 4, pv = c - 4;
                cloth.AddRange(new[] { pv + 1, c + 1, pv + 2, pv + 2, c + 1, c + 2 });
                edge.AddRange(new[] { pv, c, pv + 1, pv + 1, c, c + 1 });
                edge.AddRange(new[] { pv + 2, c + 2, pv + 3, pv + 3, c + 2, c + 3 });
            }
            f.carpetMesh.Clear();
            if (v.Count < 8) return;
            f.carpetMesh.SetVertices(v);
            f.carpetMesh.SetNormals(n);
            f.carpetMesh.SetUVs(0, uv);
            f.carpetMesh.subMeshCount = 2;
            f.carpetMesh.SetTriangles(cloth, 0);
            f.carpetMesh.SetTriangles(edge, 1);
            f.carpetMesh.RecalculateBounds();
        }

        void DestroyCarpets()
        {
            foreach (var u in ults)
                if (u.state is KwFx f)
                {
                    if (f.carpetObject != null) Destroy(f.carpetObject);
                    if (f.carpetMesh != null) Destroy(f.carpetMesh);
                    KwBreakFree(f);
                }
            if (meshFan != null) Destroy(meshFan);
        }

        /// <summary>
        /// R1028 (Sword Fight; 사용자 "행렬 효과를 더 멋있게 표현 해"), every frame of his walk: with no carpet drawn there,
        /// the road where a teammate joins him is the golden road his steps split (KwBreakStep); everyone in his train gives off a little of his aura
        /// (embers off the body); and the train marches in step - with his heard steps a puff of dust and a few sparks under each
        /// of them and the king at once.
        /// </summary>
        void KwSwordTrain(UltShow u, KwFx f, PawnRushSkillParams s, float dt)
        {
            if (dt <= 0f || f.carpet.Count == 0) return;
            Color hot = SwordSide(u.by, SwordKingPale), deep = SwordSide(u.by, SwordEmber);
            f.train.RemoveWhere(p => p == null || p.State != PawnState.Active);
            if (f.train.Count == 0)
            {
                f.beat = 0f;
                return;
            }
            // Their embers: 14 a second each.
            f.embers += dt * 14f * f.train.Count;
            while (f.embers >= 1f)
            {
                f.embers -= 1f;
                RagdollPawn p = null;
                int pick = Random.Range(0, f.train.Count);
                foreach (var m in f.train) if (pick-- == 0) { p = m; break; }
                if (p == null) continue;
                Vector3 at = p.bodies[(int)AuraParts[Random.Range(0, AuraParts.Length)]].position + Random.insideUnitSphere * 0.2f;
                motes.Emit(at, new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.8f, 2f), Random.Range(-0.25f, 0.25f)),
                    Random.Range(0.03f, 0.06f), Random.Range(0.7f, 1.3f), Tint(Random.value < 0.35f ? hot : deep, Random.value * 0.3f));
            }
            // The march: with every step of his that is heard (KwFootSound, 2027-01-01; it had a clock of its own, and stamped while he stood).
            if (f.beat > 0f) return;
            f.beat = 1f;
            KwStamp(u.by, Mathf.Max(1f, GiantScaleOf(u.by)), hot);
            foreach (var p in f.train) KwStamp(p, 1f, hot);
        }

        /// <summary>One step of the march under <paramref name="p"/>: a puff of dust and a few sparks off the floor.</summary>
        void KwStamp(RagdollPawn p, float g, Color hot)
        {
            if (p == null) return;
            Vector3 feet = FloorUnder(p);
            BreakDust(feet, 5, 0.25f * g, 1.4f * g, Vector3.zero, 0.42f * g);
            SparkBurst(feet + Vector3.up * 0.05f, 3, hot, Vector3.up, 50f, 1f, 3f, 0.4f, 0.03f);
        }

        void KwStateFx(UltShow u, SkillFxEvent e)
        {
            var kf = u.state as KwFx;
            switch (e.count)
            {
                case 1:   // a teammate on the carpet, pulled in
                    if (e.target == null) break;
                    var mate = e.target;
                    float until = Clock + 1.6f;
                    if (SwordLook)
                    {
                        // R1028: embers streaming off them as they are pulled in, and his warm light catching them.
                        Color pale = KwOwn(u, Teal, true), deep = SwordSide(u.by, SwordEmber);
                        anims.Add(new Ongoing((age, dt) =>
                        {
                            if (mate == null || Clock >= until || (kf != null && kf.train.Contains(mate))) return false;
                            if (Random.value < dt * 60f)
                                motes.Emit(ChestOf(mate) + Random.insideUnitSphere * 0.25f, Random.insideUnitSphere * 0.4f + Vector3.up * 0.3f,
                                    Random.Range(0.04f, 0.07f), Random.Range(0.5f, 0.9f), Tint(Random.value < 0.5f ? pale : deep, 0.2f));
                            return true;
                        }) { tick = UltTick.Show });
                        Flare(ChestOf(mate), SwordKeyLight, 1.6f, 5f, 0.5f, () => mate != null ? ChestOf(mate) : Vector3.zero);
                        KwBreakPull(u, kf, mate);   // a split of the road runs out to his feet
                    }
                    if (!SwordLook) anims.Add(new Streak(root, matTrail, HdrA(KwOwn(u, Teal), 2.4f), 0.45f, 0.4f, () => mate != null && Clock < until ? ChestOf(mate) : (Vector3?)null));
                    if (!SwordLook)   // (Sword Fight: no drawn ring - the embers and the light above instead)
                        UltRing(() => mate != null && Clock < until ? FloorUnder(mate) + Vector3.up * 0.1f : (Vector3?)null, KwOwn(u, Teal), 1.2f, () => Clock < until);
                    UltPlay(sfxChime[2], 0.6f);
                    KwSound(KwSnd.Pull, 0.6f * UltAudience(u, ChestOf(mate)));   // R1028 ③
                    break;
                case 2:   // in the train
                    if (e.target == null) break;
                    if (SwordLook)
                    {
                        // R1028: taken into the train - the board splits under their feet, a warm flash, dust and embers;
                        // from now on they carry his embers and march in step (KwSwordTrain).
                        kf?.train.Add(e.target);
                        Vector3 chest = ChestOf(e.target), feet = FloorUnder(e.target);
                        Flare(chest, SwordKeyLight, 2.6f, 6f, 0.35f);
                        BreakStrike(BreakOf(u), feet, 0.9f, 1f, 1f, 1.2f, 1f);
                        BreakDust(feet, 9, 0.3f, 2.4f, Vector3.zero, 0.55f);
                        MoteBurst(feet + Vector3.up * 0.3f, 12, KwOwn(u, Teal, true), 0.6f, 1.6f, 1.2f, 1f, 0.06f);
                    }
                    UltPopWord(HeadOf(e.target) + Vector3.up * 1.1f, "합류!", HdrA(KwOwn(u, Teal), 1.4f), 0.55f, 1f);
                    UltPlay(sfxChime[Mathf.Clamp(Mathf.RoundToInt(e.size) + 2, 0, sfxChime.Length - 1)], 0.8f);
                    KwSound(KwSnd.Join, UltAudience(u, ChestOf(e.target)), 1f + 0.05f * Mathf.Clamp(Mathf.RoundToInt(e.size) - 1, 0, 6));   // R1028 ③: a step higher each
                    break;
                case 3:   // the majority
                {
                    Vector3 at = u.by != null ? HeadOf(u.by) : e.at;
                    Flare(at + Vector3.up, SwordLook ? KwOwn(u, Teal, true) : Color.white, SwordLook ? 3.5f : 5f, 14f, 0.45f);
                    if (!SwordLook) UltSquareWave(Ground(e.at), FamSquare * 0.5f, 14f, 0.8f, KwOwn(u, Teal), 3f);
                    // R1028 (Sword Fight): he grows again, and the board splits wide under him.
                    if (SwordLook && kf != null && u.by != null)
                    {
                        kf.grewAt = Clock;
                        kf.grewFrom = GiantScaleOf(u.by);
                        kf.thud = false;
                        BreakStrike(BreakOf(u), FloorUnder(u.by), 3.4f, 0.9f, 1f, 2f, 2f);
                    }
                    if (SwordLook && kf != null)
                    {
                        // R1028 (행렬): the whole train answers at once - a flash on every one of them, and the march stamps on
                        // this very frame.
                        foreach (var p in kf.train)
                        {
                            if (p == null) continue;
                            Flare(ChestOf(p), SwordKeyLight, 2f, 5f, 0.4f);
                        }
                        kf.beat = 0f;
                    }
                    UltPopWord(at + Vector3.up * 2.5f, "과반!", HdrA(SwordLook ? KwOwn(u, Teal) : GradeColors[0], 1.6f), 1.1f, 1.6f);
                    UltPlay(sfxFanfare, 1f, 0f, 1.12f);
                    KwSound(KwSnd.Majority, UltAudience(u, at));   // R1028 ③
                    HitStop(0.08f);
                    break;
                }
                case 4:   // knocked out of the train
                    if (e.target == null) break;
                    if (SwordLook)
                    {
                        // R1028: his embers go out on them - a few falling and dying.
                        kf?.train.Remove(e.target);
                        SparkBurst(ChestOf(e.target), 14, SwordSide(u.by, SwordEmber), Vector3.down, 70f, 1f, 3f, 0.6f, 0.03f);
                    }
                    if (SwordLook) BreakDust(FloorUnder(e.target), 7, 0.4f, 2f, Vector3.zero, 0.55f);
                    else DustRing(FloorUnder(e.target), 8, 0.4f, 2.5f, new Color(0.6f, 0.6f, 0.62f), 0.6f, 0.6f);
                    UltPopWord(HeadOf(e.target) + Vector3.up * 1f, "떨어짐", new Color(0.75f, 0.75f, 0.78f), 0.45f, 0.9f);
                    UltPlay(sfxOff, 0.6f);
                    KwSound(KwSnd.Fall, 0.6f * UltAudience(u, ChestOf(e.target)));   // R1028 ③
                    break;
            }
        }

        /// <summary>A 30 m fan on the floor ahead for the wave's 0.4 s warning.</summary>
        void KwWarnFx(UltShow u, SkillFxEvent e)
        {
            if (SwordLook)
            {
                KwBreakWarn(u, e);
                KwSound(KwSnd.Gather, 0.8f * UltAudience(u, Ground(e.at)));   // R1028 ③: its peak (0.38 s in, take 2) just before the blast at 0.4 s
                UltPlay(sfxPerfect, 0.6f, 0f, 0.8f);
                return;
            }
            BuildFan();
            float reach = Mathf.Max(5f, e.size), warn = Params != null ? Params.kwWarn : 0.4f;
            bool mine = Viewer == u.by || Viewer != null && u.by != null && !Teams.AreEnemies(Viewer.Team, u.by.Team);
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward;
            Add(new Shape(root, "Kw wave fan", meshFan, matFan)
            {
                life = warn + 0.05f, at = Ground(e.at) + Vector3.up * 0.07f, rotation = Quaternion.LookRotation(dir, Vector3.up), scale = new Vector3(reach, 1f, reach),
                animate = (s, t) =>
                {
                    s.color = mine ? HdrA(Teal, 1.5f) : HdrA(Blood, 1.8f);
                    s.bright = Pop(s.Age, 0.06f) * (0.55f + 0.35f * Mathf.Sin(Clock * 28f));
                },
            });
            if (u.by != null) Flare(HeadOf(u.by) + Vector3.up * 0.6f, TealPale, 1.8f, 4f, warn);
            UltPlay(sfxPerfect, 0.6f, 0f, 0.8f);
        }

        /// <summary>The crown's shock wave: an arc of light running out over the fan, a burst at the king.</summary>
        void KwLineFx(UltShow u, SkillFxEvent e)
        {
            if (SwordLook)
            {
                KwBreakWave(u, e);
                if (!KwSound(KwSnd.Wave, UltAudience(u, Ground(e.at))))   // R1028 ③: his own blast in place of the common boom
                    UltSound(UltSfx.Boom, Ground(e.at) + Vector3.up * 0.09f);
                UltPlay(sfxGrade[1], 0.7f, 0.05f);
                return;
            }
            BuildFan();
            float reach = Mathf.Max(5f, e.size);
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward, at = Ground(e.at) + Vector3.up * 0.09f;
            Add(new Shape(root, "Kw wave", meshFan, matFan)
            {
                life = 0.55f, at = at, rotation = Quaternion.LookRotation(dir, Vector3.up),
                animate = (s, t) =>
                {
                    float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(s.Age / 0.35f), 3f);
                    s.scale = new Vector3(reach * k, 1f, reach * k);
                    s.color = HdrA(Color.Lerp(Color.white, Teal, k), 2.6f);
                    s.bright = 1f - Mathf.Clamp01((s.Age - 0.25f) / 0.3f);
                },
            });
            Vector3 crown = u.by != null ? HeadOf(u.by) + Vector3.up * 0.8f : at + Vector3.up * 3f;
            Flare(crown, Color.white, 4.5f, 12f, 0.35f);
            SparkBurst(crown, 50, TealPale, dir + Vector3.up * 0.3f, 50f, 6f, 15f, 0.6f, 0.05f);
            DustRing(Ground(e.at), 16, 1f, 8f, new Color(0.55f, 0.55f, 0.57f), 0.9f, 0.9f);
            UltSound(UltSfx.Boom, at);
            UltPlay(sfxGrade[1], 0.7f, 0.05f);
            var cam = ViewCamera;
            float near = cam != null ? Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, at) / 35f) : 0.5f;
            Shake(Viewer == u.by ? 0.2f : 0.16f * near, 0.45f);
        }

        void KwStrikeFx(UltShow u, SkillFxEvent e)
        {
            if (e.target == null) return;
            Vector3 at = ChestOf(e.target);
            if (SwordLook) KwBreakImpact(u, e);   // R1028: a real blow (his crown breaking on them, sparks, dust, a smoking flight)
            else
            {
                Flare(at, Blood, 3f, 7f, 0.3f);
                SparkBurst(at, 24, Blood, e.dir + Vector3.up * 0.5f, 60f, 4f, 11f, 0.6f, 0.05f);
            }
            if (!(KwSword(u) && KwSound(KwSnd.Hit, 0.9f * UltAudience(u, at))))   // R1028 ③: his own blow in Sword Fight
                UltSound(UltSfx.Stomp, at, e.count);
            UltScreenStrike(u, e);
        }

        // ---------------------------------------------------------------- R1028 ② 다듬기 5: the wave and its blow, real

        // 사용자 12-08: "충격파 부채꼴을 지금보다 더 멋있고 훨씬 강력해 보이게 해주고 충격파로 맞출 때 상대 날아가는데 그때 빨간
        // 원기둥 빼주고 다른 이펙트 효과를 만들어줘 실사 느낌이 났으면 좋겠어". 2027-01-01: "부채꼴을 칠하지 말고" - the splits of the
        // board, the sword's crescent and the crown in relief instead of the filled fan and the two walls of light
        // (KwBreakWarn, KwBreakWave, KwBreakImpact: PawnRushSkillFx.UltBreak.King.cs). No red light from the sky on whoever it
        // throws (UltBrilliantStrike, UltBrilliantJudge).

        /// <summary>The king's own ultimate drawn in Sword Fight's real look.</summary>
        bool KwSword(UltShow u) => SwordLook && u != null && u.skill == PawnRushSkillIds.KingWalk;

        float KwHalf => (Params != null ? Params.kwWaveHalf : 35f) * Mathf.Deg2Rad;

        // ---------------------------------------------------------------- R1028 ② 다듬기 9: the walk's shove

        // 사용자 12-08: "왕이 가까이 갔을 때 밀릴 때 이펙트가 아무것도 없어서 그냥 밀리는 것 처럼 보여 멋있게 해봐". The walk
        // shoves an enemy in his way aside every 0.2 s while it is there (RagdollPawn.KwShoveAhead); Pawn Rush drew it as a
        // pawn's small ink hit, lost under Sword Fight's night. In Sword Fight the first shove of a meeting is a royal blow
        // and the ones after it (0.2 s apart while he ploughs on) the push going on. 사용자 12-08 (after the blow was drawn
        // with the king's own F and E effects): "킹 스킬을 그대로 쓰지 말고 잉크 같이 물결 같은 걸로 해서 다듬어" - it is
        // drawn in ink instead (design A's kit, SkillInkKit: gold paint, a dark ink edge, white at the heart), as ripples
        // running out from the meeting the way he is pushed.

        readonly Dictionary<RagdollPawn, float> kwShoved = new Dictionary<RagdollPawn, float>();
        readonly List<RagdollPawn> kwShovedOld = new List<RagdollPawn>();
        /// <summary>A shove this soon after the last one on the same piece is the same push going on (s).</summary>
        const float KwShoveAgain = 0.45f;
        /// <summary>2027-01-01: the shove no longer in ink. The user's rule for every ultimate now ("빛으로 그린 고리 · 부채꼴 · 곧은 띠 대신
        /// 갈라진 판 · 칼자국 · 나무 조각 · 연기") came after their own 12-08 word for ink ripples: the board splits the way the piece is driven,
        /// with chips and low dust (KwBreakShove: PawnRushSkillFx.UltBreak.King.cs). True: the ink again, as it was.</summary>
        static readonly bool KwShoveInk = false;

        /// <summary>R1028 (사용자 12-09 "아직도 뿅뿅 소리가 나 킹 궁극기 중 그냥 다가갈 때"): a PawnHit that is the king's walk
        /// shoving one aside in Sword Fight - PawnRushSkillSfx leaves out the pawn's bump for it (one every 0.2 s while he
        /// ploughs on); the first shove has its own sound (KwSnd.Shove).</summary>
        public bool KwSwordShoveOf(SkillFxEvent e) => SwordLook && e.by != null && e.target != null && KwSword(ShowOf(e.by));

        /// <summary>A PawnHit that is the king's walk shoving one aside in Sword Fight: drawn here (true), else false.</summary>
        bool KwSwordShove(SkillFxEvent e)
        {
            if (!SwordLook || e.by == null || e.target == null) return false;
            var u = ShowOf(e.by);
            if (!KwSword(u)) return false;
            var t = e.target;
            Vector3 push = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.right;
            bool going = kwShoved.TryGetValue(t, out float last) && Clock - last < KwShoveAgain;
            kwShoved[t] = Clock;
            if (kwShoved.Count > 12)
            {
                kwShovedOld.Clear();
                foreach (var kv in kwShoved) if (kv.Key == null || Clock - kv.Value > 2f) kwShovedOld.Add(kv.Key);
                foreach (var k in kwShovedOld) kwShoved.Remove(k);
            }
            KwShoveBlow(u, t, push, !going);   // (사용자 12-09 "이펙트도 똑같이 해줘": every push the blow, not a smaller one)
            return true;
        }

        /// <summary>The first shove, in ink ripples: the meeting holds a beat (a hit stop of <see cref="KwShoveStop"/>: the two
        /// of them held on this screen online, the game offline) and he flashes white, then gold (the kit's body flash); a
        /// warm flash of light at the meeting; two standing ink ripples bursting off it and running on after him the push's
        /// way, turned half to this view; three ink ripples opening on the floor one after another from under him and
        /// drifting downstream as they grow, a wake, each two brush strokes of ink over a soft gold glow spreading on the
        /// board with it, like light on water;
        /// design A's C half ring flung the way he flies; five round ink drops, splashing down on the floor ahead of him
        /// as ink splats; an inked ribbon behind his chest as he flies; his feet skidding a furrow of dust and grit; a knock through the
        /// camera, hardest for the two of them, a lighter one for those near. Gold paint with a dark ink edge, the other
        /// side's red on this screen (<see cref="KwInk"/>). 다듬기 9 이어서: first the king's own F counter crescent and E
        /// landing hit; 사용자 "킹 스킬을 그대로 쓰지 말고 잉크 같이 물결 같은 걸로 해서 다듬어" - ink ripples now, none of the
        /// king's skill effects. 사용자 "오케이 이걸 그래픽 좋게 해": the glow under the ripples, the ripples as brush strokes
        /// not perfect circles, the splats. (Bent air was tried first, Skill Shock's floor ring under each ripple and a
        /// SkillAir rush: both look up the opaque picture, which has none of the night's light pools - the key light's
        /// warm pool round the king - so each ripple laid a dark disc over the floor.)</summary>
        /// R1028 (사용자 12-09 "그냥 계속 때리기 넣어주면 안돼?" then "이펙트도 똑같이 해줘"): every push while he ploughs on
        /// (0.2 s apart) is this blow again; only <paramref name="first"/> holds the hit stop (five frames of every twelve would
        /// stutter), and the ones after it sound a little softer and off pitch, and knock the camera half as hard.
        void KwShoveBlow(UltShow u, RagdollPawn t, Vector3 push, bool first = true)
        {
            var by = u.by;
            Vector3 chest = ChestOf(t), feet = FloorUnder(t);
            var ink = KwInk(u);
            Color gold = ink.main;
            float g = Mathf.Max(1f, GiantScaleOf(t));
            Vector3 contact = chest - push * 0.3f * g;
            if (first) HitStop(KwShoveStop);   // the king and him: PawnHit's stopBy / stopTarget
            if (first) KwSound(KwSnd.Shove, 0.8f * UltAudience(u, contact));   // R1028 ③
            else KwSound(KwSnd.Shove, 0.6f * UltAudience(u, contact), Random.Range(0.9f, 1.08f));
            if (first || KwShoveInk) kit.FlashBody(t, ink.main);   // (the pushes after it: his cracks heat again, KwHurtBlow - the flat flash hid them)
            Flare(contact, ink.light, 5f, 8f, 0.2f);
            if (KwShoveInk) KwShoveInkDraw(t, push, ink, contact, feet, g);
            else KwBreakShove(u, t, push, contact, g, first);
            KwShoveSkid(t, push, g, 0.5f, gold);
            var me = Viewer;
            if (me != null)
            {
                float knock = first ? 1f : 0.5f;
                if (me == t || me == by) Shake((me == t ? 0.18f : 0.1f) * knock, 0.22f);
                else
                {
                    float d = Vector3.Distance(me.Hips.position, contact);
                    if (d < 14f) Shake(0.06f * knock * (1f - d / 14f), 0.18f);
                }
            }
        }

        /// <summary>The shove in ink (12-08), kept behind <see cref="KwShoveInk"/>.</summary>
        void KwShoveInkDraw(RagdollPawn t, Vector3 push, Kit.Palette ink, Vector3 contact, Vector3 feet, float g)
        {
            // Standing ripples: rings of ink bursting off the meeting and running on after him.
            KwInkWave(contact, push, ink, 1.1f * g, 1.3f * g, 0f, 0.26f);
            KwInkWave(contact, push, ink, 1.7f * g, 2.2f * g, 3f * Frame, 0.32f);
            // Ripples on the floor, a wake opening from under him one after another.
            Vector3 floor = Ground(feet - push * 0.3f * g) + Vector3.up * 0.03f;
            for (int i = 0; i < 3; i++)
                KwInkRipple(floor, push, ink, (1.5f + 0.95f * i) * g, i * 3f * Frame, 0.4f + 0.06f * i, (0.26f - 0.05f * i) * g, i == 2 ? 0.6f : 1f);
            kit.HalfRing(contact, push, ink, 1.2f * g, 0.22f * g, 0f, ink.light);
            kit.Drops(contact, push + Vector3.up * 0.35f, ink, 5, 9f);
            KwInkSplats(Ground(feet), push, ink, g);
            float until = Clock + 0.4f;
            InkTrail(() => t != null && Clock < until ? ChestOf(t) : (Vector3?)null, ink, 0.22f, 0.3f * g, ink.light);
        }

        /// <summary>How long the meeting holds (s): five frames.</summary>
        const float KwShoveStop = 5f / 60f;
        /// <summary>The ink's edge: a warm near-black.</summary>
        static readonly Color KwInkEdge = new Color(0.1f, 0.06f, 0.03f);

        /// <summary>The shove's ink: the king's gold paint, pale at its heart, ember deep, a dark edge; red on this screen if
        /// the king is the other side's.</summary>
        Kit.Palette KwInk(UltShow u) => new Kit.Palette
        {
            main = SwordSide(u.by, SwordKingGold),
            light = SwordSide(u.by, SwordKingPale),
            deep = SwordSide(u.by, SwordEmber),
            ink = KwInkEdge,
        };

        /// <summary>One ink ripple on the floor after <paramref name="delay"/>: a ring opening from <paramref name="at"/> to
        /// <paramref name="reach"/>, its centre drifting downstream as it grows (a wake), drawn as two brush strokes of ink (a
        /// long one and a short thinner one just inside it from a random turn, both turning a little as it opens: never a
        /// perfect circle), its band thinning from <paramref name="band"/>, white at its heart for its first frames, then
        /// fading out. Under it, while <paramref name="glow"/> is above 0, a soft ring of the ink's light spreads on the board
        /// with it (added light, the effects' ring glow), like light on water.</summary>
        void KwInkRipple(Vector3 at, Vector3 push, Kit.Palette p, float reach, float delay, float life, float band, float glow)
        {
            var strokes = new[] { new Kit.Tile(kit, "Kw ink ripple"), new Kit.Tile(kit, "Kw ink ripple") };
            float first = Random.Range(0.58f, 0.72f), second = Random.Range(0.2f, 0.3f);
            float turn = Random.Range(0f, 360f), turn2 = turn + first * 360f + Random.Range(18f, 40f);
            float thin = Random.Range(0.5f, 0.7f), inset = Random.Range(0.92f, 0.96f), drift = Random.Range(-25f, 25f);
            if (glow > 0f)
            {
                // The ring glow's bright line sits at 0.43 of its quad: the quad 2.33 times the ripple's radius.
                Add(new Shape(root, "Kw ripple glow", meshQuad, matRing)
                {
                    life = delay + life, at = at, rotation = Quaternion.Euler(90f, 0f, 0f),
                    animate = (s, kk) =>
                    {
                        float a = s.Age - delay;
                        if (a < 0f) { s.bright = 0f; return; }
                        float k = Mathf.Clamp01(a / life), e = Kit.EaseOut(k);
                        float r = Mathf.Lerp(0.25f, reach, e) * 1.04f;
                        s.at = at + push * (0.45f * reach * e) + Vector3.up * 0.01f;
                        s.scale = new Vector3(2.33f * r, 2.33f * r, 1f);
                        s.color = HdrA(Color.Lerp(p.light, p.main, Mathf.Clamp01(k * 2f)), 1.6f * glow);
                        s.bright = Mathf.Clamp01(a / (2f * Frame)) * (1f - k) * (1f - 0.5f * k);
                    },
                });
            }
            var f = kit.Run(delay + life, (fx, d) =>
            {
                float a = fx.age - delay;
                if (a < 0f)
                {
                    strokes[0].Hide();
                    strokes[1].Hide();
                    return true;
                }
                float k = Mathf.Clamp01(a / life), e = Kit.EaseOut(k);
                float r = Mathf.Lerp(0.25f, reach, e);
                Vector3 c = at + push * (0.45f * reach * e);
                float fade = 1f - Mathf.Clamp01((k - 0.5f) / 0.5f);
                float w = Mathf.Lerp(band, band * 0.3f, k);
                for (int i = 0; i < 2; i++)
                {
                    var s = strokes[i];
                    float ri = i == 0 ? r : r * inset, wi = i == 0 ? w : w * thin;
                    Vector3 along = Quaternion.AngleAxis((i == 0 ? turn : turn2) + drift * e, Vector3.up) * push;
                    s.Floor(c, along, Vector2.one * (2f * ri));
                    s.thick = 0f;
                    s.shadow = 0f;
                    s.shape = 1f;
                    s.inner = Mathf.Clamp01(1f - wi / Mathf.Max(0.05f, ri));
                    s.fill = Kit.A(Color.Lerp(p.light, p.main, Mathf.Clamp01(k * 3f)), 1f);
                    s.metal = 0f;
                    s.core = Kit.A(Color.white, 1f - Mathf.Clamp01(k * 4f));
                    s.coreWidth = Mathf.Min(0.03f, wi * 0.3f);
                    s.ink = Kit.A(p.ink, 1f);
                    s.inkWidth = 0.025f;
                    s.rim = Color.clear;
                    s.stripe = Color.clear;
                    s.arc = i == 0 ? first : second;
                    s.fade = fade;
                    s.Apply();
                }
                return true;
            });
            f.tiles.Add(strokes[0]);
            f.tiles.Add(strokes[1]);
        }

        /// <summary>The drops splashing down ahead of him: five ink splats on the floor 0.9-2.8 m on along the push (a little
        /// to either side), each landing when a drop flying out at about 9 m/s would, popping out long the way it came, then
        /// fading in half a second.</summary>
        void KwInkSplats(Vector3 floor, Vector3 push, Kit.Palette p, float g)
        {
            Vector3 side = Vector3.Cross(Vector3.up, push).normalized;
            for (int i = 0; i < 5; i++)
            {
                float dist = Random.Range(0.9f, 2.8f) * g;
                Vector3 spot = Ground(floor + push * dist + side * (Random.Range(-0.7f, 0.7f) * g)) + Vector3.up * 0.025f;
                float size = Random.Range(0.16f, 0.32f) * g, land = dist / (9f * g) + 0.04f;
                Vector3 way = Quaternion.AngleAxis(Random.Range(-15f, 15f), Vector3.up) * push;
                var s = new Kit.Tile(kit, "Kw ink splat");
                var f = kit.Run(land + 0.55f, (fx, d) =>
                {
                    float a = fx.age - land;
                    if (a < 0f)
                    {
                        s.Hide();
                        return true;
                    }
                    float sz = size * Kit.Pop(a, 1.25f, 0.3f);
                    s.Floor(spot, way, new Vector2(sz, sz * 1.6f));
                    s.thick = 0f;
                    s.shadow = 0f;
                    s.shape = 1f;
                    s.inner = 0f;
                    s.fill = Kit.A(Color.Lerp(Color.white, p.main, Mathf.Clamp01(a / (3f * Frame))), 1f);
                    s.metal = 0f;
                    s.core = Color.clear;
                    s.ink = Kit.A(p.ink, 1f);
                    s.inkWidth = 0.02f;
                    s.rim = Color.clear;
                    s.stripe = Color.clear;
                    s.arc = 1f;
                    s.fade = 1f - Mathf.Clamp01((a - 0.25f) / 0.3f);
                    s.Apply();
                    return true;
                });
                f.tiles.Add(s);
            }
        }

        /// <summary>One ink ripple standing in the air after <paramref name="delay"/>: a ring facing the push (turned half to
        /// this view, so it is never a line edge-on) bursting from the meeting to <paramref name="radius"/> while it runs
        /// <paramref name="travel"/> on the push's way, its band thinning, white at its heart at first, then eaten round.</summary>
        void KwInkWave(Vector3 at, Vector3 push, Kit.Palette p, float radius, float travel, float delay, float life)
        {
            var ring = new Kit.Tile(kit, "Kw ink wave");
            var f = kit.Run(delay + life, (fx, d) =>
            {
                float a = fx.age - delay;
                if (a < 0f) { ring.Hide(); return true; }
                float k = Mathf.Clamp01(a / life), e = Kit.EaseOut(k);
                Vector3 c = at + push * (travel * e), n = push, toEye = kit.Eye - c;
                if (toEye.sqrMagnitude > 1e-4f)
                {
                    if (Vector3.Dot(n, toEye) < 0f) n = -n;
                    n = (n + toEye.normalized).normalized;
                }
                float r = Mathf.Lerp(0.3f, radius, e);
                ring.Facing(c, n, Vector2.one * (2f * r));
                ring.thick = 0f;
                ring.shadow = 0f;
                ring.shape = 1f;
                float w = Mathf.Lerp(0.22f, 0.05f, k);
                ring.inner = Mathf.Clamp01(1f - w / Mathf.Max(0.05f, r));
                ring.fill = Kit.A(p.main, 1f);
                ring.metal = 0f;
                ring.core = Kit.A(Color.white, 1f - Mathf.Clamp01(k * 3f));
                ring.coreWidth = Mathf.Min(0.035f, w * 0.3f);
                ring.ink = Kit.A(p.ink, 1f);
                ring.inkWidth = 0.03f;
                ring.rim = Color.clear;
                ring.stripe = Color.clear;
                ring.arc = k < 0.5f ? 1f : 1f - (k - 0.5f) / 0.5f;   // eaten round from its start
                ring.fade = 1f;
                ring.Apply();
                return true;
            });
            f.tiles.Add(ring);
        }

        /// <summary>While the shoved piece slides (up to <paramref name="seconds"/>): dust spat out low behind its feet the
        /// way it goes and grit sparking off the floor, thinning with its speed.</summary>
        void KwShoveSkid(RagdollPawn t, Vector3 push, float g, float seconds, Color gold)
        {
            float puffs = 0f, grit = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (t == null || age >= seconds) return false;
                var body = t.bodies[0];
                Vector3 v = body != null ? Flat(body.linearVelocity) : Vector3.zero;
                float k = Mathf.Clamp01(v.magnitude / 4f) * (1f - age / seconds);
                if (k <= 0.02f) return age < 0.1f;
                Vector3 feet = FloorUnder(t), way = v.sqrMagnitude > 1e-3f ? v.normalized : push;
                puffs += dt * 55f * k;
                while (puffs >= 1f)
                {
                    puffs -= 1f;
                    Vector3 side = Vector3.Cross(Vector3.up, way) * Random.Range(-0.25f, 0.25f) * g;
                    smoke.Emit(feet + side + Vector3.up * 0.06f, -way * Random.Range(0.3f, 1.2f) + Vector3.up * Random.Range(0.2f, 0.7f),
                        Random.Range(0.25f, 0.5f) * g, Random.Range(0.5f, 0.9f), (Color32)Color.Lerp(SwordDust, Color.white, Random.value * 0.2f), Random.Range(-60f, 60f));
                }
                grit += dt * 90f * k;
                while (grit >= 1f)
                {
                    grit -= 1f;
                    sparks.Emit(feet + Random.insideUnitSphere * 0.15f * g + Vector3.up * 0.05f, -way * Random.Range(2f, 5f) + Vector3.up * Random.Range(0.5f, 2f),
                        Random.Range(0.03f, 0.055f) * g, Random.Range(0.2f, 0.4f), Tint(gold, Random.value * 0.4f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

        // R1028 ② 다듬기 6's hologram ("홀로그램 거인") is gone (2027-01-01, 사용자 "홀로그램을 없애고 상아 몸 그대로 커지게"): his own
        // body grows and the light is only in its seams (KwBreakWalk, BreakSeams: PawnRushSkillFx.UltBreak.King.cs).

        /// <summary>A giant's drawn height now (with the outline's 6 %, a hair over).</summary>
        float KwHoloTall(RagdollPawn by) => Mathf.Max(1f, GiantBaseHeight(by)) * GiantScaleOf(by) * 1.08f;

        /// <summary>A flat fan of radius 1 over ±kwWaveHalf about +Z, brighter towards its rim (the wave and its warning).</summary>
        void BuildFan()
        {
            if (meshFan != null) return;
            float half = (Params != null ? Params.kwWaveHalf : 35f) * Mathf.Deg2Rad;
            const int Segs = 24, Rings = 4;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var tri = new List<int>();
            for (int r = 0; r <= Rings; r++)
            {
                float rad = r / (float)Rings;
                for (int i = 0; i <= Segs; i++)
                {
                    float a = Mathf.Lerp(-half, half, i / (float)Segs);
                    v.Add(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * rad);
                    float edge = Mathf.Max(Mathf.Pow(rad, 3f), Mathf.Abs(i / (float)Segs - 0.5f) > 0.47f ? 0.8f : 0f);
                    c.Add(new Color(1f, 1f, 1f, 0.12f + 0.88f * edge));
                }
            }
            for (int r = 0; r < Rings; r++)
                for (int i = 0; i < Segs; i++)
                {
                    int a = r * (Segs + 1) + i, b = a + Segs + 1;
                    tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            meshFan = new Mesh { name = "Ult fan", hideFlags = HideFlags.HideAndDontSave };
            meshFan.SetVertices(v);
            meshFan.SetColors(c);
            meshFan.SetTriangles(tri, 0);
            meshFan.RecalculateNormals();
            meshFan.RecalculateBounds();
            if (matFan == null)
            {
                matFan = Glow(Texture2D.whiteTexture, opacity: 0.25f);
                matFan.SetFloat("_Cull", 0f);
            }
        }

        string KwHint(UltShow u)
        {
            if (u.by == null) return null;
            int waves = u.by.PlanNote & RagdollPawn.KwWavesMask;
            return waves > 0 ? "이동 키로 행진 (카펫에 선 우리 편은 행렬로), 좌클릭으로 왕관 충격파" : "이동 키로 행진 (카펫에 선 우리 편은 행렬로)";
        }

        string KwLine(UltShow u)
        {
            if (u.by == null) return "";
            int train = (u.by.PlanNote >> RagdollPawn.KwTrainShift) & RagdollPawn.KwTrainMask, waves = u.by.PlanNote & RagdollPawn.KwWavesMask;
            bool grown = (u.by.PlanNote & RagdollPawn.KwGrown) != 0;
            return $"행렬 {train + 1}명{(grown ? " (과반!)" : "")}, 충격파 {waves}번, 날린 적 {u.struckSet.Count}";
        }

        string KwWarning(UltShow u, RagdollPawn me)
        {
            if (u.by == null || me == null) return null;
            Vector3 d = Flat(me.Hips.position - u.by.Hips.position);
            return d.magnitude < 6f && Vector3.Dot(d, Flat(u.by.PlanDir)) > 0f ? "커진 킹이 걸어와요. 비켜요!" : null;
        }

        // ---------------------------------------------------------------- R1028 ③ the king's own ultimate sounds

        // 사용자 12-08: "이제 킹 개인 사운드 적용 시키자" (the order's ③, after the common sounds). Sword Fight only: the walk's
        // beats, quiet since Pawn Rush's code-made sounds went off there (⑦), get ElevenLabs ones (ArtSource/SwordFight/
        // UltCommonSfx/prompts.md round 9, process_board.py; take 1 of each until the user picks): his rise as a hologram
        // giant at the key, a teammate pulled in, one taken into the train (a step higher for each), his steps and the train's, the
        // majority, one knocked out, the wave's gathering and its blast, the blow on whoever it throws, and the walk's shove.
        // At the levels Pawn Rush's had, by the viewer's side and the distance (UltAudience).

        enum KwSnd { Rise, Pull, Join, Step, Majority, Fall, Gather, Wave, Hit, Shove, Step2, Troop, Land }

        static readonly string[] KwSndFiles =
        {
            "KingUltRise", "KingUltPull", "KingUltJoin", "KingUltStep", "KingUltMajority",
            "KingUltFall", "KingUltGather", "KingUltWave", "KingUltHit", "KingUltShove",
            "KingUltStep2", "KingUltTroop", "KingUltLand",
        };

        // 2027-01-01 (사용자: 발소리는 3번 왕의 전쟁북, 합류는 2번 황금 왕의 걸음; ArtSource/SwordFight/KingStepSfx): his steps were silent when he
        // walked alone. He takes about four a second: every other one is heard, left and right by turns; whoever walks with him
        // stamps on that same step, louder for each. They stop when he stops. KingUltMarch is not played any more.
        const float KwStepGap = 0.30f;

        /// <summary>A step of his that splits the board, heard: the war drum, and his train's stamp on it.</summary>
        void KwFootSound(UltShow u, KwFx f, Vector3 foot)
        {
            if (Clock - f.heardAt < KwStepGap) return;
            f.heardAt = Clock;
            f.beat = 0f;   // (the train's dust on the same step, KwSwordTrain)
            int n = f.heardSteps++, with = f.train.Count;
            bool grown = u.by != null && (u.by.PlanNote & RagdollPawn.KwGrown) != 0;
            float heard = UltAudience(u, foot), pitch = (n & 3) == 0 ? 1f : (n & 3) == 1 ? 0.97f : (n & 3) == 2 ? 1.03f : 0.99f;
            KwSound((n & 1) == 0 ? KwSnd.Step : KwSnd.Step2, (grown ? 1f : 0.91f) * heard, grown ? pitch / 1.06f : pitch);
            if (with > 0) KwSound(KwSnd.Troop, Mathf.Min(1f, 0.71f + 0.145f * (with - 1)) * heard, n % 3 == 0 ? 1f : n % 3 == 1 ? 1.04f : 0.97f, 0.01f);
        }

        AudioClip[] kwSnd;

        void KwSndLoad()
        {
            if (kwSnd != null) return;
            kwSnd = new AudioClip[KwSndFiles.Length];
            for (int i = 0; i < kwSnd.Length; i++) kwSnd[i] = Resources.Load<AudioClip>(SwordCueFolder + KwSndFiles[i]);
        }

        /// <summary>Whether <paramref name="clip"/> is one of the king's own (Sword Fight keeps it, SwordKeepsSound).</summary>
        bool KwSndKeeps(AudioClip clip) => clip != null && kwSnd != null && System.Array.IndexOf(kwSnd, clip) >= 0;

        /// <summary>The king's own <paramref name="which"/> at <paramref name="level"/> (Sword Fight only); false when it is
        /// not there (the caller may fall back).</summary>
        bool KwSound(KwSnd which, float level, float pitch = 1f, float delay = 0f)
        {
            if (!SwordLook) return false;
            KwSndLoad();
            var clip = kwSnd[(int)which];
            if (clip == null) return false;
            UltAudioBuild();
            if (level > 0.001f) UltPlay(clip, level, delay, pitch);
            return true;
        }
    }
}
