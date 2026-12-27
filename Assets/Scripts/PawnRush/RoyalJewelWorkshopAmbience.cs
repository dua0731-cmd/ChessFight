using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 12-27: the jewel workshop's bed of sound under every device (the list's E1 - E9). No voices, no regular beat: the
    // sieves, the arms and the saws are the beats the players read. Made as the clock tower's (RoyalClockTowerAmbience).
    //   flat, where the camera is: the great hall's air (E1), the dust pits' (E2, near one), the vats lapping (E3, softer the
    //        higher one is), the crown stand's hush (E9, the hall's air down).
    //   on the spot: the two troughs' water (E4), the shafts over the stones (E5), the three jewels' lights (E6), the two
    //        prisms (E7, from the crystal, so all three branches alike), a drop off the lofts into a vat now and then (E8).
    // Added by RoyalJewelWorkshopSound; the same on every PC, nothing sent.
    public sealed class RoyalJewelWorkshopAmbience : MonoBehaviour
    {
        const string Folder = "RoyalJewelWorkshopSfx/";
        // AudioSource volumes from bake.py (`vol`).
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            { "JwHallTone", .222f }, { "JwPitTone", .222f }, { "JwVatLap", .229f }, { "JwCrownRoom", .177f },
            { "JwTroughFlow", .527f }, { "JwShaftHum", .249f }, { "JwBeamHum", .249f }, { "JwPrismHum", .249f },
            { "JwLoftDrip0", .394f }, { "JwLoftDrip1", .384f }, { "JwLoftDrip2", .253f }, { "JwLoftDrip3", .457f },
        };
        public static IEnumerable<string> Names => Volume.Keys;

        const float FadeIn = 2f, Cross = 1.2f, PitReach = 7f;
        const int Hall = 0, Pit = 1, Vat = 2, Crown = 3;
        static readonly string[] Tones = { "JwHallTone", "JwPitTone", "JwVatLap", "JwCrownRoom" };

        // A sound along a line (the section's frame): kept at the line's point nearest the ear, silent out of its reach.
        sealed class Spot
        {
            public AudioSource source;
            public string name;
            public Vector3[] line;
            public float far;
        }

        readonly AudioSource[] tones = new AudioSource[Tones.Length];
        readonly float[] mix = new float[Tones.Length];
        readonly List<Spot> spots = new List<Spot>();
        readonly AudioClip[] drips = new AudioClip[4];
        AudioSource drop;
        Transform ear;
        float age, dripIn = 3f;

        // For the check: how loud each flat tone is now (0 .. 1 of its own), and the spots heard.
        public float Tone(int i) => mix[i];
        public int SpotsHeard { get { int n = 0; foreach (var s in spots) if (s.source.isPlaying) n++; return n; } }

        void Start()
        {
            ear = new GameObject("JW room tones").transform;
            ear.SetParent(transform, false);
            for (int i = 0; i < Tones.Length; i++) tones[i] = Source(ear.gameObject, Tones[i], 0f, 1f, 2f);
            for (int r = 0; r < 2; r++)
            {
                Vector2 a = T.StoneAt(r * T.RowSplit), b = T.StoneAt(r * T.RowSplit + T.RowSplit - 1);
                Add("JwTroughFlow", 3f, 18f, new Vector3(a.x, B.TroughY, a.y), new Vector3(b.x, B.TroughY, b.y));
                Add("JwShaftHum", 3f, 18f, new Vector3(a.x, B.BeltY, a.y), new Vector3(b.x, B.BeltY, b.y));
            }
            foreach (var beam in GetComponentsInChildren<JewelBeam>(true))
            {
                var c = beam.Corners();
                var line = new Vector3[c.Length - 1];
                System.Array.Copy(c, line, line.Length);
                Add("JwBeamHum", 2f, 12f, line);
            }
            foreach (var prism in new[] { B.Prism1, B.Prism2 }) Add("JwPrismHum", 2f, 14f, prism + Vector3.up * T.JewelUp);
            for (int i = 0; i < drips.Length; i++) drips[i] = Clip("JwLoftDrip" + i);
            var at = new GameObject("JW loft drip");
            at.transform.SetParent(transform, false);
            drop = at.AddComponent<AudioSource>();
            Set(drop, 1f, 4f, 24f);
            drop.volume = 1f;
        }

        static AudioClip Clip(string name)
        {
            var clip = Resources.Load<AudioClip>(Folder + name);
            if (clip == null) Debug.LogWarning("[왕실 세공실 소리] 공간음 파일이 없습니다: Resources/" + Folder + name);
            return clip;
        }

        static void Set(AudioSource a, float blend, float near, float far)
        {
            a.playOnAwake = false;
            a.spatialBlend = blend;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = near;
            a.maxDistance = far;
            a.dopplerLevel = 0f;
            a.volume = 0f;
            SectionSoundGate.Gate(a);
        }

        static AudioSource Source(GameObject on, string name, float blend, float near, float far)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var a = on.AddComponent<AudioSource>();
            Set(a, blend, near, far);
            a.clip = clip;
            a.loop = true;
            a.time = Random.value * clip.length;
            a.Play();
            return a;
        }

        void Add(string name, float near, float far, params Vector3[] line)
        {
            var go = new GameObject("JW spot " + name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = line[0];
            var a = Source(go, name, 1f, near, far);
            if (a != null) spots.Add(new Spot { source = a, name = name, line = line, far = far });
        }

        static Vector3 Nearest(Vector3[] line, Vector3 to)
        {
            Vector3 best = line[0];
            for (int i = 1; i < line.Length; i++)
            {
                Vector3 way = line[i] - line[i - 1];
                Vector3 p = line[i - 1] + way * Mathf.Clamp01(Vector3.Dot(to - line[i - 1], way) / Mathf.Max(1e-4f, way.sqrMagnitude));
                if ((p - to).sqrMagnitude < (best - to).sqrMagnitude) best = p;
            }
            return best;
        }

        // 1 at a pit, 0 PitReach off it.
        static float ByPit(Vector3 l)
        {
            float best = PitReach;
            foreach (var p in B.Pits)
            {
                Vector3 off = new Vector3(Mathf.Max(p.x - l.x, l.x - p.y, 0f), Mathf.Max(l.y - 2.5f, 0f), Mathf.Max(p.z - l.z, l.z - p.w, 0f));
                best = Mathf.Min(best, off.magnitude);
            }
            return 1f - best / PitReach;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 l = transform.InverseTransformPoint(SectionSoundGate.EarOr(transform.position));
            ear.localPosition = new Vector3(Mathf.Clamp(l.x, B.HallX0, B.HallX1), Mathf.Clamp(l.y, B.VatFloor, B.Ceiling), Mathf.Clamp(l.z, 0f, B.HallZ1));
            age += dt;
            float wake = Mathf.Clamp01(age / FadeIn);
            bool crowned = l.y > B.StandY && l.x > B.StandX0 - 3f && l.x < B.StandX1 + 1f && l.z > B.StandZ0 - 1f;
            for (int i = 0; i < Tones.Length; i++)
            {
                float to = i == Hall ? (crowned ? .4f : 1f)
                         : i == Pit ? ByPit(l)
                         : i == Vat ? Mathf.InverseLerp(B.YardZ1 - 8f, B.YardZ1 + 2f, l.z) * Mathf.Lerp(1f, .3f, Mathf.InverseLerp(4f, 20f, l.y))
                         : crowned ? 1f : 0f;
                mix[i] = Mathf.MoveTowards(mix[i], to, dt / Cross);
                if (tones[i] != null) tones[i].volume = Volume[Tones[i]] * mix[i] * wake;
            }
            foreach (var s in spots)
            {
                Vector3 at = Nearest(s.line, l);
                bool near = (at - l).sqrMagnitude < s.far * s.far;
                if (near) s.source.transform.localPosition = at;
                s.source.volume = Volume[s.name] * wake;
                if (near && !s.source.isPlaying) s.source.UnPause();
                else if (!near && s.source.isPlaying) s.source.Pause();
            }
            // at no beat: every 3 to 9 s, somewhere on the vat round whoever listens
            dripIn -= dt;
            if (dripIn > 0f) return;
            dripIn = Random.Range(3f, 9f);
            int take = Random.Range(0, drips.Length);
            var where = new Vector3(Mathf.Clamp(l.x + Random.Range(-8f, 8f), B.HallX0, B.HallX1), B.VatY, Mathf.Clamp(l.z + Random.Range(-8f, 8f), B.YardZ1 + 1f, B.HallZ1));
            if (drips[take] == null || (where - l).sqrMagnitude > 24f * 24f) return;
            drop.transform.localPosition = where;
            drop.pitch = Random.Range(.88f, 1.14f);
            drop.PlayOneShot(drips[take], Volume["JwLoftDrip" + take]);
        }
    }
}
