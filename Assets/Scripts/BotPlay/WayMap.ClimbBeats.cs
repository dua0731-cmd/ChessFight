using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using CT = ChessFight.PawnRush.RoyalClockTowerTimes;
using PG = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // Climbs that go at some moments only (a Beat on the climb link, as a rope's or a spring's: the plan starts the climb
    // when the beat comes, the pilot times it - WayPilot.StartLink, Timed):
    // - the clock tower's louvres (LouvreWindow): held only while open (5 s of 8, from the clock's 0); whoever is still on
    //   them when they shut is pushed off - so a climb starts early enough in an open spell to be over the sill before it ends.
    // - the portrait gallery's keepers' eye at the ladder to the bridge (EyeHoles' last zone, round the climbers' bodies):
    //   a body moving in it while the eye's beams are lit is caught and carried down - so the body passes the zone between two
    //   lit spells.
    // Each is found by where the climb goes (its foot and top round the device's own box). Logged in the map's build text.
    public sealed partial class WayMap
    {
        void TimedClimbs()
        {
            int louvres = 0, eyes = 0;
            foreach (var window in Object.FindObjectsByType<LouvreWindow>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                NoClimbSurface mark;
                try { mark = WayDangers.Read<NoClimbSurface>(window, "shutMark"); }
                catch (System.Exception) { continue; }
                var face = mark != null ? mark.GetComponent<Collider>() : null;
                if (face == null) continue;
                var box = face.bounds;
                box.Expand(new Vector3(1.6f, 0f, 1.6f));
                for (int l = 0; l < L; l++)
                {
                    if ((How)LHow[l] != How.Climb || beats.ContainsKey(l)) continue;
                    Vector3 a = P[LA[l]], b = P[LB[l]], mid = (a + b) * .5f;
                    if (mid.x < box.min.x || mid.x > box.max.x || mid.z < box.min.z || mid.z > box.max.z) continue;
                    if (a.y > box.center.y || b.y < box.center.y) continue;
                    float window2 = CT.LouvreOpen - ClimbSeconds(b.y - a.y) - .5f;
                    if (window2 < .2f) window2 = .2f;
                    beats[l] = new Beat { Take = .15, Cycle = CT.LouvreOpen + CT.LouvreShut, Window = window2, Lead = .3f };
                    louvres++;
                }
            }
            foreach (var holes in Object.FindObjectsByType<EyeHoles>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                for (int i = 0; i < holes.Count && i < PG.EyeZ.Length; i++)
                {
                    var tr = holes.transform;
                    Vector3 c = holes.ZoneCentre(i), hs = holes.ZoneSize(i) * .5f;
                    for (int l = 0; l < L; l++)
                    {
                        if ((How)LHow[l] != How.Climb || beats.ContainsKey(l)) continue;
                        Vector3 a = tr.InverseTransformPoint(P[LA[l]]), b = tr.InverseTransformPoint(P[LB[l]]);
                        Vector3 mid = (a + b) * .5f - c;
                        if (Mathf.Abs(mid.x) > hs.x + .5f || Mathf.Abs(mid.z) > hs.z + 1f) continue;
                        if (b.y < c.y - hs.y || a.y > c.y + hs.y) continue;
                        // (the hips, 0.26 m over the feet, in the zone from this far up the climb till it is over and off)
                        float enter = .25f + Mathf.Max(0f, c.y - hs.y - .26f - a.y - .35f) / ClimbPace, leave = ClimbSeconds(b.y - a.y) + .4f;
                        float lit0 = PG.EyeAt[i] + PG.EyeWarn, lit1 = lit0 + PG.EyeLit;
                        float from = lit1 - enter + .1f, until = lit0 + PG.EyeCycle - leave - .1f;
                        if (until - from < .2f) continue;
                        beats[l] = new Beat { Take = from, Cycle = PG.EyeCycle, Window = until - from, Lead = .3f };
                        eyes++;
                    }
                }
            }
            int racks = RackClimbs();
            if (louvres + eyes + racks > 0) BuildText += $" timed_climbs={louvres}/{eyes}/{racks}";
        }

        // The portrait gallery's climbing rack (HangingRack, no gate): a mesh slid out against the step's face 8 s of 14, the
        // only way up from the picture store. A mover's face makes no static climb (WayMap.Climb looks at the course's own
        // walls), so its climbs are made here, from the store's floor in front of it to the floor over the step, a few across
        // the passage, each going while the panel stays out for all of it.
        int RackClimbs()
        {
            int made = 0;
            foreach (var rack in Object.FindObjectsByType<HangingRack>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (rack.Gate >= 0) continue;
                Transform frame;
                float floorY, x0, x1, phase;
                try
                {
                    frame = WayDangers.Read<Transform>(rack, "frame");
                    floorY = WayDangers.Read<float>(rack, "floorY");
                    x0 = WayDangers.Read<float>(rack, "passX0");
                    x1 = WayDangers.Read<float>(rack, "passX1");
                    phase = WayDangers.PhaseOf(rack);
                }
                catch (System.Exception) { continue; }
                var mesh = rack.GetComponentInChildren<BoxCollider>();
                if (frame == null || mesh == null) continue;
                float tall = mesh.size.y * Mathf.Abs(mesh.transform.lossyScale.y);
                float z = frame.InverseTransformPoint(rack.transform.position).z;
                for (float x = x0 + .9f; x <= x1 - .7f; x += 1f)
                {
                    // (from 1 m before it: 0.5 m before, the panel sliding across knocked the waiting down every turn - 12-19 s9:
                    // 13 rescues at its foot, not one climb; the climb walks the rest of the way in)
                    int foot = NodeNear(frame.TransformPoint(new Vector3(x, floorY, z - 1f)), .5f, .5f);
                    int top = NodeNear(frame.TransformPoint(new Vector3(x, floorY + tall, z + .75f)), .6f, .5f);
                    if (foot < 0 || top < 0 || Shut[foot] || Shut[top]) continue;
                    float rise = P[top].y - P[foot].y, secs = ClimbSeconds(rise);
                    if (rise < ClimbLeast || rise > ClimbMost) continue;
                    float window = PG.ClimbOut - secs - .6f;
                    if (window < .2f) continue;
                    int l = AddLink(foot, top, How.Climb, secs, 0f, secs + 1f);
                    beats[l] = new Beat { Take = .1 - phase, Cycle = PG.ClimbCycle, Window = window, Lead = .3f };
                    made++;
                }
            }
            return made;
        }
    }
}
