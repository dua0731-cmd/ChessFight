using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The royal menagerie (R1121): the tigers on their meat lines.
    // Moved out of RoyalMenagerieMovers.cs unchanged (2026-12-23) so each animal can be worked on in its own file.
    // ① A tiger on its meat line: the body (this object's box) runs down the bank and across the lane after the meat lump,
    // slows onto it at the rail and eats lying there, gets up, turns round and runs back up after it. Running, it bowls over
    // whoever it meets, once a run; turning round (part of its run up, as getting up was before 12-22), it shoves them away.
    // The meat lump and the winch's wheel are pictures in the frame.
    public sealed class MeatLineTiger : RampartMover, IMenageriePicture
    {
        [SerializeField] int index;
        [SerializeField] Transform meat, wheel, rump;
        [SerializeField] Vector3 reference;

        readonly Dictionary<ImportedObstacleActor, long> knocked = new Dictionary<ImportedObstacleActor, long>();

        public int Index => index;
        public double Clock => ObstacleClock.Now + phase;   // its own clock (TigerMotion samples its run clips on it)
        public Transform Meat => meat;                      // its lump (TigerMotion lays a copy under the eating tiger)
        public int Knocked { get; private set; }

        public void Configure(int k, Transform meatLump, Transform winchWheel, Transform rumpPicture, Vector3 referencePoint)
        {
            index = k;
            meat = meatLump;
            wheel = winchWheel;
            rump = rumpPicture;
            reference = referencePoint;
        }

        // The body's middle in the frame at time t.
        public static Vector3 Middle(int k, double t, out Quaternion turn, out T.TigerDoes does)
        {
            does = T.Tiger(k, t, out float r, out float yaw, out float pitch, out float lie, out _, out float side);
            turn = Quaternion.Euler(pitch, yaw, 0f);
            return T.TigerAt(k, r, side, T.TigH * .5f - lie * .45f);   // 12-22: on this turn's strayed track (RoyalMenagerieTimes.TigerSway)
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Middle(index, time, out turn, out _) - reference;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            var does = T.Tiger(index, now, out _, out float yaw, out _, out _, out _, out _, out float age, out _);
            bool round = does == T.TigerDoes.TurnRail && age >= T.TigTurnFrom && age <= T.TigTurnFrom + T.TigTurnFor;
            if (!T.Running(does) && !round) return;
            long run = T.TigerRun(index, now, does);
            Vector3 half = new Vector3(T.TigW * .5f + .15f, T.TigH * .5f + .25f, T.TigL * .5f + .15f);
            Vector3 push = T.Ahead(yaw) * T.TigPush + Vector3.up * T.TigLift;
            foreach (var actor in MenagerieReach.Actors(transform.position, half, transform.rotation))
            {
                if (!actor.CanReceiveObstacle) continue;
                if (knocked.TryGetValue(actor, out long last) && last == run) continue;
                knocked[actor] = run;
                if (round)
                {
                    Vector3 away = transform.parent.InverseTransformVector(actor.Position - transform.position);
                    away.y = 0f;
                    push = (away.sqrMagnitude > 1e-4f ? away.normalized : T.Ahead(yaw)) * T.TigShove + Vector3.up * T.TigLift;
                }
                actor.AddObstacleHit(transform.parent.TransformDirection(push), T.TigKnock);
                Knocked++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            var does = T.Tiger(index, time, out _, out _, out _, out _, out float lump);
            float b = T.LineB[index];
            if (meat != null)
            {
                bool shown = !float.IsNaN(lump);
                if (meat.gameObject.activeSelf != shown) meat.gameObject.SetActive(shown);
                if (shown) meat.localPosition = T.LineGround(index, lump, .3f);
            }
            // The winch turns while a lump is on its way (down in the wiggle and the run, up in the run and onto the top).
            if (wheel != null)
            {
                float spin = (float)T.Mod(time * 240.0, 360.0);
                bool turning = does == T.TigerDoes.Wiggle || does == T.TigerDoes.Down || does == T.TigerDoes.Up || does == T.TigerDoes.CatchTop;
                if (turning) wheel.localRotation = Quaternion.Euler(0f, T.YawUp(b) + T.LineTurn(index, T.WinchR), 0f) * Quaternion.Euler(0f, 0f, spin);   // about its axle (local z; R1121 12-21: it tumbled about x)
            }
            if (rump != null)
                rump.localRotation = Quaternion.Euler(0f, does == T.TigerDoes.Wiggle ? 14f * Mathf.Sin((float)T.Mod(time * 6.0 * Math.PI * 2.0, Math.PI * 2.0)) : 0f, 0f);
        }
    }
}
