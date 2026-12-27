using System;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // A floating drum of the royal water garden (Bobbing platform P*) rocks under the pieces on it.
    // R543 / R544 / R635 (승규 11-10 ~ 11-13) drew that lean on the stone model alone, a few degrees over a collider that stayed
    // flat. R1173 (the user, 12-24: "보기만 좋고 아무런 기능이 없어. 차라리 더 강렬하게 흔들렸으면 좋겠어") makes it real: the
    // drum's own body tips (ObstacleMotion.tilt, on top of its bob), so the pieces stand on the very slope they see, are
    // carried by it (ImportedMovingSurface) and slip toward its low side. The numbers are Core GardenDrumRules.
    //
    // StateDrivenMover: it leans by who stands on it, not by the clock alone. Every PC steps the same spring from the pieces
    // it draws (GardenDrumDip.Online.cs), so a client's drum leans with its puppets, a snapshot behind the host's. R1194: the
    // host's lean goes with it (2 bytes a drum) and a client's is drawn to it. Only the authority's drums make anyone slip.
    // RoyalWaterGardenBuilder.Platforms adds it.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObstacleMotion))]
    public sealed partial class GardenDrumDip : MonoBehaviour, ISectionNetPart
    {
        const float DownDrag = 6f;                           // m/s2: how a piece that is down is dragged along the slope

        [SerializeField] int drum;                           // 0..7
        [SerializeField] float radius = 3f;

        GardenDrumRules.Rock rock;
        Quaternion before = Quaternion.identity, now = Quaternion.identity;
        double stepKey = double.NaN, stepClock;
        bool calm;

        // R767: a piece came down on it, falling at this many m/s (1.5 .. 9) - GardenFloatSound's hollow 통.
        public event Action<float> Landed;

        // Degrees off level, and how fast it is rocking (degrees/s).
        public float Tilt => (float)GardenDrumRules.Tilt(rock);
        public float RockSpeed => (float)Math.Sqrt(rock.SpeedX * rock.SpeedX + rock.SpeedZ * rock.SpeedZ);

        // R1056: the easy way's calm water (GardenRelief) - it rights itself and rocks no more, so the lotus leaves that
        // rest on its rim stay on it. A landing still sounds.
        public void Calm() => calm = true;

        // For the builder: on an inactive object, before it wakes.
        public void Configure(int drum, float radius)
        {
            this.drum = drum;
            this.radius = radius;
        }

        void Awake()
        {
            // It starts as the swell alone has it, not level and swinging out.
            GardenDrumRules.Swell(drum, ObstacleClock.Now, out rock.X, out rock.Z);
            before = now = Turn();
            GetComponent<ObstacleMotion>().tilt = TiltAt;
        }

        void FixedUpdate()
        {
            Step();
            if (!ObstacleClock.Authority || calm) return;
            GardenDrumRules.Slide(rock, out double x, out double z);
            var slide = Section(new Vector3((float)x, 0f, (float)z));
            if (slide.sqrMagnitude < 1e-4f) return;
            foreach (var actor in standing)
            {
                if (!actor.CanReceiveObstacle || actor.Blow(slide)) continue;
                actor.Accelerate(slide.normalized * DownDrag, slide.magnitude, Time.fixedDeltaTime);
            }
        }

        // Once a physics step, for whoever asks first: a rider's FixedUpdate may run before the drum's (Obstacle.Step does
        // the same).
        void Step()
        {
            double key = Time.fixedTimeAsDouble;
            if (key == stepKey) return;
            stepKey = key;
            stepClock = ObstacleClock.Now;
            float dt = Time.fixedDeltaTime;
            Gather(Time.fixedTime, dt);
            GardenDrumRules.Step(ref rock, drum, stepClock, load.x, load.y, calm, dt);
            if (!ObstacleClock.Authority) Follow(dt);
            before = now;
            now = Turn();
        }

        // The lean at the end of this physics step, or (asked for the clock a step ago) at its start.
        Quaternion TiltAt(double clock)
        {
            if (Time.inFixedTimeStep) Step();
            return clock > stepClock - Time.fixedDeltaTime * .5 ? now : before;
        }

        Quaternion Turn()
        {
            float angle = Tilt;
            if (angle < .001f) return Quaternion.identity;
            // Turning about up x side tips that side down.
            var side = Section(new Vector3((float)rock.X / angle, 0f, (float)rock.Z / angle));
            return Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, side));
        }

        // The rules' east and north are the section's own: a round may stand the garden any way round.
        Vector3 Section(Vector3 v) => transform.parent != null ? transform.parent.TransformDirection(v) : v;
        Vector3 ToSection(Vector3 v) => transform.parent != null ? transform.parent.InverseTransformDirection(v) : v;

        void Land(Vector2 offset, float fall)
        {
            fall = Mathf.Clamp(fall, 1.5f, 9f);
            Landed?.Invoke(fall);
            if (!calm) GardenDrumRules.Land(ref rock, offset.x, offset.y, fall);
        }
    }
}
