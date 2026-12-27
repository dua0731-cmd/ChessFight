using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // ④ The giraffes, made again (R1121, 12-25, the user: "기린도 애니메이션이 이상하고 얼굴 부분에 콜라이더 판정이 없음 모델링이
    // 이상해보임 특히 목 90도로 꺾이는 게 별로임"). Until then a stretched giraffe lay over a grey box: one stiff neck plank turned
    // about the withers, the drawn neck bent by clips beside it, the head turned 90 degrees into a trough at its side and
    // nothing solid of it. Now the Tripo model as it is stands in the pen, and one set of sums - this file - poses it: every
    // bone's place and turn from the device clock alone. The game's solid parts (GiraffePart: a mover a bone, the walked neck,
    // the skull, face, muzzle and horns; the hulls come from the drawn skin, .GiraffeRig.cs) and the drawn bones
    // (GiraffeMotion) both take it from here, so what is stood on is what is seen, on the way up and down too.
    //
    // The way: the north-east tier, a copper step, the rump, the back, the lowered neck (its braided mane trodden a hand deep),
    // between the horns, down the forehead and the nose, off onto the sand (giraffe 2, in the pen's wider end: onto a wooden
    // feeding stand before it). The neck goes from 75 degrees up to 34 at its foot, over an arch and 15 degrees down at the
    // skull: each joint turns a little (12 degrees at most from one to the next), the head stays level as the neck comes down.
    public static partial class RoyalMenagerieTimes
    {
        public static readonly float[] NeckR = { 40f, 44.5f };
        public const float PenB0 = 28f, PenB1 = 41f, PenFloor = 3.2f;

        // The cycle: down (eating: 3 bites, the ears' warning in the last second), up, chewing, down again; half a cycle apart.
        // 12-25: the neck takes 1.6 s up and 1.6 s down (1 s before: a 5 m neck cannot), out of the time it stands up; the time
        // it lies to be walked on is the same 4.2 s.
        public const float GirDown = 4.2f, GirRise = 1.6f, GirUp = 3.6f, GirLower = 1.6f, GirWarn = 1f;
        public const float GirCycle = GirDown + GirRise + GirUp + GirLower;
        public static readonly float[] GirOff = { 0f, GirCycle / 2f };

        // Where they stand: facing the beach straight across the pen, their hooves' middle GirStand from the tier's edge (the
        // tail clears its wall by a hand's breadth); the step over the tail and the stand before the second one's nose.
        public const float GirStand = 2.5f, GirStep = .42f, GirStepW = 1.7f, GirStandW = 3f, GirNoseGap = .42f;

        static Vector3 PenAcross(int i) => (P(PenB0, NeckR[i], 0f) - P(PenB1, NeckR[i], 0f)).normalized;
        public static float PenSpan(int i) => (P(PenB0, NeckR[i], 0f) - P(PenB1, NeckR[i], 0f)).magnitude;
        public static Quaternion GirTurn(int i) => Quaternion.LookRotation(PenAcross(i), Vector3.up);
        public static Vector3 GirAt(int i) => P(PenB1, NeckR[i], PenFloor) + PenAcross(i) * GirStand;
        public static Vector3 GirPlace(int i, Vector3 own) => GirAt(i) + GirTurn(i) * own;     // the giraffe's own frame -> the zoo's

        // The hay rack hung under the beach's edge (or the stand's) before its nose, cut across: (out from the edge, up from it):
        // the hay 50 degrees down from the edge, its bars' foot, back to the wall.
        public const float GirRackW = 1.9f;
        public static readonly Vector2[] GirRack =
            { new Vector2(0f, -.03f), new Vector2(.10f, -.05f), new Vector2(.72f, -.79f), new Vector2(.70f, -.95f), new Vector2(.30f, -1.45f), new Vector2(0f, -1.55f) };

        // How far before the beach's wall the second giraffe's feeding stand comes (0: the first one's nose is at the wall itself).
        public static float GirDeck(int i) => Mathf.Max(0f, PenSpan(i) - GirStand - GirNose - GirNoseGap);

        // ------------------------------------------------------------------ the walked line, lowered (between bites)

        public static Vector3 Rump(int i) => P(PenB1, NeckR[i], L2);                                  // the tier's edge behind it
        public const float GirWithersAt = .3f;                                                        // forward: where its neck begins
        public static float GirWalkEnd => GirNose - .12f;                                             // the nose's end

        // The walked top `forward` m ahead of its hooves' middle (- : the rump's side), lowered: the back and the neck by their
        // line, the head by its parts' tops.
        public static float GirTopUp(float forward)
        {
            var w = GirWalk;
            if (forward <= w[0].x) return w[0].y;
            for (int k = 0; k + 1 < w.Length; k++)
                if (forward <= w[k + 1].x) return Mathf.Lerp(w[k].y, w[k + 1].y, Mathf.InverseLerp(w[k].x, w[k + 1].x, forward));
            var h = GirFace;
            for (int k = 0; k + 1 < h.Length; k++)
                if (forward <= h[k + 1].x) return Mathf.Lerp(h[k].y, h[k + 1].y, Mathf.InverseLerp(h[k].x, h[k + 1].x, forward));
            return h[h.Length - 1].y;
        }

        public static Vector3 GirTopAt(int i, float forward) => GirPlace(i, new Vector3(0f, GirTopUp(forward), forward));
        public static Vector3 NeckTip(int i) => GirTopAt(i, GirWalkEnd);

        // The face's own line, lowered: straight down on its solid parts, every 0.1 m from the nape to the nose.
        static Vector2[] face;
        public static Vector2[] GirFace
        {
            get
            {
                if (face != null) return face;
                var held = GirHeld;
                float from = GirWalk[GirWalk.Length - 1].x;
                int n = Mathf.Max(2, Mathf.CeilToInt((GirWalkEnd - from) / .1f) + 1);
                var line = new Vector2[n];
                for (int k = 0; k < n; k++)
                {
                    float f = Mathf.Lerp(from, GirWalkEnd, (float)k / (n - 1)), up = float.NegativeInfinity;
                    foreach (var part in GirParts)
                        if (part.Bone == GirHead && part.Floor) up = Mathf.Max(up, TopOver(part, held, f));
                    line[k] = new Vector2(f, float.IsNegativeInfinity(up) ? GirWalk[GirWalk.Length - 1].y : up);
                }
                return face = line;
            }
        }

        // The highest point of a part straight over (0, forward), the giraffe held in `pose`; -infinity when it is not there.
        static float TopOver(GirPart part, GirPose pose, float forward)
        {
            float best = float.NegativeInfinity;
            for (int t = 0; t < part.Tris.Length; t += 3)
            {
                Vector3 a = pose.Of(part.Bone, part.Points[part.Tris[t]]), b = pose.Of(part.Bone, part.Points[part.Tris[t + 1]]), c = pose.Of(part.Bone, part.Points[part.Tris[t + 2]]);
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.z - c.z) * -c.x + (c.x - b.x) * (forward - c.z)) / d, w = ((c.z - a.z) * -c.x + (a.x - c.x) * (forward - c.z)) / d;
                if (u < 0f || w < 0f || u + w > 1f) continue;
                best = Mathf.Max(best, u * a.y + w * b.y + (1f - u - w) * c.y);
            }
            return best;
        }

        // ------------------------------------------------------------------ the clock

        // Where giraffe i is in its cycle (s), and which cycle (the online clock is Unix seconds: wound in double, then float).
        public static float GirPhase(int i, double t, out long cycle)
        {
            double k = Math.Floor((t - GirOff[i]) / GirCycle);
            cycle = (long)k;
            return Mathf.Clamp((float)(t - GirOff[i] - k * GirCycle), 0f, GirCycle);
        }

        public static bool NeckDown(int i, double t) => GirPhase(i, t, out _) < GirDown;

        public static bool EarsFlick(int i, double t)
        {
            float u = GirPhase(i, t, out _);
            return u >= GirDown - GirWarn && u < GirDown;
        }

        // Its neck's foot over the lowered place (degrees: 0 lying, about 22 standing) - for the checks.
        public static float NeckAngle(int i, double t) => GirPoseAt(i, t).Raised;

        // ------------------------------------------------------------------ the pose

        // Every bone's turn from its rest and its joint's place, in the giraffe's own frame.
        public sealed class GirPose
        {
            public readonly Quaternion[] Turn = new Quaternion[GirBones];
            public readonly Vector3[] At = new Vector3[GirBones];
            public float Raised;                // degrees
            public float Breath;                // the belly's size (about 1)
            public float Chew;                  // 0 .. 1: chewing
            public long Cycle;                  // which cycle it is in
            internal double time = double.NaN;
            internal int who = -1;

            public Vector3 Of(int bone, Vector3 rest) => bone < 0 ? rest : At[bone] + Turn[bone] * (rest - GirRest[bone]);

            internal void Follow(int b, Quaternion turn)      // hung on its parent, turned (from its rest, in the giraffe's frame)
            {
                int p = GirParent[b];
                At[b] = p < 0 ? GirRest[b] : At[p] + Turn[p] * (GirRest[b] - GirRest[p]);
                Turn[b] = turn;
            }
        }

        // The last few poses worked out (the parts and the bones ask for the same moments): main thread only, as all of the game.
        static readonly GirPose[] poses = NewPoses();
        static int nextPose;
        static GirPose held;

        static GirPose[] NewPoses()
        {
            var all = new GirPose[12];
            for (int k = 0; k < all.Length; k++) all[k] = new GirPose();
            return all;
        }

        public static GirPose GirPoseAt(int i, double t)
        {
            foreach (var p in poses) if (p.who == i && p.time == t) return p;
            var pose = poses[nextPose];
            nextPose = (nextPose + 1) % poses.Length;
            float u = GirPhase(i, t, out long c);
            Work(pose, i, t, u, c, false);
            pose.who = i;
            pose.time = t;
            return pose;
        }

        // Lowered and still (no bite, no breath): the place its solid parts were cut from the skin in, and are built in.
        public static GirPose GirHeld
        {
            get
            {
                if (held == null) Work(held = new GirPose(), 0, 0.0, 0f, 0, true);
                return held;
            }
        }

        // The lowered neck (degrees over level, each bone), the poll's and the head's turns from their rest (nose down).
        static readonly float[] DownElev = { 34f, 30f, 24f, 15f, 5f, -6f, -15f };
        const float DownPoll = 34f, DownHead = 6f;
        // Standing, each its own way: the first carries its neck a little forward, the second straighter up.
        static readonly float[][] UpBend =
        {
            new[] { 0f, -1f, -2.5f, -3f, -3f, -2f, 0f },
            new[] { -2.5f, -1f, 1f, 1.5f, 2f, 1f, -1f },
        };
        static readonly float[] UpHead = { 5f, 1f };
        // A joint after the other, the neck's foot first, the head last (s).
        static readonly float[] Lag = { 0f, .03f, .07f, .11f, .16f, .21f, .26f, .30f, .34f };
        static readonly float[] ChewHz = { 1.3f, 1.12f };
        static readonly float[] BiteAt = { .2f, 1.15f, 2.1f };

        // The movers a giraffe has: one a bone that carries a solid part.
        public static int GirMovers
        {
            get
            {
                var ridden = new System.Collections.Generic.HashSet<int>();
                foreach (var part in GirParts) if (part.Bone >= 0) ridden.Add(part.Bone);
                return ridden.Count;
            }
        }

        static float BiteFrom(int i, long c, int k) => BiteAt[k] + .1f * H(i, c, 10 + k);

        // Seconds since the last bite began (-1: none yet this cycle).
        public static float GirBiteAge(int i, float u, long c)
        {
            float age = -1f;
            for (int k = 0; k < BiteAt.Length; k++) if (u >= BiteFrom(i, c, k)) age = u - BiteFrom(i, c, k);
            return age;
        }

        static float S(float x)                 // smooth to the acceleration too: a heavy thing's start and stop
        {
            x = Mathf.Clamp01(x);
            return x * x * x * (x * (x * 6f - 15f) + 10f);
        }

        static float H(int i, long c, int k) => (float)MenagerieHash.Hash01(1121, i, c, k);     // 0 .. 1, a cycle's own
        static float Wave(double t, double period, float turn) => Mathf.Sin((float)(Mod(t / period + turn, 1.0) * 2.0 * Math.PI));
        // A stop's shake dying away, `since` s after it.
        static float Settle(float since, float period, float late) =>
            since <= 0f ? 0f : Mathf.Sin(2f * Mathf.PI * since / period - late) * Mathf.Exp(-2.3f * since) * S(since / .3f);

        // How far down joint j of 0 .. 8 is (1 lying, 0 standing).
        static float Lowered(int j, float u)
        {
            const float up = GirDown, low = GirDown + GirRise + GirUp;
            if (u < low) return 1f - S((u - up - Lag[j]) / (GirRise - .35f));
            return S((u - low - Lag[j] * .9f) / (GirLower - .32f));
        }

        static void Work(GirPose q, int i, double t, float u, long c, bool still)
        {
            float live = still ? 0f : 1f;
            const float upAt = GirDown + GirRise, lowAt = upAt + GirUp;
            float v = u - upAt;                                         // since it stood up
            float down = Lowered(3, u), stand = 1f - down;
            float d0 = Lowered(0, u);
            q.Cycle = c;

            // --- the body: breathing, its weight from side to side, a hind leg rested now and then, back a little as the neck
            // goes down before it (the forelegs give), pushed off as it comes up
            float breath = live * Wave(t, i == 0 ? 3.3 : 3.7, .13f * i);
            float push = live * (S((u - GirDown + .15f) / .35f) - S((u - GirDown - .35f) / .8f));
            float brake = live * (S((u - lowAt - .7f) / .5f) - S((u - lowAt - 1.25f) / .35f));
            float sway = live * (.022f * Wave(t, i == 0 ? 6.7 : 7.9, .3f * i) + .010f * Wave(t, i == 0 ? 3.9 : 4.7, .7f));
            int leg = H(i, c, 1) < .5f ? 0 : 1;                         // which hind leg rests this cycle (0 its left), or neither
            float rest = live * (H(i, c, 2) < .75f ? S((u - .4f) / 1.1f) - S((u - 8.2f - .8f * H(i, c, 3)) / .9f) : 0f);
            float lean = rest * (leg == 0 ? 1f : -1f);                  // its weight over the other one
            float x = sway + .05f * lean;
            float back = -.045f * d0 - .02f * push + .035f * brake;
            float sink = -.035f * d0 - .012f * push - .025f * brake - .012f * Mathf.Abs(lean) + .006f * breath;
            var body = Quaternion.Euler(.9f * d0 + .5f * brake - .4f * push, .5f * lean, -.9f * lean - 18f * sway);
            q.Breath = 1f + .012f * breath;
            q.At[GirHips] = GirRest[GirHips] + new Vector3(x, sink, back);
            q.Turn[GirHips] = body;
            q.Follow(GirSpine, body);
            q.Follow(GirSpine + 1, body);
            var chest = body * Quaternion.Euler(1.3f * d0 + .5f * brake - .25f * breath, 0f, .5f * lean);
            q.Follow(GirSpine + 2, chest);

            // --- the bites (three while it eats, the second giraffe's tugs the other way round) and looking round up there
            float reach = 0f, tug = 0f, tugTurn = 0f, open = 0f, mouthful = 0f;
            for (int k = 0; k < BiteAt.Length; k++)
            {
                float b = u - BiteFrom(i, c, k), side = (k + i) % 2 == 0 ? 1f : -1f, hard = .8f + .4f * H(i, c, 13 + k);
                float pull = S((b - .36f) / .2f) - S((b - .60f) / .36f);
                reach += S(b / .26f) - S((b - .32f) / .22f);
                tug += hard * pull;
                tugTurn += hard * side * pull;
                open += S(b / .17f) - S((b - .24f) / .12f);
                mouthful += S((b - .62f) / .1f) - S((b - .86f) / .12f);
            }
            reach *= live; tug *= live; tugTurn *= live; open *= live; mouthful *= live;

            float way = H(i, c, 20) < .5f ? -1f : 1f, look1 = way * (17f + 15f * H(i, c, 21)), look2 = -way * (5f + 14f * H(i, c, 22));
            float at1 = .35f + .3f * H(i, c, 23), at2 = at1 + 1.05f + .35f * H(i, c, 24);
            float Look(float s) => live * (look1 * S((s - at1) / .6f) + (look2 - look1) * S((s - at2) / .8f) - look2 * S((s - 2.9f) / .75f));
            float turning = live * (S((v - at1) / .25f) - S((v - at1 - .3f) / .35f) + S((v - at2) / .3f) - S((v - at2 - .4f) / .4f));

            float chewing = live * S((v - .15f) / .4f) * (1f - S((v - 3.0f) / .35f));
            float jawPhase = 2f * Mathf.PI * ChewHz[i] * v, stroke = Mathf.Sin(jawPhase);
            q.Chew = chewing;

            // --- the neck, joint by joint up it
            float warn = live * S((u - GirDown + .75f) / .5f) * (1f - S((u - GirDown - .25f) / .4f));      // the chin up out of the trough before it goes
            float shakeUp = live * 1.7f, shakeDown = live * .8f;
            for (int j = 0; j < 7; j++)
            {
                float low = Lowered(j, u);
                float up = GirNeckRest[j] + UpBend[i][j]
                           + (1f - low) * live * (.8f * Wave(t, i == 0 ? 5.3 : 6.1, .2f - .035f * j) + .25f * stroke * chewing);
                float elev = Mathf.LerpUnclamped(up, DownElev[j], low)
                             + (1f - low) * shakeUp * Settle(u - upAt + .12f, .95f, .22f * j)
                             + (u < GirDown ? shakeDown * Settle(u, .8f, .2f * j) : 0f)
                             + low * (tug * .35f * Mathf.Max(0, j - 3) - reach * .15f * Mathf.Max(0, j - 3));
                float share = .035f * j * j / 6f;                               // the neck's top follows the head round, later
                float yaw = Look(v - .16f) * share * 1.4f + (1f - low) * live * 1.3f * Wave(t, i == 0 ? 7.3 : 8.9, -.03f * j) + low * tugTurn * .12f * j;
                float roll = -.25f * yaw;
                q.Follow(GirNeck + j, chest * Quaternion.Inverse(Held(d0)) * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(GirNeckRest[j] - elev, 0f, roll));
                if (j == 0) q.Raised = elev - DownElev[0];
            }
            // the poll opens as the neck comes down, so the head stays level; the head last
            float poll = Lowered(7, u), head = Lowered(8, u);
            float hang = live * 11f * (S((u - GirDown - .2f) / .5f) - S((u - GirDown - 1f) / .75f));       // the head left hanging as the neck pulls it up
            float seek = live * 9f * (S((u - lowAt + .3f) / .5f) - S((u - lowAt - .75f) / .7f));            // looking down where it goes
            float headYaw = Look(v) + tugTurn * 4.5f;
            float pollYaw = Look(v - .08f) * .45f + tugTurn * 1.5f;
            q.Follow(GirNeck + 7, Quaternion.Euler(0f, pollYaw, 0f) * Quaternion.Euler(DownPoll * poll + .4f * hang + .5f * seek - 1.5f * tug + UpHead[i] * .3f * (1f - poll), 0f, -.2f * pollYaw));
            float pitch = Mathf.LerpUnclamped(UpHead[i], DownHead, head) + hang + seek
                          + 8f * reach - 6f * tug - 5f * warn + 2.2f * turning
                          + chewing * 1.4f * Mathf.Sin(jawPhase - .6f)
                          + (1f - head) * live * 1.6f * Settle(u - upAt, 1.1f, 1.2f)
                          + mouthful * .8f;
            float headRoll = -.18f * Look(v) + tugTurn * 5f + chewing * .8f * stroke;
            var skull = Quaternion.Euler(0f, headYaw, 0f) * Quaternion.Euler(pitch, 0f, headRoll);
            q.Follow(GirHead, skull);

            // --- the jaw (a cud's round: down, across, up), the ears, the tail
            float jaw = 13f * open + 5f * mouthful + chewing * (5.5f - 5.5f * Mathf.Cos(jawPhase)) + 2f * hang / 11f;
            q.Follow(GirJaw, skull * Quaternion.Euler(jaw, chewing * 6.5f * stroke, 0f));
            float alarm = live * (S((u - GirDown + GirWarn) / .12f) - S((u - GirDown - .1f) / .25f));
            for (int e = 0; e < 2; e++)
            {
                float side = e == 0 ? 1f : -1f;                                  // + swings the left one forward
                float tw = u - (1.2f + 7.5f * H(i, c, 30 + e)), twitch = live * (S(tw / .09f) - S((tw - .12f) / .2f)) * (1f - alarm);
                float swing = -4f + 3f * Wave(t, 4.3 + e, .4f * i) * live + 24f * twitch + alarm * (10f + 30f * Wave(t, .19, .1f * e))
                              - live * 9f * (S((u - GirDown - .1f) / .4f) - S((u - upAt + .1f) / .5f));      // blown back on the way up
                float lift = alarm * 14f + 5f * twitch;
                q.Follow(e == 0 ? GirEarL : GirEarR, skull * Quaternion.Euler(0f, side * swing, -side * lift));
            }
            float flick = u - (1f + 6.5f * H(i, c, 40)), flickWay = H(i, c, 41) < .5f ? -1f : 1f;
            for (int k = 0; k < 5; k++)
            {
                float late = flick - .09f * k;
                float swish = flickWay * (S(late / .32f) - 1.7f * S((late - .34f) / .42f) + .7f * S((late - .8f) / .6f));
                float roll = live * ((3.5f + 2.6f * k) * Wave(t, i == 0 ? 2.9 : 3.3, .2f * i - .075f * k) + (12f + 6f * k) * swish);
                float lift = live * (2f + 2f * k) * Mathf.Abs(swish);
                q.Follow(GirTail + k, body * Quaternion.Euler(-lift, 0f, roll));
            }

            // --- the legs: their hooves stay where they stand
            Fore(q, chest, GirShoulderL, GirUpperarmL, GirForearmL, GirHandL, GirFingerL);
            Fore(q, chest, GirShoulderR, GirUpperarmR, GirForearmR, GirHandR, GirFingerR);
            float stamp = u - (6.2f + 1.6f * H(i, c, 50)), stamps = live * (H(i, c, 51) < .45f ? S(stamp / .28f) - S((stamp - .34f) / .2f) : 0f);
            Hind(q, body, GirThighL, GirShinL, GirFootL, GirToeL, GirToeTipL, leg == 0 ? rest : 0f, leg == 1 ? stamps * (1f - rest) : 0f);
            Hind(q, body, GirThighR, GirShinR, GirFootR, GirToeR, GirToeTipR, leg == 1 ? rest : 0f, leg == 0 ? stamps * (1f - rest) : 0f);
        }

        // The chest's own tip as the neck goes down is in the neck's angles already (they are over level).
        static Quaternion Held(float d0) => Quaternion.Euler(2.2f * d0, 0f, 0f);

        // A foreleg: the elbow gives between the shoulder's point and the planted fetlock, the leg under it straight.
        static void Fore(GirPose q, Quaternion chest, int shoulder, int upper, int fore, int hand, int finger)
        {
            q.Follow(shoulder, chest);
            q.Follow(upper, chest);
            Vector3 hoof = GirRest[finger];
            TwoBone(GirRest[upper], GirRest[fore], hoof, q.At[upper], hoof, out var a, out var b);
            q.Turn[upper] = a;
            q.Follow(fore, b);
            q.Follow(hand, b);
            q.Follow(finger, Quaternion.identity);
        }

        // A hind leg: the stifle gives between the hip and the hock, the cannon and the hoof planted; rested, the heel comes up
        // over the toe's tip; stamped, the whole foot lifts.
        static void Hind(GirPose q, Quaternion body, int thigh, int shin, int foot, int toe, Vector3 tip, float rested, float lifted)
        {
            q.Follow(thigh, body);
            var tilt = Quaternion.Euler(15f * rested + 9f * lifted, 0f, 0f);
            Vector3 up = new Vector3(0f, .17f * lifted, .05f * lifted);
            Vector3 hock = tip + up + tilt * (GirRest[foot] - tip);
            TwoBone(GirRest[thigh], GirRest[shin], GirRest[foot], q.At[thigh], hock, out var a, out var b);
            q.Turn[thigh] = a;
            q.Follow(shin, b);
            q.Follow(foot, tilt);
            q.Follow(toe, Quaternion.Euler(24f * lifted, 0f, 0f) * tilt);
        }

        // Two bones a -> b -> c (at rest) now from `from` to `to`: each one's turn from its rest, bending in the plane they rest in.
        static void TwoBone(Vector3 a, Vector3 b, Vector3 c, Vector3 from, Vector3 to, out Quaternion first, out Quaternion second)
        {
            Vector3 u = b - a, w = c - b, rest = c - a, now = to - from;
            float lu = u.magnitude, lw = w.magnitude, d = Mathf.Clamp(now.magnitude, Mathf.Abs(lu - lw) + .001f, lu + lw - .0005f), d0 = rest.magnitude;
            Vector3 axis = Vector3.Cross(rest, u).normalized;                            // the bend's own axis at rest
            float was = Mathf.Acos(Mathf.Clamp((lu * lu + d0 * d0 - lw * lw) / (2f * lu * d0), -1f, 1f));
            float isNow = Mathf.Acos(Mathf.Clamp((lu * lu + d * d - lw * lw) / (2f * lu * d), -1f, 1f));
            var aim = Quaternion.FromToRotation(rest, now);
            first = aim * Quaternion.AngleAxis((isNow - was) * Mathf.Rad2Deg, axis);
            Vector3 mid = from + first * u;
            second = Quaternion.FromToRotation(first * w, to - mid) * first;
        }
    }
}
