using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1033 성검 소환 on the screens (the rules in RagdollPawn.HolyDescent.cs; 사용자 12-08 with the previz video: "현재 비숍
    /// 스킬 색 … 칼은 실제 비숍 검으로 … 칼 스킨이 바뀌면 그 칼 스킨으로 … 현재 칼 읽어줘 … 연출은 동영상에서 보는 것보다 훨씬
    /// 멋있는 연출"). In the bishop's own silver (#C2C9D3, BSilver of his F and E), the other side's red on this screen
    /// (SwordSide, as R534 draws F and E); the four middle squares red on every screen (where it will strike: danger for
    /// everyone). Real things rather than marks (the R1028-R1030 line: "ai 스러운" neon goes): metal chains, a hole torn in
    /// the clouds with light pouring through it, a real light, his own sword.
    ///
    ///   the rise    silver motes winding up round him, the air he pushes down raising dust; the clouds over the middle
    ///               start to turn and darken; out of a hatch in the board's middle (the four squares' shared corner) a
    ///               chain winch comes up, iron and steel (② 다듬기, 사용자 "가운데에 쇠사슬 장치가 있고 그걸 모든 기물에
    ///               걸리게"): a flanged base bolted to the board, a drum with chain wound on it, four capstan bars, a domed
    ///               cap - lit metal made here in code, landing with a thud of dust
    ///   the chains  from the drum a chain of real gold links (lit, with a warm glow running along it; ② 다듬기 5, was
    ///               steel) shoots out to every enemy at once - the drum spinning back as they pay out - coils round its body
    ///               and snaps tight; the square the enemy stood on flashes red once; the four middle squares start to burn red
    ///   the drag    the drum winds them in slowly (② 다듬기 5: 2.6 s, five heaves - each a turn of the drum with a clank of
    ///               gold sparks and dust, the chains snapping taut and flaring, the bodies scraping dust off the board and
    ///               writhing), the chain piling up on it, until they hang chained over the four squares round it
    ///   the sword   his sword leaves his hip and flies up into the clouds; a gate of light tears open there (a turning hole
    ///               in the clouds, rays, a shaft of light - a volume of light, Skill Light Shaft, with a pool of it, rings
    ///               and motes drifting down where it strikes the board (② 다듬기 6) - and a real spot light down onto the
    ///               board) and out of it comes
    ///               his sword as a giant hologram (② 다듬기, 사용자 "칼은 후처리로 홀로그램 같이 거대하게 동영상처럼"): the
    ///               very model he carries (SwordFightPawn.SwordModel - so a sword skin carries over) drawn in projected
    ///               light (ChessFight/Skill Holo, R1028's: bright edges, a faint body, bands of light running along it,
    ///               flickers, slices jumping), 5.5 squares long; the picture itself goes a little holographic while it is
    ///               there (a colour split and more bloom: a volume of this file's own); it flickers in, comes down slowly,
    ///               turning, hangs trembling over the winch, draws up a little and plunges
    ///   the blow    a hit stop, a white flash and a shock through the camera, the sword driven through the winch into the
    ///               board, the winch bursting (its cap, bars and bolts thrown, its drum crushed), the chains bursting,
    ///               dust thrown out in two rings, a shell of light, four glowing cracks running out along the diagonals
    ///               (the way the four are thrown), sparks and chips, a pillar of light up to the gate, his F_Hit on each
    ///               one thrown and a smoking trail behind it
    ///   the end     the sword stays, ringing, blazing white-hot for 0.8 s and throwing light orbs out wide off the whole
    ///               blade (big soft ones among the small), then crumbles away like dust, softly, over 2 s while he still
    ///               hangs there and his camera holds back on it: grains going in patches from the hilt down to the board,
    ///               the holes' rims glowing, silver dust and flakes trailing off it on a slow breeze across the screen (no
    ///               band, nothing rising); the orbs and the dust drifting on over the board; the hatch closes over where
    ///               it stood; the gate closes; what is left of the winch sinks back into the board; he comes down, his own
    ///               sword back on his hip
    ///
    /// Sounds (③, Sword Fight only, ElevenLabs takes in Resources/SwordFightUltSfx, HdSnd): his rise at the key, the winch
    /// coming up, a chain's lash on each one bound, the reel's grind looping through the drag with a clank on each heave,
    /// the sword shooting up and the gate opening, the giant sword's swell as it comes down (cut at the blow), the blow
    /// itself in place of the hit knock (PawnRushSkillSfx), the crumbling to dust, his way down. Not seen in Unity yet.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>The bishop's silver (BSilver, #C2C9D3) and its pale form (his F's slivers: halfway to white).</summary>
        static readonly Color HdSilver = new Color(0.76f, 0.79f, 0.83f);
        static readonly Color HdPale = new Color(0.9f, 0.93f, 1f);
        /// <summary>The chains' gold (② 다듬기 5, 사용자 12-09 "그 사슬은 금색으로 칠해줘"; was steel): its metal (lit,
        /// metallic), and the warm light along it, its sparks and motes - the same on every screen.</summary>
        static readonly Color HdGold = new Color(1f, 0.77f, 0.34f);
        static readonly Color HdGoldGlow = new Color(1f, 0.7f, 0.28f);
        /// <summary>The four squares' burn.</summary>
        static readonly Color HdBurn = new Color(1f, 0.16f, 0.08f);

        /// <summary>The giant sword's length as a share of a square (② 다듬기: 3.4 → 5.5, "거대하게"), the gate's height over
        /// the board (over the sword's length), where the tip hangs before it plunges and how deep it goes in.</summary>
        const float HdSwordSquares = 5.5f, HdGateOver = 4f, HdHangUp = 3.2f, HdBury = 0.9f;
        /// <summary>The winch's radius as a share of a square (within 0.5-1 m: the four held round it stand 0.71 squares from
        /// its middle, its bars reach 1.15 radii) and its height over the board, as shares of that radius.</summary>
        const float HdWinchSquares = 0.3f, HdWinchTall = 1.64f;
        /// <summary>Where the chains feed onto its drum (radius, height: shares of its radius) and the drum's wound part.</summary>
        const float HdFeedR = 0.47f, HdFeedY = 0.6f, HdDrumLow = 0.38f, HdDrumHigh = 0.84f;
        /// <summary>A chain link's length (m; ② 다듬기 0.3 → 0.24, to wind on the drum).</summary>
        const float HdLinkSize = 0.24f;

        Color HdOwn(UltShow u, bool pale = false) => SwordSide(u.by, pale ? HdPale : HdSilver);

        sealed class HdChain
        {
            public RagdollPawn p;
            public int square;
            public float born, flight, caughtAt = -1f, size = 1f;
            public bool wraps, broken;
            public LineRenderer halo;
        }

        /// <summary>A piece of the winch thrown by the blow.</summary>
        sealed class HdBit
        {
            public Transform t;
            public Vector3 v, spin;
            public float born;
        }

        sealed class HdFx
        {
            public Vector3 mid;
            public bool haveMid;
            public int stage = -1;
            public float stageAt, stageLen = 1f;
            public readonly List<HdChain> chains = new List<HdChain>();
            public readonly List<RagdollPawn> bound = new List<RagdollPawn>();
            public float bindAt = -1f, blowAt = -1f, goneAt = -1f, plungeShake;
            public bool gateFlashed;
            // His sword (the real one hidden meanwhile), its small copy flying up, the giant.
            public Transform real;
            public readonly List<Renderer> hidden = new List<Renderer>();
            public Transform flyer, giant, giantGlow;
            public Vector3 flyFrom;
            public Quaternion flyFromRot;
            public Vector3 tipLocal;
            public float giantK, giantLen, giantSpin;
            public readonly List<Material> giantMats = new List<Material>();
            public readonly List<Object> made = new List<Object>();
            public Material chainMat;
            public Light gateLight, burnLight;
            public Color own, pale;
            public float lastTipY = float.NaN;
            // The winch (② 다듬기): its root at the middle, the drum turning on it (the bars and the cap with it), its size,
            // when it came up, the drum's turn and the chain wound on it (turns), its metals, the pieces the blow threw.
            public Transform winch, drum;
            public readonly List<Transform> winchLoose = new List<Transform>();
            public readonly List<HdBit> bits = new List<HdBit>();
            public float winchR = 0.9f, winchAt = -1f, drumAngle, drumK, wound = 3f, camK, heaveAt = -1f;
            public int heave = -1;   // (② 다듬기 5: the drag's last heave seen, and when)
            public bool winchLanded, winchBroken;
            public Material iron, steel;
            // The hologram (② 다듬기): its body and its brighter shell, when it first showed; its orbs at the end (② 다듬기 2:
            // the burst thrown, the drift's carry); whether its shader crumbles it to dust (② 다듬기 3), the dust's carry and
            // the breeze that carries it off.
            public Material holoBody, holoShell;
            public float holoAt = -1f, orbCarry, dustCarry, flakeCarry;
            public bool orbsThrown, holoDust;
            public Vector3 dustWind;
            /// <summary>R1033 ⑧ (Sword Fight): drawn in ink and silver instead (PawnRushSkillFx.UltBreak.Bishop.cs).</summary>
            public HdBreakFx broke;
        }

        // ---------------------------------------------------------------- the parts (made once)

        static Texture2D hdTexSquare, hdTexRays, hdTexCrack, hdTexHalo, hdTexWhite;
        static Mesh hdLinkMesh, hdMeshBase, hdMeshDrum, hdMeshCap, hdMeshBolt, hdMeshBar;
        Material hdMatSquare, hdMatRays, hdMatCrack, hdMatHalo, hdMatRim, hdMatCloud, hdMatShaft, hdMatDisc, hdMatPillar, hdMatRing;
        readonly List<Matrix4x4> hdLinks = new List<Matrix4x4>();
        readonly Matrix4x4[] hdBatch = new Matrix4x4[1023];
        readonly List<Vector3> hdPath = new List<Vector3>();
        readonly List<float> hdRun = new List<float>();

        void HdBuild()
        {
            if (hdTexSquare == null)
            {
                // A square soft at its edges (the burning squares).
                hdTexSquare = Tex(64, 64, TextureWrapMode.Clamp, (u, v) =>
                {
                    float d = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
                    return White(Mathf.Clamp01((1f - Mathf.SmoothStep(0.72f, 1f, d)) * (0.55f + 0.45f * Fbm(u * 2f, v * 2f, 3, 3))));
                });
                // Rays out of the gate: eight long ones (the bishop's diagonals and the files), sixteen thin ones, a bright
                // middle, all of it soft.
                hdTexRays = Tex(256, 256, TextureWrapMode.Clamp, (u, v) =>
                {
                    float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y) * 2f;
                    float a = Mathf.Atan2(y, x);
                    float big = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4f)), 18f), thin = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 12f + 0.4f)), 40f);
                    float fall = Mathf.Clamp01(1f - r);
                    return White(Mathf.Clamp01((big * 0.8f + thin * 0.35f) * fall * fall + Mathf.Exp(-r * r * 30f)));
                });
                // A crack: a jagged bright line along u, fading at both ends.
                hdTexCrack = Tex(256, 32, TextureWrapMode.Clamp, (u, v) =>
                {
                    float n = (Fbm(u * 3f, 0.37f, 6, 3) - 0.5f) * 0.55f + (Fbm(u * 9f, 0.71f, 12, 2) - 0.5f) * 0.18f;
                    float d = Mathf.Abs(v - 0.5f - n);
                    float ends = Mathf.SmoothStep(0f, 0.06f, u) * Mathf.SmoothStep(1f, 0.55f, u);
                    return White(Mathf.Clamp01((Mathf.Exp(-d / 0.03f) + 0.35f * Mathf.Exp(-d / 0.12f)) * ends));
                });
                // A halo across a line (the chains' glow): soft across v, even along u.
                hdTexHalo = Tex(8, 32, TextureWrapMode.Clamp, (u, v) => White(Mathf.Exp(-Sq((v - 0.5f) / 0.2f))));
                hdTexWhite = Tex(4, 4, TextureWrapMode.Clamp, (u, v) => White(1f));
                hdLinkMesh = HdLinkMeshBuild();
                // The winch, turned on a lathe (profiles in its radius: out along the bottom, up, in along the top; y 0 is the
                // board's top). The base: a flanged collar standing out of its hatch, its foot hidden in the board.
                hdMeshBase = HdLathe("Hd winch base", 40, 0f,
                    new Vector2(0f, -0.3f), new Vector2(1f, -0.3f), new Vector2(1f, 0.06f), new Vector2(0.96f, 0.1f), new Vector2(0.86f, 0.12f),
                    new Vector2(0.8f, 0.16f), new Vector2(0.62f, 0.18f), new Vector2(0.62f, 0.2f), new Vector2(0f, 0.2f));
                // The drum: a spool between two flanges.
                hdMeshDrum = HdLathe("Hd winch drum", 40, 0f,
                    new Vector2(0f, 0.2f), new Vector2(0.6f, 0.2f), new Vector2(0.62f, 0.24f), new Vector2(0.62f, 0.3f), new Vector2(0.46f, 0.34f),
                    new Vector2(0.44f, 0.36f), new Vector2(0.44f, 0.86f), new Vector2(0.46f, 0.88f), new Vector2(0.62f, 0.92f), new Vector2(0.62f, 0.98f),
                    new Vector2(0.58f, 1.02f), new Vector2(0f, 1.02f));
                // The cap: a dome rising to a knob like the bishop's mitre (where the sword goes in); its own origin at its
                // foot (it sits on the drum at 1.02, and the blow throws it about that point).
                hdMeshCap = HdLathe("Hd winch cap", 40, 0f,
                    new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(0.48f, 0.06f), new Vector2(0.4f, 0.12f), new Vector2(0.28f, 0.18f),
                    new Vector2(0.2f, 0.24f), new Vector2(0.16f, 0.34f), new Vector2(0.2f, 0.44f), new Vector2(0.16f, 0.54f), new Vector2(0.08f, 0.6f),
                    new Vector2(0f, HdWinchTall - 1.02f));
                // A bolt's hex head (its own size: 1 across).
                hdMeshBolt = HdLathe("Hd winch bolt", 6, Mathf.PI / 6f,
                    new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.6f), new Vector2(0.42f, 0.75f), new Vector2(0f, 0.75f));
                hdMeshBar = HdBoxMesh();
            }
            if (hdMatSquare != null) return;
            hdMatSquare = Glow(hdTexSquare, opacity: 0.35f, noise: 0.3f, noiseST: new Vector4(2f, 2f, 0.3f, 0.2f));
            hdMatRays = Glow(hdTexRays);
            hdMatCrack = Glow(hdTexCrack, noise: 0.25f, noiseST: new Vector4(4f, 1f, 0f, 0f));
            hdMatHalo = Glow(hdTexHalo, noise: 0.45f, noiseST: new Vector4(6f, 1f, -3f, 0f));
            hdMatRim = Glow(hdTexWhite, rim: 1f, rimPower: 2.2f);
            hdMatCloud = Glow(texSmoke, opacity: 0.85f, noise: 0.5f, noiseST: new Vector4(1.5f, 1.5f, 0.05f, 0.03f), soft: 0.5f);
            // (사용자 12-09 "비숍 칼 원기둥 쉐이더 그래픽 더 좋게 해": the shaft and the blow's pillar are volumes of light now -
            // Skill Light Shaft; the beam-textured cylinder, which drew as a flat slab with hard sides, only without it.)
            hdMatShaft = HdShaftMat(rays: 9f, width: 4.5f, core: 1f, flow: 1.6f, top: 1.2f, foot: 0.8f)
                ?? Glow(texBeam, noise: 0.35f, noiseST: new Vector4(3f, 1f, 0f, -0.4f), soft: 0.6f);
            hdMatPillar = HdShaftMat(rays: 7f, width: 3f, core: 2.2f, flow: -6f, top: 0.6f, foot: 1.6f) ?? hdMatShaft;
            hdMatDisc = Glow(texSoft);
            hdMatRing = Glow(texRing, soft: 0.2f);
        }

        /// <summary>Whether the shaft is drawn as a volume of light (Skill Light Shaft found), so wider than it looks.</summary>
        bool HdShaftVolume => hdMatShaft != null && hdMatShaft.shader != null && hdMatShaft.shader.name == "ChessFight/Skill Light Shaft";

        /// <summary>A Skill Light Shaft material (null without the shader):<paramref name="rays"/> rays round it,
        /// <paramref name="width"/> its falloff across, <paramref name="core"/> its white-hot core, light pouring down it at
        /// <paramref name="flow"/> m/s (below 0 up), the glare at its top and its foot.</summary>
        Material HdShaftMat(float rays, float width, float core, float flow, float top, float foot)
        {
            var shader = Shader.Find("ChessFight/Skill Light Shaft");
            if (shader == null) shader = Resources.Load<Shader>("PawnRushSkillFx/SkillShaft");
            if (shader == null || !shader.isSupported) return null;
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            m.SetTexture("_NoiseTex", texNoise);
            m.SetFloat("_Rays", rays);
            m.SetFloat("_Width", width);
            m.SetFloat("_Core", core);
            m.SetFloat("_Flow", flow);
            m.SetFloat("_TopGlow", top);
            m.SetFloat("_FootGlow", foot);
            materials.Add(m);
            return m;
        }

        /// <summary>A chain link of length 1 along +Z: a stadium (two half circles joined by straight sides) swept by a round
        /// wire, its opening in the XZ plane, 0.56 across.</summary>
        static Mesh HdLinkMeshBuild()
        {
            const int around = 28, tube = 8;
            const float wire = 0.1f, a = 0.18f;            // the wire's radius, the half circles' radius (to the wire's middle)
            const float s = 0.5f - a - wire;               // half the straight sides' length
            float perim = 4f * s + 2f * Mathf.PI * a;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i < around; i++)
            {
                float d = perim * i / around;
                Vector3 c, outward;
                if (d < 2f * s) { c = new Vector3(a, 0f, -s + d); outward = Vector3.right; }
                else if ((d -= 2f * s) < Mathf.PI * a) { float t = d / a; c = new Vector3(Mathf.Cos(t) * a, 0f, s + Mathf.Sin(t) * a); outward = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)); }
                else if ((d -= Mathf.PI * a) < 2f * s) { c = new Vector3(-a, 0f, s - d); outward = Vector3.left; }
                else { d -= 2f * s; float t = Mathf.PI + d / a; c = new Vector3(Mathf.Cos(t) * a, 0f, -s + Mathf.Sin(t) * a); outward = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)); }
                for (int j = 0; j < tube; j++)
                {
                    float phi = j * Mathf.PI * 2f / tube;
                    Vector3 dir = outward * Mathf.Cos(phi) + Vector3.up * Mathf.Sin(phi);
                    v.Add(c + dir * wire);
                    n.Add(dir);
                    int i1 = (i + 1) % around, j1 = (j + 1) % tube;
                    int a0 = i * tube + j, a1 = i * tube + j1, b0 = i1 * tube + j, b1 = i1 * tube + j1;
                    // (② 다듬기: the first build wound these inward - Unity's front is where Cross(b - a, c - a) points,
                    // and along the path x round the tube that is into the wire - so the lit links showed their insides.)
                    tri.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
            }
            var m = new Mesh { hideFlags = HideFlags.HideAndDontSave, name = "Hd chain link" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A solid turned on a lathe: <paramref name="profile"/> (radius, height) swept round Y in
        /// <paramref name="around"/> steps from <paramref name="turn"/> radians, each step of the profile its own band (hard
        /// edges along the profile, smooth round it).</summary>
        static Mesh HdLathe(string name, int around, float turn, params Vector2[] profile)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            for (int s = 0; s + 1 < profile.Length; s++)
            {
                Vector2 p0 = profile[s], p1 = profile[s + 1], d = p1 - p0;
                if (d.sqrMagnitude < 1e-10f) continue;
                // (radius, height) outward of a profile that runs out along the bottom, up the side and in along the top.
                Vector2 out2 = new Vector2(d.y, -d.x).normalized;
                int b = v.Count;
                for (int i = 0; i <= around; i++)
                {
                    float a = turn + i * Mathf.PI * 2f / around, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    var nv = new Vector3(ca * out2.x, out2.y, sa * out2.x);
                    v.Add(new Vector3(ca * p0.x, p0.y, sa * p0.x));
                    v.Add(new Vector3(ca * p1.x, p1.y, sa * p1.x));
                    n.Add(nv);
                    n.Add(nv);
                }
                for (int i = 0; i < around; i++)
                {
                    int a0 = b + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                    float am = turn + (i + 0.5f) * Mathf.PI * 2f / around;
                    HdQuad(tri, v, a0, b0, b1, a1, new Vector3(Mathf.Cos(am) * out2.x, out2.y, Mathf.Sin(am) * out2.x));
                }
            }
            var m = new Mesh { hideFlags = HideFlags.HideAndDontSave, name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A unit box (sides 1, centred), hard edged.</summary>
        static Mesh HdBoxMesh()
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var ax in faces)
            {
                Vector3 u = Mathf.Abs(ax.y) > 0.5f ? Vector3.right : Vector3.up, w = Vector3.Cross(ax, u);
                Vector3 c = ax * 0.5f;
                int b = v.Count;
                v.Add(c - u * 0.5f - w * 0.5f);
                v.Add(c + u * 0.5f - w * 0.5f);
                v.Add(c + u * 0.5f + w * 0.5f);
                v.Add(c - u * 0.5f + w * 0.5f);
                for (int k = 0; k < 4; k++) n.Add(ax);
                HdQuad(tri, v, b, b + 1, b + 2, b + 3, ax);
            }
            var m = new Mesh { hideFlags = HideFlags.HideAndDontSave, name = "Hd winch bar" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The quad a → b → c → d as two triangles facing <paramref name="want"/> (Unity's front: where Cross(b - a,
        /// c - a) points; the quad's own way from its diagonals, which still holds where one side has shrunk to a point).</summary>
        static void HdQuad(List<int> tri, List<Vector3> v, int a, int b, int c, int d, Vector3 want)
        {
            Vector3 face = Vector3.Cross(v[c] - v[a], v[d] - v[b]);
            if (Vector3.Dot(face, want) >= 0f) tri.AddRange(new[] { a, b, c, a, c, d });
            else tri.AddRange(new[] { a, c, b, a, d, c });
        }

        // ---------------------------------------------------------------- the moments

        void HdCast(UltShow u)
        {
            HdBuild();
            var f = new HdFx();
            u.state = f;
            var by = u.by;
            f.own = HdOwn(u);
            f.pale = HdOwn(u, true);
            if (by != null && by.PlanSkill == PawnRushSkillIds.HolyDescent)
            {
                f.mid = by.PlanPoint;
                f.haveMid = true;
            }
            if (Breaks(u)) { HdBreakCast(u, f); return; }   // R1033 ⑧
            // The chains' gold: lit, metallic, glowing faintly warm; drawn instanced.
            f.chainMat = LitMaterials.NewLit(HdGold, 0.85f, 1f);
            LitMaterials.SetEmission(f.chainMat, HdrA(HdGoldGlow, 0.4f));
            f.chainMat.enableInstancing = true;
            f.made.Add(f.chainMat);
            // The winch's metals: dark worked iron, bright steel trim with his light faintly in it.
            f.iron = LitMaterials.NewLit(new Color(0.15f, 0.15f, 0.165f), 0.5f, 0.92f);
            f.steel = LitMaterials.NewLit(new Color(0.7f, 0.72f, 0.76f), 0.82f, 1f);
            f.made.Add(f.iron);
            f.made.Add(f.steel);
            if (f.haveMid) HdWinchMake(u, f);
            if (by == null) return;
            // R1033 ③ (Sword Fight): his own rise at the key, over the common cue.
            HdSound(HdSnd.Rise, SwordCueLevel(u));
            // The rise: the air he pushes down off the floor, silver motes winding up round him.
            Vector3 feet = FloorUnder(by);
            DustRing(feet, 16, 0.4f, 5f, SwordDust, 0.8f, 1.1f);
            DustRing(feet, 8, 0.2f, 2f, SwordDust * 0.85f, 1.1f, 1.6f);
            float wind = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (u.gone || !ults.Contains(u) || by == null) return false;
                if (f.stage >= RagdollPawn.HdBlow || !u.Playing) return age < 0.1f;
                wind += dt * 30f;
                while (wind >= 1f)
                {
                    wind -= 1f;
                    float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.45f, 0.9f);
                    Vector3 at = by.Hips.position + new Vector3(Mathf.Cos(a) * r, Random.Range(-0.9f, 0.4f), Mathf.Sin(a) * r);
                    Vector3 swirl = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Random.Range(0.8f, 1.6f) + Vector3.up * Random.Range(0.8f, 1.8f);
                    motes.Emit(at, swirl, Random.Range(0.03f, 0.06f), Random.Range(0.8f, 1.4f), Tint(Random.value < 0.4f ? f.pale : f.own, Random.value * 0.4f));
                }
                return true;
            }));
            // His light under him while he floats (it lights the dust he raises).
            Add(new Shape(root, "Hd under light", meshQuad, hdMatDisc)
            {
                life = 1e9f, rotation = FlatOnFloor(),
                animate = (s, t) =>
                {
                    if (u.gone || by == null || f.goneAt >= 0f) { s.life = 0f; return; }
                    float k = Mathf.Clamp01(s.Age / 0.8f) * (u.Playing ? 1f : Mathf.Clamp01(1f - (Clock - u.endAt) / 0.6f));
                    s.bright = 0.5f * k;
                    s.at = FloorUnder(by) + Vector3.up * 0.04f;
                    s.scale = new Vector3(2.6f, 2.6f, 1f);
                    s.color = HdrA(f.own, 1.2f);
                },
            });
            HdClouds(u, f);
        }

        /// <summary>Every frame: the chains, the swords, the gate's light.</summary>
        void HdStep(UltShow u, float dt, Camera cam)
        {
            if (!(u.state is HdFx f)) return;
            var by = u.by;
            if (!f.haveMid && by != null && by.PlanSkill == PawnRushSkillIds.HolyDescent)
            {
                f.mid = by.PlanPoint;
                f.haveMid = true;
            }
            if (f.broke != null) { HdBreakStep(u, f, dt, cam); return; }   // R1033 ⑧
            if (f.haveMid && f.winch == null && f.winchAt < 0f) HdWinchMake(u, f);
            HdWinchStep(u, f, dt);
            HdChainsDraw(u, f);
            // (The picture's hologram look: the most any sword asks for this frame.)
            if (hdPostFrame != Time.frameCount)
            {
                hdPostFrame = Time.frameCount;
                hdPostK = hdPostSplit = hdPostGlow = 0f;
            }
            HdSwords(u, f, cam);
            HdPost(hdPostK, hdPostSplit, hdPostGlow);
            HdLights(u, f);
        }

        // ---------------------------------------------------------------- the picture's hologram look (② 다듬기)

        int hdPostFrame = -1;
        float hdPostK, hdPostSplit, hdPostGlow;
