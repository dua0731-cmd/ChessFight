using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // ⑤ The loose roasts on the hearth's mantel (왕궁 주방, R1067 design v0.1 ⑤, the catch-up stretch; R1069 grey box).
    // The mantel is cut into five spit racks (6 m, not jumped); in each the hearth keeper has hung two roasts just done side
    // by side, front and back, their backs 0.3 m over the shelf: the only way on is along a roast's back. They look the
    // same; one's twine has burnt through in the middle. Once someone stands on that one's middle 4 m (all but 0.5 m at each end: the walk along it has
    // to cross it; a hop onto its end tells nothing), 0.05 s later (at once) it swings round its spit (0.4 s) - its collider is gone
    // for 1 s and whoever was on it is thrown off to the left (south, R1097 12-17) onto the cooks' floor (caught on the way by a
    // KillVolume with a 2 s delay (12-20, was 5 s), the same as the smoke under the fire, for whoever still drops in there: back on the mantel
    // piece he stood on). From then on it hangs pale side up for the round, and stays loose (whoever gets on it later turns
    // it a whole turn round, back to pale side up); the good one, once crossed (its west end stood on), is basted and shines. Which is which comes from the section's seed (OnSection): the same for the
    // whole round on every PC. The C# draw (SeededRandom) is not the layout script's Python one: the design's example
    // ("seed 1: back, back, back, front, front") is the plan's, not the game's.
    // Who stands where is judged only by the PC that simulates the characters (ObstacleClock.Authority); the roasts' state
    // goes to the others in NetBytes (4 bytes: a roast's 'swung', 'crossed' and 'swung an odd number of times' bits, ten
    // roasts) for the pictures.
    public sealed class LooseRoasts : MonoBehaviour, ISectionPart, ISectionNetPart, IKitchenPicture
    {
        [SerializeField] Transform[] spits = new Transform[0];   // [gap * 2 + lane]: the roast's pivot on its spit (it turns about local x)
        [SerializeField] Collider[] meat = new Collider[0];      // [gap * 2 + lane]
        [SerializeField] Renderer[] skins = new Renderer[0];     // [gap * 2 + lane]: the browned roast
        [SerializeField] Material browned, basted;
        [SerializeField] int salt = 1069;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ILaunchable> seen = new HashSet<ILaunchable>();
        int[] loose, turns;
        bool[] swung, crossed;
        float[] onSince, swungAt;
        bool told;                   // the host's word has come (online, not the host)

        public int Gaps => T.RoastGapX0.Length;
        public int Swings { get; private set; }
        // R1194: how often they were put as they stand by a first word from the host (once, on a PC that came late): turns and
        // crossings that are new with it happened before, so the sounds and the fire let them pass.
        public int PutAsTheyStand { get; private set; }
        // Characters thrown off a turning roast (R1097 12-17).
        public int Thrown { get; private set; }
        public int Turns(int gap, int lane) { Ready(); return turns[gap * 2 + lane]; }
        public event Action<Vector3> Dropped;
        // R1097 12-20 (sound ⑤): each character thrown off, as it is thrown (on the PC that judges it).
        public event Action<Component, Vector3> Flung;

        public int LooseLane(int gap) { Ready(); return loose[gap]; }
        public bool Swung(int gap, int lane) { Ready(); return swung[gap * 2 + lane]; }
        public bool Crossed(int gap, int lane) { Ready(); return crossed[gap * 2 + lane]; }

        public void Configure(Transform[] roastPivots, Collider[] roastColliders, Renderer[] roastSkins, Material brownedMaterial, Material bastedMaterial)
        {
            spits = roastPivots;
            meat = roastColliders;
            skins = roastSkins;
            browned = brownedMaterial;
            basted = bastedMaterial;
        }

        void Awake() => Ready();

        void Ready()
        {
            if (loose != null && loose.Length == Gaps) return;
            loose = new int[Gaps];
            swung = new bool[Gaps * 2];
            crossed = new bool[Gaps * 2];
            turns = new int[Gaps * 2];
            onSince = new float[Gaps * 2];
            swungAt = new float[Gaps * 2];
            Draw(1);
            Clear();
        }

        // The loose lane of each rack from a seed.
        public void Draw(int seed)
        {
            Ready();
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int gap = 0; gap < Gaps; gap++) loose[gap] = (int)(rng.NextUInt() & 1u);
        }

        void Clear()
        {
            for (int k = 0; k < Gaps * 2; k++)
            {
                swung[k] = crossed[k] = false;
                turns[k] = 0;
                onSince[k] = -1f;
                swungAt[k] = float.NegativeInfinity;
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            Draw(section.Seed);
            Clear();
            Swings = Thrown = 0;
        }

        // ------------------------------------------------------------------ who stands on a roast

        // Characters whose feet are on the roast of `lane` in rack `gap`, within x0 .. x1 along it (the kitchen frame;
        // this object sits at the kitchen's origin).
        int On(int gap, int lane, float x0, float x1, List<ILaunchable> who)
        {
            float z = T.RoastLaneZ[lane], top = T.RoastTop;
            Vector3 centre = new Vector3((x0 + x1) * .5f, top + .9f, z), half = new Vector3((x1 - x0) * .5f + .2f, 1.1f, T.RoastD * .5f + .1f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore), count = 0;
            seen.Clear();
            for (int i = 0; i < n; i++)
            {
                var one = near[i].GetComponentInParent<ILaunchable>();
                if (one == null || !seen.Add(one)) continue;
                Vector3 local = transform.InverseTransformPoint(one.LaunchFrom);
                if (local.x < x0 || local.x > x1 || Mathf.Abs(local.z - z) > T.RoastD * .5f) continue;
                if (local.y < top - .3f || local.y > top + .6f) continue;
                count++;
                who?.Add(one);
            }
            return count;
        }

        readonly List<ILaunchable> riders = new List<ILaunchable>();

        void FixedUpdate()
        {
            Ready();
            float now = Time.time;
            for (int k = 0; k < Gaps * 2 && k < meat.Length; k++)
            {
                bool there = now - swungAt[k] >= T.RoastGone;
                if (meat[k] != null && meat[k].enabled != there) meat[k].enabled = there;
            }
            if (!ObstacleClock.Authority) return;
            for (int gap = 0; gap < Gaps; gap++)
            {
                float mid = T.RoastX(gap);
                int bad = loose[gap], good = 1 - bad, kb = gap * 2 + bad, kg = gap * 2 + good;
                // Crossed: someone on the good roast's west end (the last 1.5 m before the next mantel piece).
                if (!crossed[kg] && On(gap, good, mid - T.RoastL * .5f, mid - T.RoastL * .5f + T.RoastEnd, null) > 0) crossed[kg] = true;
                if (now - swungAt[kb] < T.RoastGone) continue;
                riders.Clear();
                if (On(gap, bad, mid - T.RoastMid, mid + T.RoastMid, riders) == 0) { onSince[kb] = -1f; continue; }
                if (onSince[kb] < 0f) { onSince[kb] = now; continue; }
                if (now - onSince[kb] < T.RoastSettle) continue;
                swung[kb] = true;
                turns[kb]++;
                swungAt[kb] = now;
                onSince[kb] = -1f;
                Swings++;
                if (kb < meat.Length && meat[kb] != null) meat[kb].enabled = false;
                // R1097 12-17: rolled off to the left (south) onto the cooks' floor, not dropped through into the smoke.
                Vector3 push = transform.TransformDirection(new Vector3(0f, T.RoastThrow[bad].x, -T.RoastThrow[bad].y));
                foreach (var one in riders)
                {
                    Dropped?.Invoke(one.LaunchFrom);
                    if (one is Component c) Flung?.Invoke(c, one.LaunchFrom);
                    var hits = (one as Component)?.GetComponentInParent<IHitReceiver>();
                    if (hits == null) continue;
                    hits.ApplyHit(push, T.RoastThrowDown, 0f, true);
                    Thrown++;
                }
            }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 4;

        public void WriteNet(ref NetBlock block)
        {
            Ready();
            int bits = 0;
            for (int k = 0; k < Gaps * 2; k++)
            {
                if (swung[k]) bits |= 1 << k;
                if (crossed[k]) bits |= 1 << (10 + k);
                if ((turns[k] & 1) != 0) bits |= 1 << (20 + k);
            }
            block.U8(bits & 255);
            block.U8((bits >> 8) & 255);
            block.U8((bits >> 16) & 255);
            block.U8((bits >> 24) & 255);
        }

        // Not the host: the host's roasts, for the pictures (a new round there clears them here). A roast seen swung again (its
        // first swing, or its count's oddness changed) swings now.
        // R1194: the first word a PC hears (one that comes late) only says how they stand - what swung before it came is not
        // swung, nor heard, again.
        public void ReadNet(ref NetBlock block)
        {
            Ready();
            bool first = !told;
            told = true;
            if (first) PutAsTheyStand++;
            int b0 = block.ReadU8();
            int b1 = block.ReadU8();
            int b2 = block.ReadU8();
            int b3 = block.ReadU8();
            int bits = b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
            for (int k = 0; k < Gaps * 2; k++)
            {
                bool s = (bits & (1 << k)) != 0, odd = (bits & (1 << (20 + k))) != 0;
                if (!s) { turns[k] = 0; swungAt[k] = float.NegativeInfinity; }
                else if (first) { turns[k] = odd ? 1 : 2; swungAt[k] = float.NegativeInfinity; }
                else if (turns[k] == 0 || ((turns[k] & 1) != 0) != odd) { turns[k]++; swungAt[k] = Time.time; }
                swung[k] = s;
                crossed[k] = (bits & (1 << (10 + k))) != 0;
            }
        }

        // ------------------------------------------------------------------ pictures

        void LateUpdate() => PosePicture(Time.time);

        // The roasts as they stand (`time` on the clock the swings were counted on): a swung one turns over (0.4 s) and hangs
        // pale side up - a later swing is a whole turn, back to pale side up; a crossed good one shines.
        public void PosePicture(double time)
        {
            Ready();
            for (int k = 0; k < Gaps * 2; k++)
            {
                float angle = 0f;
                if (swung[k] && turns[k] > 0)
                {
                    float ago = (float)time - swungAt[k], to = 180f + 360f * (turns[k] - 1), from = turns[k] == 1 ? 0f : to - 360f;
                    angle = float.IsInfinity(ago) || ago >= T.RoastFlip ? to : Mathf.Lerp(from, to, T.Ease(ago / T.RoastFlip));
                }
                // R1097 12-17: negative about +x - the top rolls south (left, walking west), the way its rider is thrown.
                if (k < spits.Length && spits[k] != null) spits[k].localRotation = Quaternion.Euler(-(angle % 360f), 0f, 0f);
                var m = crossed[k] ? basted : browned;
                if (k < skins.Length && skins[k] != null && m != null) skins[k].sharedMaterial = m;
            }
        }

        // Edit mode only (the validation's pictures): a rack as if it had been tried - its loose roast swung `ago` seconds
        // before `time`, its good one crossed.
        public void PretendForPicture(int gap, bool swing, bool cross, float ago, double time)
        {
            if (Application.isPlaying && !Application.isEditor) return;   // R1097 12-17: the play shots use it too
            Ready();
            int bad = gap * 2 + loose[gap], good = gap * 2 + 1 - loose[gap];
            swung[bad] = swing;
            turns[bad] = swing ? 1 : 0;
            swungAt[bad] = swing ? (float)time - ago : float.NegativeInfinity;
            crossed[good] = cross;
        }
    }
}
