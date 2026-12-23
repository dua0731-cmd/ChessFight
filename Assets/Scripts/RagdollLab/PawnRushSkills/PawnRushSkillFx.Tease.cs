using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The tease loop's picture over a head (놀림 고리 1, part B; PawnRushTeaseShow asks for it, spec 요청_놀림고리.md 2절): the
    /// skills' speech bubble (SayBubble - the white squircle with its tail at the head, popping in, wobbling, rising a
    /// little, popping out) with the mood's words in the mood's ink, made big: its letters PawnRushTease.StickerHeight
    /// (0.45 m) high, never under StickerMinScreen (3.5%) of the picture's height, so it still reads 15 m off (as the
    /// hindrance names, 04_구현/cc.md NamePop), and never over StickerMaxScreen (8%), so a piece close to a camera does not
    /// cover that player's course; half that for a piece teased again soon. Not drawn past StickerRange (40 m) or
    /// while the piece is out of sight (swallowed). One a head: a new one ends the last. No new art: the first round
    /// borrows the bubble, as the spec says. Not seen in Unity yet.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class TeasePop { public bool done; }

        const float TeaseBubbleLetters = 0.26f;   // the bubble is made at SayBubble's own size, then scaled
        readonly Dictionary<RagdollPawn, TeasePop> teasePops = new Dictionary<RagdollPawn, TeasePop>();

        /// <summary>The tease picture over <paramref name="who"/>: <paramref name="word"/> (already in the game's language) in
        /// <paramref name="ink"/>, for <paramref name="life"/> seconds, at <paramref name="scale"/> (1, or a half).</summary>
        public void TeaseBubble(RagdollPawn who, string word, Color ink, float life, float scale)
        {
            if (NoWords || who == null || font == null || kit == null || string.IsNullOrEmpty(word)) return;
            if (teasePops.TryGetValue(who, out var last)) last.done = true;
            var st = teasePops[who] = new TeasePop();
            var b = new Bubble4();
            b.shape = CmProp(BubbleMesh(word, TeaseBubbleLetters, out b.width), CmWhite, "Tease bubble", 0.016f);
            b.text = new Text3D(root, font, word, ink, TeaseBubbleLetters);
            life = Mathf.Max(0.3f, life);
            scale = Mathf.Clamp(scale, 0.1f, 2f);
            float wob = Random.value * 6f;
            var f = kit.Run(life, (fx, d) =>
            {
                if (st.done || who == null) return false;
                var cam = ViewCamera;
                if (cam == null) return true;
                float t = fx.age / life;
                float pop = Kit.EaseOutBack(Mathf.Clamp01(fx.age / 0.16f)), outk = Mathf.Clamp01((fx.age - (life - 0.14f)) / 0.14f);
                Vector3 head = DrawnHead(who);
                float dist = Mathf.Max(1f, Vector3.Distance(cam.transform.position, head));
                float view = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                // (never over StickerMaxScreen of the view: a piece close to a camera must not cover the course)
                float letters = Mathf.Min(Mathf.Max(PawnRushTease.StickerHeight, PawnRushTease.StickerMinScreen * view),
                                          PawnRushTease.StickerMaxScreen * view) * scale;
                float k = letters / TeaseBubbleLetters;
                float s = Mathf.Max(0.01f, k * pop * (1f - outk));
                if (dist > PawnRushTease.StickerRange || S4cHidden(who)) s = 0.01f;   // (far off, or swallowed: out of sight)
                // Up to the right of the head as SayBubble, its offsets grown with it so the tail stays at the head.
                Vector3 at = head + cam.transform.up * ((0.5f + 0.08f * t) * k) + cam.transform.right * ((0.42f + b.width * 0.5f) * k);
                PlaceBubble(b, at, cam, s, 3f * Mathf.Sin(fx.age * 9f + wob));
                return true;
            });
            f.props.Add(b.shape);
            f.end = () =>
            {
                b.text.Destroy();
                if ((object)who != null && teasePops.TryGetValue(who, out var now) && now == st) teasePops.Remove(who);
            };
        }
    }
}
