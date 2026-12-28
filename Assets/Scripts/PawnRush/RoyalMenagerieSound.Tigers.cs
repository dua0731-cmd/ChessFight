using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-28, sign 1: the six tigers on the meat lines (the list's B1, C1 - C17). All of it from the turn's own numbers
    // (T.TigerNow): the growl a second before the spring, a paw where and when the gallop puts it, the meat and its winch as
    // fast as the lump goes. Heard from the three nearest; the growl from all six. What happens on the hill top (its winches too) is
    // heard further off than the list had it: the way passes 20 m below.
    public sealed partial class RoyalMenagerieSound
    {
        public const int HitTiger = 140, HitTigerSide = 141, HitPouch = 142;      // CourseHitSound's kinds: the menagerie's own from 140
        const float GrowlLead = 1f, PawAhead = 1.7f;

        sealed class Tiger
        {
            public MeatLineTiger device;
            public T.TigerState was;
            public bool known, slid;
            public AudioSource drag, winch;
            public float m, speed, loud, wind;
        }

        readonly List<Tiger> tigers = new List<Tiger>();
        readonly List<Vector3> tigerAt = new List<Vector3>(), lumpAt = new List<Vector3>(), winchAt = new List<Vector3>();

        void FindTigers()
        {
            foreach (var d in frame.GetComponentsInChildren<MeatLineTiger>(true))
                tigers.Add(new Tiger { device = d, drag = Loop("RmMeatDrag", d.Index, 3f, 16f), winch = Loop("RmWinchTurn", d.Index, 6f, 36f) });
            CourseHitSound.Heard += OnHeard;
        }

        void OnDestroy()
        {
            CourseHitSound.Heard -= OnHeard;
            foreach (var p in pools) if (p != null) p.Splashed -= OnSplash;
        }

        void OnHeard(int kind, Vector3 at, float strength)
        {
            if (!ready) return;
            if (kind == HitTiger) Play(Take("RmTigerHit", 2), at, 7f, 28f);                  // C16
            else if (kind == HitTigerSide) Play("RmTigerShove", at, 5f, 20f);                // C17
            else if (kind == HitPouch) Play("RmPouchBounce", at, 5f, 20f);                   // C46
        }

        Vector3 TigerSpot(int k, float up) => World(T.TigerStands(k, T.TigerNow(k, DeviceNow(k)), out _, out _) + Vector3.up * up);
        double DeviceNow(int k) { foreach (var t in tigers) if (t.device.Index == k) return t.device.Clock; return 0.0; }

        void Tigers(bool ticks, float dt)
        {
            tigerAt.Clear(); lumpAt.Clear(); winchAt.Clear();
            foreach (var t in tigers)
            {
                int k = t.device.Index;
                var s = T.TigerNow(k, t.device.Clock);
                var l = T.TigerLump(k, s);
                tigerAt.Add(World(T.TigerStands(k, s, out _, out _) + Vector3.up));
                lumpAt.Add(World(T.LumpAt(k, l, out _)));
                winchAt.Add(World(T.LineGround(k, T.WinchR, 1.3f)));
            }
            for (int i = 0; i < tigers.Count; i++)
            {
                var t = tigers[i];
                int k = t.device.Index;
                var s = T.TigerNow(k, t.device.Clock);
                var l = T.TigerLump(k, s);
                float v = t.known && ticks ? Mathf.Abs(l.m - t.m) / dt : 0f;
                if (v > 40f) v = 0f;
                t.speed = Mathf.Lerp(t.speed, v, 1f - Mathf.Exp(-14f * dt));
                t.m = l.m;
                if (t.known && ticks) Tiger1(k, s, t, tigerAt[i], lumpAt[i], Among(tigerAt[i], tigerAt, 3));
                // C10, C14: the meat in its groove and the winch that lets it out or takes it in
                float slides = l.held < .5f && t.speed > .3f && Among(lumpAt[i], lumpAt, 2) ? Mathf.Clamp01(t.speed / 6f) : 0f;
                float winds = t.speed > .3f && Among(winchAt[i], winchAt, 2) ? Mathf.Clamp01(t.speed / 5f) : 0f;
                t.loud = Mathf.MoveTowards(t.loud, slides, dt * 6f);
                t.wind = Mathf.MoveTowards(t.wind, winds, dt * 5f);
                Hold(t.drag, "RmMeatDrag", lumpAt[i], t.loud, Mathf.Lerp(.78f, 1.15f, t.speed / T.LumpV));
                Hold(t.winch, "RmWinchTurn", winchAt[i], t.wind, Mathf.Lerp(.75f, 1.2f, t.speed / T.LumpV));
                bool slidNow = l.held < .5f && t.speed > 1f;
                if (t.slid && !slidNow && ticks && s.does != T.TigerDoes.EatTop) Play(Take("RmRopeSway", 2), Rope(k, l.m), 2f, 10f, .8f);   // C15: come to rest
                t.slid = slidNow;
                t.was = s;
                t.known = true;
            }
        }

        // The rope over the lane: between the winch and the lump, no further off than the hill's foot.
        Vector3 Rope(int k, float m) => World(T.LineSpot(k, Mathf.Lerp(m, T.LineOut(k, T.WinchR), .4f), 0f, .6f));

        void Tiger1(int k, in T.TigerState s, Tiger t, Vector3 at, Vector3 meat, bool near)
        {
            var was = t.was;
            bool fresh = s.does != was.does || s.turn != was.turn;
            float from = fresh ? -1f : was.at, age = fresh ? -1f : was.age, now = s.at, aged = s.age;
            bool P(float u) => from < u && now >= u;
            bool A(float u) => age < u && aged >= u;
            switch (s.does)
            {
                case T.TigerDoes.Wiggle:
                    if (A(Mathf.Max(0f, s.length - GrowlLead))) Ride(Take("RmTigerGrowl", 3), () => TigerSpot(k, 1f), 10f, 42f, Among(at, tigerAt, 2) ? 1f : .8f);   // B1
                    if (A(s.length - .9f) || A(s.length - .4f)) Play(Take("RmTigerRump", 2), at - Vector3.up * .6f, 5f, 28f);                          // C1
                    if (fresh && near) Play(Take("RmRopeSway", 2), Rope(k, T.TigerLump(k, s).m), 2f, 10f);                                                   // C15: let down
                    break;
                case T.TigerDoes.Spring:
                    if (P(.16f)) Play(Take("RmTigerSpring", 2), at - Vector3.up * .7f, 8f, 36f);                                                              // C2
                    break;
                case T.TigerDoes.Down:
                    if (near && A(.1f)) Ride(Take("RmTigerRush", 2), () => TigerSpot(k, 1.2f), 4f, 24f, .65f, .97f);                                          // C5
                    if (A(Mathf.Max(.5f, s.length - .95f))) Ride(Take("RmTigerRush", 2), () => TigerSpot(k, 1.2f), 4f, 24f, 1f, 1.04f);
                    if (near) Gallop(k, s, was, fresh, TigerMoves.StrideDown);
                    break;
                case T.TigerDoes.Up:
                    if (near) Gallop(k, s, was, fresh, TigerMoves.StrideUp);
                    break;
                case T.TigerDoes.EatRail:
                {
                    var move = T.RailOf(s);
                    if (P(.06f)) Play(Take("RmTigerBrake", 2), at - Vector3.up * .8f, 4f, 20f);                                                               // C6
                    if (P(move.bite)) Play(Take("RmTigerBite", 2), meat, 4f, 18f);                                                                            // C7
                    if (P(T.TearFrom + .02f)) Ride(Take("RmTigerTear", 3), () => TigerSpot(k, .9f), 4f, 18f);                                                 // C8
                    if (P(T.TearFrom + .30f)) Ride(Take("RmTigerTear", 3), () => TigerSpot(k, .9f), 4f, 18f, .85f, 1.05f);
                    if (P(T.TearFrom)) Play(Take("RmMeatRope", 3), Rope(k, t.m), 3f, 18f, .7f);                                                               // C13
                    if (P(move.letGo)) Play(Take("RmMeatRope", 3), Rope(k, t.m), 3f, 18f);
                    if (Among(at, tigerAt, 2)) TurnPaws(k, s, move, from, now, move.turnFrom - .1f);
                    break;
                }
                case T.TigerDoes.EatTop:
                {
                    var move = TigerMoves.Top;
                    if (near && P(move.bite)) Play(Take("RmTigerBite", 2), meat, 4f, 18f, .6f);
                    if (Among(at, tigerAt, 2)) TurnPaws(k, s, move, from, now, move.turnFrom - .1f);
                    if (P(move.turnFrom + .25f)) Ride(Take("RmTigerChew", 2), () => TigerSpot(k, .9f), 5f, 28f);                                      // C12
                    if (P(move.letGo)) Play(Take("RmMeatDrop", 2), meat, 6f, 30f);                                                                           // C11
                    break;
                }
            }
        }

        // C3, C4: the two forepaws of each stride, where they come down. Heard as far as the rush down the hill lasts (user 12-28:
        // "호랑이 발 소리 더 잘 들리면 좋을 듯"): it is what tells how near the tiger is.
        void Gallop(int k, in T.TigerState s, in T.TigerState was, bool fresh, float stride)
        {
            int whole = Mathf.Max(1, Mathf.RoundToInt(s.runs / stride));
            float n0 = fresh ? TigerMoves.Gate : TigerMoves.Gate + whole * was.run / s.runs, n1 = TigerMoves.Gate + whole * s.run / s.runs;
            for (int i = 0; i < 2; i++)
            {
                float beat = TigerMoves.RunBeats[i * 4];
                if (Mathf.Floor(n0 - beat) == Mathf.Floor(n1 - beat)) continue;
                Vector3 p = T.TigerTrackAt(k, s.turn, s.does == T.TigerDoes.Up, s.run + PawAhead, out _);
                bool grass = T.Radius(p) >= T.BankFoot;
                Play(grass ? Take("RmTigerPawGrass", 3) : Take("RmTigerPawStone", 4), World(T.OnGround(p)), 9f, 36f, i == 1 ? 1f : .8f, i == 1 ? 1f : 1.06f);
            }
        }

        // C9: its forepaws as it goes round, where the movement sets them down.
        void TurnPaws(int k, in T.TigerState s, TigerMove move, float from, float now, float since)
        {
            for (int i = 0; i < 2; i++)
            {
                var paw = move.paws[i];
                for (int g = 0; g + 3 < paw.Length; g += 4)
                {
                    float down = paw[g];
                    if (down < since || !(from < down && now >= down)) continue;
                    Play(Take("RmTigerTurnPaw", 2), World(T.OnGround(T.TigerMoveSpot(k, s, paw[g + 2], paw[g + 3]))), 3f, 12f);
                }
            }
        }
    }
}
