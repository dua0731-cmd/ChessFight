using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    using T = RoyalMenagerieTimes;

    // The wall elephant's five ropes in Play (12-28, the user: "로프 줄같이 타면 움직이게 해줘 지금 너무 딱딱 해";
    // RoyalMenagerieDressing.WallRopes.cs): two real pawns climb them - one the middle rope to the saddle without stopping, one
    // the south edge's rope, who hangs still half way for 2 s and then lets go. The ropes go with their hands, sway them, are
    // whole (no stretch, not through the floor or the elephant), and come to rest again. P41 a - d and pictures.
    // 12-28 (the user: "줄을 잡으면 올라가야 하는데 판정이 매끄럽지 않아"): a third runs at the wall 0.3 m beside the north rope with
    // the grab button down (P41e).
    public static partial class RoyalMenageriePlayCheck
    {
        sealed class RopeClimber
        {
            public string kind;
            public int rope;
            public GameObject go;
            public ICharacterDriver driver;
            public double start, upAt = double.NaN, topAt = double.NaN, stopAt = double.NaN, letGo = double.NaN;
            public bool fell;
            public float low = float.MaxValue, high = float.MinValue, highest;
            public string path = "";
            public double told;
            public readonly Vector3[] palm = new Vector3[2];
            public readonly double[] palmAt = { double.NaN, double.NaN }, heldFrom = { double.NaN, double.NaN };
        }
        static readonly List<RopeClimber> ropeClimbers = new List<RopeClimber>();
        static readonly HashSet<string> ropeShots = new HashSet<string>();
        static bool ropePlaced;
        static float ropeFar, ropeFast, ropeStretch, ropeLowest, ropeGapWorst, ropeGapMoving, ropeGapSum, ropeIn;
        static int ropeGaps, ropeHeld, ropeSteps;
        static double ropeQuietAt = double.NaN, ropeFreeAt = double.NaN;
        const double RopeFrom = 1.5;
        static double ropeFarAt, ropeTold;
        static string ropeLine = "", ropeGapTold = "";

        static void RopeClear()
        {
            foreach (var c in ropeClimbers) if (c.go != null) Object.Destroy(c.go);
            ropeClimbers.Clear();
            ropeShots.Clear();
            ropePlaced = false;
            ropeFar = ropeFast = ropeStretch = ropeGapWorst = ropeGapMoving = ropeGapSum = ropeIn = 0f;
            ropeLowest = float.MaxValue;
            ropeGaps = ropeHeld = ropeSteps = 0;
            ropeQuietAt = ropeFreeAt = double.NaN;
            ropeFarAt = ropeTold = 0.0;
            ropeLine = ropeGapTold = "";
        }

        static RoyalMenagerieDressing.WallRopes RopesOf()
        {
            var dressing = placed != null ? placed.GetComponentInChildren<RoyalMenagerieDressing>(true) : null;
            return dressing != null ? dressing.Ropes : null;
        }

        static void RopeSample()
        {
            var ropes = RopesOf();
            double t = Time.timeAsDouble - placedAt;
            if (ropes == null || t < RopeFrom) return;
            if (!ropePlaced)
            {
                ropePlaced = true;
                RopeShot("rm_play_rope_0_still", 0f);
                RopeClimb(ropes, "up", ropes.Count / 2, .1f, 0.0);
                RopeClimb(ropes, "hang", 0, .02f, .5);
                RopeClimb(ropes, "beside", ropes.Count - 1, .3f, 0.0, 28.4f);
                return;
            }
            ropeSteps++;
            int on = 0;
            foreach (var c in ropeClimbers)
            {
                if (c.driver == null || c.driver.FollowTarget == null) continue;
                Vector3 hips = zoo.InverseTransformPoint(c.driver.FollowTarget.position);
                var command = new CharacterCommand();
                double since = Time.timeAsDouble - c.start;
                bool climbing = hips.y > .5f && hips.x < 31.6f && double.IsNaN(c.letGo) && double.IsNaN(c.topAt);
                if (climbing && double.IsNaN(c.upAt)) c.upAt = since;
                if (climbing && c.kind == "beside" && hips.y < c.highest - .15f) c.fell = true;
                if (climbing)
                {
                    on++;
                    if (hips.y < 3.6f) { c.low = Mathf.Min(c.low, hips.z); c.high = Mathf.Max(c.high, hips.z); }
                    c.highest = Mathf.Max(c.highest, hips.y);
                    if (since - c.told > .2) { c.told = since; c.path += " " + F(hips.y) + "/" + F(hips.z); }
                    if (c.kind != "beside" && c.driver is IMiniGamePawn hands)
                        for (int s = 0; s < 2; s++)
                        {
                            // how far each palm is from the rope it is on (its middle line, along the wall)
                            Vector3 palm = zoo.InverseTransformPoint(hands.HandPosition(s));
                            // a hand that has hold: no faster than the ropes sway for 0.12 s (one on its way to its next hold crosses the gap)
                            double now = Time.timeAsDouble;
                            bool slow = now > c.palmAt[s] && (palm - c.palm[s]).magnitude < .7f * (float)(now - c.palmAt[s]);
                            c.palm[s] = palm;
                            c.palmAt[s] = now;
                            if (!slow) c.heldFrom[s] = double.NaN; else if (double.IsNaN(c.heldFrom[s])) c.heldFrom[s] = now;
                            bool held = now - c.heldFrom[s] > .12;
                            if (since - c.upAt < .5 || palm.y > 3.7f || palm.y < .4f) continue;
                            float gap = float.MaxValue;
                            for (int r = 0; r < ropes.Count; r++) gap = Mathf.Min(gap, Mathf.Abs(RopeAt(ropes, r, palm.y).z - palm.z));
                            if (held) { ropeHeld++; ropeGapWorst = Mathf.Max(ropeGapWorst, gap); } else ropeGapMoving = Mathf.Max(ropeGapMoving, gap);
                            ropeGapSum += gap;
                            ropeGaps++;
                            if (held && gap >= ropeGapWorst) ropeGapTold = c.kind + ", a palm at " + F(palm.y) + " m, hips at " + F(hips.y) + " m, " + F(since) + " s in";
                        }
                    if (c.kind == "up" && hips.y > 1.3f) RopeShot("rm_play_rope_1_low", hips.y);
                    if (c.kind == "up" && hips.y > 2.3f) RopeShot("rm_play_rope_2_middle", hips.y);
                    if (c.kind == "up" && hips.y > 3.3f) RopeShot("rm_play_rope_3_high", hips.y);
                }
                Vector3 east = zoo.TransformDirection(Vector3.right);
                if (since > 0 && double.IsNaN(c.topAt) && double.IsNaN(c.letGo))
                {
                    command.Grab = true;
                    command.Move = east;
                    command.Sprint = c.kind == "beside" && hips.x < 31f;
                    if (c.kind == "hang" && hips.y > 1.9f)
                    {
                        if (double.IsNaN(c.stopAt)) c.stopAt = since;
                        command.Move = Vector3.zero;
                    }
                    if (!double.IsNaN(c.stopAt)) command.Move = Vector3.zero;
                    if (since - c.stopAt > 1.0) RopeShot("rm_play_rope_4_hanging", hips.y);
                    if (since - c.stopAt > 2.0) { c.letGo = since; command.Grab = false; }
                    if (hips.x > 31.75f && hips.y > T.L1 + .1f) c.topAt = since;
                }
                command.Aim = east;
                c.driver.SetCommand(command);
            }
            for (int r = 0; r < ropes.Count; r++)
            {
                float length = 0f;
                for (int j = 0; j < ropes.JointCount; j++)
                {
                    Vector3 p = ropes.Joint(r, j);
                    if (j > 0) length += (p - ropes.Joint(r, j - 1)).magnitude;
                    ropeLowest = Mathf.Min(ropeLowest, p.y);
                    ropeIn = Mathf.Max(ropeIn, p.x - ropes.Joint(r, 0).x);
                }
                float whole = 4.02f - .06f;
                ropeStretch = Mathf.Max(ropeStretch, Mathf.Abs(length / whole - 1f));
            }
            if (ropes.FarthestNow > ropeFar) { ropeFar = ropes.FarthestNow; ropeFarAt = t; }
            if (t - ropeTold > .5) { ropeTold = t; ropeLine += " " + F(t) + "/" + F(ropes.FarthestNow) + "/" + F(ropes.FastestNow); }
            ropeFast = Mathf.Max(ropeFast, ropes.FastestNow);
            bool all = ropeClimbers.TrueForAll(c => !double.IsNaN(c.topAt) || !double.IsNaN(c.letGo));
            if (all && on == 0 && double.IsNaN(ropeFreeAt)) ropeFreeAt = t;
            if (!double.IsNaN(ropeFreeAt))
            {
                if (t - ropeFreeAt > .35) RopeShot("rm_play_rope_5_let_go", 0f);
                if (ropes.FarthestNow > .06f) ropeQuietAt = double.NaN;
                else if (double.IsNaN(ropeQuietAt)) ropeQuietAt = t - ropeFreeAt;
            }
        }

        // The rope's middle at height y.
        static Vector3 RopeAt(RoyalMenagerieDressing.WallRopes ropes, int r, float y)
        {
            for (int j = 1; j < ropes.JointCount; j++)
            {
                Vector3 a = ropes.Joint(r, j - 1), b = ropes.Joint(r, j);
                if (y <= a.y && y >= b.y) return Vector3.Lerp(a, b, a.y - b.y > 1e-4f ? (a.y - y) / (a.y - b.y) : 0f);
            }
            return ropes.Joint(r, y > 2f ? 0 : ropes.JointCount - 1);
        }

        static void RopeClimb(RoyalMenagerieDressing.WallRopes ropes, string kind, int rope, float side, double after, float x = 30.8f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RealPawnPath);
            if (prefab == null) return;
            var c = new RopeClimber { kind = kind, rope = rope, start = Time.timeAsDouble + after };
            c.go = Object.Instantiate(prefab, zoo.TransformPoint(new Vector3(x, .05f, ropes.RopeZ(rope) + side)), zoo.rotation * Quaternion.Euler(0f, 90f, 0f));
            c.go.name = "R1121 real pawn on the wall elephant's rope " + (rope + 1) + " (" + kind + ")";
            c.driver = c.go.GetComponentInChildren<ICharacterDriver>();
            if (c.driver is ITeamAssignable member) member.AssignTeam(0);
            c.driver?.SetCommand(default);
            ropeClimbers.Add(c);
        }

        static void RopeShot(string name, float y)
        {
            if (!ropeShots.Add(name)) return;
            var cam = new GameObject("Rope camera").AddComponent<Camera>();
            try
            {
                PlayShot(cam, name, new Vector3(26.6f, 2.3f, 57.4f), new Vector3(31.5f, 2.1f, 58.6f), 50f);
                PlayShot(cam, name + "_near", new Vector3(28.7f, Mathf.Max(1.5f, y + .7f), 56.9f), new Vector3(31.5f, Mathf.Max(1.2f, y), 58.4f), 45f);
            }
            finally { Object.Destroy(cam.gameObject); }
        }

        static void RopeJudge()
        {
            var ropes = RopesOf();
            Check("P41a the wall elephant's five ropes hang as ropes: bound to their joints, on the held face, which says it stands still with nobody on it",
                  ropes != null && ropes.Count == 5 && ropes.Skins.Count > 1 && ropes.PointVelocity(zoo.TransformPoint(new Vector3(31.4f, 1.5f, 58.6f))) == Vector3.zero,
                  ropes == null ? "not bound" : ropes.Count + " ropes at z " + string.Join(", ", Enumerable.Range(0, ropes.Count).Select(i => F(ropes.RopeZ(i))))
                  + ", " + ropes.Skins.Count + " skins (near and far), " + ropes.Riders + " on them at the end");
            if (ropes == null) return;
            foreach (var c in ropeClimbers)
                Log("      the pawn on rope " + (c.rope + 1) + " (" + c.kind + "): off the floor " + F(c.upAt) + " s in, " + (double.IsNaN(c.topAt) ? "not on the saddle" : "on the saddle at " + F(c.topAt) + " s")
                    + (double.IsNaN(c.letGo) ? "" : ", let go at " + F(c.letGo) + " s") + ", highest " + F(c.highest) + " m, along the wall " + F(c.low) + " - " + F(c.high) + "; height/z:" + c.path);
            var up = ropeClimbers.Find(c => c.kind == "up");
            var hang = ropeClimbers.Find(c => c.kind == "hang");
            Check("P41b a pawn climbs the middle rope onto the saddle in under 8 s, the rope swaying it 0.05 - 0.4 m on the way",
                  up != null && up.topAt < 8.0 && up.high - up.low > .05f && up.high - up.low < .4f,
                  up == null ? "no pawn" : "on the saddle at " + F(up.topAt) + " s, swayed " + F(up.high - up.low) + " m");
            Check("P41c a pawn hangs on the edge's rope for 2 s without losing it, until it lets go",
                  hang != null && !double.IsNaN(hang.letGo) && hang.highest > 1.9f, hang == null ? "no pawn" : "highest " + F(hang.highest) + " m, let go at " + F(hang.letGo) + " s");
            var beside = ropeClimbers.Find(c => c.kind == "beside");
            Check("P41e a pawn that runs at the wall 0.3 m beside the outer rope with the grab button down is on the saddle in under 6 s without losing hold once, brought onto the rope",
                  beside != null && beside.topAt < 6.0 && !beside.fell && beside.low < ropes.RopeZ(ropes.Count - 1) + .05f,
                  beside == null ? "no pawn" : "on the saddle at " + F(beside.topAt) + " s, " + (beside.fell ? "slipped" : "never slipped") + ", along the wall " + F(beside.low) + " - " + F(beside.high));
            Log("      the ropes (s / the farthest joint from where it hangs still / the fastest): " + ropeLine + "; the farthest " + F(ropeFarAt) + " s in, everyone off " + F(ropeFreeAt) + " s in");
            float mean = ropeGaps > 0 ? ropeGapSum / ropeGaps : float.NaN;
            Check("P41d the ropes go to the hands (a palm that has hold within 0.2 m of its rope's middle line, all 0.12 m on the whole), move (0.1 - 0.8 m), keep their length (3 %), stay over the floor and out of the elephant, and hang still again 6 s after",
                  ropeGaps > 20 && ropeHeld > 60 && mean < .12f && ropeGapWorst < .2f && ropeFar > .1f && ropeFar < .8f && ropeStretch < .03f && ropeLowest > .02f && ropeIn < .03f && ropeQuietAt < 6.0,
                  ropeGaps + " palms, " + F(mean) + " m off their rope on the whole, " + ropeHeld + " with hold " + F(ropeGapWorst) + " m at most (" + ropeGapTold + "), one on its way " + F(ropeGapMoving) + " m; the farthest joint " + F(ropeFar) + " m, the fastest " + F(ropeFast) + " m/s, stretch "
                  + F(ropeStretch * 100f) + " %, lowest " + F(ropeLowest) + " m, into the elephant " + F(ropeIn) + " m, still " + F(ropeQuietAt) + " s after the last one was off");
        }
    }
}
