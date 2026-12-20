using UnityEngine;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // 12-19 (R1098, the user: "확인 다음 사운드" after beat ⑤; Docs/PawnRush/PAWN_RUSH_ROYAL_CLOCK_TOWER_SFX.md section D): the
    // clock tower's bed of sound, under every device. No voices and no regular ticking (the tick and tock, A1, are the beat
    // the players read).
    //   D1, D2, D4 - D8, one room tone for the part of the tower the camera is in, the others faded out (Cross s): the
    //        pendulum pit and the ground floor (D1 CtPitTone), the machine room and the clockmakers' floor (D2
    //        CtMachineTone), the bell loft (D4 CtLoftTone), the open top and the louvre sill (D5 CtBelfryWind), the clock
    //        yard (D6 CtYardTone), out on the north dial (D7 CtDialWind), the bridge porch, the gate tower and the bridge
    //        (D8 CtBridgeTone). 2D, as the gallery's (PortraitGalleryAmbience): the source is kept at the point of the
    //        section nearest the listener, so it counts as the tower's for SectionSoundGate and fades out past it.
    //   D3 the going train's whir at the escapement wheel, 2 - 12 m (3D).
    // Fades in over FadeIn s when the tower wakes. The same on every PC, nothing sent.
    public sealed class RoyalClockTowerAmbience : MonoBehaviour
    {
        const string Folder = "RoyalClockTowerSfx/";
        static readonly string[] Tones = { "CtPitTone", "CtMachineTone", "CtLoftTone", "CtBelfryWind", "CtYardTone", "CtDialWind", "CtBridgeTone" };
        // the AudioSource volumes bake.py gives (ArtSource/PawnRush/RoyalClockTower/Sound; heard at the list's RMS) (12-20: CtBelfryWind re-taken with no birds in it -
        // the crows on the roofs call by the tower clock now, RoyalClockTowerCrows)
        static readonly float[] ToneGain = { .249f, .249f, .276f, .314f, .333f, .314f, .249f };
        const float TrainGain = .212f;
        const float FadeIn = 2f, Cross = 1.2f, TrainNear = 2f, TrainFar = 12f;
        const int Pit = 0, Machine = 1, Loft = 2, Belfry = 3, Yard = 4, Dial = 5, Bridge = 6;

        readonly AudioSource[] tones = new AudioSource[Tones.Length];
        readonly float[] mix = new float[Tones.Length];
        Transform ear;
        AudioListener listener;
        float age;
        int zone = -1;

        public int Zone => zone;

        void Start()
        {
            ear = new GameObject("CT room tones").transform;
            ear.SetParent(transform, false);
            int n = 0;
            for (int i = 0; i < Tones.Length; i++)
            {
                var clip = Resources.Load<AudioClip>(Folder + Tones[i]);
                if (clip == null)
                {
                    Debug.LogWarning("[왕실 시계탑 소리] 공간음 파일이 없습니다: Resources/" + Folder + Tones[i]);
                    continue;
                }
                var a = ear.gameObject.AddComponent<AudioSource>();
                a.clip = clip;
                a.loop = true;
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                a.dopplerLevel = 0f;
                a.volume = 0f;
                a.time = Random.value * clip.length;
                SectionSoundGate.Gate(a);
                a.Play();
                tones[i] = a;
                n++;
            }
            int train = Spot(new Vector3(4f, 9.7f, T.PivotZ), "CtGoingTrain", TrainGain, TrainNear, TrainFar);
            Debug.Log($"[왕실 시계탑 소리] 공간음 {n}/{Tones.Length} · 탈진기 톱니 {train}");
        }

        // A loop at `at` (the tower's frame), heard `near` .. `far` metres.
        int Spot(Vector3 at, string name, float gain, float near, float far)
        {
            var clip = Resources.Load<AudioClip>(Folder + name);
            if (clip == null)
            {
                Debug.LogWarning("[왕실 시계탑 소리] 공간음 파일이 없습니다: Resources/" + Folder + name);
                return 0;
            }
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.loop = true;
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = near;
            a.maxDistance = far;
            a.dopplerLevel = 0f;
            a.volume = gain;
            a.time = Random.value * clip.length;
            SectionSoundGate.Gate(a);
            a.Play();
            return 1;
        }

        void Update()
        {
            if (ear == null) return;
            if (listener == null || !listener.isActiveAndEnabled) listener = FindAnyObjectByType<AudioListener>();
            if (listener != null)
            {
                var l = transform.InverseTransformPoint(listener.transform.position);
                ear.localPosition = new Vector3(Mathf.Clamp(l.x, B.X0, B.X1), Mathf.Clamp(l.y, B.SandY, B.WallTop),
                                                Mathf.Clamp(l.z, B.YardZ1 - 2f * B.YardHalf, B.ExitZ));
                zone = ZoneOf(l);
            }
            age += Time.deltaTime;
            float wake = Mathf.Clamp01(age / FadeIn);
            for (int i = 0; i < Tones.Length; i++)
            {
                mix[i] = Mathf.MoveTowards(mix[i], i == zone ? 1f : 0f, Time.deltaTime / Cross);
                if (tones[i] != null) tones[i].volume = ToneGain[i] * mix[i] * wake;
            }
        }

        // Which room tone the listener's spot (the tower's frame) belongs to.
        static int ZoneOf(Vector3 l)
        {
            if (l.z > B.Z1 + B.Wall) return l.y > B.PorchRidge + 1f ? Dial : Bridge;   // out north: the dial, then the bridge under it
            if (l.z < B.Z0) return l.y > B.TopY - 2f ? Belfry : Yard;                   // south: the louvre sill high up, the yard below
            if (l.y < B.MachineY - 1f) return Pit;
            if (l.y < B.LoftY - .5f) return Machine;
            if (l.y < B.TopY - .5f) return Loft;
            return Belfry;
        }
    }
}
