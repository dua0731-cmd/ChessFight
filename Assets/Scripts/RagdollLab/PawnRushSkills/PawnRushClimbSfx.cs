using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1020 (user 12-05: "아직 적용되지 않은 SFX나 BGM" → "전부 적용시켜줘"; PAWN_RUSH_AUDIO.md §4 had kept "벽타기 소리" for a
    /// held loop): a climbing pawn's light wooden taps on stone, the user's 3 s ElevenLabs loop-mode take
    /// (Resources/PawnRushMiniGameSfx/sfx_climb_loop, kept whole by ArtSource/PawnRush/Sfx/bake_minigame.py; a tap every
    /// 0.16 s), held from the climb's start to its end.
    ///
    /// The start and the end are movement moments like the jump (SkillFxKind.CourseClimb, count 1 / 0, raised where the
    /// body is simulated - RagdollPawn.CourseSounds.cs - and sent on by the host's effect stream), since only that PC knows a
    /// pawn is on a wall. Between them every PC follows the pawn it sees: the loop sits at its hips (panned, quieter with
    /// distance as the footsteps are - PawnRushStepSfx - and as the course's sound rule says, CourseSoundPlace) and is as
    /// loud as the hips move (a pawn hanging still on the wall is quiet, one going up at the climb's pace is full).
    /// Should an end never come, the loop stops on its own when the pawn falls fast, is gone, or after MaxSeconds.
    /// </summary>
    [DefaultExecutionOrder(213)]
    public sealed class PawnRushClimbSfx : MonoBehaviour
    {
        const string ClipPath = "PawnRushMiniGameSfx/sfx_climb_loop";
        // bake_minigame.py sets the loop at -30 dB RMS heard at this volume and the default effects (.8): about the steps'
        const float Volume = .5f;
        // the hips' speed (m/s) from which the taps are heard, and full
        const float QuietSpeed = .12f, FullSpeed = .7f;
        const float NearAll = 6f, FarNone = 26f;
        const float FadeIn = 12f, FadeOut = 8f;   // 1/s
        const float Falling = -5f, MaxSeconds = 40f;
        const int MaxVoices = 8;
        const float HeldReach = 1f;   // m from the hips to a marked wall

        sealed class Climb
        {
            public AudioSource voice;
            public Vector3 last;
            public float speed, level, since;
            public float volume = Volume;   // 12-19: a marked wall's own loop at its own volume
            public bool ending, seen;
        }

        readonly Dictionary<RagdollPawn, Climb> climbs = new Dictionary<RagdollPawn, Climb>();
        readonly List<RagdollPawn> done = new List<RagdollPawn>();
        readonly Stack<AudioSource> spare = new Stack<AudioSource>();
        AudioClip clip;
        Transform holder;

        void Awake()
        {
            clip = Resources.Load<AudioClip>(ClipPath);
            if (clip == null)
            {
                Debug.LogWarning("[PawnRush] 벽타기 소리 파일이 없어 재생하지 않습니다: Resources/" + ClipPath);
                enabled = false;
                return;
            }
            holder = new GameObject("Pawn Rush climb sounds").transform;
            holder.SetParent(transform, false);
        }

        void OnEnable() => RagdollPawn.SkillFx += OnFx;

        void OnDisable()
        {
            RagdollPawn.SkillFx -= OnFx;
            foreach (var c in climbs.Values) Release(c);
            climbs.Clear();
        }

        void OnFx(SkillFxEvent e)
        {
            if (e.kind != SkillFxKind.CourseClimb || e.by == null) return;
            if (e.count == 1)
            {
                if (climbs.TryGetValue(e.by, out var going)) { going.ending = false; going.since = 0f; return; }
                var voice = Voice();
                if (voice == null) return;
                // 12-19 (R1083): a wall marked with its own climbing loop (Gameplay.CourseSurfaceSound - the portrait
                // gallery's ladders and wire racks) plays that loop instead of the taps on stone.
                var wall = ChessFight.Gameplay.CourseSurfaceSound.Held(e.at, HeldReach);
                var own = wall != null ? Own(wall.climb) : null;
                voice.clip = own != null ? own : clip;
                voice.pitch = Random.Range(.96f, 1.04f);
                voice.timeSamples = Random.Range(0, voice.clip.samples);   // two climbers do not tap in step
                voice.volume = 0f;
                voice.Play();
                climbs[e.by] = new Climb { voice = voice, last = e.at, volume = own != null ? wall.climbGain : Volume };
            }
            else if (climbs.TryGetValue(e.by, out var c)) c.ending = true;
        }

        void Update()
        {
            if (climbs.Count == 0) return;
            float dt = Time.deltaTime;
            var cam = Camera.main;
            done.Clear();
            foreach (var pair in climbs)
            {
                var pawn = pair.Key;
                var c = pair.Value;
                if (pawn == null || pawn.Hips == null) { done.Add(pawn); continue; }
                Vector3 at = pawn.Hips.position;
                c.since += dt;
                if (dt > 0f)
                {
                    var v = (at - c.last) / dt;
                    // a respawn's jump is not a climb
                    if (v.sqrMagnitude > 400f) v = Vector3.zero;
                    c.speed = c.seen ? Mathf.Lerp(c.speed, v.magnitude, 1f - Mathf.Exp(-10f * dt)) : 0f;
                    if (v.y < Falling || c.since > MaxSeconds) c.ending = true;
                }
                c.last = at;
                c.seen = true;
                float want = c.ending ? 0f : Mathf.InverseLerp(QuietSpeed, FullSpeed, c.speed);
                c.level = Mathf.MoveTowards(c.level, want, dt * (want > c.level ? FadeIn : FadeOut));
                if (c.ending && c.level <= 0f) { done.Add(pawn); continue; }
                float near = 1f;
                if (cam != null)
                {
                    float d = Vector3.Distance(cam.transform.position, at);
                    near = 1f - Mathf.Clamp01((d - NearAll) / (FarNone - NearAll));
                    var vp = cam.WorldToViewportPoint(at);
                    c.voice.panStereo = vp.z <= 0f ? 0f : Mathf.Clamp(vp.x * 2f - 1f, -1f, 1f) * .4f;
                }
                c.voice.volume = Mathf.Clamp01(c.volume * c.level * near * ChessFight.Game.GameSettings.Effects
                                               * ChessFight.Gameplay.CourseSoundPlace.Gain(at));
            }
            foreach (var pawn in done)
            {
                Release(climbs[pawn]);
                climbs.Remove(pawn);
            }
        }

        readonly Dictionary<string, AudioClip> owns = new Dictionary<string, AudioClip>();

        AudioClip Own(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!owns.TryGetValue(path, out var c)) owns[path] = c = Resources.Load<AudioClip>(path);
            return c;
        }

        AudioSource Voice()
        {
            if (spare.Count > 0) return spare.Pop();
            if (holder.childCount >= MaxVoices) return null;
            var go = new GameObject("Climb voice");
            go.transform.SetParent(holder, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.loop = true;
            a.clip = clip;
            return a;
        }

        void Release(Climb c)
        {
            if (c.voice == null) return;
            c.voice.Stop();
            spare.Push(c.voice);
        }
    }
}
