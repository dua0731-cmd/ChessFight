using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // V10 (seoungtest, Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_FX.md; the user 12-01: "이제 금고실에 있는 모든 vfx 및 연출을
    // 진행한다 ... 경비병은 레이저 쏘기 등등 하나하나 세부적으로 ... 그에 맞게 사운드도 일레븐 랩스에서"): the royal vault's
    // device effects and sounds, one component so each moment is found once and both are played from it. Every machine but
    // the guards and the scales is a pure function of the shared obstacle clock (RoyalVaultRules), so each moment is found
    // here from the clock on every PC alike - nothing is sent and no gameplay file changes. The guards and the scales are
    // read from their received state (VaultGuards.State, the flash cue, VaultScales). Hits come through YardKit.HitGiven
    // -> CourseHitSound (every PC hears them), the guards' through VaultGuards.Struck.
    //   .Devices.cs   pistons, gems, bridge coins, hammers, drawer face, roof drawers, wind, scales, rolls, door, board, arch
    //   .Guards.cs    the guards: laser glow and end dot, "!" pop, lock glow, muzzle flash, tracer, wall hit, reload steam
    //   .Landing.cs   the gold landing rims replaced (R1), gold glints (L7), the gems' inner glow (L8), cue lamp lights (L9)
    //   .Vents.cs     R990: the grey-box's red and green signals off but the round door's (Q1), the vents' smoke (Q2)
    // Clips: Resources/RoyalVaultSfx (ArtSource/PawnRush/RoyalVaultModels/Sound: ElevenLabs takes, bake.py). Every source goes
    // through SectionSoundGate (heard only in the vault, times the effects volume). Off: Enabled.
    public sealed partial class RoyalVaultShow : MonoBehaviour
    {
        public static bool Enabled = true;
        const string Folder = "RoyalVaultSfx/";

        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md section 0
        // asks; 1 where the take is quieter). Filled from the bake's report.
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            { "RvGuardAlert", 0.412f }, { "RvGuardTrack", 0.294f }, { "RvGuardLock", 0.555f }, { "RvGuardShot", 0.86f },
            { "RvShotWall", 0.525f }, { "RvGuardReload", 0.649f }, { "RvHitLaser", 1f }, { "RvLaserHum", 0.314f },
            { "RvPistonThump", 0.462f }, { "RvGemWhoosh", 0.511f }, { "RvGemChain", 0.459f }, { "RvHitGem", 1f },
            { "RvBridgeStart", 0.588f }, { "RvBridgeStop", 0.73f }, { "RvBridgeWarn", 0.868f }, { "RvBridgeSpin", 0.56f },
            { "RvHammerWhoosh", 0.819f }, { "RvHammerAxle", 0.352f }, { "RvHitHammer", 1f }, { "RvDrawerRattle", 0.686f },
            { "RvDrawerPunch", 0.75f }, { "RvHitWood", 0.947f }, { "RvRoofSlide", 0.573f }, { "RvRoofSlam", 0.873f },
            { "RvWindWarn", 0.629f }, { "RvWindBlow", 0.558f }, { "RvScaleClunk", 0.951f }, { "RvScaleCreak", 0.51f },
            { "RvRollWarn", 0.687f }, { "RvRollSink", 0.86f }, { "RvCoinRoll", 0.558f }, { "RvBarRoll", 0.558f },
            { "RvDoorTick", 1f }, { "RvDoorOpen", 0.875f }, { "RvDoorShut", 0.841f },
            { "RvDoorUnlock", 1f }, { "RvDoorClose", 1f }, { "RvDoorLock", 1f },   // R1003: Sound/door_sfx.py, at the old door's loudness
            { "RvTileWarn", 0.751f }, { "RvTileOpen", 1f },
            { "RvTileClose", 1f }, { "RvExitChime", 0.613f }, { "RvRoomTone", 0.249f }, { "RvLantern", 0.402f },
        };

        const float LongestStep = .5f;   // a clock step longer than this (first frame, a hitch, joining late) plays nothing
        const int Voices = 16;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        Transform frame;
        readonly AudioSource[] voices = new AudioSource[Voices];
        int nextVoice;
        double before = double.NaN;
        bool ready;
        readonly List<Object> made = new List<Object>();

        public static void AddTo(GameObject content)
        {
            if (Enabled && content.GetComponent<RoyalVaultShow>() == null) content.AddComponent<RoyalVaultShow>();
        }

        IEnumerator Start()
        {
            yield return null;   // the other after-dress steps (cut floor, guard looks, LODs) finish this frame
            var section = GetComponentInParent<PawnRushSection>();
            frame = section != null ? section.transform : transform;
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Vault sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 3f, 30f);
                voices[i].volume = 1f;
            }
            MakeFx();
            int devices = SetupDevices();
            int guards = SetupGuards();
            int landing = SetupLanding();
            int quiet = QuietCues();
            int vented = SetupVents();
            RoomTone();
            YardKit.HitGiven += OnHitGiven;
            CourseHitSound.Heard += OnHeard;
            KillVolume.Entered += OnFell;
            RollingSpawner.Hit += OnRollHit;
            ready = true;
            Debug.Log($"[금고실 연출] 장치 {devices} · 경비병 {guards} · 착지 면 · 반짝임 · 보석 · 신호등 {landing} · 끈 빨강/초록 신호 {quiet} · 환풍구 {vented}");
        }

        void OnDestroy()
        {
            YardKit.HitGiven -= OnHitGiven;
            CourseHitSound.Heard -= OnHeard;
            KillVolume.Entered -= OnFell;
            RollingSpawner.Hit -= OnRollHit;
            if (guardsSystem != null) guardsSystem.Struck -= OnStruck;
            foreach (var o in made)
                if (o != null) Destroy(o);
        }

        // Played in Update, so the gate (its LateUpdate) has each pooled voice's new spot the same frame.
        void Update()
        {
            if (!ready) return;
            double now = ObstacleClock.Now;
            double step = now - before;
            bool live = !double.IsNaN(before) && step > 0 && step < LongestStep;
            if (live) Devices(before, now);
            Loops(now, live);
            Vents(now);
            GuardsUpdate(now, live);
            if (double.IsNaN(before) || step > 0) before = now;
            Flashes();
        }

        void LateUpdate()
        {
            if (!ready) return;
            GuardsLate();
            LandingLate();
            DoorLate();
        }

        Vector3 At(double x, double y, double z) => frame.TransformPoint(new Vector3((float)x, (float)y, (float)z));
        Vector3 Dir(Vector3 local) => frame.TransformDirection(local);
        Vector3 Local(Vector3 world) => frame.InverseTransformPoint(world);

        // A section-frame point inside the vault (the hall, the mint, the board and the runout to the exit).
        static bool InVault(Vector3 p) => p.x > -14f && p.x < 14f && p.y > -10f && p.y < 31f && p.z > -1f && p.z < 208f;

        static Transform FindUnder(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = FindUnder(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        Transform Find(string name) => FindUnder(transform, name);

        // ------------------------------------------------------------------ sound

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Folder + name);
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[금고실 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
            return clip;
        }

        static float VolumeOf(string name) => Volume.TryGetValue(name, out var v) ? v : .5f;

        static AudioSource Source(GameObject on, float near, float far)
        {
            var a = on.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = near;
            a.maxDistance = far;
            a.dopplerLevel = 0f;
            a.volume = 0f;
            SectionSoundGate.Gate(a);
            return a;
        }

        sealed class Loop { public AudioSource a; public float volume; }

        Loop AddLoop(Transform on, Vector3 local, string name, float near, float far, int index, bool playing = true)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var go = new GameObject("Sound: " + name);
            go.transform.SetParent(on, false);
            go.transform.localPosition = local;
            var a = Source(go, near, far);
            a.clip = clip;
            a.loop = true;
            a.volume = playing ? VolumeOf(name) : 0f;
            a.time = clip.length * ((index * .37f) % 1f);   // two of a kind never drone in step
            a.Play();
            return new Loop { a = a, volume = VolumeOf(name) };
        }

        // A one-off at a world spot (3D, `near` .. `far` metres), `gain` times the clip's volume.
        void Play(string name, Vector3 at, float near, float far, float pitch = 1f, float gain = 1f)
        {
            var clip = Clip(name);
            if (clip == null) return;
            // the next voice that is not still playing (a long clip - the door - is not cut short), else the oldest
            int pick = nextVoice;
            for (int k = 0; k < Voices; k++)
            {
                int i = (nextVoice + k) % Voices;
                if (!voices[i].isPlaying) { pick = i; break; }
            }
            var a = voices[pick];
            nextVoice = (pick + 1) % Voices;
            a.transform.position = at;
            a.spatialBlend = 1f;
            a.minDistance = near;
            a.maxDistance = far;
            a.pitch = pitch * Random.Range(.97f, 1.03f);
            a.volume = 1f;
            a.PlayOneShot(clip, VolumeOf(name) * gain);
            SoundTap.Say(clip, at, VolumeOf(name) * gain);
        }

        void RoomTone()
        {
            var room = new GameObject("Vault room tone");
            room.transform.SetParent(transform, false);
            room.transform.position = At(0, 4, 60);
            var tone = AddLoop(room.transform, Vector3.zero, "RvRoomTone", 1f, 2f, 0);
            if (tone != null) tone.a.spatialBlend = 0f;
        }

        // A loop's volume eased toward `on` x its clip volume x `share`.
        static void Ease(Loop l, bool on, float share = 1f, float rate = 4f)
        {
            if (l == null) return;
            float want = on ? l.volume * share : 0f;
            l.a.volume = Mathf.MoveTowards(l.a.volume, want, Time.deltaTime * rate * Mathf.Max(.05f, l.volume));
        }

        // ------------------------------------------------------------------ hits (every PC) and falls

        // Vault devices knocking a character: sent on as a course hit (CourseHitSound) so every PC hears it.
        const int HitGem = 40, HitHammer = 41, HitWood = 42, HitDoor = 43, HitTile = 44, HitLaser = 45, HitCoin = 46, HitBar = 47;

        void OnHitGiven(ICharacterDriver driver, Component source, Vector3 push, float knockdown)
        {
            if (source == null || !source.transform.IsChildOf(transform)) return;
            string n = source.name;
            int kind = n.StartsWith("RV gem") ? HitGem : n.StartsWith("RV hammer") ? HitHammer
                     : n.Contains("drawer") ? HitWood : n.StartsWith("RV vault door") ? HitDoor : n.StartsWith("RV board tile") ? HitTile : -1;
            if (kind < 0) return;
            var at = driver != null && driver.FollowTarget != null ? driver.FollowTarget.position : source.transform.position;
            CourseHitSound.Hit(driver as Component, kind, at, knockdown > 0f ? 1f : .6f);
        }

        void OnStruck(int g, ImportedObstacleActor actor)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitLaser, actor.Position, 1f);
        }

        // A ramp roll knocking a character (RollingSpawner raises it on the host for every spawner: ours are the ones in the
        // vault): sent on as a course hit like the rest.
        void OnRollHit(GameObject character, string what)
        {
            if (!ready || character == null || frame == null || !InVault(Local(character.transform.position))) return;
            CourseHitSound.Hit(character.transform, what == "금괴" ? HitBar : HitCoin, character.transform.position + Vector3.up * .8f, 1f);
        }

        void OnHeard(int kind, Vector3 at, float strength)
        {
            if (kind < HitGem || kind > HitBar || frame == null) return;
            if (!InVault(Local(at))) return;
            float gain = Mathf.Lerp(.7f, 1f, strength);
            switch (kind)
            {
                case HitGem: Play("RvHitGem", at, 3f, 30f, 1f, gain); Glint(at, .6f, .2f, GlintWhite); Sparks(at, Vector3.up, 8, 3f); break;
                case HitHammer: Play("RvHitHammer", at, 3f, 32f, 1f, gain); Sparks(at, Vector3.up, 10, 4f); break;
                case HitWood: Play("RvHitWood", at, 3f, 28f, 1f, gain); Dust(at, 6, .3f, .8f); break;
                case HitDoor: Play("RvHitHammer", at, 4f, 34f, .8f, gain); Dust(at, 8, .4f, 1f); break;
                case HitTile: Play("RvHitWood", at, 3f, 28f, .85f, gain); Dust(at, 6, .3f, .8f); break;
                case HitLaser: Play("RvHitLaser", at, 3f, 30f, 1f, gain); Sparks(at, Vector3.up, 12, 4f, true); break;
                case HitCoin: Play("RvHitHammer", at, 3f, 30f, 1.12f, gain); Play("RvRollSink", at, 2f, 20f, 1.1f, .6f); Sparks(at, Vector3.up, 8, 3f); break;
                case HitBar: Play("RvHitHammer", at, 3f, 30f, .88f, gain); Sparks(at, Vector3.up, 8, 3f); break;
            }
        }

        // A pawn falling into the pit's treasure: a splash of gold where it went in, and coins chinking.
        void OnFell(ICharacterDriver driver, KillVolume volume)
        {
            if (!ready || volume == null || !volume.transform.IsChildOf(transform) || driver == null || driver.FollowTarget == null) return;
            var at = driver.FollowTarget.position;
            for (int i = 0; i < 18; i++)
                gold.Emit(new ParticleSystem.EmitParams
                {
                    position = at, velocity = Random.insideUnitSphere * 2.5f + Vector3.up * 4f, startSize = Random.Range(.05f, .1f),
                    startLifetime = Random.Range(.6f, 1.1f), startColor = Color.white,
                }, 1);
            Play("RvRollSink", at, 3f, 28f, .9f);
        }
    }
}
