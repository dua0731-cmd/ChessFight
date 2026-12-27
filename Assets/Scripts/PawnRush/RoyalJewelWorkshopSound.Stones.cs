using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 12-27, sign 5: the row of grindstones (C35 - C37). The ten turn all the time, so only the nearest to the ear are
    // heard: three stones dragging the trough's water round (C35), the belts of two of them (C36), and the scrape under the feet
    // of whoever stands on the nearest one that runs against them (C37). The two that run with the pawn turn a little higher.
    // A fall into a trough is Fell's (D2); the wet loft and the stones step with their own (A3, A5: MarkFloors).
    public sealed partial class RoyalJewelWorkshopSound
    {
        const int StonesHeard = 3, BeltsHeard = 2;
        // Whole up to StoneFull: the camera hangs some 7 m from the stone under the feet, and the first cut (2 .. 13 m) was half gone
        // there (12-27, "5번 숫돌 줄 사운드가 안들려").
        const float StoneSwap = .4f, StoneFull = 9f, StoneFar = 20f, BeltFar = 18f;
        readonly AudioSource[] wheels = new AudioSource[T.StoneN], belts = new AudioSource[T.StoneN];
        readonly float[] stoneAway = new float[T.StoneN];
        AudioSource carry;
        float feetIn;
        bool carried;

        static Vector3 StoneMiddle(int k) => new Vector3(T.StoneAt(k).x, B.GrindY + T.StoneOver - T.StoneD * .5f, T.StoneAt(k).y);

        void FindStones()
        {
            for (int k = 0; k < T.StoneN; k++)
            {
                Vector3 at = StoneMiddle(k);
                Vector2 w = T.StoneWay(k);
                wheels[k] = Loop("JwWheelTurn", frame.TransformPoint(at + Vector3.up * T.StoneD * .5f), StoneFull, StoneFar);
                belts[k] = Loop("JwBeltRun", frame.TransformPoint(new Vector3(at.x, B.GrindY + 1.6f, at.z) + Vector3.Cross(Vector3.up, new Vector3(w.x, 0f, w.y)) * JewelBelts.OnAxle), StoneFull, BeltFar);
                // no two in step
                if (wheels[k] != null) wheels[k].time = wheels[k].clip.length * ((k * 3) % T.StoneN) / T.StoneN;
                if (belts[k] != null) belts[k].time = belts[k].clip.length * ((k * 7) % T.StoneN) / T.StoneN;
            }
            carry = Loop("JwWheelCarry", frame.TransformPoint(StoneMiddle(0)), StoneFull, StoneFar);
        }

        void Stones(float dt)
        {
            if (dt < 1e-4f) return;
            Vector3 ear = frame.InverseTransformPoint(SectionSoundGate.EarOr(frame.position));
            int nearest = 0;
            for (int k = 0; k < T.StoneN; k++)
            {
                stoneAway[k] = (StoneMiddle(k) + Vector3.up * T.StoneD * .5f - ear).magnitude;
                if (stoneAway[k] < stoneAway[nearest]) nearest = k;
            }
            for (int k = 0; k < T.StoneN; k++)
            {
                int nearer = 0;
                for (int j = 0; j < T.StoneN; j++) if (stoneAway[j] < stoneAway[k] || (stoneAway[j] == stoneAway[k] && j < k)) nearer++;
                float pitch = (T.RunsWith(k) ? 1.12f : 1f) + (k % 3 - 1) * .03f;
                if (wheels[k] != null) Turn(wheels[k], "JwWheelTurn", wheels[k].transform.position, nearer < StonesHeard && stoneAway[k] < StoneFar ? 1f : 0f, pitch, dt, StoneSwap);
                if (belts[k] != null) Turn(belts[k], "JwBeltRun", belts[k].transform.position, nearer < BeltsHeard && stoneAway[k] < BeltFar ? 1f : 0f, pitch, dt, StoneSwap);
            }
            feetIn -= dt;
            Vector3 top = StoneMiddle(nearest) + Vector3.up * T.StoneD * .5f;
            if (feetIn <= 0f)
            {
                feetIn = .08f;
                Vector2 w = T.StoneWay(nearest);
                carried = stoneAway[nearest] < StoneFar && !T.RunsWith(nearest)
                          && WorkshopReach.Drivers(frame.TransformPoint(top + Vector3.up * .08f), new Vector3(T.StoneW * .5f, .12f, .7f), frame.rotation * Quaternion.LookRotation(new Vector3(w.x, 0f, w.y))).Count > 0;
            }
            if (carry != null) Turn(carry, "JwWheelCarry", carried ? frame.TransformPoint(top) : carry.transform.position, carried ? 1f : 0f, 1f, dt, .15f);
        }

        // For the check: how loud the row reaches the ear now, its loudest stone, belt and the scrape, each of its own volume.
        public (float stone, float belt, float scrape) GrindingAtEar
        {
            get
            {
                Vector3 ear = SectionSoundGate.EarOr(frame.position);
                float s = 0f, b = 0f;
                foreach (var a in wheels) if (a != null && a.isPlaying) s = Mathf.Max(s, AtEar(a, ear) / VolumeOf("JwWheelTurn"));
                foreach (var a in belts) if (a != null && a.isPlaying) b = Mathf.Max(b, AtEar(a, ear) / VolumeOf("JwBeltRun"));
                return (s, b, carry != null && carry.isPlaying ? AtEar(carry, ear) / VolumeOf("JwWheelCarry") : 0f);
            }
        }

        // For the check: the stones and belts heard now, and the scrape's volume of its own.
        public (int stones, int belts, float scrape) Grinding
        {
            get
            {
                int s = 0, b = 0;
                foreach (var a in wheels) if (a != null && a.isPlaying && a.volume > 0f) s++;
                foreach (var a in belts) if (a != null && a.isPlaying && a.volume > 0f) b++;
                return (s, b, carry != null && carry.isPlaying ? carry.volume / VolumeOf("JwWheelCarry") : 0f);
            }
        }
    }
}
