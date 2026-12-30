using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The alchemy lab's first stretch (R1122, 2026-12-29): the entry plate, the walk over the lead pipe, the posts with their
    // shields, and the two bellows (al_stem.py). The bellows are five pieces each: the frame stands with the rest, the
    // leather, the back plate, the crank and the rod to the cam shaft are moved here by the device clock (AlchemyBellows).
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Hang[] Stem =
        {
            new Hang
            {
                zone = "Stem", model = "AL_Stem",
                covers = new[] { "AL entry plate", "AL stem pipe", "AL bellows cam shaft", "AL bellows board", "AL bellows nozzle" },
                off = new[] { "AL bellows rod", "AL bellows leather*" },
            },
        };

        static readonly Action<RoyalAlchemyLabDressing> StemBellows = d =>
        {
            if (!d.Models.Exists(m => m.name == "AL_Stem (model)")) return;
            for (int k = 0; k < RoyalAlchemyLabBuilder.BellowsZ.Length; k++)
            {
                var go = new GameObject("AL bellows moving " + (k + 1));
                go.transform.SetParent(d.Frame, false);
                float z = RoyalAlchemyLabBuilder.BellowsZ[k];
                go.transform.localPosition = new Vector3(RoyalAlchemyLabBuilder.BellowsX0, RoyalAlchemyLabBuilder.StemY(z) + AlchemyBellows.Axis, z);
                go.AddComponent<AlchemyBellows>().Set(d, k);
            }
            var boards = new List<Transform>();
            Find(d.transform, "AL bellows board", boards);
            foreach (var board in boards) FitBoard(d.Frame, board);
        };

        // The grey board (x 5.2 .. 9, 5 x 5 m) as wide in front as behind: its corners stood up to 0.9 m out of the model there, in the
        // air. In Play its collider is the bellows' own shape: the front plate (3.24 m), then the leather, out to the back plate (4.7 m)
        // half swollen. Still not to be held (NoClimbSurface stays), still too tall to jump on from the walk.
        static void FitBoard(Transform frame, Transform board)
        {
            var box = board.GetComponent<BoxCollider>();
            if (box == null) return;
            float near = float.MaxValue;
            int k = 0;
            for (int i = 0; i < RoyalAlchemyLabBuilder.BellowsZ.Length; i++)
            {
                float off = Mathf.Abs(frame.InverseTransformPoint(board.position).z - RoyalAlchemyLabBuilder.BellowsZ[i]);
                if (off < near) { near = off; k = i; }
            }
            var o = new Vector3(RoyalAlchemyLabBuilder.BellowsX0, RoyalAlchemyLabBuilder.StemY(RoyalAlchemyLabBuilder.BellowsZ[k]) + AlchemyBellows.Axis, RoyalAlchemyLabBuilder.BellowsZ[k]);
            var points = new List<Vector3>();
            foreach (var (x, half) in new[] { (-.36f, 1.62f), (0f, 1.62f), (3f, 2.35f), (3.38f, 2.35f) })
                for (int q = 0; q < 4; q++)
                    points.Add(board.InverseTransformPoint(frame.TransformPoint(o + new Vector3(x, q < 2 ? -half : half, q == 0 || q == 3 ? -half : half))));
            var faces = new List<int>();
            void Quad(int a, int b, int c, int e) { faces.AddRange(new[] { a, b, c, a, c, e }); }
            for (int r = 0; r < 3; r++)
                for (int q = 0; q < 4; q++)
                    Quad(r * 4 + q, r * 4 + (q + 1) % 4, (r + 1) * 4 + (q + 1) % 4, (r + 1) * 4 + q);
            Quad(3, 2, 1, 0);
            Quad(12, 13, 14, 15);
            var mesh = new Mesh { name = "AL bellows hull" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces, 0);
            var hull = board.gameObject.AddComponent<MeshCollider>();
            hull.sharedMaterial = box.sharedMaterial;
            hull.convex = true;
            hull.sharedMesh = mesh;
            box.enabled = false;
        }
    }

    // One bellows' four moving pieces on the device clock: as the leather fills over GustTell s the back plate slides out 0.8 m,
    // pushed by the crank the cam's rod turns; all of it falls back while it blows. al_stem.py's pose(), its numbers.
    public sealed class AlchemyBellows : MonoBehaviour, IAlchemyPicture
    {
        public const float Axis = 1.3f;                                    // its middle over the walk
        const float Rest = 2.6f, Travel = .8f, PinX = 3.7f, PinY = 3.1f, ShortArm = 1.9f, LongArm = 2.5f;

        int bellows;
        Transform leather, back, crank, rod;

        public void Set(RoyalAlchemyLabDressing d, int which)
        {
            bellows = which;
            leather = Part(d, "Leather");
            back = Part(d, "Back");
            crank = Part(d, "Crank");
            rod = Part(d, "Rod" + (which + 1));
            crank.localPosition = new Vector3(PinX, PinY, 0f);
            PosePicture(ObstacleClock.Now);
        }

        Transform Part(RoyalAlchemyLabDressing d, string name)
        {
            var t = new GameObject("AL bellows " + name.ToLowerInvariant()).transform;
            t.SetParent(transform, false);
            d.HangOn(t, "Stem", "AL_Bellows" + name);
            return t;
        }

        // 0 empty .. 1 full: full exactly as the gust begins, empty as it ends.
        public static float Swell(int bellows, double time)
        {
            double p = RoyalAlchemyLabTimes.GustPhase(bellows, time);
            if (RoyalAlchemyLabTimes.GustOn(bellows, time)) return Mathf.SmoothStep(1f, 0f, (float)(p / RoyalAlchemyLabTimes.Gust));
            if (!RoyalAlchemyLabTimes.GustTelling(bellows, time)) return 0f;
            return Mathf.SmoothStep(0f, 1f, (float)((p - (RoyalAlchemyLabTimes.GustCycle - RoyalAlchemyLabTimes.GustTell)) / RoyalAlchemyLabTimes.GustTell));
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (rod == null) return;
            float swell = Swell(bellows, time), turn = Mathf.Asin(Travel * .5f / LongArm) * (1f - 2f * swell);
            leather.localScale = new Vector3(1f + Travel / Rest * swell, 1f + .05f * swell, 1f + .05f * swell);
            back.localPosition = new Vector3(Rest + Travel * swell, 0f, 0f);
            crank.localRotation = Quaternion.Euler(0f, 0f, -turn * Mathf.Rad2Deg);
            rod.localPosition = new Vector3(PinX - ShortArm * Mathf.Cos(turn), PinY + ShortArm * Mathf.Sin(turn), 0f);
        }
    }
}
