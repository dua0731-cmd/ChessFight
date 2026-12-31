using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1237 (the user 12-31: "궁극기로 어두워졌을 때 검은 바닥과 뚫린 바닥이 구분이 잘 안가는 것도 고쳐줘"): the board while an
    /// ultimate's night is on. The night takes most of the sun and the sky away, and a walnut square was then as black as a hole.
    /// The standing squares give the light back in part (their own colour raised as the night falls, the dark ones more), and
    /// every hole gets a thin pale line round its edge. By day neither shows. Pictures only.
    /// </summary>
    public sealed partial class SwordFightArena
    {
        /// <summary>How far the night has fallen (0..1), set before each Step.</summary>
        internal float Night;

        /// <summary>How much a square's colour is raised in full night: 1 + this many times (the night leaves about a quarter
        /// of the light).</summary>
        const float NightDark = 1.1f, NightLight = 0.45f;
        /// <summary>A square whose middle hangs under this (m, in place it is at -0.3) is a hole.</summary>
        const float HoleFrom = -0.7f;
        static readonly Color HoleEdge = new Color(0.62f, 0.8f, 1f, 0.85f);

        Material holeMat;

        Color NightWood(Square s)
        {
            if (Night <= 0f) return s.baseColor;
            Color c = s.baseColor * (1f + Night * (s.dark ? NightDark : NightLight));
            c.a = s.baseColor.a;
            return c;
        }

        void StepNight()
        {
            if (holeMat == null) return;
            Color c = HoleEdge;
            c.a *= Mathf.Clamp01(Night);
            holeMat.color = c;
        }

        void StepHole(Square s, bool open)
        {
            bool on = open && Night > 0.02f && root != null;
            if (s.hole == null)
            {
                if (!on) return;
                var mat = HoleMaterial();
                StepNight();
                s.hole = SwordFightShapes.MeshObject($"Hole edge {s.cell}", frameMesh, mat, root);
                s.hole.transform.localPosition = new Vector3(s.home.x, 0f, s.home.z);
                var r = s.hole.GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            if (s.hole.activeSelf != on) s.hole.SetActive(on);
        }

        /// <summary>One for all the holes (they come and go with the night together).</summary>
        Material HoleMaterial()
        {
            WarmMarks();
            return holeMat != null ? holeMat : holeMat = Paint("Hole edge", Own(HoleTexture()), 3080);
        }

        /// <summary>White: a line along the rim and a faint glow a little way in; clear in the middle, so a hole stays black.</summary>
        static Texture2D HoleTexture()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Hole edge", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float d = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float line = Mathf.Exp(-Sq((d - 0.025f) / 0.014f)), glow = Mathf.Exp(-d * 16f) * 0.35f;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(line + glow)));
                }
            t.Apply();
            return t;
        }
    }
}