#if CF_URP
        Volume hdPostVolume;
        ChromaticAberration hdPostSplitter;
        Bloom hdPostBloom;
#endif

        /// <summary>While the holy sword shows (every screen): the picture a little holographic - a colour split that
        /// flickers, and more bloom on what is brighter than white (the hologram, the gate) - through a volume of this
        /// file's own (priority 146: under the impact frames' 147, whose split wins while one shows). Weight
        /// <paramref name="k"/>; the split and <paramref name="glow"/> (bloom stronger while the sword blazes after the blow,
        /// ② 다듬기 2) halved with 깜빡임 줄이기.</summary>
        void HdPost(float k, float split, float glow)
        {
#if CF_URP
            if (hdPostVolume == null)
            {
                if (k <= 0f) return;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.hideFlags = HideFlags.HideAndDontSave;
                hdPostSplitter = profile.Add<ChromaticAberration>(false);
                hdPostSplitter.intensity.overrideState = true;
                hdPostBloom = profile.Add<Bloom>(false);
                hdPostBloom.intensity.overrideState = hdPostBloom.threshold.overrideState = hdPostBloom.scatter.overrideState = true;
                hdPostBloom.intensity.value = 0.9f;
                hdPostBloom.threshold.value = Mathf.LinearToGammaSpace(1.8f);   // (only what is brighter than white)
                hdPostBloom.scatter.value = 0.6f;
                var go = new GameObject("Hd hologram look (volume)");
                go.transform.SetParent(root, false);
                hdPostVolume = go.AddComponent<Volume>();
                hdPostVolume.isGlobal = true;
                hdPostVolume.priority = 146f;
                hdPostVolume.sharedProfile = profile;
            }
            if (GameSettings.ReduceFlash)
            {
                split *= 0.5f;
                glow *= 0.5f;
            }
            hdPostVolume.weight = Mathf.Clamp01(k);
            hdPostSplitter.intensity.value = Mathf.Clamp01(split);
            hdPostBloom.intensity.value = 0.9f + 1.1f * Mathf.Clamp01(glow);
#endif
        }

        void HdStateFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is HdFx f)) return;
            if (e.count == RagdollPawn.HdHole) { HdHoleFx(u, f, e); return; }   // R1033 ⑧: no stage, one enemy's hole (at: its middle)
            f.stage = e.count;
            f.stageAt = Clock;
            f.stageLen = Mathf.Max(0.05f, e.size);
            if (e.count != RagdollPawn.HdDown)
            {
                f.mid = e.at;
                f.haveMid = true;
            }
            switch (e.count)
            {
                case RagdollPawn.HdBind:
                    f.bindAt = Clock;
                    if (f.broke != null) HdBreakSquares(u, f);
                    else HdSquaresBurn(u, f);
                    break;
                case RagdollPawn.HdDrag:
                    f.drumK = 0f;
                    f.heave = -1;
                    f.heaveAt = -1f;
                    HdReelLoop(u, f);   // R1033 ③: the chains reeling in
                    break;
                case RagdollPawn.HdSword:
                    if (f.broke != null) HdBladeBegin(u, f);
                    else HdSwordBegin(u, f);
                    // R1033 ③: his sword shooting up and the gate tearing open; the giant sword's swell as it comes down.
                    HdSound(HdSnd.Gate, 0.9f * UltAudience(u, f.mid));
                    HdDescendSound(u, f);
                    break;
                case RagdollPawn.HdDown:
                    f.goneAt = Clock;
                    if (f.broke != null) HdRestoreReal(u, f);
                    else HdSwordBreak(u, f);
                    if (u.by != null) HdSound(HdSnd.Down, 0.75f * UltAudience(u, u.by.Hips.position));   // R1033 ③: he comes down
                    break;
            }
        }

        /// <summary>A chain for each one bound (target: it, count: its square, size: the chains' time): out of the winch's drum,
        /// coiling round it; the square it stood on flashes red.</summary>
        void HdWarnFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is HdFx f) || e.target == null) return;
            if (!f.bound.Contains(e.target)) f.bound.Add(e.target);
            if (f.broke != null)
            {
                HdBreakCaught(u, f, e);
                HdSound(HdSnd.Chain, 0.6f * UltAudience(u, e.target.Hips.position), Random.Range(0.94f, 1.06f), Random.Range(0f, 0.05f));
                return;
            }
            HdAddChain(f, e.target, Mathf.Clamp(e.count, 0, 3), Mathf.Max(0.12f, e.size * 0.55f), true, 1f);
            // R1033 ③: its lash and snap tight (a little apart, each a little different).
            HdSound(HdSnd.Chain, 0.6f * UltAudience(u, e.target.Hips.position), Random.Range(0.94f, 1.06f), Random.Range(0f, 0.05f));
            // Where it leaves the drum: a spit of sparks, the drum kicked back.
            if (f.winch != null)
            {
                Vector3 feed = HdFeed(f, e.target.Hips.position);
                SparkBurst(feed, 8, HdGoldGlow, Flat(e.target.Hips.position - f.mid).normalized + Vector3.up * 0.3f, 50f, 2f, 6f, 0.3f, 0.03f);
            }
            // The square it stood on: red once.
            Vector3 floor = Ground(e.at);
            Vector3 c = CellFlat(Cell(floor));
            c.y = floor.y + 0.05f;
            float sq = FamSquare;
            Add(new Shape(root, "Hd caught square", meshQuad, hdMatSquare)
            {
                life = 0.7f, at = c, rotation = FlatOnFloor(), scale = new Vector3(sq, sq, 1f),
                animate = (s, t) =>
                {
                    s.bright = t < 0.12f ? t / 0.12f : Mathf.Pow(1f - (t - 0.12f) / 0.88f, 1.5f);
                    s.color = HdrA(Blood, 2.2f);
                    s.paint = 0.4f;
                },
            });
            SparkBurst(ChestOf(e.target), 10, HdGoldGlow, Vector3.up, 80f, 2f, 5f, 0.4f, 0.035f);
        }

        void HdAddChain(HdFx f, RagdollPawn p, int square, float flight, bool wraps, float size)
        {
            var c = new HdChain { p = p, square = square, born = Clock, flight = flight, wraps = wraps, size = size };
            var go = new GameObject("Hd chain glow");
            go.transform.SetParent(root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = hdMatHalo;
            lr.textureMode = LineTextureMode.Tile;
            lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 2;
            lr.widthMultiplier = 0.42f * size;
            lr.positionCount = 0;
            lr.useWorldSpace = true;
            c.halo = lr;
            f.made.Add(go);
            f.chains.Add(c);
        }

        /// <summary>The blow: the sword driven in (e.at the middle; count how many it threw).</summary>
        void HdLandFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is HdFx f)) return;
            f.blowAt = Clock;
            f.mid = e.at;
            f.haveMid = true;
            Vector3 mid = e.at, floor = new Vector3(mid.x, mid.y + 0.02f, mid.z);
            // R1033 ③ (사용자 12-09 "기존에 있는 내려 찍기 사운드도 교체"): his own blow in place of the hit knock (FeelHit,
            // PawnRushSkillSfx skips it for this show), and the sword's crumbling once its blaze is over.
            HdSound(HdSnd.Blow, UltAudience(u, mid));
            HdSound(HdSnd.Dust, 0.8f * UltAudience(u, mid), 1f, HdBlazeFor);
            // (② 다듬기 7, 사용자 12-09 "사운드 추가해줘": what it throws out, under the blow - the dust's shock wave racing
            // out, the sparks skidding away over the board, the motes of light scattering - each a beat after the boom.)
            HdSound(HdSnd.Wave, 0.75f * UltAudience(u, mid), 1f, 0.03f);
            HdSound(HdSnd.Skid, 0.55f * UltAudience(u, mid), Random.Range(0.97f, 1.03f), 0.08f);
            HdSound(HdSnd.Scatter, 0.5f * UltAudience(u, mid), 1f, 0.15f);
            float sq = FamSquare;
            var me = Viewer;
            float d = me != null ? Vector3.Distance(me.Hips.position, mid) : 20f;
            // The stop and the shock.
            stopBy = u.by;
            stopTarget = null;
            HitStop(0.12f);
            Shake(Mathf.Lerp(0.34f, 0.12f, Mathf.Clamp01(d / 35f)), 0.75f);
            if (f.broke != null) { HdBreakLand(u, f, e); return; }   // R1033 ⑧
            Flare(floor + Vector3.up * 2.5f, HdPale, 14f, 36f, 0.7f);
            // The chains burst: sparks along them, gone.
            foreach (var c in f.chains)
            {
                if (c.broken) continue;
                c.broken = true;
                if (c.p != null) SparkBurst(ChestOf(c.p), 14, HdGoldGlow, Vector3.up, 90f, 3f, 9f, 0.5f, 0.035f);
            }
            // The winch under it bursts.
            HdWinchBreak(u, f);
            // What it throws out (② 다듬기 7, 사용자 12-09 "바닥에 칼이 떨어질 때 파티클이 크게 퍼져 보이게 해줘": was dust
            // and sparks to about three squares; now out over the whole board and past it). The dust: a fast shock ring
            // racing out along the board (about 15 m - the smoke's drag 2.5 stops it at its speed / 2.5), a wall of big
            // billows rolling after it (about 9 m), the slow ring close in as before.
            DustRing(floor, 80, 1f, 38f, SwordDust * 1.05f, 1.1f, 1.6f);
            DustRing(floor, 52, 0.9f, 22f, SwordDust * 0.9f, 2.1f, 2.6f);
            DustRing(floor, 22, 0.5f, 7f, SwordDust * 0.85f, 1.8f, 2.2f);
            // Chips and sparks off the board, white-hot sparks up the blade (as before)...
            SparkBurst(floor + Vector3.up * 0.15f, 90, f.pale, Vector3.up, 75f, 6f, 22f, 1.1f, 0.06f);
            SparkBurst(floor + Vector3.up * 0.1f, 40, SwordEmber, Vector3.up, 85f, 3f, 10f, 1.3f, 0.06f);
            // ...and a ring of them flung out low along the board, skidding and bouncing out past its edges.
            for (int i = 0; i < 170; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), Random.Range(0.04f, 0.4f), Mathf.Sin(a)).normalized;
                sparks.Emit(floor + Vector3.up * 0.2f + Flat(dir) * 0.4f, dir * Random.Range(10f, 26f), Random.Range(0.05f, 0.1f),
                    Random.Range(0.9f, 1.8f), Tint(i % 3 == 0 ? SwordEmber : f.pale, Random.value * 0.5f));
            }
            // Smoke thrown up from the hole (as before, higher and wider).
            for (int i = 0; i < 34; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.value * 360f, 0f) * new Vector3(1f, Random.Range(0.6f, 1.8f), 0f);
                smoke.Emit(floor + Vector3.up * 0.2f, dir * Random.Range(2f, 8f), Random.Range(0.8f, 1.6f), Random.Range(1.4f, 2.6f), (Color32)(SwordDust * 1.1f), Random.Range(-60f, 60f));
            }
            MoteBurst(floor + Vector3.up * 0.8f, 40, f.pale, 1.6f, 3f, 3.5f, 1.8f, 0.07f);
            // Motes of his light flung wide over the board (to about 13 m - the motes' drag 1.2), drifting and twinkling
            // there for two or three seconds, and bigger flakes of the sword's light among them.
            for (int i = 0; i < 170; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), Random.Range(0.1f, 0.75f), Mathf.Sin(a)).normalized;
                motes.Emit(floor + Vector3.up * Random.Range(0.3f, 1.6f), dir * Random.Range(5f, 16f), Random.Range(0.05f, 0.14f),
                    Random.Range(1.8f, 3.2f), Tint(Random.value < 0.6f ? f.pale : f.own, Random.value * 0.5f));
            }
            for (int i = 0; i < 36; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), Random.Range(0.2f, 0.9f), Mathf.Sin(a)).normalized;
                motes.Emit(floor + Vector3.up * Random.Range(0.8f, 3f), dir * Random.Range(7f, 17f), Random.Range(0.18f, 0.34f),
                    Random.Range(1.6f, 2.6f), Tint(HdPale, 0.3f + Random.value * 0.5f), Random.Range(-200f, 200f));
            }
            // A ring of light racing out over the board with the dust (to about seven squares), a second, fainter, after it.
            for (int w = 0; w < 2; w++)
            {
                float late = 0.12f * w, reach = w == 0 ? 16f : 11f, bright = w == 0 ? 1.6f : 0.8f;
                Add(new Shape(root, "Hd blow wave", meshQuad, hdMatRing)
                {
                    life = 0.9f + late, at = floor + Vector3.up * (0.05f + 0.01f * w), rotation = FlatOnFloor(),
                    animate = (s, t) =>
                    {
                        float k = Mathf.Clamp01((s.Age - late) / 0.9f);
                        if (s.Age < late) { s.bright = 0f; return; }
                        float r = Mathf.Lerp(2f, reach, 1f - Mathf.Pow(1f - k, 2.5f)) * sq;
                        s.scale = new Vector3(r, r, 1f);
                        s.bright = Mathf.Pow(1f - k, 1.5f) * bright;
                        s.color = HdrA(f.pale, 2.4f);
                    },
                });
            }
            // A shell of light swelling out and gone.
            Add(new Shape(root, "Hd blow shell", meshSphere, hdMatRim)
            {
                life = 0.55f, at = floor,
                animate = (s, t) =>
                {
                    float r = Mathf.Lerp(0.4f, 2.6f * sq, 1f - Mathf.Pow(1f - t, 3f));
                    s.scale = new Vector3(r, r * 0.55f, r);
                    s.bright = Mathf.Pow(1f - t, 1.6f);
                    s.color = HdrA(f.pale, 3f);
                },
            });
            // The board under it lit white, cooling.
            Add(new Shape(root, "Hd blow floor", meshQuad, hdMatDisc)
            {
                life = 1.6f, at = floor + Vector3.up * 0.03f, rotation = FlatOnFloor(),
                animate = (s, t) =>
                {
                    float r = Mathf.Lerp(2f, 4.5f, t) * sq;
                    s.scale = new Vector3(r, r, 1f);
                    s.bright = Mathf.Pow(1f - t, 2f) * 1.4f;
                    s.color = Color.Lerp(HdrA(f.pale, 2.6f), HdrA(SwordEmber, 1.2f), t);
                },
            });
            // Four glowing cracks along the diagonals (the way the four are thrown), and four short ones along the files.
            for (int i = 0; i < 8; i++)
            {
                bool diag = i < 4;
                float ang = diag ? 45f + 90f * i : 90f * (i - 4) + Random.Range(-8f, 8f);
                float len = diag ? 4.2f * sq : 1.6f * sq;
                Vector3 way = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                Vector3 at = floor + way * (len * 0.5f) + Vector3.up * 0.04f;
                Quaternion rot = Quaternion.LookRotation(Vector3.down, way) * Quaternion.Euler(0f, 0f, 90f);
                float delay = diag ? 0f : 0.05f, width = diag ? 0.55f : 0.35f;
                Add(new Shape(root, "Hd crack", meshQuad, hdMatCrack)
                {
                    life = 3.2f, at = at, rotation = rot, scale = new Vector3(len, width, 1f),
                    animate = (s, t) =>
                    {
                        float age = s.Age - delay;
                        if (age < 0f) { s.bright = 0f; return; }
                        // It runs out from the middle (0.18 s), white-hot, cooling to embers, fading.
                        float run = Mathf.Clamp01(age / 0.18f);
                        s.scale = new Vector3(len * run, width, 1f);
                        s.at = floor + way * (len * run * 0.5f) + Vector3.up * 0.04f;
                        float cool = Mathf.Clamp01(age / 1.2f);
                        s.color = Color.Lerp(HdrA(f.pale, 3.2f), HdrA(SwordEmber, 1.6f), cool);
                        s.bright = age < 2.2f ? 1f : Mathf.Clamp01(1f - (age - 2.2f) / 1f);
                    },
                });
            }
            // A pillar of light from the blow up to the gate.
            float gate = HdGateY(f);
            Add(new Shape(root, "Hd blow pillar", meshCylinder, hdMatPillar)
            {
                life = 0.7f, at = new Vector3(mid.x, gate, mid.z), rotation = Quaternion.Euler(180f, 0f, 0f),
                animate = (s, t) =>
                {
                    // (Skill Light Shaft: its edges melt away, so the cylinder is drawn wider than the light looks.)
                    float r = (HdShaftVolume ? Mathf.Lerp(1.4f, 0.4f, t) : Mathf.Lerp(0.9f, 0.25f, t)) * sq;
                    s.scale = new Vector3(r, gate - mid.y, r);
                    s.bright = Mathf.Pow(1f - t, 2f) * 2.2f;
                    s.color = HdrA(f.pale, 2.4f);
                },
            });
            // The X where the blow lands: his F's cross (VfxSets/Bishop), red on the other side's screens.
            if (u.by != null) SwordVfx(u.by, "Bishop", "F_Cross", floor + Vector3.up * 1.2f, ViewCamera != null ? Flat(ViewCamera.transform.position - floor) : u.castDir);
        }

        /// <summary>Each one thrown (UltStrike): his F's hit on it, a flash on its body, a smoking trail behind it as it flies.</summary>
        void HdStrikeFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is HdFx f) || e.target == null) return;
            if (f.broke != null) { HdBreakThrown(u, f, e); return; }   // R1033 ⑧
            var t = e.target;
            if (u.by != null) SwordVfx(u.by, "Bishop", "F_Hit", ChestOf(t), -e.dir);
            Flare(ChestOf(t), f.pale, 4f, 8f, 0.35f, () => ChestOf(t));
            float puff = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (t == null || age > 1.3f) return false;
                puff += dt * 40f * (1f - age / 1.3f);
                while (puff >= 1f)
                {
                    puff -= 1f;
                    smoke.Emit(t.Hips.position + Random.insideUnitSphere * 0.2f, Random.insideUnitSphere * 0.4f, Random.Range(0.35f, 0.6f), Random.Range(0.7f, 1.2f), (Color32)SwordDust, Random.Range(-60f, 60f));
                    if (Random.value < 0.5f) motes.Emit(t.Hips.position, Random.insideUnitSphere * 1.2f, 0.05f, 0.6f, Tint(f.pale, 0.3f));
                }
                return true;
            }));
            anims.Add(new Streak(root, matTrail, HdrA(f.own, 1.6f), 0.5f, 0.45f, () => t != null && Clock < f.blowAt + 0.9f ? t.Hips.position : (Vector3?)null));
        }

        // ---------------------------------------------------------------- the chains

        /// <summary>Where a chain leaves the winch's drum for one at <paramref name="body"/> (the drum's side facing it, at its
        /// feed height; with the winch not up yet, the middle of the board).</summary>
        Vector3 HdFeed(HdFx f, Vector3 body)
        {
            Vector3 way = Flat(body - f.mid);
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            Vector3 root = f.winch != null ? f.winch.position : f.mid;
            return root + way * (HdFeedR * f.winchR) + Vector3.up * (HdFeedY * f.winchR);
        }

        // ---------------------------------------------------------------- the winch (② 다듬기)

        /// <summary>The winch, made under the board at the middle as soon as the middle is known (HdWinchStep brings it up out
        /// of its hatch): an iron base bolted down, the drum on it (iron) with the cap and four capstan bars (steel) turning
        /// with it; every screen draws it alike.</summary>
        void HdWinchMake(UltShow u, HdFx f)
        {
            if (f.winch != null || f.winchAt >= 0f || hdMeshBase == null || f.iron == null) return;
            f.winchAt = Clock;
            // R1033 ③: the hatch, the gears, its landing thud as it is up (0.9 s in, HdWinchStep).
            HdSound(HdSnd.Winch, 0.8f * UltAudience(u, f.mid));
            float r = Mathf.Clamp(HdWinchSquares * FamSquare, 0.5f, 1f);
            f.winchR = r;
            var go = new GameObject("Hd winch");
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(f.mid + Vector3.down * ((HdWinchTall + 0.35f) * r), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.transform.localScale = Vector3.one * r;
            f.winch = go.transform;
            f.made.Add(go);
            HdPart(f.winch, "base", hdMeshBase, f.iron, Vector3.zero, Quaternion.identity, Vector3.one);
            // Twelve bolts round its flange (every other one thrown by the blow).
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                var bolt = HdPart(f.winch, "bolt", hdMeshBolt, f.steel, new Vector3(Mathf.Cos(a) * 0.9f, 0.1f, Mathf.Sin(a) * 0.9f),
                    Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Vector3.one * 0.075f);
                if ((i & 1) == 0) f.winchLoose.Add(bolt);
            }
            var drum = new GameObject("drum");
            drum.layer = go.layer;
            drum.transform.SetParent(f.winch, false);
            f.drum = drum.transform;
            HdPart(f.drum, "spool", hdMeshDrum, f.iron, Vector3.zero, Quaternion.identity, Vector3.one);
            f.winchLoose.Add(HdPart(f.drum, "cap", hdMeshCap, f.steel, new Vector3(0f, 1.02f, 0f), Quaternion.identity, Vector3.one));
            // Four capstan bars through its head.
            for (int i = 0; i < 4; i++)
            {
                var turn = Quaternion.Euler(0f, 90f * i, 0f);
                f.winchLoose.Add(HdPart(f.drum, "bar", hdMeshBar, f.steel, turn * new Vector3(0.78f, 1.1f, 0f), turn, new Vector3(0.74f, 0.075f, 0.075f)));
            }
            // The hatch it comes out of: a dark round opening in the board, closing over what is left of it at the end.
            Add(new Shape(root, "Hd winch hatch", meshQuad, hdMatDisc)
            {
                life = 1e9f, rotation = FlatOnFloor(),
                animate = (s, t) =>
                {
                    if (u.gone || !ults.Contains(u) || f.winch == null) { s.life = 0f; return; }
                    float open = Smooth01((Clock - f.winchAt) / 0.2f);
                    float close = f.blowAt >= 0f ? 1f - Smooth01((Clock - f.blowAt - (HdBlazeFor + HdDustFor)) / 0.6f)   // (once the sword is dust)
                        : u.Playing ? 1f : 1f - Smooth01((Clock - u.endAt - 0.6f) / 0.5f);
                    float d = 2.3f * f.winchR * open;
                    s.at = f.mid + Vector3.up * 0.035f;
                    s.scale = new Vector3(d, d, 1f);
                    s.color = Color.black;
                    s.paint = 0.85f * close;
                    s.bright = close;
                },
            });
            SparkBurst(f.mid + Vector3.up * 0.05f, 16, f.pale, Vector3.up, 70f, 2f, 6f, 0.5f, 0.035f);
        }

        /// <summary>A lit part of the winch.</summary>
        Transform HdPart(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Quaternion turn, Vector3 scale)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            return go.transform;
        }

        /// <summary>Every frame: the winch coming up (0.15 s for the hatch, 0.75 s up, a little past and back, a thud), its drum
        /// paying the chains out (spinning back) and winding them in (a jerk, fast: the host's reel), locked and shaking
        /// under the sword, its steel warming in his light; after the blow crushed, its bits flying; then down into the board.</summary>
        void HdWinchStep(UltShow u, HdFx f, float dt)
        {
            if (f.winch == null) return;
            float r = f.winchR, now = Clock;
            float k = Mathf.Clamp01((now - f.winchAt - 0.15f) / 0.75f), km = k - 1f;
            float rise = k >= 1f ? 1f : 1f + 1.6f * km * km * km + 0.6f * km * km;   // (out and a little past)
            float sink = f.blowAt >= 0f ? Smooth01((now - f.blowAt - 1.6f) / 1.2f) : u.Playing ? 0f : Smooth01((now - u.endAt) / 0.8f);
            float depth = (HdWinchTall + 0.35f) * r;
            f.winch.position = f.mid + Vector3.down * (depth * (1f - rise) + depth * sink);
            if (k > 0f && k < 1f && Random.value < 0.6f)
            {
                // Grit off the hatch's rim as it comes up.
                float a = Random.value * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                smoke.Emit(f.mid + way * (1.1f * r) + Vector3.up * 0.05f, way * Random.Range(0.6f, 1.6f) + Vector3.up * Random.Range(0.3f, 1f),
                    Random.Range(0.25f, 0.5f), Random.Range(0.6f, 1f), (Color32)SwordDust, Random.Range(-60f, 60f));
            }
            if (k >= 1f && !f.winchLanded)
            {
                f.winchLanded = true;
                DustRing(f.mid, 18, 0.5f * r, 3.5f, SwordDust, 0.6f, 0.9f);
                SparkBurst(f.mid + Vector3.up * 0.1f, 18, f.pale, Vector3.up, 80f, 2f, 7f, 0.5f, 0.035f);
                var me = Viewer;
                if (me != null && Vector3.Distance(me.Hips.position, f.mid) < 12f) Shake(0.05f, 0.18f);
            }
            if (f.drum == null) return;
            if (!f.winchBroken)
            {
                float since = now - f.stageAt;
                if (f.stage == RagdollPawn.HdBind)
                {
                    // Paying out: spinning back, slowing as the chains reach them.
                    f.drumAngle -= 900f * (1f - Mathf.Clamp01(since / Mathf.Max(0.05f, f.stageLen))) * dt;
                    f.wound = Mathf.MoveTowards(f.wound, 1.2f, dt * 6f);
                }
                else if (f.stage == RagdollPawn.HdDrag)
                {
                    // Winding in, as the host reels them (RagdollPawn.HdReel, ② 다듬기 5: slowly, heave by heave - a turn of
                    // the drum each), a clank on each heave: gold sparks off it, a kick of dust, a jolt to those near.
                    float uu = Mathf.Clamp01(since / Mathf.Max(0.05f, f.stageLen));
                    float kk = RagdollPawn.HdReel(uu);
                    f.drumAngle += (kk - f.drumK) * 1800f;
                    f.wound += (kk - f.drumK) * 2.6f;
                    f.drumK = kk;
                    int pull = Mathf.FloorToInt(uu * RagdollPawn.HdPulls);
                    if (uu < 1f && pull > f.heave)
                    {
                        f.heave = pull;
                        f.heaveAt = now;
                        Vector3 top = f.drum.position + Vector3.up * 0.9f;
                        SparkBurst(top, 18, HdGoldGlow, Vector3.up, 75f, 2f, 7f, 0.45f, 0.035f);
                        Flare(top, HdGoldGlow, 2.2f, 6f, 0.2f);
                        DustRing(new Vector3(f.mid.x, f.mid.y + 0.03f, f.mid.z), 14, 0.5f * f.winchR, 3.5f, SwordDust, 0.6f, 0.7f);
                        var me = Viewer;
                        if (me != null && Vector3.Distance(me.Hips.position, f.mid) < 14f) Shake(0.035f, 0.14f);
                        // R1033 ③: the heave's clank, a little higher each time.
                        HdSound(HdSnd.Heave, 0.85f * UltAudience(u, f.mid), 0.95f + 0.025f * pull);
                    }
                    f.drum.localPosition = Vector3.down * (0.04f * Mathf.Exp(-(now - f.heaveAt) * 10f));   // (it dips on each heave)
                }
                float come = f.stage == RagdollPawn.HdSword ? Mathf.Clamp01(since / f.stageLen) : 0f;
                float tremble = f.stage == RagdollPawn.HdSword ? (0.6f + 2f * come) * Mathf.Sin(now * 47f) : 0f;
                f.drum.localRotation = Quaternion.Euler(0f, f.drumAngle + tremble, 0f);
                if (f.steel != null) LitMaterials.SetEmission(f.steel, HdrA(f.own, 0.12f + 0.9f * come * come));
            }
            else
            {
                // Crushed by the blow: squashed and leaning, its steel flashing and cooling.
                float a = now - f.blowAt, sq = Smooth01(a / 0.07f);
                f.drum.localScale = new Vector3(1f + 0.12f * sq, 1f - 0.5f * sq, 1f + 0.12f * sq);
                f.drum.localRotation = Quaternion.Euler(7f * sq, f.drumAngle, -5f * sq);
                if (f.steel != null) LitMaterials.SetEmission(f.steel, HdrA(f.own, 2.5f * Mathf.Exp(-a * 3f)));
                HdBitsStep(f, dt);
            }
        }

        /// <summary>The chain wound on the drum (links in turns along it, layer on layer, turning with it).</summary>
        void HdWoundDraw(HdFx f)
        {
            if (f.drum == null || f.winchBroken || f.wound <= 0.05f) return;
            float r = f.winchR, size = HdLinkSize;
            float pitch = size * 0.6f, low = HdDrumLow * r, high = HdDrumHigh * r;
            int perLayer = Mathf.Max(1, Mathf.FloorToInt((high - low) / pitch));
            float r0 = 0.44f * r + size * 0.3f;
            Vector3 at = f.drum.position, up = f.drum.up;
            hdPath.Clear();
            int steps = Mathf.CeilToInt(f.wound * 24f);
            for (int i = 0; i <= steps; i++)
            {
                float turns = f.wound * i / steps;
                int layer = Mathf.Min(3, Mathf.FloorToInt(turns / perLayer));
                float inLayer = Mathf.Min(perLayer, turns - layer * perLayer);
                float y = (layer & 1) == 0 ? low + inLayer * pitch : high - inLayer * pitch;
                float ang = turns * Mathf.PI * 2f;
                Vector3 way = f.drum.rotation * new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                hdPath.Add(at + way * (r0 + layer * size * 0.5f) + up * y);
            }
            HdLay(hdPath, size);
        }

        /// <summary>The blow bursts the winch: its cap, bars and half its bolts thrown (out from it and up, spinning), sparks
        /// and a flash; HdWinchStep crushes the drum and flies the bits.</summary>
        void HdWinchBreak(UltShow u, HdFx f)
        {
            if (f.winch == null || f.winchBroken) return;
            f.winchBroken = true;
            float r = f.winchR;
            Vector3 c = f.winch.position;
            foreach (var t in f.winchLoose)
            {
                if (t == null) continue;
                var rend = t.GetComponent<Renderer>();
                Vector3 at = rend != null ? rend.bounds.center : t.position;
                t.SetParent(root, true);
                f.made.Add(t.gameObject);
                Vector3 way = Flat(at - c);
                if (way.sqrMagnitude < 1e-4f) way = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
                way.Normalize();
                f.bits.Add(new HdBit
                {
                    t = t, born = Clock,
                    v = way * Random.Range(4f, 9f) + Vector3.up * Random.Range(3f, 8f),
                    spin = Random.insideUnitSphere * 720f,
                });
            }
            f.winchLoose.Clear();
            SparkBurst(c + Vector3.up * r, 50, f.pale, Vector3.up, 80f, 4f, 14f, 0.9f, 0.05f);
            SparkBurst(c + Vector3.up * (0.6f * r), 30, SwordEmber, Vector3.up, 90f, 3f, 10f, 1.1f, 0.05f);
            Flare(c + Vector3.up * r, HdPale, 6f, 14f, 0.4f);
        }

        /// <summary>The winch's thrown bits: falling, bouncing on the board (off it they fall on), gone after 2.4 s.</summary>
        void HdBitsStep(HdFx f, float dt)
        {
            var s = Params;
            for (int i = f.bits.Count - 1; i >= 0; i--)
            {
                var b = f.bits[i];
                if (b.t == null || !b.t.gameObject.activeSelf) { f.bits.RemoveAt(i); continue; }
                float age = Clock - b.born;
                b.v += Vector3.down * (18f * dt);
                Vector3 p = b.t.position + b.v * dt;
                bool onBoard = s == null || s.qdZone.width <= 0f || s.qdZone.Contains(new Vector2(p.x, p.z));
                float floor = f.mid.y + 0.04f;
                if (onBoard && p.y < floor && b.v.y < 0f && b.t.position.y >= floor - 0.3f)
                {
                    p.y = floor;
                    if (b.v.y < -2f) sparks.Emit(p, Vector3.up * 2f + Random.insideUnitSphere, 0.035f, 0.25f, Tint(f.pale, 0.4f));
                    b.v = new Vector3(b.v.x * 0.6f, -b.v.y * 0.35f, b.v.z * 0.6f);
                    b.spin *= 0.6f;
                }
                b.t.position = p;
                b.t.rotation = Quaternion.Euler(b.spin * dt) * b.t.rotation;
                if (age > 2.4f)
                {
                    b.t.localScale *= Mathf.Max(0f, 1f - dt * 4f);
                    if (age > 3.2f) b.t.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>The chains, every frame: each laid as links along a curve from the winch's drum to the one it holds (still
        /// on its way: to its head), coiled round the body; the glow along each; the chain wound on the drum.</summary>
        void HdChainsDraw(UltShow u, HdFx f)
        {
            hdLinks.Clear();
            if (!f.haveMid) return;
            float now = Clock;
            bool reeling = f.stage == RagdollPawn.HdDrag && now - f.stageAt < f.stageLen;
            // (② 다듬기 5: each heave of the drum, HdWinchStep - the chains snap taut and flare, the bodies scrape.)
            float heave = reeling && f.heaveAt >= 0f ? Mathf.Exp(-(now - f.heaveAt) * 7f) : 0f;
            foreach (var c in f.chains)
            {
                if (c.broken || c.p == null || !c.p.gameObject.activeInHierarchy)
                {
                    if (c.halo != null) c.halo.positionCount = 0;
                    continue;
                }
                Vector3 hips = c.p.Hips.position, chest = ChestOf(c.p);
                Vector3 axis = chest - hips;
                if (axis.sqrMagnitude < 1e-4f) axis = Vector3.up * 0.4f;
                Vector3 a = HdFeed(f, hips);
                float sIn = Mathf.Clamp01((now - c.born) / c.flight);
                if (sIn >= 1f && c.caughtAt < 0f)
                {
                    c.caughtAt = now;
                    if (c.wraps)
                    {
                        SparkBurst(Vector3.Lerp(hips, chest, 0.5f), 16, HdGoldGlow, Vector3.up, 90f, 2f, 6f, 0.4f, 0.03f);
                        Flare(Vector3.Lerp(hips, chest, 0.5f), HdGoldGlow, 2.5f, 5f, 0.25f);
                    }
                }
                // The coil: 1.75 turns from just under the hips to the chest, snapping in from wide as it catches.
                float coilR = c.wraps ? Mathf.Lerp(0.7f, 0.3f, c.caughtAt < 0f ? 0f : Mathf.Clamp01((now - c.caughtAt) / 0.12f)) : 0f;
                Vector3 side = Vector3.Cross(axis, Vector3.forward);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(axis, Vector3.right);
                side.Normalize();
                Vector3 other = Vector3.Cross(axis.normalized, side);
                Vector3 coilFrom = hips - axis.normalized * 0.15f;
                // Where the chain from the drum meets the body: the coil's start (or the hips).
                Vector3 b = c.wraps ? coilFrom + side * coilR : Vector3.Lerp(hips, chest, 0.25f);
                // The curve: arched up while it flies; once it holds, hanging - a chain's sag, pulled out of it as the drum
                // reels (snapped taut on each heave, sagging a little between, straining) and under the sword (a tremble then).
                float dist = (b - a).magnitude;
                float sag = f.stage == RagdollPawn.HdBind ? 0.09f : reeling ? 0.045f * (1f - heave) : 0.025f;
                float arch = c.caughtAt < 0f ? 0.25f * dist + 0.6f : -sag * dist;
                Vector3 ctrl = Vector3.Lerp(a, b, 0.5f) + Vector3.up * arch;
                if (reeling && c.caughtAt >= 0f)
                {
                    ctrl += new Vector3(Mathf.Sin(now * 43f + c.square), Mathf.Sin(now * 31f), Mathf.Cos(now * 37f + c.square)) * (0.015f + 0.05f * heave);
                    // Where it feeds on: gold sparks off the drum, a spray on each heave.
                    if (Random.value < 0.3f + 0.7f * heave)
                        sparks.Emit(a, (Flat(a - f.mid).normalized + Vector3.up * 0.6f) * Random.Range(1.5f, 4f) + Random.insideUnitSphere, 0.04f, 0.3f, Tint(HdGoldGlow, 0.4f));
                    // The body dragged over the board: dust scraped up at its feet (thicker on a heave), sparks on a heave.
                    Vector3 feet = c.p.FeetPoint, toward = Flat(f.mid - feet).normalized;
                    if (Random.value < 0.12f + 0.6f * heave)
                        smoke.Emit(feet + Flat(Random.insideUnitSphere) * 0.25f + Vector3.up * 0.1f, -toward * Random.Range(0.4f, 1.2f) + Vector3.up * Random.Range(0.2f, 0.6f),
                            Random.Range(0.35f, 0.7f), Random.Range(0.7f, 1.3f), (Color32)SwordDust, Random.Range(-40f, 40f));
                    if (heave > 0.6f && Random.value < 0.35f)
                        sparks.Emit(feet + Vector3.up * 0.05f, (-toward + Vector3.up * 0.5f) * Random.Range(1.5f, 3.5f) + Random.insideUnitSphere * 0.6f, 0.03f, 0.25f, Tint(SwordEmber, 0.3f));
                }
                if (f.stage == RagdollPawn.HdSword)
                {
                    float shake = 0.03f + 0.05f * Mathf.Clamp01((now - f.stageAt) / f.stageLen);
                    ctrl += new Vector3(Mathf.Sin(now * 37f + c.square), Mathf.Sin(now * 29f), Mathf.Cos(now * 41f + c.square)) * shake;
                }
                hdPath.Clear();
                float reach = 1f - Mathf.Pow(1f - sIn, 2.2f);   // (fast out, slowing as it gets there)
                const int steps = 24;
                for (int i = 0; i <= steps; i++)
                {
                    float t = reach * i / steps, w = 1f - t;
                    hdPath.Add(w * w * a + 2f * w * t * ctrl + t * t * b);
                }
                if (c.wraps && c.caughtAt >= 0f)
                {
                    const int coil = 28;
                    float len = axis.magnitude + 0.25f;
                    for (int i = 1; i <= coil; i++)
                    {
                        float k = (float)i / coil, ang = k * 1.75f * Mathf.PI * 2f;
                        hdPath.Add(coilFrom + axis.normalized * (k * len) + (side * Mathf.Cos(ang) + other * Mathf.Sin(ang)) * coilR);
                    }
                }
                HdLay(hdPath, HdLinkSize * c.size);
                // The gold glow along it, brightest as it flies, on each heave and as the sword comes.
                if (c.halo != null)
                {
                    c.halo.positionCount = hdPath.Count;
                    for (int i = 0; i < hdPath.Count; i++) c.halo.SetPosition(i, hdPath[i]);
                    float flash = c.caughtAt < 0f ? 1.6f : Mathf.Lerp(1.6f, 0.7f, Mathf.Clamp01((now - c.caughtAt) / 0.4f));
                    if (f.stage == RagdollPawn.HdSword) flash += 0.6f * Mathf.Clamp01((now - f.stageAt) / f.stageLen);
                    flash += 0.9f * heave;
                    var col = HdrA(HdGoldGlow, flash);
                    c.halo.startColor = c.halo.endColor = col;
                    hdBlock.SetColor("_Color", col);
                    c.halo.SetPropertyBlock(hdBlock);
                }
                // Its head while it flies: a bright point and sparks.
                if (sIn < 1f && hdPath.Count > 0 && Random.value < 0.7f)
                    sparks.Emit(hdPath[hdPath.Count - 1], Random.insideUnitSphere * 1.5f, 0.05f, 0.25f, Tint(HdGoldGlow, 0.5f));
                // Motes now and then along it.
                if (hdPath.Count > 1 && Random.value < 0.25f)
                    motes.Emit(hdPath[Random.Range(0, hdPath.Count)], Vector3.up * Random.Range(0.3f, 0.8f), 0.04f, 0.7f, Tint(HdGoldGlow, 0.3f));
            }
            HdWoundDraw(f);
            // Instanced: 1023 a call.
            for (int i = 0; i < hdLinks.Count; i += hdBatch.Length)
            {
                int n = Mathf.Min(hdBatch.Length, hdLinks.Count - i);
                hdLinks.CopyTo(i, hdBatch, 0, n);
                Graphics.DrawMeshInstanced(hdLinkMesh, 0, f.chainMat, hdBatch, n, null, ShadowCastingMode.On, false);
            }
        }

        // Made on first use: Unity refuses a MaterialPropertyBlock made in a MonoBehaviour's field initializer (it would
        // throw in the constructor and leave the whole component disabled - every ultimate's effects gone).
        MaterialPropertyBlock hdBlockMade;
        MaterialPropertyBlock hdBlock => hdBlockMade ??= new MaterialPropertyBlock();

        /// <summary>Links of <paramref name="size"/> m laid along a polyline, each turned a quarter round the way from the last.</summary>
        void HdLay(List<Vector3> path, float size)
        {
            if (path.Count < 2) return;
            hdRun.Clear();
            hdRun.Add(0f);
            for (int i = 1; i < path.Count; i++) hdRun.Add(hdRun[i - 1] + (path[i] - path[i - 1]).magnitude);
            float total = hdRun[hdRun.Count - 1], pitch = size * 0.62f;
            int seg = 1, k = 0;
            Vector3 scale = new Vector3(size, size, size);
            for (float d = pitch * 0.5f; d < total && hdLinks.Count < 4000; d += pitch, k++)
            {
                while (seg < path.Count - 1 && hdRun[seg] < d) seg++;
                float span = Mathf.Max(1e-5f, hdRun[seg] - hdRun[seg - 1]);
                Vector3 p = Vector3.Lerp(path[seg - 1], path[seg], (d - hdRun[seg - 1]) / span);
                Vector3 t = path[seg] - path[seg - 1];
                if (t.sqrMagnitude < 1e-8f) continue;
                t.Normalize();
                Vector3 up = Vector3.Cross(t, Mathf.Abs(t.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                if ((k & 1) != 0) up = Vector3.Cross(t, up);
                hdLinks.Add(Matrix4x4.TRS(p, Quaternion.LookRotation(t, up), scale));
            }
        }

        // ---------------------------------------------------------------- the squares, the clouds, the gate

        /// <summary>The four middle squares burning red from the chains on, every screen (where it will strike), a red light
        /// over them; embers rising off them; scorched dark after the blow.</summary>
        void HdSquaresBurn(UltShow u, HdFx f)
        {
            float sq = FamSquare;
            for (int i = 0; i < 4; i++)
            {
                int square = i;
                Add(new Shape(root, "Hd burning square", meshQuad, hdMatSquare)
                {
                    life = 1e9f, rotation = FlatOnFloor(), scale = new Vector3(sq * 0.96f, sq * 0.96f, 1f),
                    animate = (s, t) =>
                    {
                        if (u.gone || !ults.Contains(u)) { s.life = 0f; return; }
                        var p = Params;
                        s.at = (p != null ? RagdollPawn.HdSquarePoint(p, f.mid, square) : f.mid) + Vector3.up * 0.045f;
                        float since = Clock - f.bindAt;
                        if (f.blowAt >= 0f)
                        {
                            // Scorched: dark where it burned, fading out.
                            float a = Clock - f.blowAt;
                            s.color = Color.black;
                            s.paint = 0.55f * Mathf.Clamp01(1f - (a - 2f) / 1.5f);
                            s.bright = a < 3.5f ? 1f : 0f;
                            if (a > 3.5f) s.life = 0f;
                            return;
                        }
                        // A heartbeat, quicker and brighter as the sword comes.
                        float come = f.stage == RagdollPawn.HdSword ? Mathf.Clamp01((Clock - f.stageAt) / f.stageLen) : 0f;
                        float beat = 0.5f + 0.5f * Mathf.Sin(Clock * Mathf.Lerp(5f, 14f, come));
                        s.bright = Mathf.Clamp01(since / 0.3f) * (0.55f + 0.25f * beat + 0.5f * come);
                        s.color = HdrA(HdBurn, 1.6f + 1.4f * come);
                        s.paint = 0.3f;
                        if (Random.value < 0.18f + 0.5f * come)
                        {
                            Vector3 at = s.at + new Vector3(Random.Range(-0.45f, 0.45f) * sq, 0.05f, Random.Range(-0.45f, 0.45f) * sq);
                            motes.Emit(at, Vector3.up * Random.Range(0.6f, 1.6f), Random.Range(0.03f, 0.06f), Random.Range(0.7f, 1.3f), Tint(Random.value < 0.5f ? HdBurn : SwordEmber, 0.1f));
                        }
                    },
                });
            }
            // The red light over them (it lights the four held over them from below).
            var go = new GameObject("Hd burn light");
            go.transform.SetParent(root, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = HdBurn;
            l.range = sq * 2.4f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            f.burnLight = l;
            f.made.Add(go);
        }

        /// <summary>The gate's height over the board.</summary>
        float HdGateY(HdFx f) => f.mid.y + HdSwordSquares * FamSquare + HdGateOver;

        /// <summary>The clouds over the middle: from the key they gather and turn, darker; the gate tears open in them when the
        /// sword comes (rays, a bright hole, a shaft of light to the board), and closes after the blow.</summary>
        void HdClouds(UltShow u, HdFx f)
        {
            float sq = FamSquare;
            // How open the gate is (0..1), every screen from the stage.
            float Open()
            {
                if (f.stage < RagdollPawn.HdSword) return 0f;
                float since = f.stage == RagdollPawn.HdSword ? Clock - f.stageAt : 99f;
                float k = Smooth01((since - 0.45f) / 0.35f);
                if (f.goneAt >= 0f) k *= Mathf.Clamp01(1f - (Clock - f.goneAt - 0.3f) / 0.9f);
                return k;
            }
            for (int layer = 0; layer < 3; layer++)
            {
                int lay = layer;
                Add(new Shape(root, "Hd clouds", meshQuad, hdMatCloud)
                {
                    life = 1e9f,
                    animate = (s, t) =>
                    {
                        if (u.gone || !ults.Contains(u) || !f.haveMid) { if (u.gone || !ults.Contains(u)) s.life = 0f; s.bright = 0f; return; }
                        float gather = Mathf.Clamp01(s.Age / 2f) * u.Life(Clock);
                        float open = Open();
                        float r = (6f + 2.5f * lay) * sq * (1f + 0.15f * open);
                        s.at = new Vector3(f.mid.x, HdGateY(f) + 0.6f * lay + 0.3f, f.mid.z);
                        s.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward) * Quaternion.Euler(0f, 0f, Clock * (lay % 2 == 0 ? 9f : -6f) * (1f + 2f * open) + lay * 40f);
                        s.scale = new Vector3(r, r, 1f);
                        s.color = Color.Lerp(new Color(0.06f, 0.065f, 0.08f), new Color(0.2f, 0.21f, 0.24f), open * (lay == 0 ? 1f : 0.4f));
                        s.paint = 0.75f - 0.15f * lay;
                        s.bright = gather * (0.9f - 0.2f * lay);
                    },
                });
            }
            // The hole of light in them.
            Add(new Shape(root, "Hd gate", meshQuad, hdMatDisc)
            {
                life = 1e9f,
                animate = (s, t) =>
                {
                    if (u.gone || !ults.Contains(u)) { s.life = 0f; return; }
                    float open = Open();
                    s.bright = open;
                    if (open <= 0f) return;
                    float r = 2.6f * sq * open * (1f + 0.04f * Mathf.Sin(Clock * 3f));
                    s.at = new Vector3(f.mid.x, HdGateY(f) - 0.1f, f.mid.z);
                    s.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                    s.scale = new Vector3(r, r, 1f);
                    s.color = HdrA(f.pale, 3.2f);
                },
            });
            // Its rays, turning slowly.
            Add(new Shape(root, "Hd gate rays", meshQuad, hdMatRays)
            {
                life = 1e9f,
                animate = (s, t) =>
                {
                    if (u.gone || !ults.Contains(u)) { s.life = 0f; return; }
                    float open = Open();
                    s.bright = open;
                    if (open <= 0f) return;
                    float r = 7f * sq * open;
                    s.at = new Vector3(f.mid.x, HdGateY(f) - 0.2f, f.mid.z);
                    s.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward) * Quaternion.Euler(0f, 0f, Clock * 6f);
                    s.scale = new Vector3(r, r, 1f);
                    s.color = HdrA(f.own, 1.8f);
                },
            });
            // The shaft of light from it down onto the board (brightest at the gate): a volume of light (Skill Light Shaft,
            // 사용자 12-09 "비숍 칼 원기둥 쉐이더 그래픽 더 좋게 해") - soft all round, a white-hot core, rays standing in it
            // and light pouring down them, its glare at the gate and where it strikes the board. Its edges melt away, so
            // the cylinder is drawn wider than the light looks (it reads about a square across either side of the axis).
            Add(new Shape(root, "Hd gate shaft", meshCylinder, hdMatShaft)
            {
                life = 1e9f, rotation = Quaternion.Euler(180f, 0f, 0f),
                animate = (s, t) =>
                {
                    if (u.gone || !ults.Contains(u)) { s.life = 0f; return; }
                    float open = Open();
                    // (A flare as it breaks through, then steady.)
                    float since = f.stage == RagdollPawn.HdSword ? Clock - f.stageAt - 0.45f : 9f;
                    s.bright = open * (0.75f + (since > 0f ? 0.6f * Mathf.Exp(-since * 2.5f) : 0f));
                    if (open <= 0f) return;
                    float gate = HdGateY(f), r = (HdShaftVolume ? 1.8f : 1.15f) * sq * (0.6f + 0.4f * open);
                    s.at = new Vector3(f.mid.x, gate, f.mid.z);
                    s.scale = new Vector3(r, gate - f.mid.y, r);
                    s.color = HdrA(f.own, 0.9f);
                },
            });
            // Where it strikes the board: a pool of its light, breathing, and slow rings of light spreading from it.
            Add(new Shape(root, "Hd shaft pool", meshQuad, hdMatDisc)
            {
                life = 1e9f, rotation = FlatOnFloor(),
                animate = (s, t) =>
                {
                    if (u.gone || !ults.Contains(u)) { s.life = 0f; return; }
                    float open = Open();
                    s.bright = open * 0.5f * (0.9f + 0.1f * Mathf.Sin(Clock * 2.1f));
                    if (open <= 0f) return;
                    float r = 2.4f * sq * (0.5f + 0.5f * open);
                    s.at = new Vector3(f.mid.x, f.mid.y + 0.03f, f.mid.z);
                    s.scale = new Vector3(r, r, 1f);
                    s.color = HdrA(f.own, 1.3f);
                },
            });
            float nextRing = 0f, motesDue = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (u.gone || !ults.Contains(u)) return false;
                float open = Open();
                if (open <= 0.05f) return f.goneAt < 0f || Clock - f.goneAt < 2f;
                Vector3 foot = new Vector3(f.mid.x, f.mid.y + 0.035f, f.mid.z);
                if (Clock >= nextRing)
                {
                    nextRing = Clock + 0.9f;
                    Add(new Shape(root, "Hd shaft ring", meshQuad, hdMatRing)
                    {
                        life = 1.3f, at = foot, rotation = FlatOnFloor(),
                        animate = (s, k) =>
                        {
                            float r = Mathf.Lerp(0.8f, 3.2f, Smooth01(k)) * sq;
                            s.scale = new Vector3(r, r, 1f);
                            s.bright = open * 0.55f * Mathf.Sin(k * Mathf.PI) * (1f - 0.5f * k);
                            s.color = HdrA(f.own, 1.4f);
                        },
                    });
                }
                // Motes in the light drifting down it, slowly turning.
                float gate = HdGateY(f);
                motesDue += dt * 30f * open;
                while (motesDue >= 1f)
                {
                    motesDue -= 1f;
                    float a = Random.value * Mathf.PI * 2f, r = Mathf.Sqrt(Random.value) * 0.95f * sq;
                    Vector3 at = new Vector3(f.mid.x + Mathf.Cos(a) * r, Mathf.Lerp(f.mid.y + 0.4f, gate - 0.5f, Random.value), f.mid.z + Mathf.Sin(a) * r);
                    Vector3 turn = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Random.Range(0.1f, 0.35f);
                    motes.Emit(at, turn + Vector3.down * Random.Range(0.5f, 1.4f), Random.Range(0.025f, 0.06f), Random.Range(1.2f, 2.4f),
                        Tint(Random.value < 0.5f ? f.pale : f.own, Random.value * 0.3f));
                }
                return true;
            }));
        }

        // ---------------------------------------------------------------- the swords

        /// <summary>The sword stage: his sword leaves his hip for the gate (hidden on him, a copy flies), the giant made from
        /// the same model.</summary>
        void HdSwordBegin(UltShow u, HdFx f)
        {
            var by = u.by;
            if (by == null || f.giant != null) return;
            // His sword: the model the match drew on him (a skin later is the same model slot: SwordFightPawn.UpdateSwordModel),
            // or, with none (Pawn Rush's test scene), the bishop's from Resources with its team's paint.
            var fighter = by.GetComponent<SwordFightPawn>();
            f.real = fighter != null ? fighter.SwordModel : null;
            GameObject source = f.real != null ? f.real.gameObject : Resources.Load<GameObject>("SwordFightSwords/" + PieceKind.Bishop);
            if (source == null) return;
            Material paint = null;
            if (f.real == null)
            {
                paint = Resources.Load<Material>("SwordFightSwords/Team/" + PieceKind.Bishop + (by.Team == Teams.Black ? "_Black" : "_White"));
                if (paint == null)
                {
                    paint = LitMaterials.NewLit(new Color(0.72f, 0.74f, 0.78f), 0.6f, 0.9f);
                    f.made.Add(paint);
                }
            }
            // The small copy at his sword, flying up to the gate; his own hidden till the end.
            if (f.real != null)
            {
                foreach (var r in f.real.GetComponentsInChildren<Renderer>())
                    if (r != null && !r.forceRenderingOff)
                    {
                        r.forceRenderingOff = true;
                        f.hidden.Add(r);
                    }
                var fly = Object.Instantiate(source, root, false);
                fly.name = "Hd flying sword";
                fly.transform.SetPositionAndRotation(f.real.position, f.real.rotation);
                fly.transform.localScale = f.real.lossyScale;
                foreach (var r in fly.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
                f.flyer = fly.transform;
                f.flyFrom = f.real.position;
                f.flyFromRot = f.real.rotation;
                f.made.Add(fly);
                anims.Add(new Streak(root, matTrail, HdrA(f.own, 2.2f), 0.35f, 0.35f, () => f.flyer != null && f.flyer.gameObject.activeSelf ? f.flyer.position : (Vector3?)null));
                MoteBurst(f.real.position, 14, f.pale, 0.3f, 1f, 1.5f, 0.8f, 0.05f);
            }
            // The giant: the same model drawn as a hologram (② 다듬기, 사용자 "칼은 후처리로 홀로그램 같이 거대하게 동영상처럼"):
            // R1028's ChessFight/Skill Holo - light only, bright at its edges, a faint body, bands of light running along it,
            // a flicker, slices jumping - in his colours, a brighter shell a hair over it; its copy Skill Holo Dust (② 다듬기 3)
            // can crumble it away like dust at the end, plain Skill Holo only fade it. Without either: lit copies of its paint
            // glowing in his light, a rim of light on the shell (the first build's).
            var holo = Shader.Find("ChessFight/Skill Holo Dust");
            if (holo == null) holo = Resources.Load<Shader>("PawnRushSkillFx/SkillHoloDust");
            if (holo == null) holo = Shader.Find("ChessFight/Skill Holo");
            if (holo == null) holo = Resources.Load<Shader>("PawnRushSkillFx/SkillHolo");
            if (holo != null)
            {
                f.holoBody = HdHoloMat(f, holo, Color.Lerp(f.pale, f.own, 0.35f), 1.5f, 0.3f, 2f);
                f.holoShell = HdHoloMat(f, holo, f.own, 2.2f, 0.04f, 1.5f);
                f.holoDust = f.holoBody.HasProperty("_Dissolve");
            }
            var giant = Object.Instantiate(source, root, false);
            giant.name = "Hd holy sword";
            giant.transform.localPosition = Vector3.zero;
            giant.transform.localRotation = Quaternion.identity;
            giant.transform.localScale = Vector3.one;
            Bounds b = HdLocalBounds(giant.transform);
            float len = Mathf.Max(0.2f, b.size.y);
            f.giantLen = HdSwordSquares * FamSquare;
            f.giantK = f.giantLen / len;
            f.tipLocal = new Vector3(b.center.x, b.max.y, b.center.z);
            foreach (var c in giant.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var r in giant.GetComponentsInChildren<Renderer>(true))
            {
                r.forceRenderingOff = false;
                r.enabled = true;
                r.shadowCastingMode = f.holoBody != null ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = false;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (f.holoBody != null)
                    {
                        mats[i] = f.holoBody;
                        continue;
                    }
                    var from = paint != null ? paint : mats[i];
                    var m = from != null ? new Material(from) : LitMaterials.NewLit(new Color(0.72f, 0.74f, 0.78f), 0.6f, 0.9f);
                    m.hideFlags = HideFlags.HideAndDontSave;
                    f.giantMats.Add(m);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            var glow = Object.Instantiate(giant, root, false);
            glow.name = "Hd holy sword glow";
            foreach (var r in glow.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = f.holoShell != null ? f.holoShell : hdMatRim;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            glow.transform.SetParent(giant.transform, false);
            glow.transform.localPosition = Vector3.zero;
            glow.transform.localRotation = Quaternion.identity;
            glow.transform.localScale = Vector3.one * (f.holoShell != null ? 1.035f : 1.025f);
            f.giant = giant.transform;
            f.giantGlow = glow.transform;
            f.giantSpin = Random.Range(0f, 360f);
            giant.SetActive(false);
            f.made.Add(giant);
            // The light through the gate: a real spot onto the board (the sword's shadow on it as it comes).
            var go = new GameObject("Hd gate light");
            go.transform.SetParent(root, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = Color.Lerp(HdPale, f.own, 0.35f);
            l.spotAngle = 56f;
            l.innerSpotAngle = 30f;
            l.intensity = 0f;
            l.shadows = LightShadows.Soft;
            l.renderMode = LightRenderMode.ForcePixel;
            f.gateLight = l;
            f.made.Add(go);
        }

        /// <summary>The bounds of a model in its root's own space (the mesh filters under it).</summary>
        static Bounds HdLocalBounds(Transform root)
        {
            var toRoot = root.worldToLocalMatrix;
            bool any = false;
            var b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = toRoot * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) != 0 ? 1f : -1f, (i & 2) != 0 ? 1f : -1f, (i & 4) != 0 ? 1f : -1f));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return any ? b : new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(0.1f, 1f, 0.03f));
        }

        /// <summary>Every frame: the small sword's flight up, the giant's coming (formed in the gate, down slowly turning,
        /// hanging, drawn up, the plunge), stuck after the blow, ringing.</summary>
        void HdSwords(UltShow u, HdFx f, Camera cam)
        {
            if (f.giant == null || !f.haveMid || f.stage < RagdollPawn.HdSword) return;
            var s = Params;
            float plunge = s != null ? s.hdPlunge : 0.22f;
            float gate = HdGateY(f);
            Vector3 gateAt = new Vector3(f.mid.x, gate, f.mid.z);
            float since = f.stage == RagdollPawn.HdSword ? Clock - f.stageAt : 1e3f;
            float len = f.stage == RagdollPawn.HdSword ? f.stageLen : (s != null ? s.hdDescend : 3.2f);
            // His small sword: up to the gate in 0.5 s, spinning, gone into the light.
            if (f.flyer != null && f.flyer.gameObject.activeSelf)
            {
                float k = Mathf.Clamp01(since / 0.5f);
                if (k >= 1f || f.stage != RagdollPawn.HdSword)
                {
                    f.flyer.gameObject.SetActive(false);
                    if (!f.gateFlashed)
                    {
                        f.gateFlashed = true;
                        Flare(gateAt, HdPale, 10f, 30f, 0.6f);
                        MoteBurst(gateAt, 30, f.pale, 1.5f, -1f, 3f, 1.2f, 0.08f);
                    }
                }
                else
                {
                    float e = k * k * (3f - 2f * k);
                    Vector3 c = Vector3.Lerp(f.flyFrom, gateAt, 0.5f) + Vector3.up * 2f;
                    float w = 1f - e;
                    f.flyer.position = w * w * f.flyFrom + 2f * w * e * c + e * e * gateAt;
                    f.flyer.rotation = Quaternion.AngleAxis(k * 900f, Vector3.up) * Quaternion.Slerp(f.flyFromRot, Quaternion.LookRotation(Vector3.forward, Vector3.down), k);
                }
            }
            // The giant: formed at 0.5-0.8 s, its tip at the gate; down to hang HdHangUp over the board; trembling and drawn
            // up 0.35 m in the 0.35 s before the plunge; the plunge (ease in, hard) into the board HdBury deep.
            float formAt = 0.5f, downEnd = Mathf.Max(formAt + 0.6f, len - plunge - 0.35f), plungeAt = len - plunge;
            float hang = f.mid.y + HdHangUp, bury = f.mid.y - HdBury;
            float tipY, form = Smooth01((since - formAt) / 0.3f);
            bool show = since >= formAt;
            float tremble = 0f;
            if (f.blowAt >= 0f)
            {
                tipY = bury;
                // Ringing after the blow: a wobble, dying away.
                float a = Clock - f.blowAt;
                tremble = 0.06f * Mathf.Exp(-a * 3f);
            }
            else if (since < downEnd)
            {
                float k = Smooth01((since - formAt) / Mathf.Max(0.1f, downEnd - formAt));
                tipY = Mathf.Lerp(gate, hang, k);
            }
            else if (since < plungeAt)
            {
                float k = Smooth01((since - downEnd) / Mathf.Max(0.05f, plungeAt - downEnd));
                tipY = hang + 0.35f * Mathf.Sin(k * Mathf.PI * 0.5f);
                tremble = 0.015f + 0.03f * k;
            }
            else
            {
                float k = Mathf.Clamp01((since - plungeAt) / Mathf.Max(0.02f, plunge));
                tipY = Mathf.Lerp(hang + 0.35f, bury, k * k * k);
            }
            if (!show)
            {
                f.giant.gameObject.SetActive(false);
                return;
            }
            // (The hologram is gone once it has crumbled away, HdHoloStep: from the blow, or from the end if no blow was seen;
            // the lit fallback is gone in a flash at the end.)
            bool over = f.holoBody != null
                ? f.blowAt >= 0f ? Clock - f.blowAt > HdBlazeFor + HdDustFor : f.goneAt >= 0f && Clock - f.goneAt > HdDustFor
                : f.goneAt >= 0f && Clock - f.goneAt > 0.25f;
            if (over)
            {
                f.giant.gameObject.SetActive(false);
                return;
            }
            if (!f.giant.gameObject.activeSelf)
            {
                f.giant.gameObject.SetActive(true);
                f.holoAt = Clock;
                // Formed in a burst of light at the gate.
                Flare(gateAt + Vector3.down * 2f, HdPale, 12f, 34f, 0.7f);
                SparkBurst(gateAt, 40, f.pale, Vector3.down, 60f, 4f, 12f, 0.9f, 0.05f);
            }
            // Turning slowly as it comes (to rest when it plunges), its flat towards this screen.
            Vector3 face = cam != null ? Flat(cam.transform.position - f.mid) : u.castDir;
            if (face.sqrMagnitude < 1e-4f) face = Vector3.forward;
            float turn = f.blowAt >= 0f || since >= plungeAt ? 0f : 25f * Mathf.Clamp01((plungeAt - since) / Mathf.Max(0.1f, plungeAt)) * Mathf.Sin(since * 0.8f + f.giantSpin);
            Quaternion rot = Quaternion.LookRotation(Quaternion.Euler(0f, turn, 0f) * face.normalized, Vector3.down);
            Vector3 jitter = tremble > 0f ? new Vector3(Mathf.Sin(Clock * 53f), 0f, Mathf.Cos(Clock * 47f)) * tremble : Vector3.zero;
            float scale = f.giantK * Mathf.Lerp(0.2f, 1f, form);
            Vector3 tip = new Vector3(f.mid.x, tipY, f.mid.z) + jitter;
            f.giant.SetPositionAndRotation(tip - rot * (f.tipLocal * scale), rot);
            f.giant.localScale = Vector3.one * scale;
            float come = since < downEnd ? 0f : Mathf.Clamp01((since - downEnd) / Mathf.Max(0.05f, len - downEnd));
            if (f.holoBody != null)
            {
                HdHoloStep(f, form, come, tipY);
                HdSwordAir(f, tipY, since, plungeAt);
                return;
            }
            // Its paint (no hologram shader): white-hot as it forms, then lit steel with his light in it, brighter as it
            // comes, a flash at the blow.
            float heat = (1f - form) * 6f + 0.5f + 0.9f * come;
            if (f.blowAt >= 0f) heat = 0.6f + 4f * Mathf.Exp(-(Clock - f.blowAt) * 4f);
            if (f.goneAt >= 0f) heat += 8f * Mathf.Clamp01((Clock - f.goneAt) / 0.25f);
            foreach (var m in f.giantMats)
                if (m != null) LitMaterials.SetEmission(m, HdrA(f.own, heat * 0.6f));
            if (f.giantGlow != null)
            {
                foreach (var r in f.giantGlow.GetComponentsInChildren<Renderer>())
                {
                    hdBlock.SetColor("_Color", HdrA(f.pale, 0.9f + heat * 0.35f));
                    r.SetPropertyBlock(hdBlock);
                }
            }
            HdSwordAir(f, tipY, since, plungeAt);
        }

        /// <summary>A hologram material of the sword's (R1028's Skill Holo), made for this show.</summary>
        Material HdHoloMat(HdFx f, Shader holo, Color color, float hdr, float fill, float rimPower)
        {
            var m = new Material(holo) { hideFlags = HideFlags.HideAndDontSave };
            m.SetColor("_Color", HdrA(color, hdr));
            m.SetFloat("_Fill", fill);
            m.SetFloat("_RimPower", rimPower);
            m.SetFloat("_Lines", 1.2f);      // (bands a metre: the sword is metres long, R1028's giant 4)
            m.SetFloat("_Speed", 2.4f);
            m.SetFloat("_Flicker", 0.3f);
            m.SetFloat("_Glitch", 0.12f);
            m.SetFloat("_Cut", -10000f);
            m.SetFloat("_Band", 0f);
            f.made.Add(m);
            return m;
        }

        // The end (② 다듬기 2 · 3, 사용자 12-08 "칼이 사라질 때 동영상처럼", then "칼이 먼지 같이 슬며시 살아져야 해"): after
        // the blow the hologram blazes - white-hot, its body filled, held steady - for HdBlazeFor s, light orbs thrown out
        // wide off the whole blade (the picture's); then over HdDustFor s it crumbles away like dust, softly - fine grains
        // going in patches from the hilt down to the board, each glowing as it goes, silver dust drifting off it on a slow
        // breeze, the hologram cooling and dimming as it goes. No band, nothing rising. Without Skill Holo Dust it fades
        // evenly over the same time, the dust still drifting. ② 다듬기 4 (사용자 "알갱이로 무리 지어 사라지는 게 안보여
        // 시간을 약간 더 늘려서 먼지 처럼 사라지는 것도 보이게 해"): 1.1 -> 1.8 s, the grains bigger and crisp-edged, the
        // crumbling spread evenly over the time; gone 2.6 s after the blow, so past the show's own end (2.1 s) - the sword
        // is left there crumbling on by itself (HdLeaveCrumbling). ② 다듬기 5 (사용자 12-09 "지금 칼이 먼지 처럼 사라지는
        // 연출이 잘 안보여 궁극기 시간을 늘려도 돼"): the show runs 3 s past the blow now (hdAfter 0.9 -> 3), so it
        // crumbles inside it over 2 s (gone 2.8 s after the blow), his camera held back on it all that time (HdCamK); the
        // hologram dimmed to a plain solid silver while it crumbles so only the holes' rims glow (_DustColor) and the holes
        // show; grains of about 40 cm; bigger flakes; the breeze across this screen. HdLeaveCrumbling stays for a show
        // ended early after its blow.
        const float HdBlazeFor = 0.8f, HdDustFor = 2f;

        /// <summary>The hologram each frame: flickering in for its first 0.2 s (there, not there), slices jumping hard as it
        /// forms and at the blow, brighter as it comes and in a flash at the blow; after the blow the blaze, its orbs, and
        /// its crumbling to dust (HdBlazeFor, HdDustFor). The picture's own hologram look (HdPost) with it.</summary>
        void HdHoloStep(HdFx f, float form, float come, float tipY)
        {
            float h = Clock - f.holoAt;
            bool on = h >= 0.2f || (Mathf.FloorToInt(h * 36f) & 1) == 0;
            float a = f.blowAt >= 0f ? Clock - f.blowAt : -1f;
            float blow = a >= 0f ? Mathf.Exp(-a * 4f) : 0f;
            // How far it has crumbled, 0..1 (from the end, if no blow was seen), eased in and out: softly.
            float u = Mathf.Clamp01(a >= 0f ? (a - HdBlazeFor) / HdDustFor : f.goneAt >= 0f ? (Clock - f.goneAt) / HdDustFor : 0f);
            float gone = Smooth01(u);
            // The blaze: white-hot at once, held, cooling a little; cooler still as it crumbles.
            float heat = a >= 0f ? Mathf.Lerp(Mathf.Lerp(1f, 0.5f, Smooth01((a - 0.3f) / 0.5f)), 0.2f, gone) : 0f;
            // (The dust takes it grain by grain, dimming what is left a little; plain Skill Holo can only fade it.)
            float keep = f.holoDust ? Mathf.Lerp(1f, 0.75f, gone) : Mathf.Pow(1f - u, 1.6f);
            float alpha = on ? (0.85f + 0.45f * come + 2.5f * blow + 1.2f * heat) * Mathf.Lerp(1.8f, 1f, form) * keep : 0f;
            // (Steady once it is in: the slices still and the flicker gone after the blow but for the blow's own jolt.)
            float glitch = a >= 0f ? 0.04f + 0.5f * blow : 0.12f + 0.5f * (1f - form) + 0.15f * come;
            if (h < 0.2f) glitch += 0.4f;
            float flicker = a >= 0f ? 0.05f : 0.3f;
            Color body = Color.Lerp(Color.Lerp(f.pale, f.own, 0.35f), Color.white, 0.6f * heat);
            // (Its body kept well filled while it crumbles and dimmed under the bloom - a plain solid silver - its shell
            // faint, so the holes show and only their rims glow.)
            float dim = f.holoDust ? Smooth01(u / 0.12f) : 0f;
            float fill = Mathf.Max(Mathf.Lerp(0.3f, 0.85f, heat), u > 0f ? 0.6f : 0f);
            HdHoloSet(f.holoBody, alpha, glitch, flicker, fill, HdrA(body, Mathf.Lerp(Mathf.Lerp(1.5f, 2.6f, heat), 1.05f, dim)));
            HdHoloSet(f.holoShell, alpha * Mathf.Lerp(0.85f, 0.4f, dim), glitch, flicker, Mathf.Lerp(0.04f, 0.35f, heat), HdrA(Color.Lerp(f.own, f.pale, heat), Mathf.Lerp(2.2f, 2.8f, heat)));
            // Its glow swollen a little round it while it blazes.
            float look = 1f - gone, shellScale = Mathf.Lerp(1.035f, 1.065f, heat * look);
            if (f.giantGlow != null) f.giantGlow.localScale = Vector3.one * shellScale;
            // The dust (Skill Holo Dust): eaten from the hilt (its top) down to the board, its shell in the same grains. The
            // grains' values lie mostly between 0.2 and 0.84 (bunched about 0.5): the line through them moves evenly across
            // that over the time (eased a little at its ends), so a few go first, then many, the last few lingering; past
            // it at the very end so none is left.
            float line = Mathf.Lerp(0.2f, 0.84f, Mathf.Lerp(u, Smooth01(u), 0.3f)) + 0.2f * Smooth01((u - 0.85f) / 0.15f);
            float dissolve = u > 0f ? Mathf.Clamp01((line + 0.04f) / 1.04f) : 0f;   // (the shader's line: dissolve·1.04 - 0.04)
            float low = f.mid.y - 0.2f, high = tipY + f.giantLen;
            if (f.holoDust)
            {
                float edge = u > 0f ? Mathf.Lerp(3.5f, 1.6f, u) * Smooth01(u / 0.06f) : 0f;
                float grains = 28f / Mathf.Max(1f, f.giantLen);   // (about 40 cm grains on its 11 m, patches of 2.5 m)
                Color rim = HdrA(Color.Lerp(f.pale, Color.white, 0.5f), 1.3f);
                Vector3 pivot = f.giant.position;
                HdDustSet(f.holoBody, dissolve, edge, grains, low, high, pivot, 1f, rim);
                HdDustSet(f.holoShell, dissolve, edge * 0.5f, grains, low, high, pivot, 1f / shellScale, rim);
            }
            // The picture: a colour split that flickers (harder as it forms, a jolt at the blow, still as it blazes and
            // crumbles), more bloom while it blazes; going with it as it crumbles.
            float flick = Mathf.Repeat(Mathf.Sin(Mathf.Floor(Clock * 20f) * 12.9898f) * 43758.5453f, 1f) < 0.18f ? 1f : 0f;
            hdPostK = Mathf.Max(hdPostK, form * look);
            hdPostSplit = Mathf.Max(hdPostSplit, (0.16f + (a >= 0f ? 0f : 0.1f * flick)) * look + 0.35f * (1f - form) + 0.6f * blow + (h < 0.2f ? 0.4f : 0f));
            hdPostGlow = Mathf.Max(hdPostGlow, heat * look * (1f - 0.6f * dim));
            if (u > 0f && u < 1f)
            {
                // Dust off it where it is crumbling (the hilt first, the board last: the grains' sweep in the shader, 0.3),
                // soft and slow on a breeze, thinning as less is left: fine specks, flakes of its light, a faint haze. The
                // breeze blows across this screen (so the dust trails sideways, seen), one way or the other.
                if (f.dustWind == Vector3.zero)
                {
                    var cam = ViewCamera;
                    Vector3 across = cam != null ? Flat(cam.transform.right) : Vector3.zero;
                    if (across.sqrMagnitude < 1e-4f) across = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
                    f.dustWind = (across.normalized * (Random.value < 0.5f ? -1f : 1f) + Flat(Random.insideUnitSphere) * 0.25f) * Random.Range(0.5f, 0.8f);
                }
                float front = Mathf.Clamp01(1f - (line - 0.35f) / 0.3f);
                f.dustCarry = Mathf.Min(f.dustCarry + realDt * 220f * (1f - 0.4f * u), 40f);
                for (; f.dustCarry >= 1f; f.dustCarry -= 1f) HdDustMote(f, low, high, front, 0);
                f.flakeCarry = Mathf.Min(f.flakeCarry + realDt * 60f * (1f - 0.3f * u), 12f);
                for (; f.flakeCarry >= 1f; f.flakeCarry -= 1f) HdDustMote(f, low, high, front, 1);
                if (Random.value < realDt * 14f) HdDustMote(f, low, high, front, 2);
            }
            if (a < 0f)
            {
                // Now and then a scrap of light off its edge.
                if (on && Random.value < 0.35f)
                    motes.Emit(new Vector3(f.mid.x, tipY + Random.value * f.giantLen, f.mid.z) + Flat(Random.insideUnitSphere) * (0.04f * f.giantLen),
                        Random.insideUnitSphere * 0.6f, Random.Range(0.03f, 0.06f), Random.Range(0.4f, 0.8f), Tint(f.pale, 0.4f));
                return;
            }
            // The orbs: a burst off the whole blade at the blow, then a steady drift off it as it blazes (its dust after).
            float orbLow = Mathf.Max(tipY, f.mid.y + 0.1f), orbHigh = tipY + f.giantLen * 0.92f;
            if (!f.orbsThrown)
            {
                f.orbsThrown = true;
                for (int i = 0; i < 160; i++) HdOrb(f, orbLow, orbHigh, Random.Range(4f, 12f), 1f);
            }
            if (u <= 0f)
            {
                f.orbCarry = Mathf.Min(f.orbCarry + realDt * 22f, 8f);
                for (; f.orbCarry >= 1f; f.orbCarry -= 1f) HdOrb(f, orbLow, orbHigh, Random.Range(1.5f, 4.5f), 0.85f);
            }
        }

        /// <summary>A grain of the sword's dust (② 다듬기 3) about <paramref name="front"/> up it (0 its foot, 1 its top:
        /// where it is crumbling now) between <paramref name="low"/> and <paramref name="high"/>, on it (wider at its guard,
        /// grip and pommel than along its blade), never under the board, on the breeze - <paramref name="kind"/> 0: a fine
        /// silver speck rising slowly; 1: a flake of its light (② 다듬기 4: big enough to see from afar, slower, brighter);
        /// 2: a faint silver haze.</summary>
        void HdDustMote(HdFx f, float low, float high, float front, int kind)
        {
            float k = Mathf.Clamp01(front + Random.Range(-0.35f, 0.25f));
            float y = Mathf.Max(Mathf.Lerp(low, high, k), f.mid.y + 0.05f + Random.value * 0.2f);
            Quaternion r = f.giant != null ? f.giant.rotation : Quaternion.identity;
            float w = f.giantLen * (k > 0.8f ? 0.05f : 0.022f);
            // (Across it, its blade's width facing this screen: the giant's own x; a little through it, its z.)
            Vector3 at = new Vector3(f.mid.x, y, f.mid.z) + r * new Vector3(Random.Range(-w, w), 0f, Random.Range(-0.2f, 0.2f) * w);
            Vector3 v = f.dustWind * Random.Range(0.6f, 1.4f) + Vector3.up * Random.Range(0.15f, 0.6f) + Random.insideUnitSphere * 0.3f;
            switch (kind)
            {
                case 0:
                    motes.Emit(at, v, Random.Range(0.04f, 0.09f), Random.Range(1.4f, 2.6f), Tint(Random.value < 0.7f ? f.pale : f.own, Random.Range(0.2f, 0.6f)));
                    break;
                case 1:
                    motes.Emit(at, v * Random.Range(0.5f, 0.9f), Random.Range(0.12f, 0.24f), Random.Range(1.6f, 2.8f), Tint(f.pale, Random.Range(0.25f, 0.5f)));
                    break;
                default:
                    var c = Tint(f.pale, 0.55f);
                    c.a = 70;
                    smoke.Emit(at, v * 0.8f, Random.Range(0.5f, 1f), Random.Range(1.4f, 2.2f), c, Random.Range(-30f, 30f));
                    break;
            }
        }

        static void HdDustSet(Material m, float dissolve, float edge, float grains, float low, float high, Vector3 pivot, float rescale, Color rim)
        {
            if (m == null) return;
            m.SetFloat("_Dissolve", dissolve);
            m.SetFloat("_DustEdge", edge);
            m.SetColor("_DustColor", rim);
            m.SetFloat("_DustScale", grains);
            m.SetFloat("_DustSweep", 0.3f);
            m.SetFloat("_DustLow", low);
            m.SetFloat("_DustHigh", high);
            m.SetVector("_DustPivot", pivot);
            m.SetFloat("_DustRescale", rescale);
        }

        /// <summary>② 다듬기 4: the show is over (its UltEnd, 2.1 s after the blow) while the hologram is still crumbling - the
        /// sword is left standing there, crumbling on by itself to its end (HdHoloStep on what it needs, HdBlazeFor +
        /// HdDustFor after the blow), then goes with its paint. Not for one cut short before the blow (it goes with the show).</summary>
        void HdLeaveCrumbling(HdFx f)
        {
            if (f.giant == null || !f.giant.gameObject.activeSelf || f.holoBody == null || f.blowAt < 0f) return;
            if (Clock - f.blowAt >= HdBlazeFor + HdDustFor) return;
            var left = new HdFx
            {
                mid = f.mid, haveMid = true, stage = f.stage, giant = f.giant, giantGlow = f.giantGlow, giantLen = f.giantLen,
                blowAt = f.blowAt, goneAt = f.goneAt, holoAt = f.holoAt, holoBody = f.holoBody, holoShell = f.holoShell,
                holoDust = f.holoDust, orbsThrown = true, dustWind = f.dustWind, pale = f.pale, own = f.own,
            };
            f.made.Remove(f.giant.gameObject);
            f.made.Remove(f.holoBody);
            if (f.holoShell != null) f.made.Remove(f.holoShell);
            float tipY = f.mid.y - HdBury;   // (where the blow left it)
            anims.Add(new Ongoing((age, dt) =>
            {
                if (left.giant == null || Clock - left.blowAt >= HdBlazeFor + HdDustFor) return false;
                HdHoloStep(left, 1f, 1f, tipY);
                return true;
            }, () =>
            {
                if (left.giant != null) Object.Destroy(left.giant.gameObject);
                if (left.holoBody != null) Object.Destroy(left.holoBody);
                if (left.holoShell != null) Object.Destroy(left.holoShell);
                left.giant = left.giantGlow = null;
                left.holoBody = left.holoShell = null;
            }));
        }

        /// <summary>One light orb off the blade (the picture's bokeh) between heights <paramref name="low"/> and
        /// <paramref name="high"/>, more of them low: mostly small, some middling, now and then a big soft one; out from the
        /// blade at <paramref name="speed"/> m/s and a little up, slowing in the air (the motes' drag) and drifting.</summary>
        void HdOrb(HdFx f, float low, float high, float speed, float sizeK)
        {
            float y = Mathf.Lerp(low, high, Mathf.Pow(Random.value, 1.3f));
            float ang = Random.value * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 at = new Vector3(f.mid.x, y, f.mid.z) + dir * (0.03f * f.giantLen * Random.value);
            float r = Random.value;
            float size = (r < 0.7f ? Random.Range(0.04f, 0.09f) : r < 0.95f ? Random.Range(0.12f, 0.2f) : Random.Range(0.3f, 0.5f)) * sizeK;
            var c = Tint(Random.value < 0.55f ? f.pale : f.own, Random.Range(0.1f, 0.5f));
            if (size > 0.25f) c.a = 140;   // (the big ones soft)
            motes.Emit(at, dir * speed + Vector3.up * Random.Range(0.3f, 1.8f) + Random.insideUnitSphere * 0.6f, size, Random.Range(1.2f, 2.6f), c);
        }

        static void HdHoloSet(Material m, float alpha, float glitch, float flicker, float fill, Color color)
        {
            if (m == null) return;
            m.SetFloat("_Alpha", alpha);
            m.SetFloat("_Glitch", glitch);
            m.SetFloat("_Flicker", flicker);
            m.SetFloat("_Fill", fill);
            m.SetColor("_Color", color);
        }

        /// <summary>The air the giant pushes: dust off the board as it nears, a shake as it plunges.</summary>
        void HdSwordAir(HdFx f, float tipY, float since, float plungeAt)
        {
            if (f.blowAt < 0f && tipY - f.mid.y < 4f && Random.value < 0.6f)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                smoke.Emit(new Vector3(f.mid.x, f.mid.y + 0.1f, f.mid.z) + dir * Random.Range(0.5f, 2f) * FamSquare,
                    dir * Random.Range(1f, 3f) + Vector3.up * 0.3f, Random.Range(0.5f, 0.9f), Random.Range(0.8f, 1.4f), (Color32)SwordDust, Random.Range(-40f, 40f));
            }
            if (since >= plungeAt && f.plungeShake <= 0f && f.blowAt < 0f)
            {
                f.plungeShake = 1f;
                Shake(0.08f, 0.25f);
            }
            f.lastTipY = tipY;
        }

        /// <summary>The end (HdDown): his own sword back on him. The hologram has thrown its orbs at the blow and crumbles to
        /// dust by itself (HdHoloStep); the lit fallback bursts into light rising back into the gate here.</summary>
        void HdSwordBreak(UltShow u, HdFx f)
        {
            if (f.holoBody == null && f.giant != null && f.giant.gameObject.activeSelf)
            {
                Vector3 hilt = f.giant.position;
                Vector3 down = f.giant.rotation * Vector3.up;
                float len = f.giantLen;
                for (int i = 0; i < 90; i++)
                {
                    Vector3 at = hilt + down * Random.Range(0f, len) + Random.insideUnitSphere * 0.25f;
                    motes.Emit(at, Vector3.up * Random.Range(3f, 8f) + Random.insideUnitSphere, Random.Range(0.04f, 0.09f), Random.Range(0.9f, 1.6f), Tint(Random.value < 0.5f ? f.pale : f.own, 0.4f));
                }
                Flare(hilt + down * (len * 0.5f), HdPale, 8f, 26f, 0.6f);
            }
            HdRestoreReal(u, f);
        }

        void HdRestoreReal(UltShow u, HdFx f)
        {
            if (f.hidden.Count == 0) return;
            foreach (var r in f.hidden) if (r != null) r.forceRenderingOff = false;
            f.hidden.Clear();
            if (f.real != null) MoteBurst(f.real.position, 16, f.pale, 0.3f, 0.6f, 1.2f, 0.7f, 0.045f);
        }

        /// <summary>The lights: the gate's spot (with the gate open, brighter as the sword comes, a flash at the blow, closing
        /// with the gate) and the red over the squares.</summary>
        void HdLights(UltShow u, HdFx f)
        {
            if (!f.haveMid) return;
            float gate = HdGateY(f), h = gate - f.mid.y;
            if (f.gateLight != null)
            {
                float since = f.stage == RagdollPawn.HdSword ? Clock - f.stageAt : 99f;
                float open = f.stage < RagdollPawn.HdSword ? 0f : Smooth01((since - 0.45f) / 0.35f);
                if (f.goneAt >= 0f) open *= Mathf.Clamp01(1f - (Clock - f.goneAt - 0.3f) / 0.9f);
                float come = f.stage == RagdollPawn.HdSword ? Mathf.Clamp01(since / f.stageLen) : 1f;
                float level = open * (30f + 20f * come);
                if (f.blowAt >= 0f) level += 70f * Mathf.Exp(-(Clock - f.blowAt) * 5f);
                var l = f.gateLight;
                l.range = h + 6f;
                l.transform.SetPositionAndRotation(new Vector3(f.mid.x, gate, f.mid.z), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                l.intensity = level * (h / 6f) * (h / 6f) * 0.5f;
                l.enabled = l.intensity > 1e-3f;
            }
            if (f.burnLight != null)
            {
                float come = f.stage == RagdollPawn.HdSword ? Mathf.Clamp01((Clock - f.stageAt) / f.stageLen) : 0f;
                float on = f.bindAt >= 0f ? Mathf.Clamp01((Clock - f.bindAt) / 0.3f) : 0f;
                if (f.blowAt >= 0f) on = Mathf.Clamp01(1f - (Clock - f.blowAt) / 0.3f);
                var l = f.burnLight;
                l.transform.position = f.mid + Vector3.up * 1.2f;
                l.intensity = on * (3f + 5f * come) * (0.85f + 0.15f * Mathf.Sin(Clock * 11f));
                l.enabled = l.intensity > 1e-3f;
            }
        }

        // ---------------------------------------------------------------- the HUD's lines

        static int HdStageOf(RagdollPawn p) => p != null ? p.PlanNote & RagdollPawn.HdStageMask : 0;
        static int HdBoundOf(RagdollPawn p) => p != null ? (p.PlanNote >> RagdollPawn.HdBoundShift) & 15 : 0;

        string HdHint(UltShow u) => HdStageOf(u.by) switch
        {
            RagdollPawn.HdRise => "떠오르는 중",
            RagdollPawn.HdBind => "사슬로 묶는 중",
            RagdollPawn.HdDrag => "가운데로 끌어오는 중",
            RagdollPawn.HdSword => "성검이 내려와요",
            _ => null,
        };

        string HdLine(UltShow u) => $"묶은 적 {HdBoundOf(u.by)}";

        string HdWarning(UltShow u, RagdollPawn me)
        {
            if (!(u.state is HdFx f) || me == null || f.blowAt >= 0f) return null;
            // R1033 ⑧: a hole open under this one's own feet, while it can still be left.
            if (f.broke != null && f.stage <= RagdollPawn.HdRise)
                foreach (var h in f.broke.holes)
                    if (h.who == me && h.caughtAt < 0f && Flat(me.FeetPoint - h.at).magnitude <= HdHoleWide) return "발밑에서 사슬이 올라와요. 벗어나세요!";
            if (!f.bound.Contains(me)) return null;
            return "사슬에 묶였어요. 성검이 내려와요!";
        }

        /// <summary>R1033 (UltFlow.cs): the bishop's has its own blow - none of the common red capture marks or judgement pillars.</summary>
        static bool HdSword(UltShow u) => u != null && u.skill == PawnRushSkillIds.HolyDescent;

        /// <summary>A show going: what it made goes with it, his own sword shown again.</summary>
        void HdClear(HdFx f)
        {
            HdBreakClear(f);
            HdLeaveCrumbling(f);
            foreach (var r in f.hidden) if (r != null) r.forceRenderingOff = false;
            f.hidden.Clear();
            foreach (var m in f.giantMats) if (m != null) Object.Destroy(m);
            f.giantMats.Clear();
            foreach (var o in f.made) if (o != null) Object.Destroy(o);
            f.made.Clear();
            f.giant = f.giantGlow = f.flyer = null;
            f.gateLight = f.burnLight = null;
            f.winch = f.drum = null;
            f.winchLoose.Clear();
            f.bits.Clear();
            f.holoBody = f.holoShell = null;
            f.iron = f.steel = null;
            f.chains.Clear();
            HdPost(0f, 0f, 0f);
        }

        /// <summary>R1033 ② (UltScreen.cs, the caster's camera): how far to pull back for the giant sword (0..1, eased) - in
        /// as it comes, out after the blow.</summary>
        float HdCamK(UltShow u)
        {
            if (!(u.state is HdFx f)) return 0f;
            // (② 다듬기 5: held back after the blow until the sword has crumbled away - was 0.6 s.)
            bool want = u.Playing && (f.stage == RagdollPawn.HdSword || f.stage == RagdollPawn.HdBlow && Clock - f.blowAt < HdBlazeFor + HdDustFor);
            f.camK = Mathf.MoveTowards(f.camK, want ? 1f : 0f, realDt / (want ? 0.9f : 0.6f));
            return Smooth01(f.camK);
        }

        // ---------------------------------------------------------------- R1033 ③: the sounds (Sword Fight only)
        // (사용자 12-09 "비숍 사운드 넣어줘 기존에 있는 내려 찍기 사운드도 교체 해주고": ElevenLabs takes, prompts.md round 15,
        // take 1 of each in until the user picks; each cut so its loudest lands on its moment, process_board.py ALIGN.)

        enum HdSnd { Rise, Winch, Chain, Heave, Reel, Gate, Descend, Blow, Dust, Down, Wave, Skid, Scatter }

        static readonly string[] HdSndFiles =
        {
            "BishopUltRise", "BishopUltWinch", "BishopUltChain", "BishopUltHeave", "BishopUltReel", "BishopUltGate",
            "BishopUltDescend", "BishopUltBlow", "BishopUltDust", "BishopUltDown",
            "BishopUltWave", "BishopUltSkid", "BishopUltScatter",   // (② 다듬기 7: what the blow throws out, HdLandFx)
        };

        AudioClip[] hdSnd;

        void HdSndLoad()
        {
            if (hdSnd != null) return;
            hdSnd = new AudioClip[HdSndFiles.Length];
            for (int i = 0; i < hdSnd.Length; i++) hdSnd[i] = Resources.Load<AudioClip>(SwordCueFolder + HdSndFiles[i]);
        }

        /// <summary>Whether <paramref name="clip"/> is one of the bishop's own (Sword Fight keeps it, SwordKeepsSound).</summary>
        bool HdSndKeeps(AudioClip clip) => clip != null && hdSnd != null && System.Array.IndexOf(hdSnd, clip) >= 0;

        /// <summary>The bishop's own <paramref name="which"/> at <paramref name="level"/> (Sword Fight only).</summary>
        void HdSound(HdSnd which, float level, float pitch = 1f, float delay = 0f)
        {
            if (!SwordLook) return;
            HdSndLoad();
            var clip = hdSnd[(int)which];
            if (clip == null) return;
            UltAudioBuild();
            if (level > 0.001f) UltPlay(clip, level, delay, pitch);
        }

        /// <summary>A looping or cut sound of the show on its own source, its level each frame from <paramref name="want"/>
        /// (0 = fading out, and gone once out), easing in over <paramref name="fadeIn"/> s and out over
        /// <paramref name="fadeOut"/> s; <paramref name="lead"/> s before it starts (or, below 0, that far into it).</summary>
        void HdSoundHeld(HdSnd which, bool loop, float lead, System.Func<float> want, float fadeIn, float fadeOut)
        {
            if (!SwordLook) return;
            HdSndLoad();
            var clip = hdSnd[(int)which];
            if (clip == null) return;
            var src = root.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = loop;
            src.clip = clip;
            src.volume = 0f;
            if (loop) src.time = Random.Range(0f, clip.length * 0.9f);
            else if (lead < 0f) src.time = Mathf.Min(-lead, clip.length - 0.05f);
            if (lead > 0f) src.PlayDelayed(lead);
            else src.Play();
            float now = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (src == null) return false;
                float w = want();
                now = Mathf.MoveTowards(now, w, dt / Mathf.Max(0.01f, w > now ? fadeIn : fadeOut));
                src.volume = Mathf.Clamp01(now * ChessFight.Game.GameSettings.Effects);
                bool playing = src.isPlaying || age < lead + 0.05f;
                return playing && (w > 0f || now > 0.001f);
            }, () => { if (src != null) Destroy(src); }) { tick = UltTick.Real });
        }

        /// <summary>Through the drag: the chains reeling in on the drum - 0.4 of the viewer's level, in over 0.2 s, out over
        /// 0.3 s once the drag is over or the show ends (the heaves' clanks over it, HdWinchStep).</summary>
        void HdReelLoop(UltShow u, HdFx f) =>
            HdSoundHeld(HdSnd.Reel, true, 0f,
                () => !u.gone && ults.Contains(u) && u.Playing && f.stage == RagdollPawn.HdDrag ? 0.4f * UltAudience(u, f.mid) : 0f,
                0.2f, 0.3f);

        /// <summary>As the giant sword comes down: its hum swelling to the blow (its swell 3.1 s into the clip, so it starts
        /// the stage's length less 3.2 s in), cut quickly at the blow (its own sound takes over) or if the show ends first.</summary>
        void HdDescendSound(UltShow u, HdFx f) =>
            HdSoundHeld(HdSnd.Descend, false, f.stageLen - 3.2f,
                () => !u.gone && ults.Contains(u) && f.blowAt < 0f && f.stage == RagdollPawn.HdSword ? 0.75f * UltAudience(u, f.mid) : 0f,
                0.05f, 0.12f);
    }
}
