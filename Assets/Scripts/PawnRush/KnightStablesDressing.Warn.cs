using System.Collections.Generic;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // R1072 12-17 (the user: "이제 나머지 vfx 효과 해"; FxPlan/README.md 2: "지금 예고는 회색 상자 재질을 빨강으로 통째
    // 바꾸는 방식이다 ... 깃발 천 · 마구 끈 · 굴뚝 · 말 머리 · 건초 단이 한순간 빨간 블록으로 바뀌어 보인다"). A device
    // warns by painting its grey-box piece with the warning red (Look.Comb). Covered by models, that piece used to draw
    // again and the models riding it hid until it was back: a red block in place of the flag's cloth or the harness strap.
    // Now the piece stays hidden and the models riding it show the portrait gallery's warning look instead (their own grain
    // warmed red-orange, a glowing rim, a pulse quickening as the warning goes on - PortraitGalleryWarnLook, the gallery's,
    // the kitchen's and the clock tower's). A piece no model rides keeps the old red block (nothing else would show it), as
    // does any other material a device gives (the upset knight's ears, a bale held up). Times and judging stay the devices'.
    public sealed partial class KnightStablesDressing
    {
        // Off: the warning red block as before (a switch for before / after pictures).
        public static bool WarnOnModels = true;

        // Now: grey-box pieces whose warning shows on their models, and ones shown as the red block (the validation's FX2).
        public int Glowing { get { int n = 0; foreach (var h in watched) if (h.glow) n++; return n; } }
        public int RedBlocks { get { int n = 0; foreach (var h in watched) if (h.warning) n++; return n; } }

        // How long a warning takes to reach its fastest pulse (its devices warn 0.6 - 0.8 s).
        const float GlowRamp = .7f;

        bool GlowsInstead(Host h)
        {
            if (!WarnOnModels || h.renderer.sharedMaterial != Look.Comb) return false;
            return Views(h).Count > 0;
        }

        List<Renderer> Views(Host h)
        {
            if (h.views != null) return h.views;
            h.views = new List<Renderer>();
            foreach (var r in riders)
                if (r.host == h && r.renderers != null)
                    foreach (var rr in r.renderers) if (rr != null) h.views.Add(rr);
            return h.views;
        }

        void Glow(Host h)
        {
            float urgency = Application.isPlaying ? Mathf.Clamp01((Time.realtimeSinceStartup - h.glowSince) / GlowRamp) : .6f;
            PortraitGalleryWarnLook.Set(Views(h), h.glow ? 1f : 0f, h.glow ? urgency : 0f);
            h.glowShown = h.glow;
        }

        // The models riding a grey-box piece (the hatch lids' planks: KnightStablesFx warms them while the lid creaks).
        public List<Renderer> ModelsOn(Renderer piece)
        {
            var list = new List<Renderer>();
            if (piece == null) return list;
            foreach (var r in riders)
                if (r.host != null && r.host.renderer == piece && r.renderers != null)
                    foreach (var rr in r.renderers) if (rr != null) list.Add(rr);
            return list;
        }

        // The Blender straw wisps and their material, for KnightStablesFx's straw (KnightStablesDressing.Hay.cs).
        internal static Mesh[] WispMeshes() => Straw.Meshes();
        internal static Material WispLook() => Straw.WispMaterial();
    }
}
