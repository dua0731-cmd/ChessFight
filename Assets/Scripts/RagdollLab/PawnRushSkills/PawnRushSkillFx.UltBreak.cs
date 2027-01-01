using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1028 (2027-01-01, the user's plan for the ultimates: "지금 궁극기는 수학 도형 같아서 스킬과 따로 놀아 … 스킬 이펙트와 한
    /// 그림처럼"): what every Sword Fight ultimate shares, drawn as its skills are - the board breaks and the piece's light leaks out
    /// of it - in place of rings, filled squares, curtains and pillars of drawn light:
    /// <list type="bullet">
    /// <item>the key: splits run from the caster's feet along the seams of the board, all of it in the same half second the squares
    /// were painted in; the squares enemies stand on only have their edge red-hot;</item>
    /// <item>while it plays: gold dust and low smoke round the caster instead of the aurora, no pulse of rings - dust only where
    /// something steps or strikes;</item>
    /// <item>the end: the board's own squares lift out in the order the last blow ran over them, and the night parts along its
    /// cut.</item>
    /// </list>
    /// Only the picture: no rule, range, time, gauge or packet is read differently, and Pawn Rush never comes here
    /// (<see cref="Breaks"/>). The shaders are Resources/SwordFightSkillFx/SwordUlt*.shader, the splits are baked by
    /// Tools/make-sword-ult-cracks.py. The king's own beats are in PawnRushSkillFx.UltBreak.King.cs; since the user said yes to
    /// the others ("어 켜 주고 다른 기물도 진행 하고") the bishop's (UltBreak.Bishop.cs, R1033), the rook's (UltBreak.Rook.cs,
    /// R1029) and the knight's (UltBreak.Knight.cs, R1038) are drawn so too, each in its own light (<see cref="BreakInk"/>).
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>The ultimates drawn the new way: all five pieces' (the queen's since 체크메이트 일섬, R1030: UltBreak.Queen.cs;
        /// her 여왕 강림 stays Pawn Rush's). Never in Pawn Rush (SwordLook).</summary>
        bool Breaks(UltShow u) => SwordLook && u != null && (KwSword(u) || HdSword(u) || RrSword(u) || NmSword(u) || CkSword(u));

        // ---------------------------------------------------------------- each piece's light

        /// <summary>A piece's light as the shaders draw it (made from the colours of its Sword Fight skills): its light, its hot
        /// core and its deep; its sparks, the dust hanging round it, the lamp at its blows.</summary>
        sealed class BreakInk
        {
            public Color edge, lip, deep, spark, ember, mote, key;
            /// <summary>How much redder weak light is than strong: 1 fire, 0 steel.</summary>
            public float warm = 1f;
        }

        static BreakInk breakKing, breakBishop, breakRook, breakKnight;
        static BreakInk BreakKing => breakKing ??= new BreakInk
        {
            edge = BreakEdgeColor, lip = BreakLipColor, deep = BreakDeepColor, spark = SwordKingPale, ember = SwordEmber, mote = SwordKingGold, key = SwordKeyLight,
        };
        /// <summary>The bishop: silver over ink (#CCCCCC, #E4E4E4; the skills' 그림자 비숍).</summary>
        static BreakInk BreakBishop => breakBishop ??= new BreakInk
        {
            edge = new Color(0.98f, 1.03f, 1.12f), lip = new Color(1.55f, 1.6f, 1.68f), deep = new Color(0.030f, 0.032f, 0.040f), warm = 0f,
            spark = new Color(0.86f, 0.90f, 0.98f), ember = new Color(0.62f, 0.66f, 0.74f), mote = new Color(0.78f, 0.81f, 0.87f), key = new Color(0.86f, 0.91f, 1f),
        };
        /// <summary>The rook: ivory stone with a hearth behind it (#B46C24; the skills' 성채검).</summary>
        static BreakInk BreakRook => breakRook ??= new BreakInk
        {
            edge = BreakTimes(Color.Lerp(new Color(0.706f, 0.424f, 0.141f), new Color(1f, 0.60f, 0.27f), 0.62f), 1.45f),
            lip = BreakTimes(Color.Lerp(new Color(1f, 0.72f, 0.42f), Color.white, 0.25f), 1.5f), deep = new Color(0.12f, 0.065f, 0.03f),
            spark = new Color(1f, 0.70f, 0.40f), ember = new Color(1f, 0.46f, 0.16f), mote = new Color(0.86f, 0.80f, 0.70f), key = new Color(1f, 0.80f, 0.58f),
        };
        /// <summary>The knight: amber and bronze (#CC9C3C, #9C540C; his F and E).</summary>
        static BreakInk BreakKnight => breakKnight ??= new BreakInk
        {
            edge = BreakTimes(Color.Lerp(new Color(0.612f, 0.329f, 0.047f), new Color(1f, 0.52f, 0.12f), 0.6f), 1.4f),
            lip = BreakTimes(Color.Lerp(new Color(0.80f, 0.612f, 0.235f), Color.white, 0.2f), 1.6f), deep = new Color(0.10f, 0.045f, 0.012f),
            spark = new Color(1f, 0.74f, 0.36f), ember = new Color(1f, 0.48f, 0.14f), mote = new Color(0.86f, 0.58f, 0.22f), key = new Color(1f, 0.78f, 0.50f),
        };

        BreakInk BreakInkOf(UltShow u) => HdSword(u) ? BreakBishop : RrSword(u) ? BreakRook : NmSword(u) ? BreakKnight : CkSkill(u) ? BreakQueen : BreakKing;

        /// <summary>The king's gold (the user's plan: "깊은 금색 #CC9C3C, #E4B454").</summary>
        static readonly Color BreakMain = new Color(0.800f, 0.612f, 0.235f), BreakLight = new Color(0.894f, 0.706f, 0.329f), BreakDeep = new Color(0.36f, 0.21f, 0.05f);

        static readonly int BreakEdgeId = Shader.PropertyToID("_Edge"), BreakLipId = Shader.PropertyToID("_Lip"), BreakDeepId = Shader.PropertyToID("_Deep"),
            BreakMapId = Shader.PropertyToID("_Map"), BreakLitId = Shader.PropertyToID("_Lit"), BreakAlphaId = Shader.PropertyToID("_Alpha"),
            BreakHeatId = Shader.PropertyToID("_Heat"), BreakFlareId = Shader.PropertyToID("_Flare"), BreakFrontId = Shader.PropertyToID("_Front"),
            BreakHalfId = Shader.PropertyToID("_Half"), BreakThickId = Shader.PropertyToID("_Thick"), BreakCastId = Shader.PropertyToID("_Cast"),
            BreakNowId = Shader.PropertyToID("_Now"), BreakFanAtId = Shader.PropertyToID("_FanAt"), BreakFanWayId = Shader.PropertyToID("_FanWay"),
            BreakFanNowId = Shader.PropertyToID("_FanNow"), BreakHereId = Shader.PropertyToID("_Here"), BreakBurstId = Shader.PropertyToID("_Burst"),
            BreakClockId = Shader.PropertyToID("_Clock"), BreakWoodId = Shader.PropertyToID("_Wood"), BreakUnderId = Shader.PropertyToID("_Under"),
            BreakLineId = Shader.PropertyToID("_Line"), BreakDarkId = Shader.PropertyToID("_Dark"), BreakSheetId = Shader.PropertyToID("_Sheet"),
            BreakOpenId = Shader.PropertyToID("_Open"), BreakRunId = Shader.PropertyToID("_Run"), BreakFlashId = Shader.PropertyToID("_Flash"),
            BreakWarmId = Shader.PropertyToID("_Warm"), BreakLine2Id = Shader.PropertyToID("_Line2"), BreakLine3Id = Shader.PropertyToID("_Line3"),
            BreakFillId = Shader.PropertyToID("_Fill"), BreakReachId = Shader.PropertyToID("_Reach"), BreakBackId = Shader.PropertyToID("_Back"),
            BreakSeedId = Shader.PropertyToID("_Seed"), BreakRoomId = Shader.PropertyToID("_Room"), BreakTopId = Shader.PropertyToID("_Top");

        Material matBreakFloor, matBreakRim, matBreakPit, matBreakCrown, matBreakMoon, matBreakMetal, matBreakGroove, matBreakSeams, matBreakNight;
        /// <summary>From the skills' 그림자 비숍 (SwordShade.shader): the hole of ink, the X left in the floor, a strip of shadow.</summary>
        Material matBreakPool, matBreakScar, matBreakRibbon;
        Mesh meshBreakFlat, meshBreakMoon, meshBreakCrown, meshBreakWhole;
        Mesh[] meshBreakShards, meshBreakChips;
        bool breakLooked;

        /// <summary>The shaders' materials and the meshes, made once (at a cast, or behind the loading screen: PrewarmSwordUlts).</summary>
        void BreakBuild()
        {
            if (breakLooked) return;
            breakLooked = true;
            var shader = Resources.Load<Shader>("SwordFightSkillFx/SwordUltBreak");
            var seams = Resources.Load<Shader>("SwordFightSkillFx/SwordUltSeams");
            var night = Resources.Load<Shader>("SwordFightSkillFx/SwordUltNight");
            var picture = Resources.Load<Texture2D>("SwordFightSkillFx/SwordUltCracks");
            Material Made(Shader sh, string name, string keyword = null)
            {
                if (sh == null) return null;
                var m = new Material(sh) { name = "Ult break " + name, hideFlags = HideFlags.HideAndDontSave };
                if (keyword != null) m.EnableKeyword(keyword);
                materials.Add(m);
                return m;
            }
            matBreakFloor = Made(shader, "board", "BREAK_FLOOR");
            if (matBreakFloor != null && picture != null) matBreakFloor.mainTexture = picture;
            matBreakRim = Made(shader, "rim", "BREAK_RIM");
            matBreakPit = Made(shader, "pit", "BREAK_PIT");
            matBreakCrown = Made(shader, "crown", "BREAK_CROWN");
            matBreakMoon = Made(shader, "moon", "BREAK_MOON");
            matBreakMetal = Made(shader, "metal", "BREAK_METAL");
            matBreakGroove = Made(shader, "groove", "BREAK_GROOVE");
            matBreakSeams = Made(seams, "seams");
            var shade = Resources.Load<Shader>("SwordFightSkillFx/SwordShade");
            matBreakPool = Made(shade, "pool", "SHADE_POOL");
            matBreakScar = Made(shade, "scar", "SHADE_SCAR");
            matBreakRibbon = Made(shade, "ribbon", "SHADE_RIBBON");
            matBreakNight = Made(night, "night");
            if (matBreakMetal != null)
            {
                // Pieces of metal are solid: they hide each other and what is behind them.
                matBreakMetal.renderQueue = (int)RenderQueue.Transparent + 20;
            }
            if (matBreakGroove != null) matBreakGroove.renderQueue = (int)RenderQueue.Transparent + 13;
            if (matBreakRim != null) matBreakRim.renderQueue = (int)RenderQueue.Transparent + 14;
            if (matBreakPit != null) matBreakPit.renderQueue = (int)RenderQueue.Transparent + 15;
            if (matBreakCrown != null) matBreakCrown.renderQueue = (int)RenderQueue.Transparent + 24;
            if (matBreakMoon != null) matBreakMoon.renderQueue = (int)RenderQueue.Transparent + 25;
            meshBreakFlat = BreakFlat();
            meshBreakWhole = BreakWhole();
            meshBreakMoon = BreakMoonMesh();
            meshBreakCrown = BreakCrownMesh(KwHalf);
            meshBreakShards = BreakShardMeshes();
            meshBreakChips = BreakChipMeshes();
        }

        void DestroyUltBreak()
        {
            foreach (var u in ults) BreakFree(u);
            BreakSeamsFree();
            BreakPartsFree();
            foreach (var m in new[] { meshBreakFlat, meshBreakMoon, meshBreakCrown, meshBreakWhole }) if (m != null) Destroy(m);
            foreach (var set in new[] { meshBreakShards, meshBreakChips })
                if (set != null)
                    foreach (var m in set) if (m != null) Destroy(m);
            meshBreakShards = meshBreakChips = null;
            meshBreakFlat = meshBreakMoon = meshBreakCrown = meshBreakWhole = null;
            breakLooked = false;
        }

        void BreakPrewarm(System.Action<Material, Mesh> draw)
        {
            BreakBuild();
            if (draw == null) return;
            void Draw(Material m, Mesh mesh) { if (m != null && mesh != null) draw(m, mesh); }
            Draw(matBreakFloor, meshBreakFlat);
            Draw(matBreakRim, meshBreakFlat);
            Draw(matBreakPit, meshBreakFlat);
            Draw(matBreakCrown, meshBreakCrown);
            Draw(matBreakMoon, meshBreakMoon);
            Draw(matBreakMetal, meshBreakShards[0]);
            Draw(matBreakGroove, meshBreakFlat);
            Draw(matBreakSeams, meshBreakShards[0]);
            Draw(matBreakNight, meshBreakWhole);
            Draw(matBreakPool, meshBreakFlat);
            Draw(matBreakScar, meshBreakFlat);
            Draw(matBreakRibbon, meshBreakFlat);
            HdBreakPrewarm(Draw);
            NmBreakPrewarm(Draw);
            CkSndLoad();
            ChessFight.VFX.VfxSet.Load("Queen");
        }

        // ---------------------------------------------------------------- the meshes

        /// <summary>The whole picture (-1..1), never left out: it is wherever the camera is.</summary>
        static Mesh BreakWhole()
        {
            var m = new Mesh { name = "Ult break whole", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[] { new Vector3(-1f, -1f), new Vector3(1f, -1f), new Vector3(1f, 1f), new Vector3(-1f, 1f) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            return m;
        }

        /// <summary>A unit square lying flat (its uv the picture's).</summary>
        static Mesh BreakFlat()
        {
            var m = new Mesh { name = "Ult break flat", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.bounds = new Bounds(Vector3.zero, new Vector3(1f, 0.1f, 1f));
            return m;
        }

        /// <summary>The crescent's grid: along it -1..1, round its section 0..1 (the shader bends it).</summary>
        static Mesh BreakMoonMesh()
        {
            const int Along = 56, Round = 16;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= Along; i++)
                for (int j = 0; j <= Round; j++)
                {
                    float a = i / (float)Along * 2f - 1f;
                    v.Add(new Vector3(a, 0f, j / (float)Round));
                    uv.Add(new Vector2(a, j / (float)Round));
                    if (i == Along || j == Round) continue;
                    int k = i * (Round + 1) + j, n = k + Round + 1;
                    t.AddRange(new[] { k, n, k + 1, k + 1, n, n + 1 });
                }
            var m = new Mesh { name = "Ult break crescent", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.bounds = new Bounds(new Vector3(0f, 1f, 5f), new Vector3(24f, 6f, 24f));
            return m;
        }

        /// <summary>How many of a crown's points stand on the wave's arc, and how far out it is made (m): one point is 1.57 m there,
        /// as 왕명's.</summary>
        const float BreakPoints = 6f;
        static float BreakCrownFar(float half) => BreakPoints * 1.5707963f / (2f * half);

        /// <summary>The crown's wall over the wave's fan, as far out as it goes: u in its points, v in metres up.</summary>
        static Mesh BreakCrownMesh(float half)
        {
            const int Along = 60;
            float far = BreakCrownFar(half);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= Along; i++)
            {
                float f = i / (float)Along, a = Mathf.Lerp(-half, half, f);
                var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int j = 0; j < 2; j++)
                {
                    v.Add(way * far + Vector3.up * (j * 0.9f));
                    n.Add(way);
                    uv.Add(new Vector2(f * BreakPoints, j * 0.9f));
                }
                if (i == Along) break;
                int k = i * 2;
                t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            var m = new Mesh { name = "Ult break crown", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.bounds = new Bounds(new Vector3(0f, 0.5f, far * 0.5f), new Vector3(far * 2f, 1.4f, far * 1.6f));
            return m;
        }

        /// <summary>A flat outline (x, y) given thickness, its faces slightly raised in the middle: a broken piece of relief.</summary>
        static Mesh BreakSolid(string name, Vector2[] shape, float thick, float belly)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            Vector2 mid = Vector2.zero;
            foreach (var p in shape) mid += p / shape.Length;
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                t.Add(v.Count); t.Add(v.Count + 1); t.Add(v.Count + 2);
                v.Add(a); v.Add(b); v.Add(c);
            }
            for (int i = 0; i < shape.Length; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Length];
                Vector2 ai = Vector2.Lerp(a, mid, 0.28f), bi = Vector2.Lerp(b, mid, 0.28f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = s * thick * 0.5f, up = z + s * belly * 0.7f, top = z + s * belly;
                    Vector3 A = new Vector3(a.x, a.y, z), B = new Vector3(b.x, b.y, z), C = new Vector3(ai.x, ai.y, up), D = new Vector3(bi.x, bi.y, up), M = new Vector3(mid.x, mid.y, top);
                    if (s > 0) { Tri(A, B, C); Tri(C, B, D); Tri(C, D, M); }
                    else { Tri(B, A, C); Tri(B, C, D); Tri(D, C, M); }
                }
                Vector3 a0 = new Vector3(a.x, a.y, -thick * 0.5f), a1 = new Vector3(a.x, a.y, thick * 0.5f), b0 = new Vector3(b.x, b.y, -thick * 0.5f), b1 = new Vector3(b.x, b.y, thick * 0.5f);
                Tri(a0, b0, a1); Tri(a1, b0, b1);
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>What a crown breaks into: a tall point, a point's half, two bits of its band, a crumb.</summary>
        static Mesh[] BreakShardMeshes() => new[]
        {
            BreakSolid("Crown shard point", new[] { new Vector2(-0.24f, -0.26f), new Vector2(0.18f, -0.30f), new Vector2(0.20f, -0.06f), new Vector2(0.03f, 0.40f), new Vector2(-0.12f, 0.02f) }, 0.05f, 0.035f),
            BreakSolid("Crown shard half", new[] { new Vector2(-0.10f, -0.22f), new Vector2(0.13f, -0.16f), new Vector2(0.10f, 0.05f), new Vector2(-0.03f, 0.28f) }, 0.045f, 0.03f),
            BreakSolid("Crown shard band", new[] { new Vector2(-0.22f, -0.10f), new Vector2(0.16f, -0.12f), new Vector2(0.24f, 0.04f), new Vector2(0.06f, 0.11f), new Vector2(-0.18f, 0.08f) }, 0.055f, 0.02f),
            BreakSolid("Crown shard bit", new[] { new Vector2(-0.09f, -0.08f), new Vector2(0.10f, -0.05f), new Vector2(0.03f, 0.10f) }, 0.04f, 0.02f),
            BreakSolid("Crown shard crumb", new[] { new Vector2(-0.05f, -0.03f), new Vector2(0.04f, -0.05f), new Vector2(0.05f, 0.03f), new Vector2(-0.02f, 0.05f) }, 0.03f, 0.012f),
        };

        /// <summary>Wood torn out of the board: a chip, a splinter, a long splinter.</summary>
        static Mesh[] BreakChipMeshes() => new[]
        {
            BreakSolid("Wood chip", new[] { new Vector2(-0.07f, -0.04f), new Vector2(0.05f, -0.05f), new Vector2(0.09f, 0.01f), new Vector2(0.01f, 0.05f), new Vector2(-0.06f, 0.03f) }, 0.022f, 0.004f),
            BreakSolid("Wood splinter", new[] { new Vector2(-0.13f, -0.012f), new Vector2(0.06f, -0.018f), new Vector2(0.15f, 0.004f), new Vector2(0.02f, 0.016f) }, 0.018f, 0.003f),
            BreakSolid("Wood long splinter", new[] { new Vector2(-0.24f, -0.008f), new Vector2(0.10f, -0.016f), new Vector2(0.27f, 0.002f), new Vector2(-0.04f, 0.015f) }, 0.016f, 0.003f),
        };

        // ---------------------------------------------------------------- one drawn part

        /// <summary>A renderer of its own with its own block (what a Shape cannot carry).</summary>
        sealed class BreakPart
        {
            public Transform tf;
            public MeshRenderer mr;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public BreakInk ink;

            public void Show(bool on) { if (mr != null && mr.enabled != on) mr.enabled = on; }
            public void Apply() { if (mr != null) mr.SetPropertyBlock(block); }
            public void Free() { if (tf != null) Object.Destroy(tf.gameObject); tf = null; mr = null; }
        }

        BreakPart BreakMake(string name, Mesh mesh, Material mat, BreakInk ink = null)
        {
            BreakBuild();
            var go = new GameObject("Ult break " + name);
            go.transform.SetParent(root, false);
            var part = new BreakPart { tf = go.transform, ink = ink ?? BreakKing };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.mr = go.AddComponent<MeshRenderer>();
            part.mr.sharedMaterial = mat;
            part.mr.shadowCastingMode = ShadowCastingMode.Off;
            part.mr.receiveShadows = false;
            part.mr.lightProbeUsage = LightProbeUsage.Off;
            part.mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            part.mr.enabled = false;
            BreakPaint(part, 1f);
            return part;
        }

        /// <summary>A part in its own piece's light.</summary>
        void BreakPaint(BreakPart part, float bright)
        {
            var ink = part.ink ?? BreakKing;
            part.block.SetColor(BreakEdgeId, BreakTimes(ink.edge, bright));
            part.block.SetColor(BreakLipId, BreakTimes(ink.lip, bright));
            part.block.SetColor(BreakDeepId, ink.deep);
            part.block.SetFloat(BreakWarmId, ink.warm);
            part.block.SetFloat(BreakLitId, BreakLit);
        }

        static Color BreakTimes(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static Color BreakEdgeColor => BreakTimes(Color.Lerp(BreakMain, new Color(1f, 0.64f, 0.20f), 0.7f), 1.4f);
        static Color BreakLipColor => BreakTimes(Color.Lerp(BreakLight, Color.white, 0.2f), 1.6f);
        static Color BreakDeepColor => BreakTimes(BreakDeep, 0.55f);

        /// <summary>The piece's light, hot and deep, as 왕명's are made from its colours (a foe's turn red on the other side's
        /// screens: SkillTeamTint).</summary>
        void BreakPaint(MaterialPropertyBlock block, float bright)
        {
            block.SetColor(BreakEdgeId, BreakTimes(BreakEdgeColor, bright));
            block.SetColor(BreakLipId, BreakTimes(BreakLipColor, bright));
            block.SetColor(BreakDeepId, BreakDeepColor);
            block.SetFloat(BreakLitId, BreakLit);
        }

        /// <summary>How much of the room's light the shaders' own wood gets now (they are not lit by it).</summary>
        float BreakLit => Mathf.Lerp(0.72f, 0.17f, UltNight);

        // ---------------------------------------------------------------- the board

        const int BreakMapSide = 128;

        /// <summary>A blow left on the board: a round one, or a line from a to b (m from the board's middle).</summary>
        sealed class BreakBlow
        {
            public Vector2 a, b;
            public float wide, hard, gold, born, hold, fade, walked = -1f;
        }

        sealed class BreakBoard
        {
            public BreakPart floor;
            public BreakInk ink;
            public Vector3 mid;
            public float half, y, close = 1f, castFront, near = 0.9f;
            public Texture2D map;
            public Color32[] px;
            public float mapAt = -1f, hereAt = -1f, walked;
            public readonly List<BreakBlow> blows = new List<BreakBlow>();
            public Vector4 here = new Vector4(65535f, 65535f, 65535f, 65535f);
            public Transform arena;
            public Transform[] squares;
            public Vector3 lastFeet;
            /// <summary>The wave's fan (PawnRushSkillFx.UltBreak.King.cs): whose turn it is (a newer one takes it over), where, how
            /// far out its outline, how hard and how hot it is, its flash.</summary>
            public int fanTurn;
            public Vector3 fanAt, fanWay = Vector3.forward;
            public float fanReach = 8f, fanHalf = 0.61f, fanFront, fanEdgeFront, fanHard, fanHeat, fanEdge, fanFlare, fanFlash;
            /// <summary>The last cut's ends in the world (the night parts along them), and when the night started to.</summary>
            public Vector3 cutA, cutB;
            public bool cutSet, parted;
            /// <summary>A second cut across it (the bishop's X), and a third (the queen's three).</summary>
            public Vector3 cut2A, cut2B, cut3A, cut3B;
            public bool cut2Set, cut3Set;
            /// <summary>How long (s) after the judgement a square lifts, from where the last blow ran; none: the king's fan.</summary>
            public System.Func<Vector3, float> order;
            public bool over;
        }

        static BreakBoard BreakOf(UltShow u) => u != null ? u.broken as BreakBoard : null;

        /// <summary>The cast on the board: its splits run out from the caster's feet along the seams, wood and dust thrown up there.
        /// In place of the painted squares, the from-square and its label.</summary>
        void BreakCast(UltShow u, Vector3 feet)
        {
            BreakBuild();
            Vector3 at = Ground(feet);
            var ink = BreakInkOf(u);
            var b = new BreakBoard { half = CellSize * 4f, y = at.y, lastFeet = at, ink = ink };
            u.broken = b;
            BreakArena(b);
            if (b.arena != null) b.mid = b.arena.position;
            else
            {
                // (No board of its own under it: the picture round the caster, on the squares' own lines.)
                Vector3 c = CellFlat(u.fromCell);
                b.mid = new Vector3(c.x - CellSize * 0.5f, 0f, c.z - CellSize * 0.5f);
            }
            b.y = BoardFloorNow(u, u.fromCell, at.y);
            b.map = new Texture2D(BreakMapSide, BreakMapSide, TextureFormat.RGBA32, false, true)
            {
                name = "Ult break blows", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
            b.px = new Color32[BreakMapSide * BreakMapSide];
            b.map.SetPixels32(b.px);
            b.map.Apply(false, false);
            b.floor = BreakMake("board", meshBreakFlat, matBreakFloor, ink);
            b.floor.tf.position = new Vector3(b.mid.x, b.y + 0.02f, b.mid.z);
            b.floor.tf.localScale = new Vector3(b.half * 2f, 1f, b.half * 2f);
            BreakStrike(b, at, 1.5f, 1f, 1f, 3f, 2.5f);
            BreakStrike(b, at, 2.6f, 0.72f, 0.35f, 3f, 2.5f);
            float t0 = u.t0Real, shutAt = -1f;
            anims.Add(new Ongoing((age, dt) =>
            {
                bool live = !u.gone && u.by != null && !b.over;
                float now = RealClock, since = now - t0;
                // (Closing: from the moment the night starts to part, or at once when the show is cut off.)
                if (shutAt < 0f && (b.over || u.gone || u.by == null || (BreakPartAt(u) is float p && p >= 0f && now >= p + 0.45f))) shutAt = now;
                if (shutAt >= 0f) b.close = 1f - Mathf.Clamp01((now - shutAt) / (live ? 1.35f : 0.5f));
                if (b.close <= 0f) return false;
                BreakBoardStep(u, b, since);
                return true;
            }, () =>
            {
                b.floor.Free();
                if (b.map != null) Destroy(b.map);
                b.map = null;
            }) { tick = UltTick.Real });

            // What is thrown up at his feet: wood off the board, sparks, a low uneven dust - no rings.
            BreakChips(b, at, 16, Vector3.zero, 3.6f);
            BreakDust(at, 30, 0.5f, 5.5f, Vector3.zero, 1.05f);
            BreakDust(at, 10, 0.2f, 1.8f, Vector3.zero, 1.5f);
            SparkBurst(at + Vector3.up * 0.15f, 30, BreakSpark(u), Vector3.up, 75f, 3f, 11f, 0.8f, 0.045f);
            Flare(at + Vector3.up * 1.2f, ink.key, 6f, 12f, 0.5f);
            var me = Viewer;
            float d = me != null ? Vector3.Distance(me.Hips.position, at) : 20f;
            Shake(me != null && me == u.by ? 0.2f : 0.16f * Mathf.Clamp01(1f - d / 30f), 0.45f);
        }

        /// <summary>The piece's sparks (red on this screen if it is the other side's).</summary>
        Color BreakSpark(UltShow u, bool deep = false) => SwordSide(u.by, deep ? BreakInkOf(u).ember : BreakInkOf(u).spark);

        void BreakFree(UltShow u)
        {
            var b = BreakOf(u);
            if (b == null) return;
            b.over = true;
            if (b.map != null) Destroy(b.map);
            b.map = null;
        }

        /// <summary>The match's board and its 64 squares, if there is one (SwordFightArena).</summary>
        void BreakArena(BreakBoard b)
        {
            var go = GameObject.Find("Sword Fight arena (demo)");
            if (go == null) return;
            b.arena = go.transform;
            b.squares = new Transform[64];
            for (int i = 0; i < 8; i++)
                for (int j = 0; j < 8; j++) b.squares[j * 8 + i] = b.arena.Find($"Square {(char)('a' + i)}{j + 1}");
        }

        /// <summary>Whether a square of the board is where it belongs (not fallen, sunk or broken up).</summary>
        static bool BreakHere(Transform square) => square != null && square.gameObject.activeInHierarchy && square.localPosition.y > -0.42f && square.up.y > 0.98f;

        /// <summary>The board each frame: how far the key's splits have run, what is left on it of the blows, its light.</summary>
        void BreakBoardStep(UltShow u, BreakBoard b, float since)
        {
            float now = RealClock;
            if (b.squares != null && now - b.hereAt > 0.08f)
            {
                b.hereAt = now;
                var rows = new int[4];
                for (int i = 0; i < 64; i++) if (BreakHere(b.squares[i])) rows[i / 16] |= 1 << (i % 16);
                b.here = new Vector4(rows[0], rows[1], rows[2], rows[3]);
            }
            // The whole board in the half second the seven rings took (0.06 .. 0.55 s).
            float k = Mathf.Clamp01((since - 0.03f) / 0.52f);
            b.castFront = 27f * (1f - (1f - k) * (1f - k));
            Vector3 feet = u.by != null ? FloorUnder(u.by) : b.lastFeet;
            if (Flat(feet - b.lastFeet).magnitude < 3f) b.walked += Flat(feet - b.lastFeet).magnitude;
            b.lastFeet = feet;
            if (now - b.mapAt > 0.045f)
            {
                b.mapAt = now;
                BreakMap(b, u.Playing);
            }
            var block = b.floor.block;
            BreakPaint(b.floor, b.floor.ink == BreakBishop ? 0.55f : 1f);   // (white light in the splits read as lightning: silver)
            Vector2 cast = BreakPlace(b, u.castAt), here = BreakPlace(b, feet), fan = BreakPlace(b, b.fanAt);
            float settle = Smooth01((since - 0.55f) / 0.9f), dim = b.close * b.close;
            float strength = Mathf.Lerp(1f, 0.82f, settle) * Mathf.Lerp(0f, 1f, b.close);
            block.SetTexture(BreakMapId, b.map);
            block.SetFloat(BreakHalfId, b.half);
            block.SetFloat(BreakClockId, now % 600f);
            block.SetVector(BreakHereId, b.here);
            block.SetVector(BreakCastId, new Vector4(cast.x, cast.y, b.castFront, strength));
            block.SetVector(BreakNowId, new Vector4(here.x, here.y, Mathf.Lerp(1.7f, b.near, settle) * dim, Mathf.Lerp(0.75f, 0.17f, settle) * dim));
            block.SetVector(BreakThickId, new Vector4(b.mid.x, b.mid.z, b.fanEdgeFront, 0f));
            block.SetVector(BreakFanAtId, new Vector4(fan.x, fan.y, b.fanReach, b.fanHalf));
            block.SetVector(BreakFanWayId, new Vector4(b.fanWay.x, b.fanWay.z, b.fanFront, b.fanHard * b.close));
            block.SetVector(BreakFanNowId, new Vector4(b.fanHeat * dim, b.fanEdge * dim, b.fanFlare, b.fanFlash));
            b.floor.Show(true);
            b.floor.Apply();
        }

        static Vector2 BreakPlace(BreakBoard b, Vector3 p) => new Vector2(p.x - b.mid.x, p.z - b.mid.z);

        /// <summary>A blow on the board: it splits <paramref name="wide"/> m round there, <paramref name="hard"/> 0..1 how finely,
        /// <paramref name="gold"/> how hot; it holds <paramref name="hold"/> s and closes over <paramref name="fade"/> s.</summary>
        BreakBlow BreakStrike(BreakBoard b, Vector3 at, float wide, float hard, float gold, float hold, float fade, Vector3? to = null)
        {
            if (b == null) return null;
            var blow = new BreakBlow { a = BreakPlace(b, at), b = BreakPlace(b, to ?? at), wide = wide, hard = hard, gold = gold, born = Clock, hold = hold, fade = fade };
            b.blows.Add(blow);
            if (b.blows.Count > 90) b.blows.RemoveAt(0);
            b.mapAt = -1f;
            return blow;
        }

        /// <summary>The blows drawn into the little picture the shader reads (R how hard, G how hot), a few times a second.</summary>
        void BreakMap(BreakBoard b, bool playing)
        {
            if (b.map == null) return;
            const int N = BreakMapSide;
            System.Array.Clear(b.px, 0, b.px.Length);
            float cell = b.half * 2f / N, carpet = Params != null ? Params.kwCarpet : 6f;
            for (int i = b.blows.Count - 1; i >= 0; i--)
            {
                var w = b.blows[i];
                float age = Clock - w.born;
                // (A step of the road stays while the road reaches that far back.)
                if (w.walked >= 0f && playing && b.walked - w.walked < carpet) w.hold = age + 0.05f;
                float left = 1f - Mathf.Clamp01((age - w.hold) / Mathf.Max(0.01f, w.fade));
                if (left <= 0f) { b.blows.RemoveAt(i); continue; }
                float open = Mathf.Clamp01((age + 0.02f) / 0.09f);
                float hard = w.hard * open * Mathf.Sqrt(left), gold = w.gold * (0.58f + 0.42f * Mathf.Exp(-age / 0.8f)) * left;
                Vector2 lo = Vector2.Min(w.a, w.b) - Vector2.one * w.wide, hi = Vector2.Max(w.a, w.b) + Vector2.one * w.wide;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((lo.x + b.half) / cell), 0, N - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((hi.x + b.half) / cell), 0, N - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((lo.y + b.half) / cell), 0, N - 1), y1 = Mathf.Clamp(Mathf.CeilToInt((hi.y + b.half) / cell), 0, N - 1);
                Vector2 ab = w.b - w.a;
                float len = ab.sqrMagnitude;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2((x + 0.5f) * cell - b.half, (y + 0.5f) * cell - b.half);
                        float f = len > 1e-5f ? Mathf.Clamp01(Vector2.Dot(p - w.a, ab) / len) : 0f;
                        float d = (p - w.a - ab * f).magnitude / w.wide;
                        if (d >= 1f) continue;
                        float fall = 1f - d * d;
                        ref var px = ref b.px[y * N + x];
                        byte r = (byte)(255f * Mathf.Clamp01(hard * Mathf.Sqrt(fall))), g = (byte)(255f * Mathf.Clamp01(gold * fall));
                        if (r > px.r) px.r = r;
                        if (g > px.g) px.g = g;
                    }
            }
            b.map.SetPixels32(b.px);
            b.map.Apply(false, false);
        }

        // ---------------------------------------------------------------- the squares enemies stand on

        /// <summary>The key reaching the enemies (in place of the unfolding squares): as the splits reach each one's square its edge
        /// goes red-hot and cools, with the same mark (sound, order, six at most) at the same moment as before.</summary>
        void BreakUnfold(UltShow u)
        {
            SwordBoardUnfold(u);
            var s = BrdOf(u);
            var red = new HashSet<Vector2Int>();
            Vector2Int from = u.fromCell;
            var caster = u.by;
            int reached = 0, ticks = 0;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (!BrdLive(u) || age > 1.35f) return false;
                while (reached < 7 && age >= 0.06f + 0.07f * (reached + 1))
                {
                    reached++;
                    var me = Viewer;
                    foreach (var p in RagdollPawn.All)
                    {
                        if (p == null || p == caster || caster == null || !Teams.AreEnemies(p.Team, caster.Team)) continue;
                        Vector2Int pc = Cell(p.Hips.position);
                        if (BrdRing(pc - from) != reached || !red.Add(pc)) continue;
                        BreakRim(u, pc, 1.35f - age);
                        if (ticks >= 6) continue;
                        float level = (me != null && me == p ? 0.6f : 0.45f) * (me != null && me == caster ? 1f : UltHeard(p.Hips.position));
                        UltClip(UltClipId.Tick, level, 1f + 0.1f * ticks);
                        SwordBoardMark(level, 1f + 0.1f * ticks);
                        ticks++;
                    }
                }
                return true;
            }) { tick = UltTick.Real });
        }

        /// <summary>One square's edge red-hot for <paramref name="life"/> s: iron out of the fire, cooling.</summary>
        void BreakRim(UltShow u, Vector2Int cell, float life)
        {
            Vector3 at = CellFlat(cell);
            at.y = BoardFloorNow(u, cell, BrdOf(u).refY) + 0.028f;
            const float Half = 1.2f;
            float side = CellSize * 0.5f - 0.02f;
            var part = BreakMake("rim", meshBreakFlat, matBreakRim, BreakInkOf(u));
            part.tf.position = at;
            part.tf.localScale = new Vector3(Half * 2f, 1f, Half * 2f);
            life = Mathf.Max(0.35f, life);
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= life) return false;
                float cool = Mathf.Clamp01((age - 0.18f) / (life - 0.18f));
                BreakPaint(part, 1f);
                part.block.SetFloat(BreakHalfId, Half);
                part.block.SetVector(BreakThickId, new Vector4(side, 0f, 0f, 0f));
                part.block.SetFloat(BreakHeatId, Mathf.Clamp01(age / 0.05f) * Mathf.Lerp(1.55f, 0f, Mathf.Pow(cool, 1.4f)));
                part.block.SetFloat(BreakFlareId, GameSettings.FlashScale * Mathf.Exp(-age / 0.12f));
                part.block.SetFloat(BreakClockId, RealClock % 600f);
                part.Show(true);
                part.Apply();
                return true;
            }, part.Free) { tick = UltTick.Real });
        }

        // ---------------------------------------------------------------- dust, wood, haze

        /// <summary>Dust kicked up low off the floor, unevenly: two or three gusts to one side and the other, never a ring.</summary>
        void BreakDust(Vector3 at, int count, float spread, float speed, Vector3 push, float size = 0.7f)
        {
            int gusts = count > 12 ? 4 : 2;
            for (int i = 0; i < count; i++)
            {
                float turn = (i % gusts) * 2.4f + at.x * 1.7f + at.z * 2.3f + Random.Range(-0.75f, 0.75f);
                var way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                if (push.sqrMagnitude > 1e-4f) way = (way * 0.55f + push.normalized).normalized;
                float go = speed * Random.Range(0.25f, 1f);
                smoke.Emit(at + way * Random.Range(0.05f, spread) + Vector3.up * Random.Range(0.05f, 0.16f), way * go + Vector3.up * Random.Range(0.08f, 0.35f),
                    size * Random.Range(0.45f, 1.15f), Random.Range(0.6f, 1.5f), (Color32)Color.Lerp(SwordDust * 0.75f, SwordDust, Random.value), Random.Range(-40f, 40f));
            }
        }

        readonly List<BreakPart> breakBits = new List<BreakPart>();

        /// <summary>Chips and splinters of the board's own wood thrown up from <paramref name="at"/>, falling and lying a moment.</summary>
        void BreakChips(BreakBoard b, Vector3 at, int count, Vector3 push, float speed)
        {
            var wood = BreakWood(b, at);
            if (wood == null) return;
            for (int i = 0; i < count; i++)
            {
                var mesh = meshBreakChips[Random.Range(0, meshBreakChips.Length)];
                var way = Random.insideUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.8f + 0.55f;
                BreakFling("chip", mesh, wood, at + new Vector3(Random.Range(-0.25f, 0.25f), 0.03f, Random.Range(-0.25f, 0.25f)),
                    way * (speed * Random.Range(0.45f, 1f)) + push, Random.Range(0.8f, 1.5f), Random.Range(1.1f, 1.9f), at.y, true);
            }
        }

        /// <summary>A thing thrown: it flies, turns, bounces once off the floor and lies, then sinks away.</summary>
        void BreakFling(string name, Mesh mesh, Material mat, Vector3 at, Vector3 speed, float size, float life, float floor, bool lit, UltShow u = null)
        {
            if (breakBits.Count > 110) return;
            var part = BreakMake(name, mesh, mat, u != null ? BreakInkOf(u) : null);
            breakBits.Add(part);
            if (lit) part.mr.lightProbeUsage = LightProbeUsage.BlendProbes;
            var turn = Random.rotation;
            var axis = Random.onUnitSphere;
            var ext = mesh.bounds.extents;
            float spin = Random.Range(240f, 760f), thick = Mathf.Max(0.02f, lit ? 0.8f * Mathf.Min(ext.x, Mathf.Min(ext.y, ext.z)) : 0f) * size;
            Vector3 v = speed;
            bool rest = false;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= life) return false;
                if (!rest)
                {
                    v += Vector3.down * 14f * dt;
                    at += v * dt;
                    turn = Quaternion.AngleAxis(spin * dt, axis) * turn;
                    if (at.y < floor + thick && v.y < 0f && floor - at.y < 0.6f)
                    {
                        at.y = floor + thick;
                        if (v.y < -1.6f) { v = new Vector3(v.x * 0.45f, -v.y * 0.28f, v.z * 0.45f); spin *= 0.5f; }
                        else
                        {
                            rest = true;
                            // (lying on its flat side)
                            Vector3 f = turn * Vector3.forward;
                            turn = Quaternion.FromToRotation(f, f.y >= 0f ? Vector3.up : Vector3.down) * turn;
                        }
                    }
                }
                float k = 1f - Mathf.Clamp01((age - (life - 0.3f)) / 0.3f);
                part.tf.SetPositionAndRotation(at, turn);
                part.tf.localScale = Vector3.one * (size * k);
                if (!lit)
                {
                    BreakPaint(part, 1f);
                    part.block.SetFloat(BreakHeatId, 0.35f * Mathf.Exp(-age / 0.30f));
                    part.block.SetFloat(BreakFlareId, GameSettings.FlashScale * 0.35f * Mathf.Exp(-age / 0.08f));
                    part.Apply();
                }
                part.Show(true);
                return true;
            }, () =>
            {
                breakBits.Remove(part);
                part.Free();
            }) { tick = UltTick.Show });
        }

        /// <summary>The wood of the square under <paramref name="at"/> (its own lit material), or none.</summary>
        Material BreakWood(BreakBoard b, Vector3 at)
        {
            if (b == null || b.squares == null) return null;
            Vector2 p = BreakPlace(b, at);
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x / CellSize) + 4, 0, 7), z = Mathf.Clamp(Mathf.FloorToInt(p.y / CellSize) + 4, 0, 7);
            var r = BreakSquare(b.squares[z * 8 + x]);
            return r != null ? r.sharedMaterial : null;
        }

        /// <summary>A square's own block of wood among what stands on it (the band, a rail, the frame): the biggest.</summary>
        static MeshRenderer BreakSquare(Transform square)
        {
            if (square == null) return null;
            MeshRenderer best = null;
            float most = 0f;
            foreach (var r in square.GetComponentsInChildren<MeshRenderer>())
            {
                if (r == null || !r.enabled) continue;
                Vector3 s = r.bounds.size;
                float big = s.x * s.y * s.z;
                if (big > most) { most = big; best = r; }
            }
            return best;
        }

        /// <summary>From the last drop of the night until the end: the piece's own dust of gold hanging and turning round the caster
        /// and smoke lying low over the splits (in place of the northern lights).</summary>
        void BreakHaze(UltShow u)
        {
            var ink = BreakInkOf(u);
            // The king stands in gold dust; the rook in the dust of his own stones, slower and lower; the bishop in a little silver
            // (his threads are his own, UltBreak.Bishop.cs); the knight in sparks off his mane.
            bool stone = RrSword(u), silver = HdSword(u), mane = NmSword(u), silk = CkSword(u);
            float many = stone ? 34f : silver ? 22f : mane ? 30f : silk ? 38f : 64f, high = stone ? 1.5f : 2.6f;
            float gold = 0f, low = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (u.gone || u.by == null || !ults.Contains(u)) return false;
                if (RealClock - u.t0Real < NightDropAt[NightDropAt.Length - 1]) return true;
                if (!u.Playing) return false;
                float g = Mathf.Max(1f, GiantScaleOf(u.by));
                Vector3 feet = FloorUnder(u.by);
                gold += dt * many;
                while (gold >= 1f)
                {
                    gold -= 1f;
                    float a = Random.value * Mathf.PI * 2f, r = Mathf.Lerp(0.6f, 5.2f, Mathf.Sqrt(Random.value)) * g;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 p = feet + way * r + Vector3.up * (Random.Range(0.05f, high) * g);
                    motes.Emit(p, new Vector3(-way.z, 0f, way.x) * Random.Range(0.12f, 0.5f) + Vector3.up * Random.Range(-0.12f, 0.22f),
                        Random.Range(0.018f, 0.046f) * g, Random.Range(1.4f, 2.8f), Tint(Random.value < 0.25f ? BreakSpark(u) : SwordSide(u.by, ink.mote), Random.value * 0.2f));
                }
                if (silk && CkStill(u)) return true;   // (the queen's held breath: gold dust and nothing else)
                low += dt * 13f;
                while (low >= 1f)
                {
                    low -= 1f;
                    float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.8f, 4.2f) * g;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    smoke.Emit(feet + way * r + Vector3.up * 0.12f, new Vector3(-way.z, 0f, way.x) * Random.Range(0.1f, 0.45f) + Vector3.up * Random.Range(0.02f, 0.10f),
                        Random.Range(0.8f, 1.6f) * g, Random.Range(1.8f, 3.2f), (Color32)Color.Lerp(SwordDust * 0.75f, SwordDust, Random.value), Random.Range(-14f, 14f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>The walk judged (UltBrilliantJudge): the board splits wide under him once more, as far as the grade's stamp of
        /// painted squares went, and its squares lift.</summary>
        void BreakJudge(UltShow u, Vector3 at, int grade)
        {
            if (NmSword(u)) NmBreakEnd(u, at);
            var b = BreakOf(u);
            float wide = grade == RagdollPawn.GradeBrilliant ? 6.5f : grade == RagdollPawn.GradeGreat ? 4.5f : grade == RagdollPawn.GradeBest ? 2.6f : 0f;
            if (wide > 0f)
            {
                BreakStrike(b, at, wide * 0.45f, 1f, 1f, 2.6f, 1.6f);
                BreakStrike(b, at, wide, 0.78f, 0.55f, 2.6f, 1.6f);
                BreakDust(at, 26, 0.6f, 5f, Vector3.zero, 1.1f);
                BreakChips(b, at, 12, Vector3.zero, 3.4f);
                SparkBurst(at + Vector3.up * 0.15f, 24, BreakSpark(u), Vector3.up, 75f, 3f, 9f, 0.7f, 0.04f);
                Flare(at + Vector3.up * 1.2f, BreakInkOf(u).key, 4f, 11f, 0.5f);
            }
            if (grade == RagdollPawn.GradeBrilliant) BreakShatter(u, at, 11f);
            else if (grade == RagdollPawn.GradeGreat) BreakShatter(u, at, 7f);
        }

        // ---------------------------------------------------------------- the end: the squares lift

        /// <summary>The board's squares lifting out round <paramref name="at"/> (in place of UltShatter's drawn boxes): the board's
        /// own blocks of wood, torn and lit from below, in the order the last blow ran over them; a hole into the dark under each;
        /// back down at the same times as before. None of them comes between this screen's camera and its player.</summary>
        void BreakShatter(UltShow u, Vector3 at, float radius)
        {
            var b = BreakOf(u);
            if (b == null || b.squares == null) { UltShatter(at, radius, true); return; }
            float settleSum = 0f;
            int settleCount = 0;
            Vector3 blow = b.cutSet ? b.fanAt : at;
            for (int i = 0; i < 64; i++)
            {
                var square = b.squares[i];
                if (!BreakHere(square)) continue;
                Vector3 c = square.position;
                float far = Flat(c - at).magnitude;
                if (far > radius || Random.value < 0.10f + far / radius * 0.32f) continue;
                var wood = BreakSquare(square);
                if (wood == null) continue;
                Vector3 off = Flat(c - blow);
                float aside = b.cutSet && off.sqrMagnitude > 0.5f ? Mathf.Max(0f, Vector3.Angle(off, b.fanWay) * Mathf.Deg2Rad - b.fanHalf) : 0f;
                float wave = b.order != null ? b.order(c) : off.magnitude / 18f + aside * 0.16f;
                float rise = Random.Range(0.9f, 3.6f) * (1f - far / (radius * 1.5f)), spin = Random.Range(-26f, 26f), stay = Random.Range(1.6f, 2.4f);
                settleSum += wave + 0.25f + stay;
                settleCount++;
                BreakTile(u, square, wood, wave, rise, spin, stay, b.y);
            }
            if (settleCount > 0) SwordBoardShatterSound(at, settleSum / settleCount);
        }

        void BreakTile(UltShow u, Transform square, MeshRenderer wood, float wave, float rise, float spin, float stay, float floor)
        {
            var filter = wood.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;
            var tile = new GameObject("Ult break tile").transform;
            tile.SetParent(root, false);
            SwordSelfSided(tile);   // (the board's wood, nobody's colour)
            var body = new GameObject("wood");
            body.transform.SetParent(tile, false);
            body.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var mr = body.AddComponent<MeshRenderer>();
            mr.sharedMaterials = wood.sharedMaterials;
            mr.enabled = false;
            Vector3 home = square.position;
            Quaternion turn = square.rotation;
            var bt = body.transform;
            Quaternion inTurn = Quaternion.Inverse(turn) * wood.transform.rotation;
            Vector3 inAt = Quaternion.Inverse(turn) * (wood.transform.position - home), size = wood.transform.lossyScale;
            float under = Vector3.Dot(wood.bounds.min - home, Vector3.up);
            var ink = BreakInkOf(u);
            var glow = BreakMake("tile light", filter.sharedMesh, matBreakSeams, ink);
            for (int s = 1; s < filter.sharedMesh.subMeshCount; s++) glow.mr.sharedMaterials = BreakSame(matBreakSeams, filter.sharedMesh.subMeshCount);
            var pit = BreakMake("tile pit", meshBreakFlat, matBreakPit, ink);
            pit.tf.position = new Vector3(home.x, floor + 0.024f, home.z);
            float half = CellSize * 0.5f + 0.08f, side = CellSize * 0.5f - 0.03f;
            pit.tf.localScale = new Vector3(half * 2f, 1f, half * 2f);
            var axis = Random.onUnitSphere;
            axis.y *= 0.35f;
            axis = axis.normalized;
            float bob = Random.Range(0f, 6f), clear = 1f;
            bool crumbled = false;
            anims.Add(new Ongoing((age, dt) =>
            {
                float a = age - wave;
                if (a < 0f) return true;
                if (!crumbled)
                {
                    crumbled = true;
                    BreakDust(new Vector3(home.x, floor, home.z), 4, CellSize * 0.6f, 1.4f, Vector3.zero, 0.7f);
                    BreakChips(BreakOf(u), new Vector3(home.x + Random.Range(-0.8f, 0.8f), floor, home.z + Random.Range(-0.8f, 0.8f)), 2, Vector3.zero, 3f);
                }
                float lift, tilt, heat;
                if (a < 0.25f)
                {
                    float f = a / 0.25f;
                    lift = 0.22f * Smooth01(f);
                    tilt = 0f;
                    heat = f;
                }
                else if (a < 0.25f + stay)
                {
                    float f = Smooth01((a - 0.25f) / stay * 1.6f);
                    lift = Mathf.Lerp(0.22f, rise, f) + 0.10f * f * Mathf.Sin(a * 2.4f + bob);
                    tilt = spin * f + 4f * f * Mathf.Sin(a * 1.7f + bob);
                    heat = 1f;
                }
                else
                {
                    float f = (a - 0.25f - stay) / 0.9f;
                    if (f >= 1f) return false;
                    // (falling home: slow to let go, then all its weight)
                    float down = 1f - f * f * (2.2f - 1.2f * f);
                    lift = Mathf.Max(0f, rise * down);
                    tilt = spin * down;
                    heat = 1f - Smooth01(f);
                }
                clear = Mathf.MoveTowards(clear, BreakClear(home), dt * 4f);
                lift = Mathf.Lerp(Mathf.Min(lift, 0.12f), lift, clear);
                tilt *= clear;
                var q = Quaternion.AngleAxis(tilt, axis);
                Vector3 p = home + Vector3.up * lift;
                bt.SetPositionAndRotation(p + q * (turn * inAt), q * turn * inTurn);
                bt.localScale = size;
                mr.enabled = lift > 0.004f;
                Vector3 up = q * Vector3.up;
                glow.tf.SetPositionAndRotation(bt.position, bt.rotation);
                glow.tf.localScale = size;
                BreakPaint(glow, 1f);
                glow.block.SetVector(BreakUnderId, new Vector4(up.x, up.y, up.z, -Vector3.Dot(up, p + up * under)));
                glow.block.SetFloat(BreakHeatId, Mathf.Lerp(0.30f, 0.85f, UltNight) * heat * Mathf.Clamp01(lift / 0.3f));
                glow.Show(lift > 0.05f);
                glow.Apply();
                BreakPaint(pit, 1f);
                pit.block.SetFloat(BreakHalfId, half);
                pit.block.SetVector(BreakThickId, new Vector4(side, 1.5f, 0f, 0f));
                pit.block.SetFloat(BreakHeatId, Mathf.Lerp(0.28f, 0.55f, UltNight) * (1f + 0.2f * Mathf.Sin(a * 5f + bob)) * heat);
                pit.block.SetFloat(BreakAlphaId, Mathf.Clamp01((lift - 0.03f) / 0.06f));
                pit.block.SetFloat(BreakClockId, RealClock % 600f);
                pit.Show(lift > 0.03f);
                pit.Apply();
                return true;
            }, () =>
            {
                if (tile != null) Destroy(tile.gameObject);
                glow.Free();
                pit.Free();
            }) { tick = UltTick.Show });
        }

        static Material[] BreakSame(Material m, int count)
        {
            var all = new Material[count];
            for (int i = 0; i < count; i++) all[i] = m;
            return all;
        }

        /// <summary>1 where a lifted square is in nobody's way, 0 near this screen's camera and between it and its player.</summary>
        float BreakClear(Vector3 p)
        {
            var cam = ViewCamera;
            if (cam == null) return 1f;
            Vector3 eye = cam.transform.position;
            if (eye.y > p.y + 9f) return 1f;   // (seen from high above)
            Vector2 a = new Vector2(eye.x, eye.z), b = a;
            if (Viewer != null) b = new Vector2(Viewer.Hips.position.x, Viewer.Hips.position.z);
            Vector2 ab = b - a, q = new Vector2(p.x, p.z);
            if (ab.magnitude > 14f) ab = ab.normalized * 14f;
            float f = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
            return Smooth01(((q - a - ab * f).magnitude - 1.7f) / 1.4f);
        }

        // ---------------------------------------------------------------- the end: the night parts

        /// <summary>How long the cut is drawn before the night opens (s), how long it opens, and how long the lights take to be back
        /// behind it.</summary>
        const float BreakCutDraw = 0.16f, BreakPartTime = 1.44f, BreakLightsBack = 0.10f;

        /// <summary>When a show's night starts to part (real time), below 0 while that is not known. Cut off: never.</summary>
        float BreakPartAt(UltShow u)
        {
            if (u.hitReal >= 0f)
            {
                float from = u.grade == RagdollPawn.GradeBrilliant ? 1.6f : u.grade == RagdollPawn.GradeInaccuracy ? 0.5f : u.grade == RagdollPawn.GradeBlunder ? 0.2f : 1.3f;
                return u.hitReal + from;
            }
            return u.endReal >= 0f && !u.cut ? u.endReal : -1f;
        }

        /// <summary>UltEnvelope's way out for a show that parts its night: full until the cut has been drawn, then the room's lights
        /// are back at once - behind the dark sheet BreakNight draws, which opens along the cut.</summary>
        float BreakNightOff(UltShow u)
        {
            float at = BreakPartAt(u);
            return at < 0f ? 1f : 1f - Mathf.Clamp01((RealClock - at - BreakCutDraw) / BreakLightsBack);
        }

        /// <summary>Each frame of a show (UltBrilliantStep): once its night starts to go, the sheet and its cut.</summary>
        void BreakNight(UltShow u)
        {
            var b = BreakOf(u);
            if (b == null || b.parted) return;
            float at = BreakPartAt(u);
            if (at < 0f || RealClock < at) return;
            b.parted = true;
            // Another night still on keeps the world dark: nothing to part.
            foreach (var o in ults) if (o != u && UltEnvelope(o) > 0.05f) return;
            BreakBuild();
            if (matBreakNight == null) return;
            float dark = UltDarkness(u), t0 = at;
            Vector3 a = b.cutSet ? b.cutA : u.castAt + Vector3.up * 2.6f - Vector3.right * 6f, c = b.cutSet ? b.cutB : u.castAt + Vector3.up * 0.4f + Vector3.right * 6f;
            var block = new MaterialPropertyBlock();
            var ink = BreakInkOf(u);
            Vector4 line = new Vector4(-1f, 0.42f, 1f, -0.30f), line2 = new Vector4(1f, 0.46f, -1f, -0.36f), line3 = new Vector4(-0.3f, 1f, 0.35f, -1f);
            bool lineSet = false, two = b.cut2Set, three = two && b.cut3Set;
            // A cut's two ends on this screen, drawn out across the whole picture through its middle third.
            Vector4 Across(Camera cam, Vector3 from, Vector3 to, Vector4 was)
            {
                Vector3 va = cam.WorldToViewportPoint(from), vb = cam.WorldToViewportPoint(to);
                if (va.z <= 0.3f || vb.z <= 0.3f) return was;
                Vector2 pa = new Vector2(va.x * 2f - 1f, va.y * 2f - 1f), pb = new Vector2(vb.x * 2f - 1f, vb.y * 2f - 1f);
                if ((pb - pa).magnitude <= 0.25f) return was;
                Vector2 way = (pb - pa).normalized, mid = (pa + pb) * 0.5f;
                mid = new Vector2(Mathf.Clamp(mid.x, -0.3f, 0.3f), Mathf.Clamp(mid.y, -0.3f, 0.35f));
                if (Mathf.Abs(way.y) > 0.9f) way = new Vector2(0.45f, way.y).normalized;
                return new Vector4(mid.x - way.x * 1.35f, mid.y - way.y * 1.35f, mid.x + way.x * 1.35f, mid.y + way.y * 1.35f);
            }
            // Two that would lie almost along each other on this screen are turned apart: it is to be seen that there are more than one.
            void Apart(ref Vector4 a1, Vector4 b1)
            {
                Vector2 mid = new Vector2(a1.x + a1.z, a1.y + a1.w) * 0.5f, wa = new Vector2(a1.z - a1.x, a1.w - a1.y), wb = new Vector2(b1.z - b1.x, b1.w - b1.y);
                float d = Mathf.DeltaAngle(Mathf.Atan2(wb.y, wb.x) * Mathf.Rad2Deg, Mathf.Atan2(wa.y, wa.x) * Mathf.Rad2Deg);
                if (d > 90f) d -= 180f; else if (d < -90f) d += 180f;
                const float Least = 27f;
                if (Mathf.Abs(d) >= Least) return;
                Vector2 way = Quaternion.Euler(0f, 0f, (d >= 0f ? 1f : -1f) * (Least - Mathf.Abs(d))) * wa * 0.5f;
                a1 = new Vector4(mid.x - way.x, mid.y - way.y, mid.x + way.x, mid.y + way.y);
            }
            anims.Add(new Ongoing((age, dt) =>
            {
                float t = RealClock - t0;
                if (t >= BreakCutDraw + BreakPartTime) return false;
                var cam = ViewCamera;
                if (cam == null) return true;
                // The cut on this screen: where the last blow's two ends are, kept once it has been drawn.
                if (!lineSet || t < BreakCutDraw)
                {
                    line = Across(cam, a, c, line);
                    if (two) line2 = Across(cam, b.cut2A, b.cut2B, line2);
                    if (three)
                    {
                        line3 = Across(cam, b.cut3A, b.cut3B, line3);
                        Apart(ref line2, line);
                        Apart(ref line3, line);
                        Apart(ref line3, line2);
                        Apart(ref line3, line);
                    }
                    lineSet = true;
                }
                float open = Mathf.Clamp01((t - BreakCutDraw - 0.06f) / (BreakPartTime - 0.06f));
                float sheet = Mathf.Clamp01((t - BreakCutDraw) / BreakLightsBack);
                block.SetColor(BreakEdgeId, SwordSide(u.by, ink.edge));
                block.SetColor(BreakLipId, SwordSide(u.by, ink.lip));
                block.SetFloat(BreakWarmId, ink.warm);
                block.SetVector(BreakLineId, line);
                block.SetVector(BreakLine2Id, line2);
                block.SetVector(BreakLine3Id, line3);
                block.SetFloat(BreakDarkId, Mathf.Lerp(1f, 0.13f, dark));
                block.SetFloat(BreakSheetId, sheet * (1f - Smooth01((open - 0.72f) / 0.28f)));
                // (One cut in 0.16 s; two, one after the other in the same time.)
                block.SetVector(BreakRunId, three ? new Vector4(Mathf.Clamp01(t / 0.07f), Mathf.Clamp01((t - 0.045f) / 0.07f), Mathf.Clamp01((t - 0.09f) / 0.07f), 3f)
                    : two ? new Vector4(Mathf.Clamp01(t / 0.10f), Mathf.Clamp01((t - 0.06f) / 0.10f), 0f, 2f)
                    : new Vector4(Mathf.Clamp01(t / BreakCutDraw), 0f, 0f, 1f));
                block.SetFloat(BreakOpenId, open <= 0f ? 0f : 0.05f * Mathf.Clamp01(open * 8f) + 2.5f * open * open * (1.6f - 0.6f * open));
                block.SetFloat(BreakFlashId, GameSettings.FlashScale);
                block.SetFloat(BreakClockId, RealClock % 600f);
                Graphics.DrawMesh(meshBreakWhole, Matrix4x4.identity, matBreakNight, 0, cam, 0, block, ShadowCastingMode.Off, false);
                return true;
            }) { tick = UltTick.Real });
        }
    }
}
