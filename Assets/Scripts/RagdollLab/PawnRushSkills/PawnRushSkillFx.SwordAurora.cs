using UnityEngine;

namespace ChessFight.RagdollLab
{
    public partial class PawnRushSkillFx
    {
        // ---------------------------------------------------------------- R1028: the aurora over the night

        // (사용자 12-09: "공통작업 밤화면에 오로라도 실제로 멋있게 보이게 해줘 그에 대한 사운드도 추가 해주고".) Pawn Rush's teal
        // aurora round the caster was left out of Sword Fight (Ult.cs). In its place every piece's ultimate night brings
        // the northern lights into the hall. Then "오로라 그래픽을 더 좋게 해" and "이렇게 빽빽하게 되있는게 아니라 약간만 있는 걸
        // 원해": not a wall of light round the room but a little - three short ribbons hanging round the board with gaps
        // between (70-80° each, 34-36 m out from its middle, 6-7.5 m over it, 14-16 m tall, lower towards their ends),
        // each lit only in stretches that drift slowly, dark sky between (made in a preview of the game's camera and night
        // grade first, ArtSource none). Drawn by the Skill Aurora shader: a sharp ragged lower edge with a thin rose fringe,
        // soft rays with a few brighter streaks, a short green body and a faint violet above, the folds swaying and
        // glowing where they turn edge-on.
        // They break out once the night's last drop has fallen (NightDropAt, 0.9 s): drawn up from their feet over 1.4 s
        // with a flare at the foot, a sound of the lights blazing out (AuroraBloom) and, while they hang, a quiet shimmering
        // bed (AuroraBed, a loop) that follows them; they go with the night. One display however many ultimates are on, the
        // same on every screen (the night's own fall, UltEnvelope). Pawn Rush has none.

        /// <summary>Sword Fight: the middle of the board the aurora hangs round (the arena's is the world's origin).</summary>
        public Vector3 SwordSkyCentre { get; set; }

        /// <summary>The ribbons: where each arc starts and how far round it runs (°, 90 = behind the board, towards the
        /// window), its distance from the middle, its foot over the board and its height (m), its seed and brightness.</summary>
        static readonly float[,] AuroraCurtains =
        {
            //  start  span  radius  foot  height  seed   bright
            {  55f,   80f,  36f,   7f,    16f,  0.13f, 1f   },
            { 175f,   70f,  34f,   6f,    14f,  0.57f, 0.9f },
            { 290f,   75f,  35f,   7.5f,  15f,  0.91f, 1f   },
        };
        /// <summary>How bright the ribbons are at their fullest (HDR: the foot's line catches the bloom).</summary>
        const float AuroraBright = 1.6f;
        /// <summary>How long they take to be drawn up from their feet (s, real time), and the flare at the foot as they do.</summary>
        const float AuroraRevealTime = 1.4f, AuroraFlare = 1.6f;
        /// <summary>The bloom's and the bed's levels (of the effects volume) at their fullest.</summary>
        const float AuroraBloomLevel = 0.75f, AuroraBedLevel = 0.6f;

        Material auroraMat;
        Mesh auroraMesh;
        Transform auroraRoot;
        MeshRenderer auroraRenderer;
        /// <summary>(made on first use: Unity allows no MaterialPropertyBlock in a MonoBehaviour's field initializer - it
        /// broke the whole component, 12-09)</summary>
        MaterialPropertyBlock auroraBlock;
        /// <summary>When this display broke out (real time; below 0 none has), and how bright it is now (0..1).</summary>
        float auroraAt = -1f, auroraLevel, auroraLastReal;
        AudioClip auroraBloom, auroraBed;
        bool auroraSoundsLoaded;
        AudioSource auroraBedSrc;

