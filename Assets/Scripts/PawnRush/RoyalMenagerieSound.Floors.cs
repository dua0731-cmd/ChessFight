using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-28: what the menagerie sounds like underfoot (the list's A1 - A19) and what a pawn's weight does to it: the
    // saddle's rings (C34), the net's ropes (C35), the bridge's planks (C76), a fall into the ha-ha's sand (D3) and the giraffes'
    // straw (D4). The pink slabs keep the shared dry step.
    public sealed partial class RoyalMenagerieSound
    {
        const float NewStepGain = .5f, WetFor = 6f, LookEvery = .12f;
        const float ChessCell = 1.12f, ChessR0 = T.TierR0 - .035f + .32f, ChessR1 = T.TierR1 + .035f;   // rm_z5_observatory.py chess_top

        CourseSurfaceSound marble, walnut, carpet, sand, wet;
        Collider saddle, net;
        readonly List<(Vector3 a, Vector3 b)> carpets = new List<(Vector3, Vector3)>();
        readonly List<(Vector3 at, float until)> wetPlanks = new List<(Vector3, float)>();      // in the frame

        // A mark on an object of its own, for a floor that is asked place by place.
        CourseSurfaceSound Underfoot(string name, string step, int steps, float stepGain, string land, int lands, float landGain)
        {
            var go = new GameObject("Menagerie floor " + name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<CourseSurfaceSound>();
            Set(s, step, steps, stepGain, land, lands, landGain);
            return s;
        }

        static void Set(CourseSurfaceSound s, string step, int steps, float stepGain, string land, int lands, float landGain)
        {
            s.flopGain = 0f;                       // a body coming down flat sounds the shared '털썩' alone (user 12-27)
            s.step = step;
            s.stepTakes = steps;
            s.stepGain = stepGain;
            s.land = land;
            s.landTakes = lands;
            s.landGain = landGain;
        }

        static CourseSurfaceSound Mark(Collider c)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
            s.flopGain = 0f;
            return s;
        }

        static CourseSurfaceSound Boards(Collider c)
        {
            if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
            var s = Mark(c);
            Set(s, null, 1, 1f, WoodLand, 3, 1f);  // (the steps are WoodFloor's)
            return s;
        }

        static void Sand(CourseSurfaceSound s) => Set(s, Shared + "SandWalk", 6, .35f, Shared + "SandLand", 4, .5f);
        static void Marble(CourseSurfaceSound s) => Set(s, Jewel + "JwMarbleStep", 6, .5f, Jewel + "JwMarbleLand", 3, .79f);

        void MarkFloors()
        {
            marble = Underfoot("marble", null, 1, 1f, null, 1, 1f);
            Marble(marble);
            sand = Underfoot("sand", null, 1, 1f, null, 1, 1f);
            Sand(sand);
            walnut = Underfoot("walnut", WoodStep, 1, .3f, WoodLand, 3, 1f);
            carpet = Underfoot("carpet", Jewel + "JwCarpetStep", 6, .5f, Jewel + "JwCarpetLand", 3, .519f);
            wet = Underfoot("wet planks", Folder + "RmWetPlankStep", 6, NewStepGain, Folder + "RmWetPlankLand", 3, 1f);
            LayCarpets();
            int marked = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                string n = c.name;
                marked++;
                if (n == "RM cage floor") Mark(c).now = p => Pit(Local(p));
                else if (n == "RM east tier" || n == "RM north-east tier" || n.StartsWith("RM north tier", StringComparison.Ordinal)) Mark(c).now = p => OnCarpet(Local(p)) ? carpet : null;
                else if (n == "RM tigers' hill") Set(Mark(c), Folder + "RmGrassStep", 6, NewStepGain, Folder + "RmGrassLand", 3, 1f);
                else if (n == "RM wall elephant's saddle")
                {
                    if (c.GetComponent<SaddleFloor>() == null) c.gameObject.AddComponent<SaddleFloor>();
                    Set(Mark(c), null, 1, 1f, Jewel + "JwCarpetLand", 3, .519f);
                    saddle = c;
                }
                else if (n == "RM wall elephant's saddle net (held)")
                {
                    var s = Mark(c);
                    s.climb = Folder + "RmClimbRope";
                    s.climbGain = VolumeOf("RmClimbRope");
                    net = c;
                }
                else if (n == "RM giraffe's step" || n == "RM giraffe's stand") Boards(c);
                else if (n == "RM giraffe's rack") Set(Mark(c), Shared + "HayWalk", 6, .24f, Shared + "HayLand", 3, .6f);
                else if (n == "RM giraffe pen's floor") Set(Mark(c), Shared + "StrawWalk", 6, .23f, Shared + "StrawLand", 4, .4f);
                else if (n.StartsWith("RM giraffe's ", StringComparison.Ordinal) && n != "RM giraffe's stand post" || n == "RM palm's floor" || n == "RM hand's finger")
                    Set(Mark(c), Folder + "RmHideStep", 6, NewStepGain, Folder + "RmHideLand", 3, 1f);
                else if (n == "RM beach")
                {
                    var s = Mark(c);
                    Sand(s);
                    s.now = p => OnCarpet(Local(p)) ? carpet : null;
                }
                else if (n == "RM C bridge's deck") Boards(c).now = p => Wet(Local(p)) ? wet : null;
                else if (n == "RM orangutans' plate" || n.StartsWith("RM orangutans' step ", StringComparison.Ordinal)) Mark(c).now = p => Chess(Local(p));
                else if (n == "RM observatory's base" || n == "RM observatory's floor")
                {
                    var s = Mark(c);
                    Marble(s);
                    s.now = p => OnCarpet(Local(p)) ? carpet : null;
                }
                else if (n == "RM observatory bridge") Boards(c).now = p => OnCarpet(Local(p)) ? carpet : null;
                else marked--;
            }
            if (Application.isPlaying) Debug.Log($"[왕실 동물원 소리] 바닥과 밧줄 {marked}곳에 소리를 붙임 · 카펫 {carpets.Count}줄");
        }

        // The strips RoyalMenagerieBuilder.TheWay lays, by its own rule.
        void LayCarpets()
        {
            var way = B.Way();
            for (int i = 0; i + 1 < way.Count; i++)
            {
                Vector3 a = way[i].at, c = way[i + 1].at;
                if (Mathf.Abs(a.y - c.y) > .01f) continue;
                string beat = way[i].beat;
                bool first = i == 0 || way[i - 1].beat != beat;
                if (beat == B.BeatTigers || beat == B.BeatRoos || beat == B.BeatObservatory || beat == B.BeatBoard && a.y > 1f || (beat == B.BeatNecks || beat == B.BeatPool) && first) carpets.Add((a, c));
            }
        }

        bool OnCarpet(Vector3 p)
        {
            if (p.y < .6f && Mathf.Abs(p.x) <= 1.5f && p.z >= 0f && p.z <= 9f) return true;      // the forecourt's
            foreach (var (a, b) in carpets)
            {
                if (Mathf.Abs(p.y - a.y) > .6f) continue;
                Vector2 way = new Vector2(b.x - a.x, b.z - a.z), off = new Vector2(p.x - a.x, p.z - a.z);
                float k = Mathf.Clamp01(Vector2.Dot(off, way) / Mathf.Max(1e-4f, way.sqrMagnitude));
                if ((off - way * k).sqrMagnitude <= .65f * .65f) return true;
            }
            return false;
        }

        // The pit's one floor: the carpets, the elephants' board, the ha-ha's sand; else the slabs (null: the shared step).
        CourseSurfaceSound Pit(Vector3 p)
        {
            if (OnCarpet(p)) return carpet;
            if (OnBoard(p)) return Light(p) ? marble : walnut;
            float b = T.Bearing(p);
            return b >= T.HahaB0 && b <= T.HahaB1 && T.Radius(p) >= T.TierR0 ? sand : null;
        }

        static bool OnBoard(Vector3 p) => p.x >= T.BoardX0 && p.x < T.BoardX1 && p.z >= T.BoardZ0 && p.z < T.BoardZ1;
        static bool Light(Vector3 p) => T.LightSquare(new Vector2Int(Mathf.FloorToInt((p.x - T.BoardX0) / T.Sq), Mathf.FloorToInt((p.z - T.BoardZ0) / T.Sq)));

        // The orangutans' table: its small squares as the model has them (chess_top), the squares its hands come to walnut.
        CourseSurfaceSound Chess(Vector3 p)
        {
            float b = T.Bearing(p), r = T.Radius(p);
            for (int k = 0; k < T.Orangs; k++)
            {
                if (b > T.StepB0[k] || b < T.StepB1[k]) continue;
                for (int h = 0; h < 2; h++)
                {
                    Vector3 off = Quaternion.Inverse(T.OrangTurn(k)) * (p - T.PalmHome(k, h));
                    if (Mathf.Abs(off.x) <= T.Palm * .5f && Mathf.Abs(off.z) <= T.Palm * .5f) return walnut;
                }
                int rows = Mathf.Max(1, Mathf.RoundToInt((ChessR1 - ChessR0) / ChessCell));
                float deep = (ChessR1 - ChessR0) / rows;
                int i = Mathf.Clamp(Mathf.FloorToInt((r - ChessR0) / deep), 0, rows - 1);
                float middle = ChessR0 + (i + .5f) * deep, wide = T.StepB0[k] - T.StepB1[k];
                int cells = Mathf.Max(1, Mathf.RoundToInt(wide * Mathf.Deg2Rad * middle / ChessCell));
                int j = Mathf.Clamp(Mathf.FloorToInt((b - T.StepB1[k]) / wide * cells), 0, cells - 1);
                return (i + j) % 2 == 0 ? marble : walnut;
            }
            return marble;
        }

        // A14: the planks a crocodile came up by.
        bool Wet(Vector3 p)
        {
            for (int i = wetPlanks.Count - 1; i >= 0; i--)
            {
                if (Time.time > wetPlanks[i].until) { wetPlanks.RemoveAt(i); continue; }
                Vector3 off = p - wetPlanks[i].at;
                if (off.x * off.x + off.z * off.z <= T.CrocGripR * T.CrocGripR) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ who is where

        // The pawns in a box, looked at every LookEvery s: who has come, who has gone, how far each went.
        sealed class Watch
        {
            public sealed class Seen { public Vector3 was; public float left, went; public bool here; }
            public readonly Dictionary<ILaunchable, Seen> all = new Dictionary<ILaunchable, Seen>();
            public Action<ILaunchable, Seen> come, stay;
            public Action<Vector3> gone;
            readonly List<ILaunchable> lost = new List<ILaunchable>();

            public void Look(Vector3 centre, Vector3 half, Quaternion turn)
            {
                foreach (var s in all.Values) s.here = false;
                foreach (var one in MenagerieReach.Launchables(centre, half, turn))
                {
                    Vector3 feet = one.LaunchFrom;
                    if (!all.TryGetValue(one, out var s))
                    {
                        all[one] = s = new Seen { was = feet, here = true };
                        come?.Invoke(one, s);
                        continue;
                    }
                    s.here = true;
                    s.went = new Vector2(feet.x - s.was.x, feet.z - s.was.z).magnitude;
                    s.was = feet;
                    stay?.Invoke(one, s);
                }
                lost.Clear();
                foreach (var kv in all) if (!kv.Value.here) lost.Add(kv.Key);
                foreach (var g in lost) { gone?.Invoke(all[g].was); all.Remove(g); }
            }
        }

        Watch onSaddle, onNet, inSand, inStraw, onBridge;
        float lookIn;
        int looks;

        void Watches()
        {
            onSaddle = new Watch
            {
                come = (one, s) => { s.left = .9f; Play(Take("RmSaddleJingle", 3), one.LaunchFrom, 3f, 12f); },
                stay = (one, s) => { if ((s.left -= s.went) > 0f) return; s.left = Random.Range(1.2f, 2.2f); Play(Take("RmSaddleJingle", 3), one.LaunchFrom, 3f, 12f, Random.Range(.5f, .8f)); },
            };
            Vector3 Top() { var b = net.bounds; return new Vector3(b.center.x, b.max.y, b.center.z); }
            onNet = new Watch { come = (one, s) => Play(Take("RmNetCreak", 3), Top(), 3f, 14f), gone = p => Play(Take("RmNetCreak", 3), Top(), 3f, 14f, .7f, 1.08f) };
            inSand = new Watch { come = (one, s) => { if (Local(one.LaunchFrom).y < .7f) Play("RmDitchThud", one.LaunchFrom, 5f, 22f); } };
            inStraw = new Watch { come = (one, s) => { if (Local(one.LaunchFrom).y < T.PenFloor + .7f) Play(HayHeap, one.LaunchFrom, 4f, 20f, .8f); } };
            onBridge = new Watch
            {
                come = (one, s) => s.left = Random.Range(.6f, 2f),
                stay = (one, s) =>
                {
                    if (s.went > 3f || (s.left -= s.went) > 0f || !T.OnBridge(Local(one.LaunchFrom))) return;
                    s.left = Random.Range(1.8f, 4.2f);
                    Play(Take("RmPlankCreak", 3), one.LaunchFrom, 3f, 10f, Random.Range(.7f, 1f), Random.Range(.92f, 1.08f));
                },
            };
        }

        void Feet(float dt)
        {
            if (onSaddle == null) Watches();
            if ((lookIn -= dt) > 0f) return;
            lookIn = LookEvery / 2f;                               // the near half of them one time, the others the next
            var turn = frame.rotation;
            if (++looks % 2 == 0)
            {
                if (saddle != null) { var b = saddle.bounds; if (Off(b.center) < 20f) onSaddle.Look(new Vector3(b.center.x, b.max.y + .7f, b.center.z), new Vector3(b.extents.x, .6f, b.extents.z), Quaternion.identity); }
                if (net != null) { var b = net.bounds; if (Off(b.center) < 20f) onNet.Look(b.center - frame.right * .45f, new Vector3(.45f, b.extents.y - .3f, b.extents.z), Quaternion.identity); }
                Vector3 middle = World(T.BridgeAt(T.BridgeLen * .5f) + Vector3.up * .7f);
                if (Off(middle) < 30f) onBridge.Look(middle, new Vector3(3.5f, .7f, T.BridgeLen * .5f), turn * Quaternion.LookRotation(T.BridgeHeading(T.BridgeLen * .5f)));
                return;
            }
            float mid = (T.TierR0 + T.TierR1) * .5f, deep = (T.TierR1 - T.TierR0) * .5f;
            Box(inSand, (T.HahaB0 + T.HahaB1) * .5f, .5f, 4.2f);
            Box(inStraw, (T.PenB0 + T.PenB1) * .5f, T.PenFloor + .5f, 5.4f);

            void Box(Watch w, float bearing, float up, float half)
            {
                Vector3 at = World(T.P(bearing, mid, up));
                if (Off(at) < 40f) w.Look(at, new Vector3(half, .5f, deep), turn * Quaternion.Euler(0f, bearing, 0f));
            }
        }
    }
}
