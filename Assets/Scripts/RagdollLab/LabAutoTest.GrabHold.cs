using System.Collections;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1155 (12-26, dy): what a hold does to the two (RagdollPawn.GrabHold.cs). Each of the six pieces holds another one once and is held once:
    ///   the grip        is where the mitten is drawn, also while the held one is dragged along
    ///   the captor      drags it along, faster at a sprint and faster still in leaps
    ///   the held one    slows that down: walking the other way, sprinting, leaping, each more than the one before
    ///   a kerb          the captor hops onto it, as anybody who walks into one, and takes the held one along
    ///   by the waist    at a walk it stays on its feet, also when it is let go of
    ///   by the head     taken in a leap it is bent down and goes over, and let go of it falls just so
    ///   over            it gets up again when it steps along with the hand; and what throws the hand off it (a pad, a skill) does not floor it
    ///   a click         throws the body that is held, also when the captor's other hand lies on a hand of it
    ///   the floor       that it lies on is nothing to hold on to: with the grab key down it is dragged along all the same, and gets up when it is let go of
    /// And one that poses its own body (Sword Fight, PoseOverride) holds and is held as it was before all this. The grip is set by what is drawn,
    /// so frames are the game's own here too. Run alone: RagdollLab.exe -batchmode -nographics -ragdollAutoTest r.txt -ragdollOnly GrabHold
    /// </summary>
    public partial class LabAutoTest
    {
        /// <summary>What the two do once a hand has hold, and what came of it.</summary>
        sealed class HoldPlay
        {
            public float captor = -1f, held;                      // which way along the lane: 1 on, -1 back, times how fast
            public float heldFrom;                                // s from which on the held one does that
            public bool captorSprints, captorLeaps, heldSprints, heldLeaps, fromAbove, kerb, thrown, sword;
            public bool clings;                                   // the held one has its own grab key down all the time, also when it is let go of
            public bool grips, head, runs, over, up, let;         // it had hold; by the head; the held one sprinted in it; went over; was on its feet at the end; is down after it is let go of
            public float speed, tilt, gap, rise;                  // m/s that the held one is dragged; degrees; m from the mitten to the grip, on average; m that it is higher up at the end
            public float clung;                                   // s that the held one held on to something that is nobody
            public float whip, shake;                             // m/s by one click: of the hand that the captor's other one lies on; of the whole body
        }

        static readonly (PieceKind captor, PieceKind held)[] HoldPairs =
        {
            (PieceKind.Pawn, PieceKind.Rook), (PieceKind.Rook, PieceKind.Bishop), (PieceKind.Knight, PieceKind.King),
            (PieceKind.Bishop, PieceKind.Pawn), (PieceKind.Queen, PieceKind.Knight), (PieceKind.King, PieceKind.Queen),
        };

        const float HoldLong = 2.4f, HoldFrom = 1f, HoldOver = 60f, HoldGap = 0.07f;       // s; s; degrees; m from the mitten to the grip in any pair: one that goes over to another place takes a moment
        const float HoldLeapFrom = 1.7f;                                                   // m away from which a captor leaps at the other's head
        const float HoldKerbFrom = 1.2f, HoldKerbHigh = 0.24f;                             // m behind the captor; m
        const float HoldDragged = 0.8f, HoldRises = 1.5f;                                  // m/s of one that lies there, 1.2 to 1.5 at a walk; s after which it is on its feet again
        const float HoldWhip = 12f;                                                        // m/s: 7 at the most, and 17 to 30 with the whole throw in that hand
        static readonly Vector3 HoldLane = new Vector3(200f, 0f, 200f);

        IEnumerator GrabHold()
        {
            float speed = Time.timeScale;
            Time.timeScale = 1f;
            Time.captureFramerate = 60;
            var floor = new GameObject("grab-hold-floor");
            floor.transform.position = HoldLane + Vector3.down * 0.5f;
            floor.AddComponent<BoxCollider>().size = new Vector3(60f, 1f, 60f);

            int n = HoldPairs.Length, plays = 0, held = 0, up = 0, heads = 0, over = 0, let = 0, rises = 0, faster = 0, slower = 0, climbs = 0;
            float gap = 0f, gapMost = 0f, lean = 0f, weakest = 9f, lowest = 9f;
            string gapBy = "-", leanBy = "-", weakestBy = "-", lowestBy = "-";
            var way = new float[3];
            var against = new float[4];
            foreach (var (a, b) in HoldPairs)
            {
                string pair = ChessPieces.Name(a) + "→" + ChessPieces.Name(b);
                var walk = new HoldPlay();
                var sprint = new HoldPlay { captorSprints = true };
                var leap = new HoldPlay { captorSprints = true, captorLeaps = true };
                var walksOff = new HoldPlay { held = 1f };
                var runsOff = new HoldPlay { held = 1f, heldSprints = true };
                var leapsOff = new HoldPlay { held = 1f, heldSprints = true, heldLeaps = true };
                var head = new HoldPlay { fromAbove = true };
                var steps = new HoldPlay { fromAbove = true, held = -1f, heldFrom = 0.5f * HoldLong };
                var kerb = new HoldPlay { kerb = true };
                foreach (var play in new[] { walk, sprint, leap, walksOff, runsOff, leapsOff, head, steps, kerb })
                {
                    yield return GrabHoldPlay(a, b, play);
                    plays++;
                    if (play.grips) held++;
                }
                foreach (var play in new[] { walk, walksOff })
                {
                    gap += play.gap / (2 * n);
                    if (play.gap > gapMost) { gapMost = play.gap; gapBy = pair; }
                }
                way[0] += walk.speed / n;
                way[1] += sprint.speed / n;
                way[2] += leap.speed / n;
                if (sprint.speed > walk.speed + 0.2f && leap.speed > sprint.speed + 0.2f) faster++;
                against[0] += walk.speed / n;
                against[1] += walksOff.speed / n;
                against[2] += runsOff.speed / n;
                against[3] += leapsOff.speed / n;
                if (walksOff.speed < walk.speed - 0.4f && leapsOff.speed < walksOff.speed - 0.2f) slower++;
                if (walksOff.speed < weakest) { weakest = walksOff.speed; weakestBy = pair; }
                if (walk.tilt > lean) { lean = walk.tilt; leanBy = pair; }
                if (!walk.over && !walk.let) up++;
                if (head.head) heads++;
                if (head.over) over++;
                if (head.let) let++;
                if (steps.over && steps.up) rises++;
                if (kerb.rise > HoldKerbHigh * 0.8f) climbs++;
                if (kerb.rise < lowest) { lowest = kerb.rise; lowestBy = pair; }
            }
            Report("붙잡기, 손이 보이는 곳이 붙잡는 지점", held == plays && gap < 0.04f && gapMost < HoldGap,
                $"잡은 것 {held}/{plays}, 그려진 손과 붙잡은 지점 사이 평균 {gap * 100f:F1} cm, 가장 먼 짝 평균 {gapMost * 100f:F1} cm ({gapBy})");
            Report("붙잡기, 붙잡은 쪽이 걷기 · 달리기 · 점프 달리기로 저마다 다른 빠르기로 끌고 감", faster >= n - 1 && way[0] > 1.4f && way[1] > way[0] + 0.4f && way[2] > way[1] + 0.4f,
                $"평균 {way[0]:F1} / {way[1]:F1} / {way[2]:F1} m/s, 셋이 뚜렷이 다른 짝 {faster}/{n}");
            Report("붙잡기, 잡힌 쪽이 버틸수록 느리게 끌려감 (가만히 · 걷기 · 달리기 · 점프)",
                slower >= n - 1 && weakest > 0f && against[1] < against[0] - 0.6f && against[2] < against[1] - 0.2f && against[3] < against[2] && against[3] > -0.2f,
                $"평균 {against[0]:F1} / {against[1]:F1} / {against[2]:F1} / {against[3]:F1} m/s, 뚜렷이 느려진 짝 {slower}/{n}, 걸어서 버티는 상대를 가장 느리게 끈 짝 {weakest:F1} m/s ({weakestBy})");
            Report("붙잡기, 끌고 낮은 턱을 올라감", climbs == n, $"높이 {HoldKerbHigh * 100f:F0} cm 턱을 함께 올라간 짝 {climbs}/{n}, 가장 낮게 올라간 짝 {lowest * 100f:F0} cm ({lowestBy})");
            Report("붙잡기, 허리를 잡고 걸어서 끌면 선 채로 끌려오고 놓아도 서 있음", up == n, $"서 있는 짝 {up}/{n}, 가장 많이 기운 각도 {lean:F0}° ({leanBy})");
            Report("붙잡기, 점프해서 머리를 잡고 끌면 넘어지고 놓으면 그대로 쓰러짐", heads == n && over == n && let == n,
                $"머리를 잡은 짝 {heads}/{n}, 넘어진 짝 {over}/{n}, 놓은 뒤 쓰러진 짝 {let}/{n}");
            Report("붙잡기, 넘어진 채 끌려가다가 걸어 나가면 일어섬", rises == n, $"다시 일어선 짝 {rises}/{n}");

            int dragged = 0, stands = 0;
            float clung = 0f, stuck = 9f;
            string stuckBy = "-";
            foreach (var (a, b) in HoldPairs)
            {
                var clings = new HoldPlay { fromAbove = true, clings = true };
                yield return GrabHoldPlay(a, b, clings);
                if (clings.over && clings.speed > HoldDragged) dragged++;
                if (clings.let && clings.up) stands++;
                clung = Mathf.Max(clung, clings.clung);
                if (clings.speed < stuck) { stuck = clings.speed; stuckBy = ChessPieces.Name(a) + "→" + ChessPieces.Name(b); }
            }
            Report("붙잡기, 잡기 키를 누르고 있어도 누운 바닥은 붙잡지 않음 (그대로 끌려가고, 놓으면 일어섬)", dragged == n && stands == n && clung < 0.1f,
                $"끌려간 짝 {dragged}/{n}, 가장 느린 짝 {stuck:F1} m/s ({stuckBy}), 놓은 뒤 일어선 짝 {stands}/{n}, 바닥을 붙잡은 시간 {clung:F1}초까지");

            var thrown = new HoldPlay { fromAbove = true, thrown = true };
            yield return GrabHoldPlay(PieceKind.Rook, PieceKind.King, thrown);
            Report("붙잡기, 넘어진 채 잡혀 있어도 발판이나 스킬이 손을 떨쳐 내면 쓰러지지 않음", thrown.over && !thrown.let && thrown.up,
                $"넘어짐 {thrown.over}, 떨쳐 낸 뒤 쓰러짐 {thrown.let}, 서 있음 {thrown.up}");

            int onHand = 0;
            float whips = 0f, throws = 9f;
            foreach (var (a, b) in HoldPairs)
            {
                foreach (bool left in new[] { true, false })
                {
                    var click = new HoldPlay();
                    yield return GrabHoldClick(a, b, left, click);
                    if (!click.grips) continue;   // (it came down elsewhere)
                    onHand++;
                    whips = Mathf.Max(whips, click.whip);
                    throws = Mathf.Min(throws, click.shake);
                }
            }
            Report("붙잡기, 다른 손이 상대의 손에 얹혀 있어도 버둥대는 힘은 붙잡힌 몸에 실림", onHand >= 2 * n - 2 && whips < HoldWhip,
                $"상대의 손에 얹힌 짝 {onHand}/{2 * n}, 그 손이 가장 빠를 때 {whips:F1} m/s, 몸이 가장 덜 흔들린 짝 {throws:F2} m/s");

            var sword = new HoldPlay { held = 1f, heldSprints = true, sword = true };
            yield return GrabHoldPlay(PieceKind.Knight, PieceKind.Queen, sword);
            Report("붙잡기, 검술 대결은 전과 같음", sword.grips && sword.gap < 0f && !sword.runs && !sword.let,
                $"잡음 {sword.grips}, 붙잡는 지점을 옮기지 않음 {sword.gap < 0f}, 잡힌 채 달리지 못함 {!sword.runs}, 놓아도 쓰러뜨리지 않음 {!sword.let}");
            Destroy(floor);
            Time.captureFramerate = 0;
            Time.timeScale = speed;
        }

        /// <summary>
        /// One hand of the captor has the body, the other one came down on a hand of the held one, as it often does when the two meet at an angle
        /// (with 18 of 100 clicks in the matches of 12-26). A click throws what is held, and that is the body: m/s that the hand on which the other
        /// one lies flies at, seen from its own chest, and that the body gets.
        /// </summary>
        IEnumerator GrabHoldClick(PieceKind a, PieceKind b, bool left, HoldPlay play)
        {
            var captor = SpawnRush(HoldLane, Vector3.forward, "hold-captor");
            var other = SpawnRush(HoldLane + Vector3.forward * 0.95f, Vector3.back, "hold-held");
            captor.Team = Teams.White;
            other.Team = Teams.Black;
            captor.SetPiece(a);
            other.SetPiece(b);
            PawnHand has = left ? captor.handL : captor.handR, lies = left ? captor.handR : captor.handL, hand = null;
            yield return Sim(0.8f);
            for (int i = 0; i < 400 && captor.GripAgeOn(other) < 0f; i++)
            {
                lies.Release(0.3f);   // the other one takes hold first, and carries it
                yield return Sim(Dt, () => Drive(captor, Vector3.forward * 0.4f, grab: true));
            }
            yield return Sim(0.45f, () => Drive(captor, Vector3.zero, grab: true));

            lies.Release();
            for (int i = 0; i < 60 && !lies.IsHolding; i++)
            {
                hand = (other.handL.Center - lies.Center).sqrMagnitude < (other.handR.Center - lies.Center).sqrMagnitude ? other.handL : other.handR;
                hand.body.position += lies.Center - hand.Center;
                yield return Sim(Dt, () => Drive(captor, Vector3.zero, grab: true));
            }
            yield return Sim(0.3f, () => Drive(captor, Vector3.zero, grab: true));
            play.grips = hand != null && lies.HeldBody == hand.body && has.Pivots;
            Rigidbody chest = other.bodies[(int)BodyId.Chest];
            Vector3 was = ComVelocity(other);
            bool clicked = false;
            yield return Sim(0.06f, () =>
            {
                Drive(captor, Vector3.zero, grab: true);
                Drive(other, Vector3.zero, shove: !clicked);
                clicked = true;
                if (hand != null) play.whip = Mathf.Max(play.whip, (hand.body.linearVelocity - chest.linearVelocity).magnitude);
                play.shake = Mathf.Max(play.shake, (ComVelocity(other) - was).magnitude);
            });
            yield return Clear();
        }

        IEnumerator GrabHoldPlay(PieceKind a, PieceKind b, HoldPlay play)
        {
            var captor = SpawnRush(HoldLane, Vector3.forward, "hold-captor");
            var other = SpawnRush(HoldLane + Vector3.forward * (play.fromAbove ? HoldLeapFrom + 0.6f : 0.95f), Vector3.back, "hold-held");
            captor.Team = Teams.White;
            other.Team = Teams.Black;
            captor.SetPiece(a);
            other.SetPiece(b);
            if (play.sword) captor.PoseOverride = other.PoseOverride = _ => null;
            GameObject step = null;
            if (play.kerb)
            {
                step = new GameObject("grab-hold-kerb");
                step.transform.position = HoldLane + new Vector3(0f, HoldKerbHigh - 0.5f, -HoldKerbFrom - 10f);
                step.AddComponent<BoxCollider>().size = new Vector3(8f, 1f, 20f);
            }
            yield return Sim(0.8f);
            int leapt = -1;
            for (int i = 0; i < 400 && captor.GripAgeOn(other) < 0f; i++)
            {
                if (play.fromAbove && leapt < 0 && Flat(other.Hips.position - captor.Hips.position).magnitude < HoldLeapFrom) leapt = i;
                bool leaps = play.fromAbove && leapt >= 0 && i - leapt < 3, reaches = !play.fromAbove || leapt >= 0 && i - leapt > 8;
                yield return Sim(Dt, () => Drive(captor, Vector3.forward * (play.fromAbove ? 1f : 0.4f), jump: leaps, grab: reaches));
            }
            bool inAir = !captor.Grounded;
            yield return Sim(play.fromAbove ? 0.6f : 0.45f, () => Drive(captor, Vector3.zero, grab: true));
            play.grips = captor.GripAgeOn(other) >= 0f;
            play.head = inAir && (captor.handL.HeldBody == other.bodies[(int)BodyId.Head] || captor.handR.HeldBody == other.bodies[(int)BodyId.Head]);

            float t = 0f, from = 0f, low = other.Hips.position.y;
            var stood = new float[2];
            int seen = 0, frame = -1, side = -1;
            Vector3 at = default;
            yield return Sim(HoldLong, () =>
            {
                stood[0] = captor.Grounded ? stood[0] + Dt : 0f;
                stood[1] = other.Grounded ? stood[1] + Dt : 0f;
                bool acts = t >= play.heldFrom;
                Drive(captor, Vector3.forward * play.captor, jump: play.captorLeaps && stood[0] > 0.05f, grab: true, sprint: play.captorSprints);
                Drive(other, Vector3.forward * (acts ? play.held : 0f), jump: acts && play.heldLeaps && stood[1] > 0.05f, sprint: acts && play.heldSprints, grab: play.clings);
                if (other.HoldingEnvironment()) play.clung += Dt;
                if (t < HoldFrom) from = other.Hips.position.z;
                t += Dt;
                play.runs |= other.Sprinting;
                float tilt = other.HipsTilt;
                play.tilt = Mathf.Max(play.tilt, tilt);
                play.over |= tilt > HoldOver;
                play.up = tilt < HoldOver * 0.5f;
                // What is drawn is still the frame before this one: so is the place it has to be at. (And a step of the physics behind that:
                // 2 cm at a walk.)
                if (Time.frameCount != frame && side >= 0)
                {
                    float off = (Middle(DrawnPoints(captor, 1f, side == 0 ? "LeftHand" : "RightHand")) - at).magnitude;
                    play.gap += off;
                    seen++;
                }
                frame = Time.frameCount;
                side = captor.handL.Pivots ? 0 : captor.handR.Pivots ? 1 : -1;
                if (side >= 0) at = (side == 0 ? captor.handL : captor.handR).Pivot;
            });
            play.speed = (from - other.Hips.position.z) / (HoldLong - HoldFrom);
            play.rise = other.Hips.position.y - low;
            play.grips &= captor.GripAgeOn(other) >= 0f;
            play.gap = seen > 0 ? play.gap / seen : -1f;

            int falls = other.Knockdowns;
            if (play.thrown) other.Launch(Vector3.up * 5f);   // (RagdollPawn.ReleaseHolders, as the skills that shake a hand off)
            yield return Sim(0.5f, () => { Drive(captor, Vector3.zero); Drive(other, Vector3.zero, grab: play.clings); });
            play.let = other.Knockdowns > falls && other.HipsTilt > 45f;
            if (play.clings)
            {
                yield return Sim(HoldRises, () =>
                {
                    Drive(captor, Vector3.back);   // (it goes: else the one on the floor has it by the leg)
                    Drive(other, Vector3.zero, grab: true);
                    if (other.HoldingEnvironment()) play.clung += Dt;
                });
            }
            if (play.thrown || play.clings) play.up = other.State == PawnState.Active && other.HipsTilt < HoldOver * 0.5f;
            if (step != null) Destroy(step);
            yield return Clear();
        }
    }
}
