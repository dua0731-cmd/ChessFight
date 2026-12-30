using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // Promotion pads (-botPads; the skill chat, 12-20: in r24-mr37..39 the bots took a pad 12 times of 144 on offer - they
    // walked past them - and the reworked skills will need bots that promote). In a mini-game section, a pawn of the team
    // the pad serves, its pad unused and within PadFar m on about its floor, goes and stands on it until the cards come
    // (PawnRushPromotion.HoldSeconds; the runner's Promote picks one). One bot a pad at a time (the first to claim it), and
    // only a type that would: a safe player or a newcomer half the time, the rest always. Given up after PadMost s.
    // Logged: pad_go, pad_off (why).
    // Round 26: on by default (r25-mr43, seed 49400: 34 promotions from 48 pad runs in 12 matches; rescues 40 against
    // r24-mr39's 53 on the same seed without pads - the pads cost no clearing). -botNoPads: as before.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool PadsOn = System.Array.IndexOf(BotPlayConfig.Args, "-botNoPads") < 0;
        const float PadFar = 14f, PadMost = 9f;

        sealed class PadRun
        {
            public StationPromotion Pad;
            public float Since;
        }

        readonly Dictionary<Bot, PadRun> padRuns = new Dictionary<Bot, PadRun>();
        readonly Dictionary<StationPromotion, Bot> padClaims = new Dictionary<StationPromotion, Bot>();
        readonly HashSet<StationPromotion> padTried = new HashSet<StationPromotion>();
        readonly Dictionary<Bot, int> padSkipSection = new Dictionary<Bot, int>();

        bool PadStep(Bot b, float clock, ref PawnInput input)
        {
            if (!PadsOn || b.Pawn == null || b.Pawn.Hips == null || round == null || b.Section < 0 || b.Section >= round.Sections.Count) return false;
            if (!(b.Driver is IPromotable promotable) || !PawnRushPromotion.CanPromote(promotable.Piece)) { PadDrop(b, null); return false; }
            var hips = b.Pawn.Hips.position;
            if (padRuns.TryGetValue(b, out var run))
            {
                var pad = run.Pad;
                if (pad == null || pad.Used || clock - run.Since > PadMost)
                {
                    PadDrop(b, pad == null ? "gone" : pad.Used ? "used" : "time");
                    return false;
                }
                if (b.Pawn.State != PawnState.Active) return false;   // (floored on the way: up, and on to it)
                Vector3 to = pad.transform.position - hips;
                to.y = 0f;
                input = default;
                input.aim = to.sqrMagnitude > .01f ? to.normalized : (Vector3)b.Pawn.Facing;
                if (to.magnitude > .35f)
                {
                    // (12-27: up on to the dais and round what stands on it; straight at the pad it stood against the dais' edge
                    // till its time was up, and of the ten pads bots had to themselves in the matches of 12-26 they took four)
                    if (b.Smart != null && !NoBrawl && !SmartBot.NoRoomFight) b.Smart.RoomGo(b.Pawn, pad.transform.position, true, ref input);
                    else input.move = to.normalized * Mathf.Min(1f, to.magnitude);
                }
                b.Waiting = true;   // (the net's clock stands while it holds the pad)
                return true;
            }
            if (padSkipSection.TryGetValue(b, out int skip) && skip == b.Section) return false;
            if (!MiniGameAt(b.Section)) return false;
            var station = TeamStation(round.Sections[b.Section], b.Team);
            var p = station != null ? station.GetComponentInChildren<StationPromotion>() : null;
            if (!PadFree(p, b)) p = PawnRushPlus.PadsEach > 1 && station != null ? station.SecondPromotion : null;   // (R1257: two a section)
            if (!PadFree(p, b)) return false;
            Vector3 rel = p.transform.position - hips;
            if (Mathf.Abs(rel.y) > 2f) return false;
            rel.y = 0f;
            if (rel.magnitude > PadFar || b.Pawn.State != PawnState.Active || PadForPerson(b)) return false;
            // the type decides whether it bothers (once a section)
            padSkipSection[b] = b.Section;
            if (minds.TryGetValue(b, out var m) && (m.Type.Id == "safe" || m.Type.Id == "newcomer") && m.R.NextDouble() < .5) return false;
            padClaims[p] = b;
            padRuns[b] = new PadRun { Pad = p, Since = clock };
            padSkipSection.Remove(b);
            log?.Line("pad_go", clock).S("bot", b.Name).I("team", b.Team).I("idx", b.Section).F("d", rel.magnitude, "0.#").End();
            world?.Line("pad_go")?.S("bot", b.Name).I("team", b.Team).I("idx", b.Section).F("d", rel.magnitude, "0.#").End();
            return false;
        }

        bool PadFree(StationPromotion p, Bot b) =>
            p != null && !p.Used && !padTried.Contains(p) && !(padClaims.TryGetValue(p, out var who) && who != b && padRuns.ContainsKey(who));

        // A person of its team, still a pawn, is in the room or about to come into it: the pad is his to take.
        const float PadComing = 30f;                  // m before the section's end from where on he is about to come
        bool PadForPerson(Bot b)
        {
            foreach (var o in bots)
            {
                if (!o.IsSeat || o.Team != b.Team || o.Pawn == null || !(o.Driver is IPromotable p) || !PawnRushPromotion.CanPromote(p.Piece)) continue;
                if (o.Section == b.Section || o.Section == b.Section - 1 && o.RouteLength - o.Along < PadComing) return true;
            }
            return false;
        }

        void PadDrop(Bot b, string why)
        {
            if (!padRuns.TryGetValue(b, out var run)) return;
            padRuns.Remove(b);
            if (run.Pad != null)
            {
                padClaims.Remove(run.Pad);
                if (why == "time") padTried.Add(run.Pad);
            }
            if (why == null) return;
            log?.Line("pad_off", RaceClock).S("bot", b.Name).S("why", why).End();
            world?.Line("pad_off")?.S("bot", b.Name).S("why", why).End();
        }
    }
}
