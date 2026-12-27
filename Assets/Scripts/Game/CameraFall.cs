using UnityEngine;

namespace ChessFight.Game
{
    // R1127 ⑦ (12-27). What the follow camera does while the piece falls off the floor it stood on.
    //
    // Until now it went down after the piece at once. A quarter of a second later the floor the piece had left was between
    // the two - a floor counts as a wall (CameraSight) - so the camera came in after it, and the eye, sinking behind the
    // piece, met that floor from above and was cut in: 6 m -> 1.2 m within a tenth of a second, in three falls of ten. And a
    // race is full of falls.
    //
    // Now it stays where it is and looks after the piece:
    //   - Falling: the piece is FallLeast under the height it last stood at and going down as fast as a free fall has it by then
    //     (carried down by an eagle, let down on a rope, it is not), with no floor within StepDown of that height (a step down, a
    //     jump, a stair is none). From then on nothing brings the camera in for the view alone; the piece shows as its silhouette
    //     behind the edge (CameraSilhouette).
    //   - Held: and the camera stands over the floor the piece has left. The aim point stays at its height - it still goes
    //     along with the piece on the level - and the view tilts down after the piece once it nears the picture's lower edge.
    //   - Settling: it has landed. The aim point comes down to it again, but not so far that the eye would sink into the
    //     floor under it: the camera comes forward over the edge first, as the view asks or as the piece walks on, then down.
    //     To a piece that has landed under something - the aim point is over it - the view goes over (OrbitCamera.FlightTime).
    //   - A piece about to be put back (PutBackSoon: a kill volume has it) is not followed into the pit at all.
    // Everything is read from the followed point and the place's own floors, so a guest's own piece, which is only posed from
    // the network, is treated as the host's is.
    public sealed class CameraFall
    {
        // Off: the camera goes down after the piece at once, as before (a switch for comparing).
        public static bool Enabled = true;

        // How far under the height it last stood at, and how fast (m/s), the piece falls; a floor no further under that height
        // than StepDown is a step down. A floor within Standing under its feet, or resting for RestTime: it stands.
        public const float FallLeast = .25f, FallSpeed = 2f, StepDown = 1.6f;
        const float Standing = .3f, RestSpeed = .6f, RestTime = .12f, SpeedTime = .05f;
        // A free fall: of the speed that so deep a fall gives (Pull, m/s²: a little under the pieces' own), squared, at least Free is there
        // on top of what it had when it last stood (at most LeftMost counts) - Kept once it falls.
        const float Pull = 13f, Free = .5f, Kept = .3f, LeftMost = 5f;
        // The aim point is this far behind the piece on the level (m): it flies on past what has stopped the camera.
        const float BehindMost = 3f;
        // The camera is over a floor the piece is under: one under the eye (a ball of EyeBall) at least Under over its feet.
        // Settling keeps the eye EyeOver above it.
        const float EyeBall = .25f, Under = .3f, EyeOver = .45f;
        // Settling lasts until the aim point is within Settled of the height it belongs at; it ends at once when something has
        // been between it and the piece for ApartMost s. Someone who puts the piece back is waited for this much longer than
        // they said (s). A step this long in one frame is no fall (m).
        const float Settled = .12f, ApartMost = .25f, Line = .04f, PutBackLate = .5f, JumpStep = 4f;
        // The camera waits over the floor left for the piece to run on and take it over the edge - WaitMost s where the piece stands
        // still, three times that while it is on its way (faster than WayLeast m/s) - then comes forward over the edge by itself, looking
        // for it every EdgeStep m of its boom.
        const float WaitMost = .6f, WayLeast = 1.2f, OnWay = .33f, EdgeStep = .15f, EdgeLeast = .3f;

        float stood, left, speed, rest, apart, waited, holdAt, putBackAt = float.NegativeInfinity;
        Vector3 last;

        // Falling: nothing brings the camera in for the view alone. Held: the aim point keeps its height. Settling: landed.
        public bool Falling { get; private set; }
        public bool Held { get; private set; }
        public bool Settling { get; private set; }
        public bool Active => Falling || Settling;
        // The piece is far on already: the camera does not wait where it is any more.
        public bool Behind { get; private set; }
        // The lowest the aim point may be this frame (-infinity: as low as the piece asks).
        public float Lowest { get; private set; } = float.NegativeInfinity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Enabled = true;

        // The piece will be put back `seconds` from now (OrbitCamera.PutBackSoon).
        public void PutBack(float seconds) => putBackAt = Time.time + seconds + PutBackLate;

