using UnityEngine;

namespace ChessFight.Game
{
    // R1127 ⑦ (12-26, the user's recording of a mini-game's way out: "미니게임 구간에서 다음 장애물 코스로 넘어갈 때 카메라가
    // 급격히 줌 인되는 버그가 있어 ... 프리팹과 프리팹 사이의 경계에서 발생하는 것 같아"; and 12-21 already: "그럴거면 차라리
    // 처음부터 가까워져야"). What the follow camera does about a wall that is about to come between it and the piece.
    //
    // Until now it knew only the present: a piece runs through a gate and turns, the gate's wall is suddenly on the line,
    // and the camera, 6 m behind, had to be at 3 m the same moment - a cut, or a jump eased over a few frames. Nothing of
    // that is a surprise, though: which way the piece runs and which way the view turns is known. So each frame the camera
    // looks up to half a second on - the piece moved on as it moves now, the view turned on as it turns now (fading: a
    // hand stops) - and asks CameraSight the same question for then: is the piece shown from where I stand? If a wall will
    // be between by then, and stays between for Lasting (what only flits past is not come in for, as before), it starts
    // coming in now, at the pace the time left asks for.
    //
    // It only ever asks for less distance than the camera has, never for more; the rules of what is a wall and what is
    // looked past (CameraSight, CameraThin) are the same ones. Standing still with a still view it does nothing.
    public sealed class CameraForesight
    {
        // Off: the camera knows the present only (a switch for comparing in the scans).
        public static bool Enabled = true;

        // How far ahead: Looks looks Gap seconds apart, set off a quarter of a gap further every frame, so that four
        // frames see every 0.04 s of it. A wall between for less than Lasting is waited out (OrbitCamera.HideGrace).
        const int Looks = 3, Sets = 4;
        const float Gap = .16f, Lasting = .15f;
        // The turn of the view: how softly it is taken (s), how fast it may be (degrees a second), how soon it is taken to
        // stop (s). The piece: at most this fast (m/s; a thrown one is not followed into the distance).
        const float TurnTime = .06f, TurnMost = 240f, TurnFade = .45f, SpeedMost = 7f;
        // Under both of these nothing is looked for (m/s, degrees a second).
        const float SpeedLeast = .8f, TurnLeast = 15f;
        // The highest step it is taken to go up (m).
        const float StepMost = .7f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Enabled = true;

        float lastYaw, turn;
        int phase;
        // What each set of looks last saw: a wall `at` seconds from now that lets the camera stand `distance` out. Kept until
        // the set's turn comes round again, so that a wall only some of the sets meet draws the camera in evenly.
        struct Sight
        {
            public bool wall;
            public float at, distance;
        }
        readonly Sight[] sights = new Sight[Sets];

        // One frame's question.
        struct View
        {
            public Vector3 pivot, body, along;     // the aim point, the piece's steady point, the way it moves (unit, level)
            public float speed, room;              // how fast, and how far before a wall
            public float yaw, pitch, turn;
            public float reach, radius;
            public Transform own;
            public RaycastHit[] hits;
            public Collider[] found;
            public bool falling;
        }

