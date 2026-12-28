using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-28, signs 3 and 4: the three kangaroos over the ha-ha (the list's B4, C37 - C48) and the two giraffes (B5, C49 -
    // C58). Both go by the clock alone: a hop is its stance's own times (KangarooTable), a bite, a chew and the neck are the
    // giraffe's cycle's.
    public sealed partial class RoyalMenagerieSound
    {
        const float BigLeap = 4f;
        // s after (before) the leap's stance ends at which a hind foot comes down in the tell, and which (rm_roo_motion.py `beats`)
        static readonly float[][] StampAt = { new[] { -.467f, -.283f }, new[] { -.5f, -.35f, -.2f }, new[] { -.433f, -.233f } };
        static readonly float[] NeckHz = { 1.3f, 1.12f };

        sealed class Kangaroo { public PouchKangaroo device; public float was = -1f, sniffIn = 2f; public bool rode, carries; public Vector3 rider; }
        sealed class Giraffe { public GiraffeMotion motion; public float was = -1f, bite = -1f, chewIn, tailIn = 4f; public bool slid; }

        readonly List<Kangaroo> kangaroos = new List<Kangaroo>();
        readonly List<Vector3> kangarooAt = new List<Vector3>();
        readonly List<Giraffe> giraffes = new List<Giraffe>();

        void FindPens()
        {
            if (kangaroos.Count == 0) foreach (var d in frame.GetComponentsInChildren<PouchKangaroo>(true)) kangaroos.Add(new Kangaroo { device = d });
            if (giraffes.Count == 0) foreach (var m in frame.GetComponentsInChildren<GiraffeMotion>(true)) giraffes.Add(new Giraffe { motion = m });
        }

        // ------------------------------------------------------------------ ③ the kangaroos

        void Kangaroos(bool ticks, float dt)
        {
            kangarooAt.Clear();
            foreach (var k in kangaroos) kangarooAt.Add(k.device.transform.position + Vector3.up);
            for (int i = 0; i < kangaroos.Count; i++)
            {
                var k = kangaroos[i];
                var d = k.device;
                int n = d.Index;
                float u = T.RooPhase(n, d.Clock), was = k.was;
                k.was = u;
                bool rides = !Gone(d.Rider);
                if (rides) k.rider = Chest(d.Rider, k.rider);
                if (!ticks || was < 0f) { k.rode = rides; continue; }
                bool wraps = u < was - T.RooCycle * .5f;
                bool P(float at) => wraps ? was < at || u >= at : was < at && u >= at;
                bool near = Among(kangarooAt[i], kangarooAt, 2);
                Vector3 Pouch() { d.PouchAt(d.Clock, out var at, out _); return d.transform.parent.TransformPoint(at); }
                Vector3 Body() => d.transform.position + Vector3.up;
                Vector3 Rider() { if (!Gone(d.Rider)) k.rider = Chest(d.Rider, k.rider); return k.rider; }
                if (rides && !k.rode) Play(Take("RmPouchIn", 2), Pouch(), 5f, 18f);                                         // C41
                k.rode = rides;
                if (P(T.RooShut)) { k.carries = rides; Ride("RmPouchShut", Pouch, 4f, 14f, rides ? 1f : .7f); }              // C42
                var s = KangarooTable.Stances[n];
                var home = d.transform.parent;
                float leaps = s[1].Off;
                foreach (float before1 in StampAt[n])
                    if (P(leaps + before1)) Play(Take("RmRooStamp", 3), home.TransformPoint(s[1].At + T.Ahead(s[1].Yaw + 90f) * Random.Range(-.25f, .25f)), 5f, 24f);   // B4
                for (int j = 0; j < s.Length; j++)
                {
                    int next = (j + 1) % s.Length, last = (j + s.Length - 1) % s.Length;
                    Vector3 at = home.TransformPoint(s[j].At);
                    if (P(s[j].Off))
                    {
                        if (Far(s[j], s[next]))
                        {
                            Play(Take("RmRooLeap", 2), at, 6f, 28f);                                                         // C38
                            Ride("RmRooAir", Body, 4f, 16f, rides ? 1f : .7f);                                               // C39
                        }
                    }
                    if (!P(s[j].Land)) continue;
                    bool big = Far(s[last], s[j]);
                    if (big) Play(Take("RmRooLand", 3), at, 6f, 28f);                                                        // C40
                    else if (near) Play(Take("RmRooHop", 3), at, 4f, 18f, 1f, Random.Range(.96f, 1.05f));                    // C37
                    if (rides) Ride(Take("RmPouchRide", 2), Pouch, 3f, 10f, big ? 1f : .7f);                                 // C43
                    if (near && (j == 1 || big)) After(.28f, Take("RmRooTail", 2), () => d.transform.position - d.transform.forward * 1.2f, 3f, 12f);   // C48
                }
                if (P(T.RooPourAt(n)) && k.carries) Ride("RmPouchPour", Pouch, 5f, 18f);                                     // C44
                if (P(T.RooDownAt(n) + T.RooRoll) && k.carries) { k.carries = false; Ride("RmPouchRoll", Rider, 4f, 14f); }   // C45
                if (near && u > .5f && u < 1.9f && (k.sniffIn -= dt) <= 0f)
                {
                    k.sniffIn = Random.Range(1.2f, 3.2f);
                    Ride(Take("RmRooSniff", 3), () => d.transform.position + Vector3.up * 2.1f, 3f, 12f, Random.Range(.7f, 1f));   // C47
                }
            }
        }

        static bool Far(KangarooTable.Stance a, KangarooTable.Stance b) => (a.At - b.At).sqrMagnitude > BigLeap * BigLeap;

        // ------------------------------------------------------------------ ④ the giraffes

        void Giraffes(bool ticks, float dt)
        {
            foreach (var g in giraffes)
            {
                var m = g.motion;
                if (m == null || !m.Live) { g.was = -1f; continue; }
                int n = m.Index;
                float u = m.Phase, was = g.was;
                g.was = u;
                var pose = m.Pose;
                float bite = pose != null ? T.GirBiteAge(n, u, pose.Cycle) : -1f, bitten = g.bite;
                g.bite = bite;
                if (!ticks || was < 0f) continue;
                bool wraps = u < was - T.GirCycle * .5f;
                bool P(float at) => wraps ? was < at || u >= at : was < at && u >= at;
                Vector3 Head() => m.Head != null ? m.Head.position : World(T.GirPlace(n, new Vector3(0f, 6f, 3f)));
                Vector3 Neck() => Vector3.Lerp(World(T.GirPlace(n, new Vector3(0f, 5.4f, .6f))), Head(), .5f);
                float up = T.GirDown, high = up + T.GirRise, low = high + T.GirUp;
                if (P(up - T.GirWarn)) Ride("RmGiraffeWarn", Head, 6f, 26f);                                                // B5
                if (P(up)) Ride("RmNeckRise", Neck, 6f, 28f);                                                               // C49
                if (P(up + .06f)) Ride(Take("RmBranchTear", 2), () => m.MouthTip, 4f, 20f);                                  // C53
                if (P(low)) Ride("RmNeckLower", Neck, 6f, 28f);                                                             // C50
                if (P(0f)) Play(Take("RmNeckRest", 2), Head(), 5f, 20f);                                                    // C51
                if (bitten >= 0f && bitten < .38f && bite >= .38f && bite < 1f) Play(Take("RmLeafBite", 3), m.MouthTip, 4f, 16f);   // C52
                if (pose != null && pose.Chew > .5f && u > high && (g.chewIn -= dt) <= 0f)                                  // C54: every other chew, a clip has two
                {
                    g.chewIn = 2f / NeckHz[Mathf.Clamp(n, 0, NeckHz.Length - 1)];
                    Ride(Take("RmGiraffeChew", 3), () => m.MouthTip, 4f, 16f, Random.Range(.8f, 1f));
                }
                if (P(high + 1.9f)) Ride(Take("RmGiraffeBreath", 2), Head, 3f, 14f);                                        // C55
                if (P(up + .45f) || P(low + .9f)) Play(Take("RmGiraffeHoof", 3), World(T.GirPlace(n, T.GirToeTipL)), 3f, 14f);   // C56
                if (P(up + 1.15f) || P(low + .4f)) Play(Take("RmGiraffeHoof", 3), World(T.GirPlace(n, T.GirToeTipR)), 3f, 14f);
                if ((g.tailIn -= dt) <= 0f)
                {
                    g.tailIn = Random.Range(4f, 9f);
                    Play(Take("RmGiraffeTail", 2), World(T.GirPlace(n, new Vector3(0f, 2.9f, -2f))), 3f, 12f);               // C57
                }
                // C58: whoever is still on it as it goes up slides
                if (u < up || u > high) g.slid = false;
                else if (!g.slid && u > up + .35f && Off(Neck()) < 20f)
                {
                    Vector3 from = World(T.GirPlace(n, new Vector3(0f, 5.4f, .6f))), way = Head() - from;
                    if (way.sqrMagnitude > .01f)
                        foreach (var one in MenagerieReach.Launchables(from + way * .5f + Vector3.up * .5f, new Vector3(.9f, .9f, way.magnitude * .5f + .5f), Quaternion.LookRotation(way)))
                        {
                            g.slid = true;
                            Ride("RmNeckSlide", () => Gone(one) ? Neck() : one.LaunchFrom, 4f, 16f);
                            break;
                        }
                }
            }
        }
    }
}