        // Whether the view must go over to the piece at once: it was put here (a respawn nobody told of), or it has landed under
        // something - the aim point cannot come down to it.
        public bool Moved(Vector3 body) => Active && (body - last).sqrMagnitude > JumpStep * JumpStep;
        public bool LandedUnder => Active && apart > ApartMost;

        // One frame. `body`: the piece's steady point; `point`: the aim point as it stands, `aim`: the height it is eased along,
        // moving at `rising` m/s and followed in `time` s, `belongs`: where that height belongs; `eye`: where the camera stood in
        // the last frame; `climbs`: the piece holds on to a wall.
        public void Frame(Vector3 body, Vector3 point, float aim, float rising, float time, float belongs, Vector3 eye, bool climbs, bool cut,
                          Transform own, RaycastHit[] hits, float dt)
        {
            Lowest = float.NegativeInfinity;
            if (cut || !Enabled)
            {
                stood = body.y;
                last = body;
                speed = left = rest = apart = waited = 0f;
                putBackAt = float.NegativeInfinity;
                Falling = Held = Settling = false;
                return;
            }
            float down = (last.y - body.y) / Mathf.Max(dt, 1e-4f), way = new Vector2(body.x - last.x, body.z - last.z).magnitude / Mathf.Max(dt, 1e-4f);
            last = body;
            speed = Mathf.Lerp(speed, down, 1f - Mathf.Exp(-dt / SpeedTime));
            rest = Mathf.Abs(speed) < RestSpeed ? rest + dt : 0f;
            bool stands = climbs || rest > RestTime
                || OrbitCamera.Below(body, CameraSight.FeetBelow + Standing, own, hits, out _);
            float fallen = stood - body.y;
            bool lost = Time.time < putBackAt && fallen > FallLeast;
            if (stands && !lost)
            {
                Settling |= Falling;
                stood = body.y;
                left = Mathf.Clamp(speed, -LeftMost, LeftMost);
                Falling = Held = false;
            }
            else if (!lost && (speed < FallSpeed || speed * speed - left * left < (Falling ? Kept : Free) * 2f * Pull * fallen))
            {
                Settling |= Falling;
                Falling = Held = false;
            }
            else if (!Falling && (lost || (fallen > FallLeast
                     && !OrbitCamera.Below(body, CameraSight.FeetBelow + Mathf.Max(StepDown - fallen, 0f), own, hits, out _))))
            {
                Falling = true;
                Settling = false;
            }
            Behind = new Vector2(point.x - body.x, point.z - body.z).sqrMagnitude > BehindMost * BehindMost;
            if (!Settling) apart = waited = 0f;
            if (Falling)
            {
                if (!Held && (OverFloor(body, eye, own, hits, out float deck) || lost))
                {
                    Held = true;
                    holdAt = Mathf.Max(aim + rising * time * .5f, deck + EyeOver + aim - eye.y);   // where it comes to rest from its speed
                }
                if (Held) Lowest = holdAt;
            }
            else if (Settling)
            {
                if (OverFloor(body, eye, own, hits, out float floor))
                {
                    Lowest = floor + EyeOver + aim - eye.y;
                    waited += way > WayLeast ? dt * OnWay : dt;
                }
                Settling = Mathf.Max(aim, point.y) - belongs > Settled;
                Vector3 up = point - body;
                float far = up.magnitude;
                apart = far > .1f && OrbitCamera.Free(body, up / far, far, Line, own, hits) < far - .01f ? apart + dt : 0f;
            }
        }

        // How far out the camera may stand once it has waited long enough over the floor the piece has left: as far as the edge of that
        // floor (`most` until then).
        public float Out(Vector3 body, Vector3 pivot, Vector3 back, float most, Transform own, RaycastHit[] hits)
        {
            if (!Settling || waited < WaitMost) return most;
            for (float d = most; d >= EdgeLeast; d -= EdgeStep)
                if (!OverFloor(body, pivot + back * d, own, hits, out _)) return d;
            return most;
        }

        // The camera has stopped where it is: something is in its eye's way.
        public void Stop(float aim)
        {
            Held = true;
            holdAt = aim;
        }

        // Whether the eye is over a floor that the piece is under, and how high that floor is (-infinity: it is not).
        static bool OverFloor(Vector3 body, Vector3 eye, Transform own, RaycastHit[] hits, out float floor)
        {
            floor = float.NegativeInfinity;
            float reach = eye.y - EyeBall - (body.y - CameraSight.FeetBelow + Under);
            if (reach <= 0f) return false;
            float free = OrbitCamera.Free(eye, Vector3.down, reach, EyeBall, own, hits);
            if (free > reach - .01f) return false;
            floor = eye.y - free - EyeBall;
            return true;
        }
    }
}