        // Whether a wall will be between: `distance` - how far from the aim point the camera may stand then - and `within`
        // - in how many seconds. Of several looks, the one that asks for the most haste. `drift`: how the aim point moves;
        // `standing`: how far the camera stands. `falling`: the piece falls (CameraFall) - only what the eye itself would be in counts
        // then, not whether the piece is shown, and only while the view turns: going along with the piece the camera just stops there.
        public bool Coming(Vector3 pivot, Vector3 body, Vector3 drift, float yaw, float pitch, float standing, float reach, float radius,
                           Transform own, RaycastHit[] hits, Collider[] found, bool cut, bool falling, float dt, out float distance, out float within)
        {
            distance = within = 0f;
            float turned = cut || dt < 1e-4f ? 0f : Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / dt, -TurnMost, TurnMost);
            lastYaw = yaw;
            turn = cut ? 0f : Mathf.Lerp(turn, turned, 1f - Mathf.Exp(-dt / TurnTime));
            phase = (phase + 1) % Sets;
            if (cut) System.Array.Clear(sights, 0, sights.Length);
            if (!Enabled || !CameraSight.Enabled || cut) return false;
            drift = falling && Mathf.Abs(turn) < TurnLeast ? Vector3.zero : new Vector3(drift.x, 0f, drift.z);
            float speed = drift.magnitude;
            sights[phase].wall = false;
            if (speed >= SpeedLeast || Mathf.Abs(turn) >= TurnLeast)
            {
                var v = new View
                {
                    pivot = pivot, body = body, along = speed > .1f ? drift / speed : Vector3.zero, speed = Mathf.Min(speed, SpeedMost),
                    yaw = yaw, pitch = pitch, turn = turn, reach = reach, radius = radius, own = own, hits = hits, found = found, falling = falling,
                };
                if (speed > .1f) v.room = OrbitCamera.Free(pivot, v.along, v.speed * (Gap * Looks + Lasting), radius, own, hits);
                float most = 0f;
                for (int i = 0; i < Looks; i++)
                {
                    float t = Gap * (i + (phase + 1f) / Sets);
                    var then = At(v, t);
                    // (what hides the piece for a moment only is waited out; what the eye itself would be in is not)
                    if (Clear(v, then, standing) && (falling || Shown(v, then, standing) || Seen(v, At(v, t + Lasting), standing))) continue;
                    float d = Allowed(v, then, standing), h = (standing - d) / t;
                    if (h <= most) continue;
                    most = h;
                    // (`at` is brought to now just below)
                    sights[phase] = new Sight { wall = true, at = t + dt, distance = d };
                }
            }
            // of all the sets, the one that asks for the most haste
            float haste = 0f;
            for (int i = 0; i < sights.Length; i++)
            {
                if (!sights[i].wall) continue;
                sights[i].at -= dt;
                float left = Mathf.Max(sights[i].at, dt), h = (standing - sights[i].distance) / left;
                if (h <= haste) continue;
                haste = h;
                distance = sights[i].distance;
                within = left;
            }
            return haste > 0f;
        }

        // The aim point, the piece and the view at some time.
        struct Then
        {
            public Vector3 pivot, body;
            public Quaternion look;
        }

        // `t` seconds on. On a step or a slope up ahead the piece is on top of it by then, not in it.
        static Then At(in View v, float t)
        {
            var on = v.along * Mathf.Min(v.speed * t, v.room);
            var feet = v.body + on + Vector3.down * CameraSight.FeetBelow;
            if (OrbitCamera.Below(feet + Vector3.up * StepMost, StepMost, v.own, v.hits, out float drop)) on.y = StepMost - drop;
            return new Then
            {
                pivot = v.pivot + on,
                body = v.body + on,
                look = Quaternion.Euler(v.pitch, v.yaw + v.turn * TurnFade * (1f - Mathf.Exp(-t / TurnFade)), 0f),
            };
        }

        // Whether an eye `standing` back is in the clear then, and whether the piece is shown to it.
        static bool Clear(in View v, in Then then, float standing) =>
            CameraSight.Clear(then.pivot, then.pivot + then.look * Vector3.back * standing, v.radius, v.own, v.found);

        static bool Shown(in View v, in Then then, float standing) =>
            CameraSight.Shown(then.pivot + then.look * Vector3.back * standing, then.body, then.look * Vector3.right, CameraSight.SeenStay, v.own);

        static bool Seen(in View v, in Then then, float standing) => Clear(v, then, standing) && Shown(v, then, standing);

        // How far the camera may stand then.
        static float Allowed(in View v, in Then then, float standing)
        {
            Vector3 back = then.look * Vector3.back;
            float safe = OrbitCamera.Free(then.pivot, back, v.reach, v.radius, v.own, v.hits);
            if (v.falling) return CameraSight.Stay(then.pivot, back, safe, standing, standing, v.radius, v.own, v.found);
            return CameraSight.Farthest(then.pivot, back, safe, v.reach, v.radius, then.body, then.look * Vector3.right, standing, v.own, v.found);
        }
    }
}
