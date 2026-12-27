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
            /// <summary>R1028 ② 다듬기 6: when his hologram began (Clock; below 0: none).</summary>
            public float holoAt = -1f;
        }

        Material matCarpet, matCarpetEdge, matFan;
        Mesh meshFan;

        /// <summary>R1028: the king's gold in Sword Fight (the other side's red on this screen), Pawn Rush's teal there.</summary>
        Color KwOwn(UltShow u, Color teal, bool pale = false) =>
            SwordLook ? SwordSide(u.by, pale ? SwordKingPale : SwordKingGold) : teal;

        void KwCast(UltShow u)
        {
            var f = new KwFx { laidAt = Clock };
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
            // R1028 (Sword Fight): the king's landing seal under him as he starts the walk (his E's E_Land).
            if (SwordLook && u.by != null) SwordVfx(u.by, "King", "E_Land", Ground(u.castAt), u.castDir);
            if (SwordLook) KwHoloStart(u, f);   // R1028 ② 다듬기 6: he grows as a hologram giant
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
                if (!(SwordLook && f.holoAt >= 0f && KwHolo(u, f, want))) WantGiant(u.by, want, 1f / 0.35f);
                if (SwordLook) KwSwordTrain(u, f, s, dt);
            }
            else if (f.endAt < 0f) f.endAt = Clock;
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
                }
            if (meshFan != null) Destroy(meshFan);
            if (meshArc != null) Destroy(meshArc);
        }

        /// <summary>
        /// R1028 (Sword Fight; 사용자 "행렬 효과를 더 멋있게 표현 해"), every frame of his walk: with no carpet drawn there,
        /// the road where a teammate joins him is gold dust hanging low over the floor along his path behind him (one gap
        /// back to where a full train would reach, thicker near him); everyone in his train gives off a little of his aura
        /// (embers off the body); and the train marches in step - every 0.5 s a puff of dust and a few sparks under each
        /// of them and the king at once.
        /// </summary>
        void KwSwordTrain(UltShow u, KwFx f, PawnRushSkillParams s, float dt)
        {
            if (dt <= 0f || f.carpet.Count == 0) return;
            Color hot = SwordSide(u.by, SwordKingPale), gold = SwordSide(u.by, SwordKingGold), deep = SwordSide(u.by, SwordEmber);
            float half = s.kwHalfWidth, gap = s.kwGap, reach = gap * 7f;
            // The road: 30 motes a second.
            f.road += dt * 30f;
            while (f.road >= 1f)
            {
                f.road -= 1f;
                float along = gap * 0.5f + Mathf.Pow(Random.value, 1.6f) * reach;
                Vector3 p = RagdollPawn.KwCarpetPoint(f.carpet, along), next = RagdollPawn.KwCarpetPoint(f.carpet, along + 0.5f);
                Vector3 way = Flat(next - p);
                way = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.forward;
                Vector3 side = new Vector3(way.z, 0f, -way.x);
                p += side * Random.Range(-half, half) + Vector3.up * Random.Range(0.05f, 0.6f);
                motes.Emit(p, new Vector3(Random.Range(-0.1f, 0.1f), -Random.Range(0.05f, 0.25f), Random.Range(-0.1f, 0.1f)),
                    Random.Range(0.03f, 0.06f), Random.Range(0.9f, 1.6f), Tint(Random.value < 0.4f ? hot : gold, Random.value * 0.3f));
            }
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
            // The march.
            f.beat -= dt;
            if (f.beat > 0f) return;
            f.beat = 0.5f;
            KwStamp(u.by, Mathf.Max(1f, GiantScaleOf(u.by)), hot);
            foreach (var p in f.train) KwStamp(p, 1f, hot);
            KwSound(KwSnd.March, 0.35f * UltAudience(u, FloorUnder(u.by)), Random.Range(0.96f, 1.04f));   // R1028 ③: quiet under it all
        }

        /// <summary>One step of the march under <paramref name="p"/>: a puff of dust and a few sparks off the floor.</summary>
        void KwStamp(RagdollPawn p, float g, Color hot)
        {
            if (p == null) return;
            Vector3 feet = FloorUnder(p);
            DustRing(feet, 6, 0.2f * g, 1.6f * g, SwordDust, 0.45f * g, 0.6f);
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
                    }
                    anims.Add(new Streak(root, matTrail, HdrA(KwOwn(u, Teal), SwordLook ? 1.6f : 2.4f), 0.45f, 0.4f, () => mate != null && Clock < until ? ChestOf(mate) : (Vector3?)null));
                    if (!SwordLook)   // (Sword Fight: no drawn ring - the embers and the light above instead)
                        UltRing(() => mate != null && Clock < until ? FloorUnder(mate) + Vector3.up * 0.1f : (Vector3?)null, KwOwn(u, Teal), 1.2f, () => Clock < until);
                    UltPlay(sfxChime[2], 0.6f);
                    KwSound(KwSnd.Pull, 0.6f * UltAudience(u, ChestOf(mate)));   // R1028 ③
                    break;
                case 2:   // in the train
                    if (e.target == null) break;
                    if (SwordLook)
                    {
                        // R1028: taken into the train - the king's block star on their chest, a warm flash, dust and
                        // embers round their feet; from now on they carry his embers and march in step (KwSwordTrain).
                        kf?.train.Add(e.target);
                        Vector3 chest = ChestOf(e.target), feet = FloorUnder(e.target);
                        SwordVfx(u.by, "King", "F_Block", chest, u.by != null ? ChestOf(u.by) - chest : Vector3.forward);
                        Flare(chest, SwordKeyLight, 2.6f, 6f, 0.35f);
                        DustRing(feet, 10, 0.3f, 3f, SwordDust, 0.6f, 0.8f);
                        MoteBurst(feet + Vector3.up * 0.3f, 12, KwOwn(u, Teal, true), 0.6f, 1.6f, 1.2f, 1f, 0.06f);
                    }
                    UltPopWord(HeadOf(e.target) + Vector3.up * 1.1f, "합류!", HdrA(KwOwn(u, Teal), 1.4f), 0.55f, 1f);
                    UltPlay(sfxChime[Mathf.Clamp(Mathf.RoundToInt(e.size) + 2, 0, sfxChime.Length - 1)], 0.8f);
                    KwSound(KwSnd.Join, 0.8f * UltAudience(u, ChestOf(e.target)), 1f + 0.04f * Mathf.Clamp(Mathf.RoundToInt(e.size) - 1, 0, 6));   // R1028 ③: a step higher each
                    break;
                case 3:   // the majority
                {
                    Vector3 at = u.by != null ? HeadOf(u.by) : e.at;
                    Flare(at + Vector3.up, SwordLook ? KwOwn(u, Teal, true) : Color.white, SwordLook ? 3.5f : 5f, 14f, 0.45f);
                    UltSquareWave(Ground(e.at), FamSquare * 0.5f, 14f, 0.8f, KwOwn(u, Teal), SwordLook ? 2f : 3f);
                    // R1028 (Sword Fight): his landing seal again under him as he grows.
                    if (SwordLook && u.by != null) SwordVfx(u.by, "King", "E_Land", FloorUnder(u.by), u.by.Facing);
                    if (SwordLook) KwHoloStart(u, kf);   // (② 다듬기 6: the hologram again as he grows more)
                    if (SwordLook && kf != null)
                    {
                        // R1028 (행렬): the whole train answers at once - a star and a flash on every one of them, and
                        // the march stamps on this very frame.
                        foreach (var p in kf.train)
                        {
                            if (p == null) continue;
                            SwordVfx(u.by, "King", "F_Block", ChestOf(p), u.by != null ? u.by.Facing : Vector3.forward);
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
                    DustRing(FloorUnder(e.target), 8, 0.4f, 2.5f, new Color(0.6f, 0.6f, 0.62f), 0.6f, 0.6f);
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
                KwSwordWarn(u, e);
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
                KwSwordWave(u, e);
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
            if (SwordLook) KwSwordImpact(u, e);   // R1028: a real blow (his cut, air, sparks, dust, a smoking flight)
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
        // 원기둥 빼주고 다른 이펙트 효과를 만들어줘 실사 느낌이 났으면 좋겠어". Sword Fight only: the warning gathers (air and
        // dust drawn back to the king, light to his crown, the floor trembling), the blow is a shock front - two walls of light
        // over the fan's arc, a wall of dust rolling out with it, sparks skimming the floor ahead, a light running with it, his
        // E landing slam under him - and whoever it throws takes a real blow: a white flash, a shell of shoved air, sparks and
        // dust blown off them on the wave's way, then smoke, embers and a gold streak behind them while they fly. No red
        // light from the sky on them (UltBrilliantStrike, UltBrilliantJudge).

        Mesh meshArc;
        Material matArc, matShell;

        /// <summary>The king's own ultimate drawn in Sword Fight's real look.</summary>
        bool KwSword(UltShow u) => SwordLook && u != null && u.skill == PawnRushSkillIds.KingWalk;

        float KwHalf => (Params != null ? Params.kwWaveHalf : 35f) * Mathf.Deg2Rad;

        /// <summary>The wave's warning (kwWarn, 0.4 s): the fan filling with his gold and flickering faster as the blow
        /// gathers; dust off the fan's floor drawn back to him and a ring of dust sucked in round his feet; motes of light
        /// pulled into his crown, a light there growing; the floor trembling.</summary>
        void KwSwordWarn(UltShow u, SkillFxEvent e)
        {
            BuildFan();
            float reach = Mathf.Max(5f, e.size), warn = Params != null ? Params.kwWarn : 0.4f, half = KwHalf;
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward, at = Ground(e.at);
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var by = u.by;
            float g = by != null ? Mathf.Max(1f, GiantScaleOf(by)) : 1f;
            Color gold = KwOwn(u, Teal), pale = KwOwn(u, TealPale, true);
            Add(new Shape(root, "Kw wave fan", meshFan, matFan)
            {
                life = warn + 0.05f, at = at + Vector3.up * 0.07f, rotation = rot, scale = new Vector3(reach, 1f, reach),
                animate = (s, t) =>
                {
                    float c = Mathf.Clamp01(s.Age / warn);
                    s.color = HdrA(Color.Lerp(gold, pale, c * c), 1.2f + 1.4f * c);
                    s.bright = Pop(s.Age, 0.05f) * (0.25f + 0.7f * c * c) * (0.82f + 0.18f * Mathf.Sin(Clock * (20f + 50f * c)));
                },
            });
            float dust = 0f, glints = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= warn) return false;
                float c = age / warn;
                Vector3 feet = by != null ? FloorUnder(by) : at;
                Vector3 crown = by != null ? HeadOf(by) + Vector3.up * 0.8f * g : at + Vector3.up * 3f;
                dust += dt * 45f * g;
                while (dust >= 1f)
                {
                    dust -= 1f;
                    float a = Random.Range(-half, half);
                    Vector3 p = feet + rot * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (Random.Range(0.3f, 1f) * reach);
                    Vector3 back = Flat(feet - p).normalized;
                    smoke.Emit(p + Vector3.up * 0.1f, back * Random.Range(3f, 6f) * (0.6f + c) + Vector3.up * 0.3f, Random.Range(0.35f, 0.7f) * g,
                        Random.Range(0.35f, 0.55f), (Color32)Color.Lerp(SwordDust, Color.white, Random.value * 0.2f), Random.Range(-60f, 60f));
                }
                glints += dt * 80f;
                while (glints >= 1f)
                {
                    glints -= 1f;
                    Vector3 off = Random.onUnitSphere * Random.Range(0.8f, 1.8f) * g;
                    motes.Emit(crown + off, -off * Random.Range(3.5f, 5f), Random.Range(0.04f, 0.08f) * g, Random.Range(0.18f, 0.26f),
                        Tint(Random.value < 0.5f ? pale : gold, Random.value * 0.4f));
                }
                return true;
            }) { tick = UltTick.Show });
            DustRing(at, 20, 2.8f * g, -4f, SwordDust, 0.6f * g, warn + 0.1f);
            if (by != null) Flare(HeadOf(by) + Vector3.up * 0.6f, pale, 2.6f, 6f, warn, () => by != null ? HeadOf(by) + Vector3.up * 0.6f : at);
            Shake(Viewer == by ? 0.06f : 0.04f, warn);
        }

        /// <summary>The blow (DriveLine): the floor's fan flashing out white to gold; two walls of light standing on the arc
        /// (2.4 m and 1.4 m tall, the second 0.06 s behind) running out to the reach in 0.32 s and sinking as they go; a wall
        /// of dust rolling out with them and sparks skimming off the floor ahead; a light running with the front; at the
        /// king his block's star at the crown, his E landing's slam at his feet, a ring of dust all round, a spray of sparks;
        /// a hard shake.</summary>
        void KwSwordWave(UltShow u, SkillFxEvent e)
        {
            BuildFan();
            BuildArc();
            float reach = Mathf.Max(5f, e.size), half = KwHalf;
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward, at = Ground(e.at);
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var by = u.by;
            float g = by != null ? Mathf.Max(1f, GiantScaleOf(by)) : 1f;
            Color gold = KwOwn(u, Teal), pale = KwOwn(u, TealPale, true);
            const float Run = 0.32f;
            float Front(float age) => reach * (1f - Mathf.Pow(1f - Mathf.Clamp01(age / Run), 2.2f));
            Add(new Shape(root, "Kw wave", meshFan, matFan)
            {
                life = 0.5f, at = at + Vector3.up * 0.09f, rotation = rot,
                animate = (s, t) =>
                {
                    float r = Mathf.Max(0.3f, Front(s.Age));
                    s.scale = new Vector3(r, 1f, r);
                    s.color = HdrA(Color.Lerp(Color.white, gold, Mathf.Clamp01(s.Age / Run)), 2.6f);
                    s.bright = 1f - Mathf.Clamp01((s.Age - 0.16f) / 0.3f);
                },
            });
            for (int i = 0; i < 2; i++)
            {
                float lag = i * 0.06f, tall = (i == 0 ? 2.4f : 1.4f) * g, k0 = i == 0 ? 1f : 0.6f;
                Add(new Shape(root, "Kw shock front", meshArc, matArc)
                {
                    life = Run + 0.32f + lag, at = at + Vector3.up * 0.02f, rotation = rot,
                    animate = (s, t) =>
                    {
                        float a = s.Age - lag;
                        if (a <= 0f) { s.bright = 0f; return; }
                        float r = Mathf.Max(0.4f, Front(a)), p = Mathf.Clamp01(a / Run);
                        s.scale = new Vector3(r, tall * Mathf.Lerp(1f, 0.35f, p), r);
                        s.color = HdrA(Color.Lerp(Color.white, pale, p), 2.8f * k0);
                        s.bright = Pop(a, 0.03f) * (1f - Mathf.Clamp01((a - Run * 0.6f) / 0.3f));
                    },
                });
            }
            float puffs = 0f, skim = 0f, front = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= Run + 0.05f) return false;
                front = Front(age);
                float width = 2f * half * front;
                puffs += dt * (40f + 12f * width);
                while (puffs >= 1f)
                {
                    puffs -= 1f;
                    float a = Random.Range(-half, half) * 0.95f;
                    Vector3 d = rot * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    smoke.Emit(at + d * front + Vector3.up * Random.Range(0.1f, 0.5f), d * Random.Range(4f, 9f) + Vector3.up * Random.Range(0.4f, 1.8f),
                        Random.Range(0.7f, 1.4f) * g * Mathf.Lerp(0.7f, 1.2f, front / reach), Random.Range(0.9f, 1.7f),
                        (Color32)Color.Lerp(SwordDust, Color.white, Random.value * 0.25f), Random.Range(-90f, 90f));
                }
                skim += dt * (30f + 6f * width);
                while (skim >= 1f)
                {
                    skim -= 1f;
                    float a = Random.Range(-half, half) * 0.95f;
                    Vector3 d = rot * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    sparks.Emit(at + d * front + Vector3.up * 0.1f, d * Random.Range(8f, 16f) + Vector3.up * Random.Range(1f, 4f),
                        Random.Range(0.04f, 0.07f) * g, Random.Range(0.3f, 0.6f), Tint(Random.value < 0.5f ? pale : gold, Random.value * 0.5f));
                }
                return true;
            }) { tick = UltTick.Show });
            Flare(at + dir + Vector3.up * 1.2f, pale, 5f, Mathf.Max(10f, reach * 0.8f), Run + 0.15f, () => at + dir * Mathf.Max(1f, front) + Vector3.up * 1.2f);
            Vector3 crown = by != null ? HeadOf(by) + Vector3.up * 0.8f * g : at + Vector3.up * 3f;
            if (by != null)
            {
                SwordVfx(by, "King", "F_Block", crown, dir);
                SwordVfx(by, "King", "E_Land", FloorUnder(by), dir);
            }
            Flare(crown, pale, 6f, 14f, 0.35f);
            SparkBurst(crown, 60, pale, dir + Vector3.up * 0.3f, 55f, 8f, 20f, 0.6f, 0.05f);
            DustRing(at, 26, 0.8f * g, 11f, SwordDust, 1.1f * g, 1.3f);
            var cam = ViewCamera;
            float near = cam != null ? Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, at) / 35f) : 0.5f;
            Shake(Viewer == by ? 0.32f : 0.24f * near, 0.55f);
        }

        /// <summary>Whoever the wave throws: his counter's cut on the chest (F_Hit, going with them); a white flash; a shell
        /// of shoved air bursting off them (0.22 s); sparks and a puff of dust blown off them the wave's way; the floor where
        /// they stood kicked up; then while they fly (fast, up to 1.1 s) smoke, embers and a gold streak behind them.</summary>
        void KwSwordImpact(UltShow u, SkillFxEvent e)
        {
            var t = e.target;
            Vector3 at = ChestOf(t);
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward;
            Color gold = KwOwn(u, Teal), pale = KwOwn(u, TealPale, true);
            float g = Mathf.Max(1f, GiantScaleOf(t));
            var cut = SwordVfx(u.by, "King", "F_Hit", at, dir);
            if (cut != null) cut.transform.SetParent(t.bodies[(int)BodyId.Chest].transform, true);
            Flare(at, pale, 4.5f, 9f, 0.22f);
            BuildArc();
            Add(new Shape(root, "Kw impact shell", meshSphere, matShell)
            {
                life = 0.22f, at = at,
                animate = (s, k) =>
                {
                    float r = Mathf.Lerp(0.3f, 1.9f, 1f - (1f - k) * (1f - k)) * g;
                    s.scale = Vector3.one * r;
                    s.at = at + dir * 0.4f * k;
                    s.color = HdrA(pale, 1.6f);
                    s.bright = 1f - k;
                },
            });
            SparkBurst(at, 45, pale, dir + Vector3.up * 0.25f, 45f, 8f, 20f, 0.5f, 0.05f);
            for (int i = 0; i < 14; i++)
                smoke.Emit(at + Random.insideUnitSphere * 0.3f * g, dir * Random.Range(3f, 8f) + Random.insideUnitSphere * 2.5f + Vector3.up * 0.8f,
                    Random.Range(0.5f, 1f) * g, Random.Range(0.6f, 1.2f), (Color32)Color.Lerp(SwordDust, Color.white, Random.value * 0.3f), Random.Range(-90f, 90f));
            DustRing(FloorUnder(t), 12, 0.3f * g, 5f, SwordDust, 0.7f * g, 0.9f);
            float until = Clock + 0.7f, puffs = 0f, embers = 0f;
            anims.Add(new Streak(root, matTrail, HdrA(gold, 1.4f), 0.35f * g, 0.3f, () => t != null && Clock < until ? ChestOf(t) : (Vector3?)null));
            anims.Add(new Ongoing((age, dt) =>
            {
                if (t == null || age >= 1.1f) return false;
                var body = t.bodies[0];
                Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
                float speed = v.magnitude;
                if (age > 0.25f && speed < 2.5f) return false;
                Vector3 c = ChestOf(t);
                float k = Mathf.Clamp01(speed / 10f) * (1f - age / 1.1f);
                puffs += dt * 40f * k;
                while (puffs >= 1f)
                {
                    puffs -= 1f;
                    smoke.Emit(c + Random.insideUnitSphere * 0.25f * g, -v * 0.05f + Vector3.up * 0.3f, Random.Range(0.3f, 0.6f) * g, Random.Range(0.5f, 0.9f),
                        (Color32)Color.Lerp(SwordDust, Color.white, Random.value * 0.2f), Random.Range(-60f, 60f));
                }
                embers += dt * 45f * k;
                while (embers >= 1f)
                {
                    embers -= 1f;
                    motes.Emit(c + Random.insideUnitSphere * 0.35f * g, Random.insideUnitSphere * 0.8f + Vector3.up * 0.6f, Random.Range(0.03f, 0.06f) * g,
                        Random.Range(0.4f, 0.8f), Tint(Random.value < 0.4f ? pale : SwordSide(u.by, SwordEmber), Random.value * 0.3f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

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
            kit.FlashBody(t, ink.main);
            Flare(contact, ink.light, 5f, 8f, 0.2f);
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

        /// <summary>The shock front's wall: an open arc over ±kwWaveHalf of radius 1, 1 tall (its top a hair further out),
        /// fading at both ends; drawn with texBeam (brightest at the floor) and noise flowing up. The impact's air shell.</summary>
        void BuildArc()
        {
            if (meshArc != null) return;
            float half = KwHalf;
            const int Segs = 32;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var tri = new List<int>();
            for (int i = 0; i <= Segs; i++)
            {
                float f = i / (float)Segs, a = Mathf.Lerp(-half, half, f);
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(d);
                v.Add(d * 1.04f + Vector3.up);
                uv.Add(new Vector2(f, 0f));
                uv.Add(new Vector2(f, 1f));
                float end = Mathf.SmoothStep(0f, 1f, Mathf.Min(f, 1f - f) / 0.15f);
                c.Add(new Color(1f, 1f, 1f, end));
                c.Add(new Color(1f, 1f, 1f, end));
                if (i < Segs)
                {
                    int b = i * 2;
                    tri.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                }
            }
            meshArc = new Mesh { name = "Kw shock front", hideFlags = HideFlags.HideAndDontSave };
            meshArc.SetVertices(v);
            meshArc.SetUVs(0, uv);
            meshArc.SetColors(c);
            meshArc.SetTriangles(tri, 0);
            meshArc.RecalculateNormals();
            meshArc.RecalculateBounds();
            matArc = Glow(texBeam, noise: 0.6f, noiseST: new Vector4(4f, 1f, 0f, -2.2f), soft: 0.15f);
            matArc.SetFloat("_Cull", 0f);
            matShell = Glow(Texture2D.whiteTexture, rim: 0.95f, rimPower: 3f);
        }

        // ---------------------------------------------------------------- R1028 ② 다듬기 6: the hologram giant

        // 사용자 12-08: "커질 때 뭔가 홀로그램 처럼 보이는 자이언트 처럼 되게 연출을 넣어줘", "홀로그램 거인 연출 한 후에 다시
        // 되돌아가기". Sword Fight only, each time he grows (the key; the majority): for 0.15 s he flicks between himself and
        // a hologram, then for the rest of 0.9 s he is all hologram (ChessFight/Skill Holo: light only, bright edges, bands
        // climbing him, a flicker, slices jumping) and swells a third past his new size, motes rising round him from the
        // floor as from a projector; then over 0.55 s he shrinks back to it and turns solid again from the feet up under a
        // bright band, the hologram still over what it has not reached; at the top his weight comes down (a thud of dust).

        Material matHoloBody, matHoloBodyFoe, matHoloShell, matHoloShellFoe;
        /// <summary>How long he is a hologram, how long he takes to turn solid again (s), how far past his size he swells.</summary>
        const float HoloSeconds = 0.9f, HoloSettle = 0.55f, HoloSwell = 0.1f;   // (사용자 "홀로 그램 크기를 살짝만 크게": 0.33 → 0.1)

        Material KwHoloMat(bool foe, bool shell)
        {
            if (matHoloBody == null)
            {
                var sh = Shader.Find("ChessFight/Skill Holo");
                if (sh == null) sh = Resources.Load<Shader>("PawnRushSkillFx/SkillHolo");
                if (sh == null) return null;
                Material Make(Color c, float fill)
                {
                    var m = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    m.SetColor("_Color", HdrA(c, 1.6f));
                    m.SetFloat("_Fill", fill);
                    materials.Add(m);
                    return m;
                }
                matHoloBody = Make(SwordKingGold, 0.22f);
                matHoloBodyFoe = Make(SkillTeamTint.Red(SwordKingGold), 0.22f);
                matHoloShell = Make(SwordKingPale, 0.06f);
                matHoloShellFoe = Make(SkillTeamTint.Red(SwordKingPale), 0.06f);
            }
            return shell ? (foe ? matHoloShellFoe : matHoloShell) : (foe ? matHoloBodyFoe : matHoloBody);
        }

        /// <summary>He grows: the hologram starts (KwStep draws it, KwHolo) with its flash, its projector motes and, once he
        /// is solid again, the thud of his weight.</summary>
        void KwHoloStart(UltShow u, KwFx f)
        {
            var by = u.by;
            if (f == null || by == null) return;
            f.holoAt = Clock;
            float start = Clock, rise = 0f, band = 0f;
            Color gold = KwOwn(u, Teal), pale = KwOwn(u, TealPale, true);
            Flare(HeadOf(by) + Vector3.up * 0.5f, pale, 3f, 9f, 0.3f);
            anims.Add(new Ongoing((age, dt) =>
            {
                if (by == null || u.gone || !u.Playing) return false;
                float t = Clock - start, g = Mathf.Max(1f, GiantScaleOf(by));
                Vector3 feet = FloorUnder(by);
                if (t >= HoloSeconds + HoloSettle)
                {
                    DustRing(feet, 18, 0.6f * g, 6f, SwordDust, 0.8f * g, 1f);
                    Flare(feet + Vector3.up, pale, 3f, 8f, 0.3f);
                    Shake(Viewer == by ? 0.1f : 0.05f, 0.25f);
                    return false;
                }
                if (t < HoloSeconds)
                {
                    // Projector motes: rising off a ring at his feet, 45 a second.
                    rise += dt * 45f;
                    while (rise >= 1f)
                    {
                        rise -= 1f;
                        float a = Random.value * Mathf.PI * 2f;
                        var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        motes.Emit(feet + d * Random.Range(0.3f, 0.7f) * g + Vector3.up * 0.05f, Vector3.up * Random.Range(1.5f, 3.5f) * g + d * 0.2f,
                            Random.Range(0.025f, 0.05f) * g, Random.Range(0.5f, 0.9f), Tint(Random.value < 0.5f ? pale : gold, Random.value * 0.4f));
                    }
                }
                else
                {
                    // Turning solid: motes thrown off the band as it climbs him, 50 a second.
                    float k = (t - HoloSeconds) / HoloSettle;
                    Vector3 hips = by.Hips.position;
                    float y = feet.y + KwHoloTall(by) * k;
                    band += dt * 50f;
                    while (band >= 1f)
                    {
                        band -= 1f;
                        float a = Random.value * Mathf.PI * 2f;
                        var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        motes.Emit(new Vector3(hips.x, y, hips.z) + d * 0.45f * g, d * Random.Range(0.6f, 1.4f), Random.Range(0.025f, 0.05f) * g,
                            Random.Range(0.4f, 0.7f), Tint(pale, Random.value * 0.4f));
                    }
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>His drawn height now (with the outline's 6 %, a hair over): where the band ends.</summary>
        float KwHoloTall(RagdollPawn by) => Mathf.Max(1f, GiantBaseHeight(by)) * GiantScaleOf(by) * 1.08f;

        /// <summary>Each frame of his hologram (KwStep, in place of its plain WantGiant): false once it is over.</summary>
        bool KwHolo(UltShow u, KwFx f, float want)
        {
            float t = Clock - f.holoAt;
            if (t >= HoloSeconds + HoloSettle)
            {
                f.holoAt = -1f;
                return false;
            }
            var by = u.by;
            bool foe = SwordFoe(by);
            float swell = t < 0.3f ? Smooth01(t / 0.3f) : 1f - Smooth01((t - (HoloSeconds - 0.25f)) / 0.45f);
            float scale = want * (1f + HoloSwell * swell);
            if (t < HoloSeconds)
            {
                bool holo = t >= 0.15f || (Mathf.FloorToInt(t * 40f) & 1) == 0;
                var body = KwHoloMat(foe, false);
                if (body != null)
                {
                    body.SetFloat("_Cut", -10000f);
                    body.SetFloat("_Band", 0f);
                    body.SetFloat("_Glitch", t < 0.3f ? 0.14f : 0.06f);
                }
                WantGiant(by, scale, 1f / 0.12f, holo ? body : null);
            }
            else
            {
                WantGiant(by, scale, 1f / 0.12f);
                var shell = KwHoloMat(foe, true);
                if (shell != null)
                {
                    float k = Mathf.Clamp01((t - HoloSeconds) / HoloSettle);
                    shell.SetFloat("_Cut", FloorUnder(by).y + KwHoloTall(by) * k);
                    shell.SetFloat("_Band", 3f * (1f - 0.5f * k));
                    shell.SetFloat("_Glitch", 0.03f);
                    WantOutline(by, shell);
                }
            }
            return true;
        }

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
        // giant at the key, a teammate pulled in, one taken into the train (a step higher for each), the march's step, the
        // majority, one knocked out, the wave's gathering and its blast, the blow on whoever it throws, and the walk's shove.
        // At the levels Pawn Rush's had, by the viewer's side and the distance (UltAudience); the march quiet under it all.

        enum KwSnd { Rise, Pull, Join, March, Majority, Fall, Gather, Wave, Hit, Shove }

        static readonly string[] KwSndFiles =
        {
            "KingUltRise", "KingUltPull", "KingUltJoin", "KingUltMarch", "KingUltMajority",
            "KingUltFall", "KingUltGather", "KingUltWave", "KingUltHit", "KingUltShove",
        };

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
