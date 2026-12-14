using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1034 (the user 12-08: "d6는 플레이어 몸이 깜빡깜빡 거리는 걸로 하고 내 화면에는 그대로 보이는데 내가 상대를 볼 때 상대가
    /// 나를 볼 때 깜빡깜빡 거리게 해주고 같은팀은 그대로 보이기", the look as proposed then taken: "이대로 진행"): a piece in a
    /// respawn's guard (SkillFxKind.RespawnGuard, RagdollPawn.RespawnGuard.cs) blinks on its enemies' screens - its whole body
    /// off and on, shown 0.1 s and gone 0.07 s (about 6 times a second), twice as fast in the last half second, for exactly
    /// the guard's seconds - and is drawn as always on its own screen, its teammates' and a spectator's. Nothing white,
    /// nothing see-through (a hit's flash stays the hit's); its nameplate stays (an OnGUI label); its shadow goes with the
    /// body; it still meets bodies while unseen.
    ///
    /// The body's renderers are switched with Renderer.enabled, which no skill here uses on a body (they hide one with
    /// forceRenderingOff), so neither undoes the other; only what this screen switched off is switched on again.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        const float BlinkShown = 0.1f, BlinkGone = 0.07f, BlinkFastLast = 0.5f;

        sealed class RespawnBlink
        {
            public float start, end;
            public readonly List<Renderer> parts = new List<Renderer>();
            public readonly List<Renderer> off = new List<Renderer>();   // the ones this screen has switched off now
        }

        readonly Dictionary<RagdollPawn, RespawnBlink> respawnBlinks = new Dictionary<RagdollPawn, RespawnBlink>();
        readonly List<RagdollPawn> respawnBlinkDone = new List<RagdollPawn>();

        /// <summary>A guard began (every PC hears it): its seconds from now; a new one on the same piece starts again.</summary>
        void RespawnBlinkBegin(SkillFxEvent e)
        {
            var p = e.target != null ? e.target : e.by;
            if (p == null || e.size <= 0f) return;
            if (!respawnBlinks.TryGetValue(p, out var b)) respawnBlinks[p] = b = new RespawnBlink();
            b.start = Time.time;
            b.end = Time.time + e.size;
        }

        /// <summary>Shown now, <paramref name="since"/> seconds into the guard with <paramref name="left"/> to go.</summary>
        static bool RespawnBlinkShown(float since, float left)
        {
            float shown = BlinkShown, gone = BlinkGone;
            if (left <= BlinkFastLast)
            {
                shown *= 0.5f;
                gone *= 0.5f;
            }
            return Mathf.Repeat(since, shown + gone) < shown;
        }

        /// <summary>Every frame (LateUpdate): each guarded piece shown or not on this screen; done ones back for good.</summary>
        void RespawnBlinkStep()
        {
            if (respawnBlinks.Count == 0) return;
            var viewer = Viewer;
            float now = Time.time;
            respawnBlinkDone.Clear();
            foreach (var kv in respawnBlinks)
            {
                var p = kv.Key;
                var b = kv.Value;
                if (p == null || now >= b.end)
                {
                    RespawnBlinkShow(b);
                    respawnBlinkDone.Add(p);
                    continue;
                }
                // Only an enemy's screen: not its own, not a teammate's, not a spectator's (no piece of its own).
                bool enemy = viewer != null && viewer != p && Teams.AreEnemies(p.Team, viewer.Team);
                if (!enemy || RespawnBlinkShown(now - b.start, b.end - now))
                {
                    RespawnBlinkShow(b);
                    continue;
                }
                b.parts.Clear();
                p.BodyRenderers(b.parts);
                foreach (var r in b.parts)
                {
                    if (r == null || !r.enabled) continue;
                    r.enabled = false;
                    b.off.Add(r);
                }
            }
            foreach (var p in respawnBlinkDone) respawnBlinks.Remove(p);
        }

        static void RespawnBlinkShow(RespawnBlink b)
        {
            foreach (var r in b.off)
                if (r != null) r.enabled = true;
            b.off.Clear();
        }

        /// <summary>Every body back as it was (this screen's effects going away, or switched off).</summary>
        void RespawnBlinkClear()
        {
            foreach (var b in respawnBlinks.Values) RespawnBlinkShow(b);
            respawnBlinks.Clear();
        }

        void OnDisable() => RespawnBlinkClear();
    }
}
