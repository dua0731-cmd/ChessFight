using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The respawn protection bubbles. R645 (11-14, 사용자 "보호막 그래픽 좀 더 좋게 해"): a clear shell with an ivory rim
    /// and a faint chessboard lattice (Resources/SwordFightFx/SwordShield; the old flat glow if it is missing). It snaps
    /// out from the piece with a short bright pop (a little past its size, then settles), breathes slightly, and in its
    /// last moments thins out and grows a touch as it lets go - or at once when the piece attacks. R808: it flares when a
    /// cut stops on it. R1028 ② 다듬기 8: under an ultimate's night it brightens with the dark.
    /// The match draws them (SwordFightMatch.Board.cs); R1028 ② 다듬기 8 이어서 (사용자 "이거 확인이 안되니까 스킬 아레나
    /// 에서도 상대 기물이 낙하하면 보호막 생성되게 해"): the Sword Fight skill test bed too (SwordFightSkillBed), the same
    /// bubble on a piece that fell and came back there.
    /// </summary>
    public sealed class SwordFightBubbles
    {
        // R808: the bubble is the shell a click cut is stopped on (SwordFightPawn.ShellRadius, 1.7 m across as before).
        const float Size = SwordFightPawn.ShellRadius * 2f, In = .22f, Out = .3f;
        static readonly int FadeId = Shader.PropertyToID("_Fade"), PopId = Shader.PropertyToID("_Pop");
        static readonly int ColorId = Shader.PropertyToID("_Color"), LatticeId = Shader.PropertyToID("_Lattice");
        // R645 (사용자 "보호막은 파란색으로 하고 … 살짝만"): the old bubble's blue, the lattice kept faint.
        static readonly Color Blue = new Color(.45f, .72f, 1f, 1f);
        // R1028 ② 다듬기 8 이어서: the blue's brightness and the lattice's strength at full ultimate night.
        const float NightGlow = 1.8f, NightLattice = 1.3f;

        readonly Dictionary<SwordFightPawn, GameObject> bubbles = new Dictionary<SwordFightPawn, GameObject>();
        readonly Dictionary<SwordFightPawn, float> from = new Dictionary<SwordFightPawn, float>();
        readonly List<SwordFightPawn> gone = new List<SwordFightPawn>();
        Material mat;
        bool shader;
        MaterialPropertyBlock block;

        /// <summary>One piece's bubble this frame: shown while <paramref name="on"/>. <paramref name="rang"/>: 1 when a cut
        /// has just stopped on it, easing to 0; <paramref name="night"/>: how far an ultimate's night has fallen (0..1).</summary>
        public void Step(SwordFightPawn f, bool on, float rang, float night)
        {
            if (f == null) return;
            bubbles.TryGetValue(f, out var b);
            if (!on) { if (b != null) b.SetActive(false); from.Remove(f); return; }
            if (mat == null) Make();
            if (b == null)
            {
                b = SwordFightShapes.Part(PrimitiveType.Sphere, mat, null, Vector3.zero, Vector3.one * Size);
                b.name = "Protection bubble";
                var r0 = b.GetComponent<Renderer>();
                r0.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r0.receiveShadows = false;
                foreach (var col in b.GetComponents<Collider>()) Object.Destroy(col);
                bubbles[f] = b;
            }
            if (!from.TryGetValue(f, out float start)) from[f] = start = Time.time;
            b.SetActive(true);
            b.transform.position = f.Pawn.Hips.position + Vector3.up * SwordFightPawn.ShellLift;
            if (!shader)
            {
                var c = mat.color;
                c.a = 0.18f + 0.08f * Mathf.Sin(Time.time * 12f) + 0.3f * rang + 0.35f * night;
                mat.color = c;
                return;
            }
            float age = Time.time - start, left = f.Protection;
            float grow = Mathf.Clamp01(age / In);
            // out a little past its size and back (easeOutBack), then a slow breath
            float back = 1f + 2.2f * Mathf.Pow(grow - 1f, 3f) + 1.2f * Mathf.Pow(grow - 1f, 2f);
            float leaving = 1f - Mathf.Clamp01(left / Out);
            float size = Size * (.35f + .65f * back) * (1f + .015f * Mathf.Sin(Time.time * 5f)) * (1f + .12f * leaving) * (1f + .05f * rang);
            b.transform.localScale = Vector3.one * size;
            block ??= new MaterialPropertyBlock();
            block.SetFloat(FadeId, Mathf.Clamp01(age / .08f) * (1f - leaving * leaving));
            block.SetFloat(PopId, Mathf.Max(1f - Mathf.Clamp01(age / .3f), rang));
            // R1028 ② 다듬기 8 (사용자 "밤화면 오로라 될 때 상대가 무적 상태 이면 궁극기 쓸 때도 보여야 해"): under an ultimate's
            // night its blue and its lattice brighten with the dark, so it shows through the grade. Four times at full night
            // blew it out into an opaque white ball that hid the piece (Unity MCP capture in the skill arena; 사용자 "응,
            // 낮춰줘"): NightGlow times now, the lattice stronger instead, so it stays blue glass with the piece inside.
            block.SetColor(ColorId, Blue * (1f + (NightGlow - 1f) * night));
            block.SetFloat(LatticeId, .35f + (NightLattice - .35f) * night);
            b.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        /// <summary>The bubbles of pieces no longer in the scene (a fighter removed while protected) go with them.</summary>
        public void DropGone()
        {
            gone.Clear();
            foreach (var kv in bubbles) if (kv.Key == null) gone.Add(kv.Key);
            foreach (var f in gone)
            {
                if (bubbles.TryGetValue(f, out var b) && b != null) Object.Destroy(b);
                bubbles.Remove(f);
                from.Remove(f);
            }
        }

        /// <summary>Every bubble and the material gone (the board's pictures cleared, the bed going).</summary>
        public void Clear()
        {
            foreach (var b in bubbles.Values) if (b != null) Object.Destroy(b);
            bubbles.Clear();
            from.Clear();
            if (mat != null) Object.Destroy(mat);
            mat = null;
        }

        void Make()
        {
            var shield = Resources.Load<Shader>("SwordFightFx/SwordShield");
            mat = shield != null ? new Material(shield) { name = "Sword shield" } : SwordFightShapes.Glow("#cfe8ff", 0.18f);
            if (shield != null)
            {
                mat.SetColor(ColorId, Blue);
                mat.SetFloat(LatticeId, .35f);
            }
            shader = shield != null;
        }
    }
}
