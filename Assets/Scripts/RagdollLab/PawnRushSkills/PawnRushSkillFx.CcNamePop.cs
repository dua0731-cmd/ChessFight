using System.Collections.Generic;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// A hindrance's name popping up big over the piece it just took (PawnRushCcTuning.NamePop, off by default; JY 12-05 "cc기도
    /// 다 좀 약한 느낌", notes in 폰러쉬-스킬-재미_12-05/04_구현/cc.md): "헤롱헤롱!", "지침!", "쪼꼬미!" .. in the hindrance's colour
    /// with the ink edge (Text3D, the game's font), popping to 125% in 0.1 s, settling at 100% by 0.2 s, rising a little,
    /// going in its last 0.25 s; NamePopSeconds (1.2 s) in all. Its letters are NamePopHeight (0.45 m) high, never under
    /// NamePopMinScreen (3.5%) of the picture's height, so it still reads 15 m off. On every PC alike: it hangs on the S4Cc
    /// moment the host sends everyone (RagdollPawn.Cc.cs GiveCc), and each PC draws it with its own knob. 콰당! has its own big
    /// word already (CcFlop). One name a piece: a new one ends the last; while it is up the small label under it waits.
    /// Not seen in Unity yet.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class CcPop { public bool done; public float until; }

        readonly Dictionary<RagdollPawn, CcPop> ccPops = new Dictionary<RagdollPawn, CcPop>();

        /// <summary>The big name is up over <paramref name="who"/> now (its small label waits).</summary>
        bool CcNamePopUp(RagdollPawn who) => who != null && ccPops.TryGetValue(who, out var p) && !p.done && Clock < p.until;

        void CcNamePop(CcLook look)
        {
            if (!PawnRushCcTuning.NamePop || look == null || look.who == null || look.kind == Cc4.Flop) return;
            if (font == null || kit == null) return;
            string word = RagdollPawn.CcName(look.kind);
            if (string.IsNullOrEmpty(word)) return;
            word += "!";
            var who = look.who;
            float life = Mathf.Max(0.3f, PawnRushCcTuning.NamePopSeconds);
            if (ccPops.TryGetValue(who, out var last)) last.done = true;
            var st = ccPops[who] = new CcPop { until = Clock + life };
            var text = new Text3D(root, font, word, CcColor(look.kind), 1f);
            float roll = Random.Range(-6f, 6f);
            var f = kit.Run(life, (fx, d) =>
            {
                if (st.done || who == null) return false;
                var cam = ViewCamera;
                if (cam == null) return true;
                float t = fx.age;
                float pop = t < 0.1f ? 1.25f * Kit.EaseOut(t / 0.1f) : t < 0.2f ? Mathf.Lerp(1.25f, 1f, (t - 0.1f) / 0.1f) : 1f;
                float outk = Mathf.Clamp01((t - (life - 0.25f)) / 0.25f);
                Vector3 head = DrawnHead(who);
                float dist = Mathf.Max(1f, Vector3.Distance(cam.transform.position, head));
                float view = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float h = Mathf.Max(PawnRushCcTuning.NamePopHeight, PawnRushCcTuning.NamePopMinScreen * view);
                // Its bottom about half a metre over the head, rising 0.2 m as it goes.
                Vector3 at = head + Vector3.up * (0.5f + 0.5f * h + 0.2f * Kit.EaseOut(t / life));
                float s = Mathf.Max(0.01f, h * pop * (1f - 0.3f * outk));
                if (S4cHidden(who)) s = 0.01f;   // (swallowed: out of sight)
                text.Place(at, cam, s, 1f - outk);
                text.root.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, roll * (1f - 0.5f * t / life));
                return true;
            });
            f.end = () =>
            {
                text.Destroy();
                if ((object)who != null && ccPops.TryGetValue(who, out var now) && now == st) ccPops.Remove(who);
            };
        }
    }
}
