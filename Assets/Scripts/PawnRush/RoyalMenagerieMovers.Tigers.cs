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
    // ① A tiger on its meat line: the body (this object's box) springs off the top, runs down the bank and across the lane after
    // the meat lump, brakes onto it at the rail, tears at it and is round and off up the line again (RoyalMenagerieTimes
    // .TigerNow). Running, it bowls over whoever it meets, once a run; turning round, it shoves them away. The meat lump and
    // the winch's wheel are pictures in the frame.
    public sealed class MeatLineTiger : RampartMover, IMenageriePicture
    {
        [SerializeField] int index;
        [SerializeField] Transform meat, wheel, rump;
        [SerializeField] Vector3 reference;

        readonly Dictionary<ImportedObstacleActor, long> knocked = new Dictionary<ImportedObstacleActor, long>();

        public int Index => index;
        public double Clock => ObstacleClock.Now + phase;   // its own clock
        // ... and as its box is drawn: a physics body, between its last two steps - a step behind.
        public double DrawnClock => Clock - (Application.isPlaying ? Time.fixedDeltaTime : 0f);
        public Transform Meat => meat;                      // its lump (TigerMotion has it in its teeth)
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
            var s = T.TigerNow(k, t);
            does = s.does;
            Vector3 p = T.TigerStands(k, s, out float pitch, out float roll);
            turn = Quaternion.Euler(pitch, s.yaw, roll);
            return p + Vector3.up * (T.TigH * .5f - s.lie * .45f);
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Middle(index, time, out turn, out _) - reference;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            var now = T.TigerNow(index, Clock);
            bool round = T.Turning(now);
            if (!T.Running(now) && !round) return;
            long run = T.TigerRun(now);
            Vector3 half = new Vector3(T.TigW * .5f + .15f, T.TigH * .5f + .25f, T.TigL * .5f + .15f);
            Vector3 push = T.Ahead(now.yaw) * T.TigPush + Vector3.up * T.TigLift;
            foreach (var actor in MenagerieReach.Actors(transform.position, half, transform.rotation))
            {
                if (!actor.CanReceiveObstacle) continue;
                if (knocked.TryGetValue(actor, out long last) && last == run) continue;
                knocked[actor] = run;
                if (round)
                {
                    Vector3 away = transform.parent.InverseTransformVector(actor.Position - transform.position);
                    away.y = 0f;
                    push = (away.sqrMagnitude > 1e-4f ? away.normalized : T.Ahead(now.yaw)) * T.TigShove + Vector3.up * T.TigLift;
                }
                actor.AddObstacleHit(transform.parent.TransformDirection(push), T.TigKnock);
                CourseHitSound.Hit(actor.gameObject.transform, round ? RoyalMenagerieSound.HitTigerSide : RoyalMenagerieSound.HitTiger, actor.Position, 1f);   // 12-28: heard on every PC
                Knocked++;
            }
        }

        void LateUpdate() => PosePicture(DrawnClock);

        public void PosePicture(double time)
        {
            var now = T.TigerNow(index, time);
            var lump = T.TigerLump(index, now);
            if (meat != null)
            {
                meat.localPosition = T.LumpAt(index, lump, out Quaternion lies);
                meat.localRotation = lies;
            }
            // The winch turns with the rope: as far as the lump has come up its line, over its drum.
            if (wheel != null)
                wheel.localRotation = Quaternion.Euler(0f, T.YawUp(T.LineB[index]) + T.LineTurn(index, T.WinchR), 0f)
                                    * Quaternion.Euler(0f, 0f, Mathf.Repeat(lump.m / .45f * Mathf.Rad2Deg, 360f));       // about its axle (local z)
            if (rump != null)
                rump.localRotation = Quaternion.Euler(0f, now.does == T.TigerDoes.Wiggle ? 14f * Mathf.Sin(now.age * 6f * Mathf.PI * 2f) : 0f, 0f);
        }
    }
}