        /// <summary>Each frame after the ultimates have stepped (SwordLookStep): the curtains and their sound by the night.</summary>
        void SwordAuroraStep()
        {
            float now = RealClock, dt = Mathf.Clamp(now - auroraLastReal, 0f, 0.1f);
            auroraLastReal = now;
            // How far the night has fallen, as on every screen (UltEnvelope: not UltNight, which the other side's screens
            // keep lighter, UltDarkness).
            float night = 0f;
            if (SwordLook)
                foreach (var u in ults) night = Mathf.Max(night, UltEnvelope(u));
            // Breaks out when the night is fully down; ends once the night has all but lifted.
            if (auroraAt < 0f && night >= 0.97f) SwordAuroraBreakOut(now);
            if (auroraAt >= 0f && night <= 0.02f && auroraLevel <= 0.01f) auroraAt = -1f;
            float want = auroraAt >= 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.95f, night)) : 0f;
            // (it follows the night down at once, and comes up with it no faster than its reveal)
            auroraLevel = want < auroraLevel ? want : Mathf.MoveTowards(auroraLevel, want, dt * 2f);
            // R1028 (2027-01-01): the king's night has gold dust and smoke instead (BreakHaze); its sound stays.
            bool seen = false;
            foreach (var u in ults) if (!Breaks(u) && UltEnvelope(u) > 0.02f) seen = true;
            if (seen || !SwordLook || ults.Count == 0) SwordAuroraDraw(now);
            else if (auroraRenderer != null) auroraRenderer.enabled = false;
            SwordAuroraBedStep();
        }

        void SwordAuroraBreakOut(float now)
        {
            auroraAt = now;
            SwordAuroraSounds();
            if (auroraBloom == null) return;
            UltAudioBuild();
            UltPlay(auroraBloom, AuroraBloomLevel);
        }

        void SwordAuroraDraw(float now)
        {
            bool on = auroraLevel > 0.002f && auroraAt >= 0f;
            if (!on)
            {
                if (auroraRenderer != null) auroraRenderer.enabled = false;
                return;
            }
            SwordAuroraBuild();
            if (auroraRenderer == null) return;
            float since = now - auroraAt;
            float reveal = Mathf.Clamp01(since / AuroraRevealTime);
            reveal = 1f - (1f - reveal) * (1f - reveal);   // (fast at first, settling)
            float flare = AuroraFlare * Mathf.Exp(-Mathf.Max(0f, since - 0.2f) / 0.9f);
            auroraRoot.position = SwordSkyCentre;
            if (auroraBlock == null) auroraBlock = new MaterialPropertyBlock();
            auroraBlock.SetColor("_Color", Color.white * (AuroraBright * auroraLevel));
            auroraBlock.SetFloat("_Reveal", reveal);
            auroraBlock.SetFloat("_Flare", flare);
            auroraBlock.SetFloat("_Since", since);   // (the surge running along each ribbon)
            auroraRenderer.SetPropertyBlock(auroraBlock);
            auroraRenderer.enabled = true;
        }

        void SwordAuroraBuild()
        {
            if (auroraRenderer != null) return;
            if (auroraMat == null)
            {
                var shader = Resources.Load<Shader>("PawnRushSkillFx/SkillAurora");
                if (shader == null) shader = Shader.Find("ChessFight/Skill Aurora");
                if (shader == null) return;
                auroraMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                auroraMat.SetFloat("_Fold", 0.8f);
            }
            if (auroraMesh == null) auroraMesh = SwordAuroraMesh();
            var go = new GameObject("Sword aurora");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = auroraMesh;
            auroraRenderer = go.AddComponent<MeshRenderer>();
            auroraRenderer.sharedMaterial = auroraMat;
            auroraRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            auroraRenderer.receiveShadows = false;
            auroraRenderer.enabled = false;
            auroraRoot = go.transform;
        }

        /// <summary>The ribbons as one mesh round (0, 0, 0): each along a sinuous arc, a vertex a metre, its top leaning 3 m
        /// out and lower towards its ends; normals across it, square to the arc (the shader folds it along them and makes a
        /// fold seen edge-on glow); uv (metres along, 0 foot .. 1 top, seed, its height there); colour r its brightness, a
        /// its ends faded over 15 m.</summary>
        static Mesh SwordAuroraMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector4>();
            var colors = new System.Collections.Generic.List<Color>();
            var tris = new System.Collections.Generic.List<int>();
            for (int c = 0; c < AuroraCurtains.GetLength(0); c++)
            {
                float start = AuroraCurtains[c, 0] * Mathf.Deg2Rad, span = AuroraCurtains[c, 1] * Mathf.Deg2Rad;
                float radius = AuroraCurtains[c, 2], foot = AuroraCurtains[c, 3], height = AuroraCurtains[c, 4];
                float seed = AuroraCurtains[c, 5], bright = AuroraCurtains[c, 6];
                float length = span * radius;
                int n = Mathf.CeilToInt(length);
                int first = verts.Count;
                for (int i = 0; i <= n; i++)
                {
                    float s = length * i / n;
                    var p = AuroraArcAt(start, span, radius, seed, length, i, n);
                    // Across the ribbon: square to the arc where it runs (from its neighbours), outward.
                    var t = (AuroraArcAt(start, span, radius, seed, length, Mathf.Min(n, i + 1), n)
                           - AuroraArcAt(start, span, radius, seed, length, Mathf.Max(0, i - 1), n)).normalized;
                    var across = new Vector3(t.z, 0f, -t.x);
                    float end = Mathf.SmoothStep(0f, 1f, Mathf.Min(s, length - s) / 15f);
                    float h = height * (0.5f + 0.5f * end);
                    verts.Add(p + Vector3.up * foot);
                    verts.Add(p + across * 3f + Vector3.up * (foot + h));
                    normals.Add(across);
                    normals.Add(across);
                    uvs.Add(new Vector4(s, 0f, seed, h));
                    uvs.Add(new Vector4(s, 1f, seed, h));
                    colors.Add(new Color(bright, 1f, 1f, end));
                    colors.Add(new Color(bright, 1f, 1f, end));
                    if (i < n)
                    {
                        int k = first + i * 2;
                        tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
                        tris.Add(k + 1); tris.Add(k + 3); tris.Add(k + 2);
                    }
                }
            }
            var m = new Mesh { name = "Sword aurora", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetColors(colors);
            m.SetTriangles(tris, 0);
            // (wide enough for the folds: never culled while any of it is on screen)
            m.bounds = new Bounds(Vector3.up * 18f, new Vector3(110f, 50f, 110f));
            return m;
        }

        /// <summary>The i-th of n points along a ribbon's arc (y 0): it wanders in and out (two slow waves), so it reads as
        /// a band in the sky, not a ring.</summary>
        static Vector3 AuroraArcAt(float start, float span, float radius, float seed, float length, int i, int n)
        {
            float s = length * i / n, a = start + span * i / n;
            float r = radius + 3f * Mathf.Sin(s * 0.045f + seed * 11f) + 1.5f * Mathf.Sin(s * 0.11f + seed * 23f);
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
        }

        void SwordAuroraSounds()
        {
            if (auroraSoundsLoaded) return;
            auroraSoundsLoaded = true;
            auroraBloom = Resources.Load<AudioClip>(SwordCueFolder + "AuroraBloom");
            auroraBed = Resources.Load<AudioClip>(SwordCueFolder + "AuroraBed");
        }

        /// <summary>The shimmering bed: a loop as loud as the curtains are bright (its own source, so it can follow them).</summary>
        void SwordAuroraBedStep()
        {
            float level = AuroraBedLevel * auroraLevel * ChessFight.Game.GameSettings.Effects;
            if (level <= 0.001f)
            {
                if (auroraBedSrc != null && auroraBedSrc.isPlaying) auroraBedSrc.Stop();
                return;
            }
            SwordAuroraSounds();
            if (auroraBed == null || root == null) return;
            if (auroraBedSrc == null)
            {
                auroraBedSrc = root.gameObject.AddComponent<AudioSource>();
                auroraBedSrc.playOnAwake = false;
                auroraBedSrc.spatialBlend = 0f;
                auroraBedSrc.loop = true;
                auroraBedSrc.clip = auroraBed;
            }
            auroraBedSrc.volume = Mathf.Clamp01(level);
            if (!auroraBedSrc.isPlaying)
            {
                // (from a different place in the loop each time, so two nights in a row do not start alike)
                auroraBedSrc.time = Random.Range(0f, Mathf.Max(0f, auroraBed.length - 0.1f));
                auroraBedSrc.Play();
            }
        }

        bool AuroraKeepsSound(AudioClip clip) => clip != null && clip == auroraBloom;

        void DestroySwordAurora()
        {
            if (auroraRoot != null) Destroy(auroraRoot.gameObject);
            if (auroraMesh != null) Destroy(auroraMesh);
            if (auroraMat != null) Destroy(auroraMat);
            if (auroraBedSrc != null) Destroy(auroraBedSrc);
            auroraRoot = null;
            auroraRenderer = null;
            auroraMesh = null;
            auroraMat = null;
            auroraBedSrc = null;
        }
    }
}
