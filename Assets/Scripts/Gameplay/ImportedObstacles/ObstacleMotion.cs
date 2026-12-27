using System;
using ChessFight.Gameplay;
using UnityEngine;
namespace ChessFight.ProtectKing
{
    public enum MotionKind { Translate, Rotate, Gate }
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ObstacleMotion : MonoBehaviour
    {
        public MotionKind kind;
        public Vector3 axis=Vector3.right;
        public float distance=4,period=5,phase,degreesPerSecond=60;
        public bool shove=true,useLocalTranslationAxes;
        Rigidbody body; ImportedMovingSurface surface;
        Vector3 origin; Quaternion rotation;
        // R1173: a lean on top of the motion, given for a clock time, that is not the clock's alone (a garden drum under the
        // pieces on it, GardenDrumDip). Kept out of Evaluate: that stays a pure function of the clock, which the bots read
        // ahead (BotEyes).
        [NonSerialized] public Func<double,Quaternion> tilt;
        public Quaternion Tilt=>tilt!=null?tilt(ObstacleClock.Now):Quaternion.identity;
        Pose Posed(double time)
        {
            var pose=Evaluate(time);
            if(tilt!=null)pose.rotation=tilt(time)*pose.rotation;
            return pose;
        }
        void Awake()
        {
            body=GetComponent<Rigidbody>(); body.isKinematic=true; body.useGravity=false;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            origin=transform.position; rotation=transform.rotation;
            ImportedMovingSurface.Bind(body,Posed,()=>isActiveAndEnabled);
            surface=GetComponent<ImportedMovingSurface>();
            var first=Evaluate(ObstacleClock.Now);body.position=first.position;body.rotation=first.rotation;
        }
        Pose Evaluate(double time)
        {
            var unit=axis.sqrMagnitude>.001f?axis.normalized:Vector3.right;
            if(kind!=MotionKind.Rotate && useLocalTranslationAxes)unit=rotation*unit;
            if(kind==MotionKind.Rotate)return new Pose(origin,rotation*Quaternion.AngleAxis((float)((time*degreesPerSecond+phase*360)%360),unit));
            float wave=(float)Math.Sin((time/Math.Max(.5f,period)+phase)%1 * Math.PI*2);
            float fraction=kind==MotionKind.Gate?Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.35f,.35f,wave)):wave;
            if(restFrom>=0 && time>restFrom)fraction=Mathf.Lerp(fraction,restAt,Mathf.SmoothStep(0,1,(float)((time-restFrom)/Math.Max(.01f,restSeconds))));
            return new Pose(origin+unit*(distance*fraction),rotation);
        }
        // R1056 (Pawn Rush's easy way): from the clock time `from` it eases out of its back and forth and stops at
        // `to` (a fraction of its travel: -1 one end, 0 the middle, 1 the other) over `seconds` - a garden drum settling
        // on the water at its own height. Evaluate still, so who stands on it rides it down and every PC sees the same.
        double restFrom=-1; float restAt,restSeconds;
        public void RestAt(double from,float to,float seconds){restFrom=from;restAt=Mathf.Clamp(to,-1,1);restSeconds=seconds;}
        // R1058: where it was put (the middle of its travel), for what is fitted round it at rest (the hall's stone path).
        public Vector3 Origin=>origin;
        int clockJumps;
        void FixedUpdate()
        {
            var pose=Posed(ObstacleClock.Now);
            if(ObstacleClock.Cut(ref clockJumps)){body.position=pose.position;body.rotation=pose.rotation;return;}   // R1149: not swept there
            body.MovePosition(pose.position);body.MoveRotation(pose.rotation);
        }
        public Vector3 PointVelocity(Vector3 point)=>surface!=null?surface.PointVelocity(point):Vector3.zero;
    }
}
