using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;

namespace ChessFight.PawnRush
{
    // 12-19 (R1083, user "D 공간음 진행"; Docs/PawnRush/PAWN_RUSH_PORTRAIT_GALLERY_SFX.md section D): the gallery's bed of
    // sound, under every device. No voices.
    //   D1 - D5, one room tone for the part of the gallery the camera is in, the others faded out (Cross s): the hall
    //        floor and the foyer (D1 PgHallTone), the east wall's servants' passage and its upper floor (D2
    //        PgPassageTone), the west wall's picture store (D3 PgStoreTone), up in the air on the scaffold bridge, the
    //        frame beam and the skylight walk (D4 PgHighAir), and the end balcony, its rooms and the servants' way under
    //        them (D5 PgRoomsTone). 2D, as the garden's bed (GardenAmbience): the source is kept at the point of the
    //        gallery nearest the listener, so it counts as the gallery's for SectionSoundGate and fades out past it.
    //   D6 each keeper's lantern (PG keeper's lamp, which the keepers carry) a small flame's crackle on it, 1 - 6 m.
    //   D7 the new king's portrait hanging on its chains under the beam, a slow chain creak on it, 3 - 20 m.
    // Fades in over FadeIn s when the gallery wakes. The same on every PC, nothing sent.
    public sealed class PortraitGalleryAmbience : MonoBehaviour
    {
        const string Folder = "PortraitGallerySfx/";
        static readonly string[] Tones = { "PgHallTone", "PgPassageTone", "PgStoreTone", "PgHighAir", "PgRoomsTone" };
        // the AudioSource volumes bake.py gives (ArtSource/PawnRush/PortraitGallery/Sound; heard at the list's RMS)
        static readonly float[] ToneGain = { .444f, .249f, .249f, .275f, .198f };
        const float LanternGain = .447f, ChainsGain = .638f;
        const float FadeIn = 2f, Cross = 1.2f;
        const float LanternNear = 1f, LanternFar = 6f, ChainsNear = 3f, ChainsFar = 20f;

        readonly AudioSource[] tones = new AudioSource[Tones.Length];
        readonly float[] mix = new float[Tones.Length];
        Transform ear;
        AudioListener listener;
        float age;
        int zone = -1;

        void Start()
        {
            ear = new GameObject("PG room tones").transform;
            ear.SetParent(transform, false);
            for (int i = 0; i < Tones.Length; i++)
            {
                var clip = Resources.Load<AudioClip>(Folder + Tones[i]);
                if (clip == null)
                {
                    Debug.LogWarning("[초상화 회랑 소리] 공간음 파일이 없습니다: Resources/" + Folder + Tones[i]);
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
            }
            int lamps = 0, kings = 0;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "PG keeper's lamp") lamps += Spot(t, "PgLantern", LanternGain, LanternNear, LanternFar);
                else if (kings == 0 && t.name == "PG the new king's portrait") kings += Spot(t, "PgKingChains", ChainsGain, ChainsNear, ChainsFar);
            }
            Debug.Log($"[초상화 회랑 소리] 공간음 {Tones.Length} · 등불 {lamps} · 새 왕 초상화 사슬 {kings}");
        }

        // A loop on `on` (it follows it: the keepers carry their lanterns), heard `near` .. `far` metres.
        static int Spot(Transform on, string name, float gain, float near, float far)
        {
            var clip = Resources.Load<AudioClip>(Folder + name);
            if (clip == null) return 0;
            var go = new GameObject(name);
            go.transform.SetParent(on, false);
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
                ear.localPosition = new Vector3(Mathf.Clamp(l.x, B.BayX0, B.WallX), Mathf.Clamp(l.y, 0f, B.CeilY), Mathf.Clamp(l.z, 0f, B.ExitZ));
                zone = Zone(l);
            }
            age += Time.deltaTime;
            float wake = Mathf.Clamp01(age / FadeIn);
            for (int i = 0; i < Tones.Length; i++)
            {
                mix[i] = Mathf.MoveTowards(mix[i], i == zone ? 1f : 0f, Time.deltaTime / Cross);
                if (tones[i] != null) tones[i].volume = ToneGain[i] * mix[i] * wake;
            }
        }

        // Which room tone the listener's spot (the gallery's frame) belongs to: 0 the hall floor and the foyer, 1 the east
        // wall's passage and upper floor, 2 the west wall's store, 3 high up in the hall, 4 the end balcony and its rooms.
        static int Zone(Vector3 l)
        {
            if (l.z >= B.LandZ0 && l.y >= B.PocketY - 2f) return 4;
            if (l.x > B.HallX + .3f && l.z > B.PassZ0 - 2f) return 1;
            if (l.x < -B.HallX - .3f && l.z > B.StoreZ0 - 2f && l.z < B.StoreZ1 + 2f) return 2;
            if (l.y > B.StairTop + 1f) return 3;
            return 0;
        }
    }
}
