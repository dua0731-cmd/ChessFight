using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalVaultRules;
using N = ChessFight.PawnRush.RoyalVaultBuilder.Names;

namespace ChessFight.PawnRush
{
    // R990 (the user 12-02): the grey-box's coloured signals put out, and the wind walls' vents pouring smoke.
    //   Q1  "기존 블록아웃에 있던 빨강 초록 다 꺼(금고실 쪽 제외)": every VaultCue lamp is Muted (its rule still read, nothing
    //       drawn) but the round vault door's - its three lamps and its two countdowns ("Cue door ..."), the one place kept;
    //       the pictures that switch themselves on by their object go dark for good: the wind's red streaks ("Cue wind n
    //       streaks", VaultWindJet) and the ramp's hole glows ("Cue ramp roll hole", RollingSpawner - its warning keeps the
    //       white puff and the rumble, D10). Text cues stay: the guards' "!" is the guards' show's (D3), the door's are kept.
    //       The static gold lips are not red or green and stay. R990 (2): every grey-box sign put away too, but the cues'
    //       own words (the door's countdowns) and the arch's "7". Only in the dressed vault: the grey-box alone (no show)
    //       and the checks (RoyalVaultValidation turns the show off) still draw every cue and sign.
    //   Q2  "환풍구 효과를 사진과 같이 연기가 자욱하게" (a picture of the wind walls' gold-framed vents pouring thick white
    //       smoke across the walk): from every nozzle of each wind wall (where the grey-box's lamp discs stood, WindNozzle)
    //       lumpy white puffs that grow as they go, roll on a slow noise and fade. Idle a thin wisp, the warning a sputter of
    //       puffs, the blow a thick jet across the walk - the smoke itself now tells the wind's three states (WindBlowing,
    //       WindWarning of the shared clock, the same on every PC), where the red and green lamps did.
    public sealed partial class RoyalVaultShow
    {
        sealed class Vent { public int jet; public Vector3 at, way; public float debt; }

        readonly List<Vent> vents = new List<Vent>();
        ParticleSystem ventSmoke;
        static Texture2D puffTex;

        // Puffs a second from one nozzle, their speed out of it (m/s), their size at the end of their life (m) and their life
        // (s): idle, warning, blowing. The blow's jet starts fast and the drag (VentDrag) slows it to a drift further
        // out, the walk's width.
        // R990 (2) ("연기 밀도를 좀 올려주고"): about 1.8 times the puffs, a little bigger and thicker. R990 (3) ("연기 밀기를 좀 더 강하게
        // 밀쳐줘"): the blow shoots out at 13 m/s (was 8.5) and slows less (drag 1.2, was 1.5), a tighter jet, so it runs on past
        // the walk's far edge (about 10 m); the warning's puffs 3.6 m/s (was 2.4). The picture only: the wind's push on a pawn
        // (RoyalVaultRules.WindDrift) is not this file's - R990 (4) raised it to 3.5 m/s in the Rules.
        const float IdleRate = 3f, IdleSpeed = .8f, IdleSize = 1.3f, IdleLife = 2f;
        const float WarnRate = 13f, WarnSpeed = 3.6f, WarnSize = 2.1f, WarnLife = 1.5f;
        const float BlowRate = 32f, BlowSpeed = 13f, BlowSize = 3.8f, BlowLife = 2.3f;
        const float VentDrag = 1.2f, NozzleSpread = .26f;
        internal static readonly Color SmokeTint = new Color(.9f, .9f, .93f, .68f);

        // The one sign kept besides the cues' own words: the arch's "7" on its lintel (part of the arch, not a hint).
        const string ArchSeven = "7";

