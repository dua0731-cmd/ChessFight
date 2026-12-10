using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1028 ⑮ (Sword Fight, every piece's ultimate; 사용자 12-09 "기물 궁극기 공통 작업 궁극기가 끝날 때 쯤 이 빛 기둥 그래픽 더
    /// 좋게 만들어"): the judgement's pattern pillars (UltBrilliantJudge: 14 m at !!, 8 m at 70 % at !) as light, where Pawn Rush
    /// keeps its rods (a thin core in a soft sheath, both cylinders of even brightness from foot to top: in the night they read
    /// as glowing tubes). Each is a column of light seen through (Skill Pillar: a white-hot thread in a teal body and a
    /// wider bluer haze, brightest where it strikes the floor and melting away ragged at the top, light pouring up it):
    ///   it shoots up in 0.16 s with a hot head, a flare and a ring running out on the floor under it and a spray of sparks;
    ///   it stands 0.32 s, motes rising in it; then over 1.15 s its foot lifts off the floor and it thins, the light drawn up
    ///   into the sky, the pool under it going out first.
    /// One after another 0.035 s apart, on show time (the judgement's slow motion slows them); one teal light over the
    /// to-square while they stand, so the pieces round it catch their colour. The other side's ultimate's are red on this
    /// screen (R1036: painted here, SwordNow, not by the tint). They outlive their show by at most 0.3 s.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        const float PillarRadius = 1.6f, PillarPool = 1.5f;
        const float PillarRise = 0.16f, PillarHold = 0.32f, PillarFade = 1.15f, PillarStagger = 0.035f;
        Material swordPillarMat;
        Mesh swordPillarBeam, swordPillarPool;
        bool swordPillarTried;

        /// <summary>Sword Fight's pattern pillars on <paramref name="cells"/> round <paramref name="home"/> (PatternPillars).
        /// False if the shader is missing (the rods then).</summary>
        bool SwordPillars(UltShow u, Vector3 centre, Vector2Int home, Vector2Int[] cells, float height, float hdr)
        {
            if (!SwordPillarBuild()) return false;
            for (int i = 0; i < cells.Length; i++)
            {
                Vector3 foot = CellFlat(home + cells[i]);
                foot.y = centre.y;
                anims.Add(new SwordPillarAnim(this, u, foot, height, hdr, i * PillarStagger, Mathf.Repeat(i * 0.618f + 0.13f, 1f)) { tick = UltTick.Show });
            }
            float stand = PillarRise + PillarHold + 0.5f * PillarFade;
            anims.Add(new StgFlashAnim(this, centre + Vector3.up * 3f, TealPale, Teal, 5f * hdr, 14f, stand, StgRankBlow) { tick = UltTick.Show });
            return true;
        }

        bool SwordPillarBuild()
        {
            if (swordPillarMat != null) return true;
            if (swordPillarTried) return false;
            swordPillarTried = true;
            var shader = Resources.Load<Shader>("PawnRushSkillFx/SkillPillar");
            if (shader == null) shader = Shader.Find("ChessFight/Skill Pillar");
            if (shader == null || !shader.isSupported) return false;
            swordPillarMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            // The beam: a strip of 24 rows, x -1..1, y 0..1 (the shader turns it to the camera and sizes it).
            const int rows = 24;
            var v = new Vector3[(rows + 1) * 2];
            var tris = new int[rows * 6];
            for (int j = 0; j <= rows; j++)
            {
                v[j * 2] = new Vector3(-1f, (float)j / rows, 0f);
                v[j * 2 + 1] = new Vector3(1f, (float)j / rows, 0f);
            }
            for (int j = 0; j < rows; j++)
            {
                int b = j * 2, t = j * 6;
                tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
            }
            swordPillarBeam = new Mesh { name = "Sword pillar beam", hideFlags = HideFlags.HideAndDontSave, vertices = v, triangles = tris };
            // Its bounds where the shader draws it (16 m tall at most, 1.6 m round).
            swordPillarBeam.bounds = new Bounds(new Vector3(0f, 8f, 0f), new Vector3(2f * PillarRadius + 0.5f, 17f, 2f * PillarRadius + 0.5f));
            swordPillarPool = new Mesh
            {
                name = "Sword pillar pool",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            swordPillarPool.bounds = new Bounds(Vector3.zero, new Vector3(2f * PillarPool + 0.5f, 0.5f, 2f * PillarPool + 0.5f));
            return true;
        }

        /// <summary>The pillars' material and meshes (DestroySwordLook).</summary>
        void DestroySwordPillars()
        {
            if (swordPillarMat != null) Destroy(swordPillarMat);
            if (swordPillarBeam != null) Destroy(swordPillarBeam);
            if (swordPillarPool != null) Destroy(swordPillarPool);
            swordPillarMat = null;
            swordPillarBeam = swordPillarPool = null;
            swordPillarTried = false;
        }

        sealed class SwordPillarAnim : StgAnim
        {
            static readonly int ColorId = Shader.PropertyToID("_Color"), BeatId = Shader.PropertyToID("_Beat"), GlowId = Shader.PropertyToID("_Glow"),
                SizeId = Shader.PropertyToID("_Size"), ClockId = Shader.PropertyToID("_Clock"), PoolId = Shader.PropertyToID("_Pool");

            readonly UltShow u;
            readonly bool owned;
            readonly float height, hdr, delay, seed;
            readonly Transform beamT, poolT;
            readonly MeshRenderer beamR, poolR;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            Vector3 foot;
            bool probed, burst;
            float motes, goneAt = -1f;

            public SwordPillarAnim(PawnRushSkillFx fx, UltShow u, Vector3 foot, float height, float hdr, float delay, float seed) : base(fx)
            {
                this.u = u;
                owned = u != null;
                this.foot = foot;
                this.height = height;
                this.hdr = hdr;
                this.delay = delay;
                this.seed = seed;
                beamT = Part(fx, "Ult pillar", fx.swordPillarBeam, out beamR);
                poolT = Part(fx, "Ult pillar pool", fx.swordPillarPool, out poolR);
            }

            static Transform Part(PawnRushSkillFx fx, string name, Mesh mesh, out MeshRenderer r)
            {
                var go = new GameObject(name);
                go.transform.SetParent(fx.root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = fx.swordPillarMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.enabled = false;
                SwordSelfSided(go.transform);   // painted here (SwordNow), not by the tint
                return go.transform;
            }

            protected override bool Run(float dt, Camera cam)
            {
                if (owned && goneAt < 0f && !fx.StgLive(u)) goneAt = age;
                float gone = goneAt < 0f ? 1f : 1f - Mathf.Clamp01((age - goneAt) / 0.3f);
                if (gone <= 0f) return false;
                float a = age - delay;
                if (a < 0f) return goneAt < 0f;
                if (a >= PillarRise + PillarHold + PillarFade) return false;
                if (!probed)
                {
                    probed = true;
                    float y = StgFloorY(foot + Vector3.up * 1.5f, 3f);
                    if (!float.IsNaN(y)) foot.y = y;
                }

                // The beats (as the preview: aurora_prev/pillar.html).
                float tip = a < PillarRise ? 1.15f * (1f - Mathf.Pow(1f - a / PillarRise, 3f)) : 1.15f;
                float head = a < PillarRise ? 1.4f : 1.4f * Mathf.Exp(-(a - PillarRise) / 0.09f);
                float f = Mathf.Clamp01((a - PillarRise - PillarHold) / PillarFade);
                float lift = f <= 0f ? -0.2f : -0.05f + 1.25f * f * f;
                float thin = 1f - 0.55f * f;
                float k = (1f + 0.5f * Mathf.Exp(-a / 0.1f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, f))) * hdr;
                float footK = (0.9f + 1.2f * Mathf.Exp(-a / 0.12f)) * (1f - Mathf.SmoothStep(0f, 1f, f / 0.15f));
                float ring = a < 0.55f ? 1f - (1f - a / 0.55f) * (1f - a / 0.55f) : 0f;
                float pool = (1f + 1.5f * Mathf.Exp(-a / 0.1f)) * (1f - Mathf.SmoothStep(0f, 1f, f / 0.3f)) * hdr;
                float warn = fx.StgWarnK(foot) * gone;

                Color colour = SwordNow(Teal);
                beamT.position = foot;
                poolT.position = foot;
                block.SetColor(ColorId, colour);
                block.SetVector(BeatId, new Vector4(tip, lift, thin, k * warn));
                block.SetVector(GlowId, new Vector4(head, footK, ring, pool * warn));
                block.SetVector(SizeId, new Vector4(PillarRadius, height, PillarPool, seed));
                block.SetFloat(ClockId, fx.ShowClock);
                block.SetFloat(PoolId, 0f);
                beamR.SetPropertyBlock(block);
                block.SetFloat(PoolId, 1f);
                poolR.SetPropertyBlock(block);
                beamR.enabled = true;
                poolR.enabled = pool * warn > 0.002f;

                // Sparks sprayed up as it strikes, motes rising in it while it stands (the shared emitters: red on this
                // screen for the other side's, R1036).
                if (!burst)
                {
                    burst = true;
                    for (int i = 0; i < 7; i++)
                    {
                        var d = Random.insideUnitCircle;
                        var vel = new Vector3(d.x * 1.4f, Random.Range(5f, 10f) * Mathf.Sqrt(hdr), d.y * 1.4f);
                        fx.sparks.Emit(foot + Vector3.up * 0.1f, vel, Random.Range(0.025f, 0.045f), Random.Range(0.45f, 0.8f), Tint(TealPale, 0.5f));
                    }
                }
                if (a < PillarRise + PillarHold)
                {
                    motes += dt * 14f;
                    while (motes >= 1f)
                    {
                        motes -= 1f;
                        var d = Random.insideUnitCircle * 0.25f;
                        var at = foot + new Vector3(d.x, Random.Range(0.1f, 4.5f), d.y);
                        fx.motes.Emit(at, new Vector3(0f, Random.Range(0.8f, 2f), 0f), Random.Range(0.02f, 0.04f), Random.Range(0.8f, 1.4f), Tint(TealPale, 0.3f + Random.value * 0.4f));
                    }
                }
                return true;
            }

            protected override void Release()
            {
                if (beamT != null) Object.Destroy(beamT.gameObject);
                if (poolT != null) Object.Destroy(poolT.gameObject);
            }
        }
    }
}
