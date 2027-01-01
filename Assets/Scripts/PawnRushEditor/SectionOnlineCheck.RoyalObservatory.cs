using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // The royal observatory (R711): a pawn where the next meteor lands, one on a folding petal, one on a planet that goes round,
    // one on the rolling planet, one on the globe's floor in the flare, one on a star gear, one between the iris's leaves, one
    // after the focus beam's spot and one that stands on the telescope cover's star pads in turn (R1233).
    public static partial class SectionOnlineCheck
    {
        static Plan RoyalObservatory()
        {
            MeteorShower[] showers = null; StarPetal[] petals = null; RollingPlanet ball = null; SolarFlare flare = null; IrisLeaf[] leaves = null; FocusBeam[] beams = null;
            ObstacleMotion[] motions = null; TelescopeCover cover = null; RoyalObservatoryVfxBeamHit[] strikes = null;
            Vector3 Here(Vector3 world) => frame.InverseTransformPoint(world);

            // put back every so often, or as soon as it has fallen a few metres
            Runner At(string who, float every, Func<float, Vector3> where) => new Runner
            {
                name = who,
                does = (r, t) => { if (r.step != 0 && t - r.at < every && r.Feet.y > r.from.y - 4f) return; r.step = 1; r.at = t; r.from = where(t); Put(r, r.from, r.facing); },
            };
            // the next meteor of the first shower that is a second away or more
            Vector3 Falls(float _)
            {
                var shower = showers[0]; double now = ObstacleClock.Now;
                long n = Math.Max(0L, (long)Math.Floor((now - shower.StartClock) / shower.Interval));
                while (shower.At(n).Time < now + .6) n++;
                return Floor(Here(shower.transform.TransformPoint(shower.Point(shower.At(n))) + Vector3.right * .3f), 1.5f);
            }
            var under = At("under a meteor", 2.3f, Falls);
            var petal = At("on a petal", 5.4f, _ => Floor(Here(petals[0].transform.TransformPoint(new Vector3(0f, 0f, 1.6f))), 1.5f));
            Collider Deck(string root, string part) => motions.First(m => m.name.StartsWith(root)).GetComponentsInChildren<Collider>().Where(c => c.name.StartsWith(part)).DefaultIfEmpty(motions.First(m => m.name.StartsWith(root)).GetComponentInChildren<Collider>()).First();
            var orbit = At("on a planet's deck", 60f, _ => Floor(Here(Deck("Device_OrbitRing", "Planet deck").bounds.center), 1.5f));
            var gear = At("on a star gear", 60f, _ => Floor(Here(Deck("Device_StarGear", "Rim").bounds.center), 1.5f));
            var roll = At("on the rolling planet", 4f, _ => Here(ball.transform.position) + Vector3.up * (ball.Radius + .08f));
            var burned = At("in the flare", 5f, _ => Floor(Here(flare.transform.TransformPoint(new Vector3(5f, 0f, 3f))), 2f));
            var squeezed = At("in the iris", 3.1f, _ => Floor(Iris(), 1f));
            Vector3 Iris() { var west = leaves[0]; var east = leaves.First(l => l != west && l.transform.parent == west.transform.parent); return Here((west.transform.position + east.transform.position) * .5f + Vector3.up * .3f); }
            var lit = At("in the beam", 6f, _ => Floor(Here(beams[0].transform.TransformPoint(beams[0].SpotAt(ObstacleClock.Now))), 2f));
            lit.command = (r, t) => { var way = Vector3.ProjectOnPlane(Here(beams[0].transform.TransformPoint(beams[0].SpotAt(ObstacleClock.Now))) - r.Feet, Vector3.up); return way.magnitude < .3f ? default : Go(way.normalized); };

            // seven pads at 4.5 s each: every one read, the false ones throwing it, and the cover open before the end
            Vector3 Star(float t) => Floor(Here(cover.PadAt(Mathf.FloorToInt(t / 4.5f) % cover.Count)), 1.5f);
            var stars = At("on the star pads", 4.5f, Star);

            // A limb pulled out of its joint on the host cannot be told to a client (a snapshot is the hips' place and every part's turn). So the
            // pawn in the iris is also held against the host's own pose put together from those turns, the way a client draws it: what is left
            // then is what the network and the drawing are off by. Said once, not checked.
            var told = new List<(double clock, Vector3[] own, Vector3[] put, bool snap)>(); bool toldSaid = false; int toldFrames = 0;
            float drawnOff = 0f, ownOff = 0f, thenOff = 0f; string drawnSaid = "", ownSaid = "";
            Vector3[] PutTogether(Runner r)
            {
                var parent = (int[])pawnType.GetField("ParentOf", Every).GetValue(null); var offset = (Vector3[])pawnType.GetField("jointOffset", Every).GetValue(r.pawn);
                var at = new Vector3[r.parts.Length]; at[0] = r.parts[0].transform.position;
                for (int i = 1; i < at.Length; i++) at[i] = at[parent[i]] + r.parts[parent[i]].transform.rotation * offset[i];
                return at;
            }
            void Told(float t)
            {
                if (toldSaid) return;
                double now = ObstacleClock.Now;
                var own = squeezed.parts.Select(p => p.transform.position).ToArray();
                if (ObstacleClock.Authority) { told.Add((now, own, PutTogether(squeezed), squeezed.snaps > 0)); return; }
                int n = told.FindIndex(one => one.clock >= now);
                if (n < 3 || n + 3 >= told.Count || told.Skip(n - 3).Take(7).Any(one => one.snap)) return;
                if (n % 8 == 5 || (n - 1) % 8 == 5) return;          // (a snapshot between the two never came: drawn over a longer way)
                var a = told[n - 1]; var b = told[n]; float u = (float)((now - a.clock) / (b.clock - a.clock));
                toldFrames++;
                for (int j = 0; j < own.Length; j++)
                {
                    float put = Vector3.Distance(own[j], Vector3.Lerp(a.put[j], b.put[j], u)), real = Vector3.Distance(own[j], Vector3.Lerp(a.own[j], b.own[j], u));
                    if (put > drawnOff) { drawnOff = put; drawnSaid = squeezed.parts[j].name + " at " + F(t) + " s"; }
                    if (real > ownOff) { ownOff = real; thenOff = put; ownSaid = squeezed.parts[j].name + " at " + F(t) + " s"; }
                }
            }

            return Jointed(new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Late_3-2_RoyalObservatory.prefab", seconds = 44f,
                runners = new List<Runner> { under, petal, orbit, gear, roll, burned, squeezed, lit, stars },
                ready = s =>
                {
                    foreach (var (r, at) in new (Runner, Func<Vector3>)[] { (under, () => Falls(0f)), (petal, () => Floor(Here(petals[0].transform.TransformPoint(new Vector3(0f, 0f, 1.6f))), 1.5f)),
                        (orbit, () => Floor(Here(Deck("Device_OrbitRing", "Planet deck").bounds.center), 1.5f)), (gear, () => Floor(Here(Deck("Device_StarGear", "Rim").bounds.center), 1.5f)),
                        (roll, () => Here(ball.transform.position) + Vector3.up * (ball.Radius + .08f)), (burned, () => Floor(Here(flare.transform.TransformPoint(new Vector3(5f, 0f, 3f))), 2f)),
                        (squeezed, () => Floor(Iris(), 1f)), (lit, () => Floor(Here(beams[0].transform.TransformPoint(beams[0].SpotAt(ObstacleClock.Now))), 2f)), (stars, () => Star(0f)) }) r.from = at();
                    Log("      pawns " + string.Join(", ", runners.Select(r => r.name + " " + F(r.from))));
                },
                watch = s =>
                {
                    SameRound(s); GivenBackAtOnce();
                    showers = s.GetComponentsInChildren<MeteorShower>(); petals = s.GetComponentsInChildren<StarPetal>(); ball = s.GetComponentInChildren<RollingPlanet>(); flare = s.GetComponentInChildren<SolarFlare>();
                    leaves = s.GetComponentsInChildren<IrisLeaf>(); beams = s.GetComponentsInChildren<FocusBeam>(); motions = s.GetComponentsInChildren<ObstacleMotion>();
                    cover = s.GetComponentInChildren<TelescopeCover>();
                    strikes = null;
                    var list = new List<Watch>();
                    for (int i = 0; i < showers.Length; i++)
                    {
                        var shower = showers[i];
                        list.Add(new Watch { name = "meteor shower " + (i + 1), state = () => { long n = (long)Math.Floor((ObstacleClock.Now - shower.StartClock) / shower.Interval); return double.IsNaN(shower.StartClock) || n < 0 ? "-" : n + " on line " + shower.At(n).Line + " at " + F(shower.At(n).Along); } });
                    }
                    list.Add(new Watch { name = "the flare", state = () => flare.Burning(ObstacleClock.Now) ? "burns" : flare.Warning(ObstacleClock.Now) ? "warns" : "calm" });
                    for (int i = 0; i < flare.PlanetCount; i++)
                    {
                        int k = i;
                        list.Add(new Watch { name = "the shelter of planet " + (i + 1), state = () => "", grip = () => flare.ShadowEllipse(k, out var centre, out _, out _, out _) ? new Vector3(centre.x, 0f, centre.y) : Vector3.zero, holds = () => true });
                    }
                    for (int i = 0; i < beams.Length; i++) { var beam = beams[i]; list.Add(new Watch { name = "the beam's spot " + (i + 1), state = () => "", grip = () => beam.SpotAt(ObstacleClock.Now), holds = () => true }); }
                    list.Add(new Watch { name = "the telescope's cover", state = () => string.Concat(Enumerable.Range(0, cover.Count).Select(i => cover.Lit(i) ? "*" : cover.IsRead(i) ? "x" : i == cover.Reading ? "?" : ".")) + (cover.Open ? " open" : " shut") + (cover.Blocks ? ", holds" : "") });
                    return list;
                },
                eachFrame = (s, t) => Told(t),
                judged = s =>
                {
                    if (!toldSaid && toldFrames > 0)
                    {
                        toldSaid = true;
                        Log("      in the iris, " + toldFrames + " frames with every snapshot there: farthest from the host's own limb " + F(ownOff * 100f) + " cm (" + ownSaid + "), and there " + F(thenOff * 100f)
                            + " cm from the host's pose put together from its turns; from that pose never more than " + F(drawnOff * 100f) + " cm (" + drawnSaid + ")");
                    }
                    return new Dictionary<string, int> { ["the flare threw"] = s.GetComponentsInChildren<SolarFlare>().Sum(k => k.Burned), ["the beams threw"] = s.GetComponentsInChildren<FocusBeam>().Sum(k => k.Thrown), ["the cover's false stars threw"] = cover.Thrown,
                        ["the meteors hit"] = s.GetComponentsInChildren<MeteorShower>().Sum(k => k.Hits) };
                },
                pictures = s => new Dictionary<string, float> { ["meteors landed"] = s.GetComponentsInChildren<MeteorShower>().Sum(k => k.Landed), ["pawns seen struck by a beam"] = s.GetComponentsInChildren<RoyalObservatoryVfxBeamHit>().Sum(k => k.Shown) },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= 1f,
                // a petal down, the flare's burn, the iris shut, a pawn in the beam
                takeovers = new[] { 2.2f, 7.9f, 14.6f, 21.3f, 33.7f },
            });
        }
    }
}
