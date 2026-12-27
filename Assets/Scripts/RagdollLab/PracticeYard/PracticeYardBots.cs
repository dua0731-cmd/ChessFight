using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's pawns on the ground when nobody else is there (R877, the design's step 3; user 11-27: "튜토리얼과
    /// 미니게임에서는 봇의 지능을 넣어서 혼자 할 때도 무리 없이 할 예정", "봇도 독수리를 타서 노리게는 하지 마"): four
    /// practice pawns that walk about the yard and never get on an eagle - they are who a rider swoops on. Offline, driven
    /// by this script, nothing sent (TutorialBots' way; dark, and nobody's side: since R1159 a player may be black too, and
    /// both may grab them and use their skills on them). Each one sees, decides and reacts:
    ///   walks to spots of its own choosing, rests, keeps clear of the others, hops when stuck, comes home when it has
    ///   fallen off the map or into the moat;
    ///   an eagle flown near and low is watched (it turns to face it);
    ///   an eagle coming at it near and low: a start (it turns to look), then a short jog across its path, then out of breath
    ///   for a good while (R879: easy to catch - they are practice);
    ///   the talons open over it (the shadow red): after a moment to react it throws itself flat (a dive - a pawn lying
    ///   low cannot be taken), now and then (3 in 10); then it is out of breath and can be had;
    ///   taken, it struggles like a player (clicks with jumps) after a moment's surprise, and gets free if held long;
    ///   hit by a snowball, it goes for some snow and throws back (R1159, PracticeYardBots.Snow.cs);
    ///   with nothing else to do, one of them now and then builds a snowman (R1159 ②, PracticeYardBots.Snowman.cs).
    /// </summary>
    public sealed partial class PracticeYardBots : MonoBehaviour
    {
        // R879 (user 11-28: the bots ran off too well to be caught): they notice late, jog rather than sprint, tire soon and
        // stay tired long, and throw themselves flat only now and then.
        const float WalkInput = 0.55f, JogInput = 0.85f, FleeInput = 0.85f, FleeReaction = 0.3f;   // R898: a little quicker (0.4)
        // R884 (user 11-28: "봇도 지능 좀 더 올려"): quicker to notice and a little longer on their feet, and cleverer in
        // how they get away - far off they cut across the eagle's path; with it nearly on them (UnderRange) they run back
        // under it the way it came (a heavy bird cannot turn that fast), sprinting those last metres.
        const float UnderRange = 3.5f;
        const float WatchRange = 16f, FleeRange = 7f, FleeHeight = 7f, FleeClosing = 2f, FleeFor = 2f, FleeRest = 2.8f;
        const float DuckRange = 2.6f, DuckHeight = 4.5f, DuckChance = 0.6f, DuckRest = 3.2f;   // R898: 0.5 -> 0.6
        const float StruggleDelay = 0.7f, TapEvery = 0.25f;
        const float Spacing = 1.6f, StuckCheck = 0.8f, StuckMove = 0.12f, Inset = 0.8f, WatchTurn = 360f, SunkFor = 1.4f;

        sealed class Bot
        {
            public RagdollDriver driver;
            public GameObject root;   // what Spawn made: switched off while the bot stands down (R899)
            public Vector3 home, goal, lastPos, pinFace;
            public float pauseUntil, stuckClock, pinnedUntil, restUntil, fleeSince = -1f, duckAt = -1f, heldSince = -1f, nextTap, sunkSince = -1f;
            public bool jog, willDuck;
            public float goalBy;
            public int taps;
            public readonly Grudge grudge = new Grudge();   // R1159
        }

        Bot[] bots = new Bot[0];
        PracticeYardCourse course;
        readonly System.Random rng = new System.Random(877);
        readonly List<Material> made = new List<Material>();

        public int Count => bots.Length;
        public RagdollPawn this[int i] => i >= 0 && i < bots.Length && bots[i] != null && bots[i].driver != null ? bots[i].driver.Pawn : null;
        /// <summary>R899 (the design's §4 "사람이 적을 때": the bots fill the yard up to L.BotFill pawns): how many are out now -
        /// bot 1 .. Out walk about, the rest are stood down (their pawns switched off, not sent, not taken). Every PC of an
        /// online yard works it out from the same room data (YardNet.People), so they agree without a word sent.</summary>
        public int Out { get; private set; }
        /// <summary>The check's way to see the yard as if `people` players were in it (0: as YardNet says).</summary>
        public int PeopleForTest { get; set; }
        /// <summary>Times a bot threw itself flat under open talons (for the check).</summary>
        public int Ducks { get; private set; }

        /// <summary>The automatic check: stand bot i at a spot facing yaw for some seconds - it does not run or duck
        /// meanwhile (it still struggles when taken).</summary>
        public void PinForTest(int i, Vector3 at, float yaw, float seconds)
        {
            if (this[i] == null) return;
            var bot = bots[i];
            var face = Quaternion.Euler(0f, yaw, 0f);
            bot.driver.Teleport(at, face);
            bot.pinFace = face * Vector3.forward;
            bot.pinnedUntil = Time.time + seconds;
            bot.duckAt = bot.fleeSince = -1f;
        }

        // R900 (user 11-28: "봇은 체스 미니게임이나 피아노 구역에는 오지 않게 경로를 조정해"): the chess board and the
        // keyboard are the players' - a bot picks no spot and walks no leg into them (Walkable), turns along their edge
        // like a floor's edge (OnFloor), and one that ends up inside (dropped there by an eagle, a dive) walks out first.
        Rect[] keepOff = new Rect[0];

        /// <summary>Is a point (x, z) where the bots do not go: the chess board or the keyboard, with L.BotKeepOff round them.</summary>
        public bool Barred(Vector3 at)
        {
            var p = new Vector2(at.x, at.z);
            foreach (var r in keepOff) if (r.Contains(p)) return true;
            return false;
        }

        static Rect[] KeepOffAreas()
        {
            float half = 4f * L.ChessSquare + L.ChessFrameRim + L.BotKeepOff;
            var chess = new Rect(L.ChessCentre.x - half, L.ChessCentre.z - half, 2f * half, 2f * half);
            // R1159: the row of pieces, pads and all.
            float room = L.PieceApart * 0.5f, west = L.PieceRow.x - room;
            var pieces = new Rect(west, L.PieceRow.z - 1f, L.PieceApart * 6f + 2f * room, L.PieceBehind + 1.6f);
            return new[] { chess, YardPiano.Area(L.BotKeepOff), pieces };
        }

        // Inside a barred area: the shortest way out (to the nearest side of the area it is in), else nothing.
        Vector3 WayOut(Vector3 at)
        {
            var p = new Vector2(at.x, at.z);
            foreach (var r in keepOff)
            {
                if (!r.Contains(p)) continue;
                float w = p.x - r.xMin, e = r.xMax - p.x, s = p.y - r.yMin, n = r.yMax - p.y;
                float least = Mathf.Min(Mathf.Min(w, e), Mathf.Min(s, n));
                return least == w ? Vector3.left : least == e ? Vector3.right : least == s ? Vector3.back : Vector3.forward;
            }
            return Vector3.zero;
        }

        /// <summary>The check: of `tries` spots bot 1 would pick from `from` (a pawn's hips), how many lie where bots do not go.</summary>
        public int BarredPicksForTest(Vector3 from, int tries)
        {
            int bad = 0;
            for (int i = 0; i < tries && bots.Length > 0 && bots[0] != null; i++) if (Barred(PickSpot(bots[0], from))) bad++;
            return bad;
        }

        public void Spawn(PracticeYardCourse owner, GameObject prefab)
        {
            course = owner;
            keepOff = KeepOffAreas();
            if (prefab == null) return;
            var homes = L.BotHomes;
            bots = new Bot[homes.Length];
            for (int i = 0; i < homes.Length; i++)
            {
                var bot = new Bot { home = homes[i], goal = homes[i], lastPos = homes[i] };
                var go = Instantiate(prefab, bot.home, Quaternion.identity, transform);
                go.name = "Practice bot " + (i + 1);
                bot.driver = go.GetComponentInChildren<RagdollDriver>();
                if (bot.driver == null) { Destroy(go); continue; }
                bot.root = go;
                var pawn = bot.driver.Pawn;
                pawn.Team = Teams.None;
                pawn.DisplayName = ChessFight.Network.Loc.T("연습 상대") + " " + (i + 1);
                pawn.IsSelf = false;
                if (pawn.skin != null && pawn.skin.sharedMaterial != null)
                {
                    // Told from the players at a glance: the pawn's own material, dark.
                    var dark = new Material(pawn.skin.sharedMaterial) { color = new Color(.2f, .19f, .23f) };
                    made.Add(dark);
                    pawn.skin.sharedMaterial = dark;
                }
                MatchNameplate.Attach(pawn);
                bot.driver.Teleport(bot.home, Quaternion.Euler(0f, 90f * i, 0f));
                bots[i] = bot;
            }
        }

        void OnDestroy()
        {
            foreach (var m in made) if (m != null) Destroy(m);
        }

        // R899: bots beyond what the yard's people leave room for stand down - one not in talons goes at once (switched off
        // where it stands; it comes back at its home), one carried waits until it is let go.
        void StandDown()
        {
            int people = PeopleForTest > 0 ? PeopleForTest : course != null && course.Net != null ? course.Net.People : 1;
            Out = Mathf.Clamp(L.BotFill - people, 0, bots.Length);
            for (int i = 0; i < bots.Length; i++)
            {
                var bot = bots[i];
                if (bot == null || bot.driver == null || bot.driver.Pawn == null) continue;
                var body = bot.root;
                if (body == null) continue;
                bool want = i < Out;
                if (body.activeSelf == want) continue;
                if (!want && bot.driver.Pawn.BeingHeld) continue;
                body.SetActive(want);
                if (want)
                {
                    bot.driver.Teleport(bot.home, Quaternion.Euler(0f, 90f * i, 0f));
                    bot.goal = bot.home;
                    bot.sunkSince = bot.fleeSince = bot.duckAt = bot.heldSince = -1f;
                }
            }
        }

        void Update()
        {
            StandDown();
            // R895: on a PC that does not simulate the yard the bots are drawn from what the simulating PC sends (YardNet).
            if (course != null && course.Remote) return;
            float now = Time.time;
            WatchBuilder(now);
            for (int i = 0; i < bots.Length; i++)
            {
                var bot = bots[i];
                if (bot == null || bot.driver == null) continue;
                if (i >= Out) continue;
                var pawn = bot.driver.Pawn;
                if (pawn == null || pawn.Hips == null) continue;
                var hips = pawn.Hips.position;
                // Off the map, or in the moat for a moment (after the splash): home again.
                bool sunk = hips.y < -3f || pawn.Floating;
                if (!sunk || pawn.BeingHeld) bot.sunkSince = -1f;
                else if (bot.sunkSince < 0f) bot.sunkSince = now;
                if (hips.y < -11f || (bot.sunkSince >= 0f && now - bot.sunkSince > SunkFor))
                {
                    bot.driver.Teleport(bot.home, Quaternion.identity);
                    bot.goal = bot.home;
                    bot.sunkSince = bot.fleeSince = bot.duckAt = -1f;
                    continue;
                }
                pawn.FaceHoldRate = 0f;
                if (pawn.Snow != null) pawn.Snow.Key = false;
                if (pawn.State != PawnState.Active && !pawn.BeingHeld)
                {
                    bot.heldSince = -1f;
                    bot.driver.SetCommand(new CharacterCommand { Aim = pawn.Facing });
                    continue;
                }
                bot.driver.SetCommand(Think(i, bot, pawn, hips, now));
            }
        }

        CharacterCommand Think(int i, Bot bot, RagdollPawn pawn, Vector3 hips, float now)
        {
            var command = new CharacterCommand { Aim = pawn.Facing };

            // In the talons: a moment's surprise, then a click every quarter second, every other one with a jump.
            if (pawn.BeingHeld)
            {
                if (bot.heldSince < 0f) { bot.heldSince = now; bot.nextTap = now + StruggleDelay; }
                command.Move = Quaternion.Euler(0f, 97f * bot.taps, 0f) * Vector3.forward;
                if (now >= bot.nextTap)
                {
                    command.Shove = true;
                    command.Jump = (bot.taps++ & 1) == 0;
                    bot.nextTap = now + TapEvery;
                }
                bot.fleeSince = bot.duckAt = -1f;
                bot.restUntil = now + 1f;
                return command;
            }
            bot.heldSince = -1f;

            Vector3 move = Vector3.zero;
            bool sprint = false, decided = false;
            bool pinned = now < bot.pinnedUntil;
            if (pinned)
            {
                pawn.FaceHold = bot.pinFace;
                pawn.FaceHoldRate = WatchTurn;
                decided = true;
            }

            // The eagle that matters: the nearest one flown by somebody.
            YardEagle eagle = null;
            Vector3 toEagle = Vector3.zero;
            float d = float.MaxValue;
            if (course != null && !pinned)
                foreach (var e in course.Eagles)
                {
                    if (e == null || e.Now != YardEagle.Mode.Flying || e.Rider == null) continue;
                    var to = Flat(e.Position - hips);
                    if (to.magnitude >= d) continue;
                    d = to.magnitude;
                    toEagle = to;
                    eagle = e;
                }
            if (eagle != null && !(course != null && course.Spared(pawn)))
            {
                float above = eagle.Position.y - hips.y;
                Vector3 coming = Flat(eagle.Velocity);
                bool rested = now >= bot.restUntil;
                // The talons open over it: flat on the ground, after a moment to see it - most times.
                if (eagle.TalonsOpen && d < DuckRange && above < DuckHeight && rested)
                {
                    if (bot.duckAt < 0f)
                    {
                        bot.duckAt = now + Range(0.16f, 0.34f);
                        bot.willDuck = rng.NextDouble() < DuckChance;
                    }
                    if (now >= bot.duckAt)
                    {
                        bot.duckAt = -1f;
                        bot.restUntil = now + DuckRest;
                        if (bot.willDuck && pawn.Grounded)
                        {
                            Vector3 side = coming.sqrMagnitude > 0.25f ? Vector3.Cross(Vector3.up, coming.normalized) : pawn.Facing;
                            if (Vector3.Dot(side, -toEagle) < 0f) side = -side;
                            command.Move = side;
                            command.Aim = side;
                            command.Shove = true;   // the dive
                            command.Sprint = true;
                            Ducks++;
                            return command;
                        }
                    }
                }
                else if (!eagle.TalonsOpen) bot.duckAt = -1f;

                // Coming at it, near and low: run across its path until out of breath.
                bool atIt = d < FleeRange && above < FleeHeight && d > 0.01f && Vector3.Dot(coming, -toEagle / d) > FleeClosing;
                if (!decided && rested && (atIt || (bot.fleeSince >= 0f && d < FleeRange)))
                {
                    if (bot.fleeSince < 0f) bot.fleeSince = now;
                    float running = now - bot.fleeSince - FleeReaction;
                    if (running < 0f) { Watch(pawn, toEagle); decided = true; }   // a start: it turns to look first
                    else if (running > FleeFor) { bot.restUntil = now + FleeRest; bot.fleeSince = -1f; }
                    else
                    {
                        Vector3 across = coming.sqrMagnitude > 0.25f ? Vector3.Cross(Vector3.up, coming.normalized) : -toEagle.normalized;
                        if (Vector3.Dot(across, -toEagle) < 0f) across = -across;
                        bool under = d < UnderRange && coming.sqrMagnitude > 0.25f;
                        Vector3 way = under ? (-coming.normalized + across * 0.35f).normalized : across;
                        move = OnFloor(hips, way) * (under ? 1f : FleeInput);
                        sprint = under && pawn.Stamina > 0.2f;   // only the last metres: a bot that sprints all the way is never caught
                        decided = true;
                    }
                }
                else if (d > FleeRange + 1.5f) bot.fleeSince = -1f;
                // Near but not coming (or out of breath): it stands and watches it.
                if (!decided && d < WatchRange && above < FleeHeight + 4f && !rested) { Watch(pawn, toEagle); decided = true; }
            }
            else bot.fleeSince = bot.duckAt = -1f;

            if (!decided) decided = ThrowBack(bot, pawn, hips, now, ref command, ref move);   // R1159
            if (!decided) decided = Build(bot, pawn, hips, now, ref command, ref move);       // R1159 ②
            if (!decided) move = Wander(bot, pawn, hips, eagle != null && d < WatchRange ? toEagle : Vector3.zero, now);
            // R900: on the chess board or the keyboard (an eagle dropped it there, a dive carried it in): out first.
            var outward = pinned ? Vector3.zero : WayOut(hips);
            if (outward != Vector3.zero)
            {
                move = outward * JogInput;
                bot.goal = hips + outward * 2.5f;   // then a fresh spot from outside
                bot.goalBy = now + 1f;
                bot.pauseUntil = 0f;
            }
            move = KeepApart(i, hips, move);
            // R898: never off a floor's edge (into the moat, off a platform) - it turns along the edge instead.
            if (move.sqrMagnitude > 0.01f && pawn.Grounded) { float push = move.magnitude; move = OnFloor(hips, move / push) * push; }

            // Stuck against something while trying to go: hop.
            if (now - bot.stuckClock >= StuckCheck)
            {
                bool tried = move.sqrMagnitude > 0.09f && pawn.Grounded;
                command.Jump = tried && Flat(hips - bot.lastPos).magnitude < StuckMove;
                bot.lastPos = hips;
                bot.stuckClock = now;
            }
            command.Move = Vector3.ClampMagnitude(move, 1f);
            command.Sprint = sprint;
            if (move.sqrMagnitude > 0.01f && pawn.FaceHoldRate <= 0f) command.Aim = move.normalized;
            return command;
        }

        // Its own spots in the yard: walk (sometimes jog) there, rest a moment (watching an eagle that is near), pick another.
        Vector3 Wander(Bot bot, RagdollPawn pawn, Vector3 hips, Vector3 toWatch, float now)
        {
            var to = Flat(bot.goal - hips);
            // R898: the whole map is theirs. A way that turns out to be shut (a wall, an edge it would not step off, a
            // spot it has been walking to for too long) is given up for another.
            if (to.magnitude >= 0.6f && (now > bot.goalBy || !Floor(hips + to.normalized * 0.9f, hips.y, out _)
                                         || (!Barred(hips) && Barred(hips + to.normalized * 0.9f)))) to = Vector3.zero;
            if (to.magnitude < 0.6f)
            {
                if (bot.pauseUntil <= 0f) bot.pauseUntil = now + Range(0.5f, 1.8f);
                if (now < bot.pauseUntil)
                {
                    Watch(pawn, toWatch);
                    return Vector3.zero;
                }
                bot.pauseUntil = 0f;
                bot.goal = PickSpot(bot, hips);
                bot.goalBy = now + 6f + Flat(bot.goal - hips).magnitude / 2.2f;
                bot.jog = rng.NextDouble() < 0.35;
                to = Flat(bot.goal - hips);
            }
            return to.normalized * (bot.jog ? JogInput : WalkInput);
        }

        Vector3 PickSpot(Bot bot, Vector3 from)
        {
            // R898: anywhere on the map it can walk to in a straight line from here (floor all the way, no wall, no
            // step higher than a pawn takes in its stride) - half the tries near, half anywhere; the further the better,
            // away from where the others are going. Leg by leg this takes it all over the map's floors.
            var yard = L.BotRoam;
            Vector3 best = from;
            float bestScore = float.MinValue;
            for (int tries = 0; tries < 12; tries++)
            {
                Vector3 spot;
                if (tries % 2 == 0)
                {
                    float turn = Range(0f, 360f), far = Range(4f, 16f);
                    spot = from + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far;
                }
                else spot = new Vector3(Range(yard.xMin, yard.xMax), 0f, Range(yard.yMin, yard.yMax));
                spot.y = from.y;
                if (!yard.Contains(new Vector2(spot.x, spot.z)) || !Walkable(from, spot)) continue;
                float score = Mathf.Min(Flat(spot - from).magnitude, 18f);
                foreach (var other in bots)
                    if (other != null && other != bot) score = Mathf.Min(score, Flat(spot - other.goal).magnitude * 1.5f);
                if (score > bestScore) { bestScore = score; best = spot; }
            }
            return best;
        }

        static void Watch(RagdollPawn pawn, Vector3 to)
        {
            if (to.sqrMagnitude < 0.01f) return;
            pawn.FaceHold = to.normalized;
            pawn.FaceHoldRate = WatchTurn;
        }

        Vector3 KeepApart(int i, Vector3 hips, Vector3 move)
        {
            for (int j = 0; j < bots.Length; j++)
            {
                if (j == i || this[j] == null) continue;
                var off = Flat(hips - this[j].Hips.position);
                float d = off.magnitude;
                if (d > 0.01f && d < Spacing) move += off / d * ((Spacing - d) / Spacing);
            }
            return move;
        }

        // ------------------------------------------------------------------ the floor (R898: the whole map)

        readonly RaycastHit[] probe = new RaycastHit[16];
        const float StepUp = 0.45f, Ahead = 0.9f;

        // The fixed floor under a point within reach of a pawn standing at height `fromY` (its hips): not a pawn, an
        // eagle's body or anything else that moves, not the moat's water (it has no floor).
        bool Floor(Vector3 at, float fromY, out float y)
        {
            y = 0f;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, fromY + 1.2f, at.z), Vector3.down, probe, 3.2f, ~0, QueryTriggerInteraction.Ignore);
            float top = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (probe[i].collider == null || probe[i].collider.attachedRigidbody != null) continue;
                if (probe[i].point.y > top) top = probe[i].point.y;
            }
            if (top == float.MinValue) return false;
            y = top;
            return true;
        }

        // Nothing fixed stands in the way from one point to the next at knee and chest height.
        bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 way = Flat(to - from);
            float far = way.magnitude;
            if (far < 0.01f) return true;
            for (int pass = 0; pass < 2; pass++)
            {
                int n = Physics.RaycastNonAlloc(from + Vector3.up * (pass == 0 ? 0.25f : 0.75f), way / far, probe, far, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (probe[i].collider != null && probe[i].collider.attachedRigidbody == null) return false;
            }
            return true;
        }

        // A straight walk from `from` (a pawn's hips) to `to`: floor all the way, each stride no step up or down more
        // than a pawn takes, no wall.
        bool Walkable(Vector3 from, Vector3 to)
        {
            if (!Floor(from, from.y, out float y)) return false;
            float hips = from.y - y;
            Vector3 way = Flat(to - from);
            float far = way.magnitude;
            if (far < 0.5f) return false;
            Vector3 dir = way / far, at = from;
            for (float gone = 0.8f; gone < far + 0.8f; gone += 0.8f)
            {
                Vector3 next = from + dir * Mathf.Min(gone, far);
                if (Barred(next)) return false;   // R900: not across the chess board or the keyboard
                if (!Floor(next, y + hips, out float there) || Mathf.Abs(there - y) > StepUp) return false;
                next.y = there + hips;
                if (!Clear(at, next)) return false;
                at = next;
                y = there;
            }
            return true;
        }

        // A heading kept on the floor: as asked if there is floor a stride ahead (and no drop), else the nearest turn
        // either way that has; none: it stops.
        Vector3 OnFloor(Vector3 hips, Vector3 dir)
        {
            dir = Flat(dir);
            if (dir.sqrMagnitude < 0.01f) return Vector3.zero;
            dir.Normalize();
            if (!Floor(hips, hips.y, out float here)) return dir;   // in the air: nothing to keep to
            bool inside = Barred(hips);   // R900: outside the chess board and the keyboard, their edge is kept like a floor's
            for (int k = 0; k < 7; k++)
            {
                float turn = k == 0 ? 0f : (k % 2 == 1 ? 1f : -1f) * 40f * ((k + 1) / 2);
                Vector3 way = Quaternion.Euler(0f, turn, 0f) * dir;
                if (!inside && Barred(hips + way * Ahead)) continue;
                if (Floor(hips + way * Ahead, hips.y, out float there) && here - there < StepUp + 0.2f) return way;
            }
            return Vector3.zero;
        }

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
