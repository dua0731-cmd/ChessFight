using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-27, sign 6: the ice house's avalanche (the list's B1, C51 - C56), and sign 7: the slide tower (C57). Each lane on
    // the clock (T.SlideSince), from its own middle, so the ear tells which of the two is about to go:
    //   B1   the packed snow splits, then the timbers groan louder and louder until it goes, SlideWarn before.
    //   C51  the slide, going down with its front.   C52  it breaks round the log wedge.   C53  it pours over the roof's edge.
    //   C54  the mass goes into the pond - low and wide, no splash (a pawn's own splash is the pool's).   C56  the last lumps roll down.
    //   C55  it takes a pawn along: judged where the pawns are simulated (RoofAvalanche), heard on every PC.
    //   C57  the tower's boards creak as someone comes up over the lattice, and every few metres they walk.
    public sealed partial class RoyalIcePondSound
    {
        public const int HitSlide = 133;           // CourseHitSound's kinds (RoofAvalanche gives it)
        const float PourAtS = 1.35f, FallAtS = 2.35f;

        sealed class Treader { public Vector3 was; public float at, left; public bool seen; }

        readonly Dictionary<ICharacterDriver, Treader> treaders = new Dictionary<ICharacterDriver, Treader>();
        Vector3 wedge;
        float treadAt;

        void FindSlide()
        {
            wedge = T.P(52f, T.VaultA0 + T.Deg((T.SlideS1[0] + T.SlideS0[1]) * .5f), T.VaultY + 1f);
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.name == "IP avalanche wedge") { sum += frame.InverseTransformPoint(r.transform.position); n++; }
            if (n > 0) wedge = sum / n;
        }

        // In lane `lane` (`share` 0 .. 1 across it), r metres out, y up.
        Vector3 InLane(int lane, float share, float r, float y) =>
            frame.TransformPoint(T.P(r, T.VaultA0 + T.Deg(Mathf.Lerp(T.SlideS0[lane], T.SlideS1[lane], share)), y));

        void Avalanche(double now, bool ticks)
        {
            if (!ticks) return;
            for (int k = 0; k < T.SlideShift.Length; k++)
            {
                int lane = k;
                bool At(float s) => Beat(now, T.SlideCycle, T.SlideShift[lane] + s);
                if (At(-T.SlideWarn))
                {
                    var snow = InLane(lane, .5f, 50f, T.VaultY + .4f);
                    Play("IpSlideCrack", snow, 6f, 34f);
                    Play("IpSlideWarn", snow, 6f, 34f);
                }
                if (At(0f)) Carry(Play("IpSlideRun", InLane(lane, .5f, 50f, T.VaultY + .4f), 7f, 40f), () =>
                    InLane(lane, .5f, Mathf.Max(T.StripR0, T.SlideToeR(T.SlideSince(ObstacleClock.Now, lane))), T.VaultY + .4f));
                if (At(.6f)) Play(Take("IpSlideWedge", 2), frame.TransformPoint(wedge), 4f, 16f, 1f, Random.Range(.94f, 1.04f));
                if (At(1.3f)) Play(Take("IpSlideWedge", 2), frame.TransformPoint(wedge), 4f, 16f, .75f, Random.Range(.88f, .98f));
                if (At(PourAtS)) Play("IpSlidePour", InLane(lane, .5f, T.StripR0 - .8f, 3.5f), 6f, 30f);
                if (At(FallAtS)) Play("IpSlideSplash", InLane(lane, .5f, 38f, T.WaterY), 6f, 36f, 1f, Random.Range(.94f, 1.02f));
                if (At(T.SlideOver + .5f))
                {
                    float s = 0f, share = Random.Range(.15f, .85f);
                    for (int n = 0; n < 4; n++)      // one lump: slower and softer, down to the edge
                    {
                        After(s, Take("IpSlideSettle", 4), InLane(lane, share, 49f - 1.6f * n, T.VaultY), 4f, 16f, 1f - .2f * n, Random.Range(.9f, 1.08f));
                        s += .26f + .14f * n + Random.Range(0f, .08f);
                    }
                }
            }
        }

        void Tower()
        {
            if (Time.time < treadAt) return;
            treadAt = Time.time + LookEvery;
            foreach (var t in treaders.Values) t.seen = false;
            var middle = frame.TransformPoint(new Vector3((T.TowerX0 + T.TowerX1) * .5f, T.DeckY + .8f, (T.TowerZ0 + T.TowerZ1) * .5f));
            foreach (var who in IcePondReach.Drivers(middle, new Vector3((T.TowerX1 - T.TowerX0) * .5f, .9f, (T.TowerZ1 - T.TowerZ0) * .5f), frame.rotation))
            {
                var feet = IcePondReach.Feet(who);
                if (frame.InverseTransformPoint(feet).y < T.DeckY - .4f) continue;     // still on the lattice
                if (!treaders.TryGetValue(who, out var t))
                {
                    treaders[who] = t = new Treader { was = feet, left = Random.Range(3.5f, 6f) };
                    Creak(feet, 1f);
                }
                t.seen = true;
                float went = new Vector2(feet.x - t.was.x, feet.z - t.was.z).magnitude;
                t.was = feet;
                if (went > 3f || went < .1f) continue;
                t.left -= went;
                if (t.left > 0f) continue;
                t.left = Random.Range(3.5f, 7f);
                Creak(feet, Random.Range(.55f, .85f));
            }
            left.Clear();
            foreach (var kv in treaders) if (!kv.Value.seen) left.Add(kv.Key);
            foreach (var g in left) treaders.Remove(g);
        }

        void Creak(Vector3 at, float gain) => Play(Take("IpTowerCreak", 3), at, 6f, 14f, gain, Random.Range(.92f, 1.06f));
    }
}