        int QuietCues()
        {
            int n = 0;
            foreach (var cue in GetComponentsInChildren<VaultCue>(true))
            {
                if (cue.IsText || cue.name.StartsWith("Cue door ", System.StringComparison.Ordinal)) continue;
                cue.Muted = true;
                n++;
            }
            // R990 (2) ("금고실에 있는 안내 글도 다 지워 단 금고실 열림 닫힘은 제외"): every grey-box sign put away - the title,
            // the beats' names, every hint, the round door's hint too. Kept: the cues' own words (VaultCue texts: the door's
            // countdowns "3 · 2 · 1 · 열림 · 닫힘", the guards' "!") and the arch's "7".
            foreach (var text in GetComponentsInChildren<TextMesh>(true))
            {
                if (text.GetComponentInParent<VaultCue>() != null || text.text == ArchSeven) continue;
                if (text.TryGetComponent<Renderer>(out var r)) r.enabled = false;
                n++;
            }
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                bool streaks = t.name.StartsWith("Cue wind ", System.StringComparison.Ordinal) && t.name.EndsWith(" streaks", System.StringComparison.Ordinal);
                if (!streaks && !t.name.StartsWith("Cue ramp roll hole", System.StringComparison.Ordinal)) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = false;
                    n++;
                }
            }
            return n;
        }

        int SetupVents()
        {
            for (int i = 0; i < R.WindPhase.Length; i++)
            {
                var lamp = Find("Cue wind " + (i + 1) + " lamp");
                var jetRoot = Find(N.WindJet(i));
                if (lamp == null || jetRoot == null || !jetRoot.TryGetComponent<VaultWindJet>(out var jet)) continue;
                var way = jet.Way;
                if (way.sqrMagnitude < .5f) continue;
                for (int c = 0; c < lamp.childCount; c++)
                {
                    var disc = lamp.GetChild(c);
                    if (disc.name.EndsWith(" disc", System.StringComparison.Ordinal))
                        vents.Add(new Vent { jet = i, at = disc.position + way * .05f, way = way, debt = Random.value });
                }
            }
            if (vents.Count == 0) return 0;
            var root = transform.Find("Vault effects");
            ventSmoke = VentSmoke(root != null ? root : transform, "Vent smoke", Alpha(PuffTexture, SmokeTint), 1800);
            return vents.Count;
        }

        internal static Texture2D PuffTexture => puffTex != null ? puffTex : puffTex = Puff();

        // The smoke itself, filled by EmitPuff only (also the grand stair hall's royal fans', R1207, VentWindFx).
        internal static ParticleSystem VentSmoke(Transform parent, string name, Material material, int max)
        {
            var system = MakeSystem(parent, name, material, max, -.04f, false);
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .22f), new Keyframe(.35f, .7f), new Keyframe(1f, 1f)));
            var col = system.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.86f, .86f, .88f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.95f, .08f), new GradientAlphaKey(.6f, .55f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var drag = system.limitVelocityOverLifetime;
            drag.drag = VentDrag;
            drag.multiplyDragByParticleSize = false;      // a big puff must not stop dead: the same slowing for every size
            drag.multiplyDragByParticleVelocity = false;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = .55f;
            noise.frequency = .35f;
            noise.scrollSpeed = .35f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            var r = system.GetComponent<ParticleSystemRenderer>();
            r.sortMode = ParticleSystemSortMode.Distance;
            return system;
        }

        // Every frame: each nozzle's puffs for the state its jet is in now (the shared clock), owed across frames.
        void Vents(double now)
        {
            if (ventSmoke == null) return;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            foreach (var v in vents)
            {
                bool blowing = R.WindBlowing(v.jet, now), warning = !blowing && R.WindWarning(v.jet, now);
                float rate = blowing ? BlowRate : warning ? WarnRate : IdleRate;
                v.debt += rate * dt;
                while (v.debt >= 1f)
                {
                    v.debt -= 1f;
                    if (blowing) VentPuff(v, BlowSpeed, BlowSize, BlowLife, .95f);
                    else if (warning) VentPuff(v, WarnSpeed, WarnSize, WarnLife, .8f);
                    else VentPuff(v, IdleSpeed, IdleSize, IdleLife, .45f);
                }
            }
        }

        void VentPuff(Vent v, float speed, float size, float life, float alpha)
        {
            var across = Vector3.Cross(v.way, Vector3.up);
            var off = Random.insideUnitCircle * NozzleSpread;
            EmitPuff(ventSmoke, v.at + across * off.x + Vector3.up * off.y, v.way, speed, size, life, alpha);
        }

        internal static void EmitPuff(ParticleSystem system, Vector3 at, Vector3 way, float speed, float size, float life, float alpha)
        {
            var velocity = way * speed * Random.Range(.8f, 1.15f) + Random.insideUnitSphere * speed * .07f + Vector3.up * Random.Range(.1f, .4f);
            system.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size * Random.Range(.8f, 1.2f),
                startLifetime = life * Random.Range(.85f, 1.15f),
                startColor = new Color(1f, 1f, 1f, alpha),
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-40f, 40f),
            }, 1);
        }

        // A lumpy soft puff (grey-white, lighter on top), its edge broken by two octaves of noise.
        static Texture2D Puff()
        {
            const int S = 128;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Vault vent puff" };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + .5f) / S * 2f - 1f, v = (y + .5f) / S * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(x * .05f + 3.1f, y * .05f + 7.7f) * .65f + Mathf.PerlinNoise(x * .13f + 11.3f, y * .13f + 5.9f) * .35f;
                    float a = Mathf.Clamp01((1f - r) * 1.7f - (1f - n) * .6f);
                    a = a * a * (3f - 2f * a);
                    float shade = Mathf.Lerp(.72f, 1f, Mathf.Clamp01((v + 1f) * .35f + n * .45f));
                    px[y * S + x] = new Color(shade, shade, shade, a);
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }
    }
}
