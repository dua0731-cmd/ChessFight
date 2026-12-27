// What stands round the game's pose code in a match, as far as that code asks for it (cut.py cuts the code out; Story.cs plays it).
using System; using System.Collections.Generic; using ChessFight.Gameplay; using UnityEngine;
namespace ChessFight.Game { }
namespace ChessFight.RagdollLab
{
    public sealed class EagleRig : EagleBody { public EagleRig(Transform model) : base(model) { } }   // (the game's sits a rider on it besides)
    public class Hips { public Vector3 position; }
    public class RagdollPawn { public Hips Hips = new Hips(); }
    public class YardSeatNow { public bool Mounted; }
    public class PracticeYardCourse { public YardSeatNow Local = new YardSeatNow(); public RagdollPawn Pawn; }
    public static class TutorialLayout { public const float StartYaw = 0f; public static readonly Vector3 Start = Vector3.zero; }

    public sealed partial class YardEagle
    {
        public enum Mode { Perched, TakeOff, Flying, Returning, Landing, Boarding }
        Mode Now = Mode.Perched; int Index; float HeightAboveFloor = 5f; RagdollPawn Carried; bool TalonsOpen; string name = "eagle";
        PracticeYardCourse course; EagleRig rig; Vector3 pos, velocity, face, flat; float yaw, speed, climb, vy, lateral, turnRate; bool overWater;
        float skim, drag, beatPhase, beatWeight, fold, reach, hover, rise, modeAt, idleSeed, riderDrop, grip, board; int surgeCount, cryCount, bumpCount, settleCount;
        const float CryVolume = 1f; object cryClip = null; float BoardShare => board;
        void SkimWater(float dt) { } void ShadowStep(float dt) { } void SoundStep() { } void WindOffTheTips(float dt) { } void Play(object clip, float volume) { }
    }

    partial class TutorialIntro
    {
        EagleBody eagle; Vector3 touchdown, stop, face, side; readonly List<Vector3> inPath = new List<Vector3>(); readonly List<float> inLength = new List<float>(); Vector3[] outPath;
        float riderLean, riderArms, riderFlail, riderLook, riderDrop, beatPhase, beatWeight; int beatStage;
        public static void Play(EagleBody body, int fps, Action<int, float, float[]> each)
        {
            var i = new TutorialIntro { eagle = body }; i.Way(); float all = Approach + Landing + Dazed + Rise + Leave;
            for (int k = 0; k / (float)fps < all; k++) { for (int s = 3; s >= 0; s--) { Time.deltaTime = .25f / fps; Time.time += .25f / fps; i.Pose(Mathf.Max(0f, (k - s * .25f) / fps)); } each(k, k / (float)fps, new[] { i.riderLean, i.riderArms, i.riderFlail, i.riderLook, i.riderDrop }); }
        }
    }
}
namespace ChessFight.PawnRush
{
    public sealed class CourseEagleRig : EagleBody { public CourseEagleRig(Transform model) : base(model) { } }
    public class Voice { public Transform transform = new Transform("voice", null); }
    sealed partial class CourseEagleBird
    {
        CourseEagleRig rig; Transform model; Voice voice = new Voice(); float beatPhase, criedAt = -100f, toesNow = 14f; bool carried;
        public static CourseEagleBird On(Transform root) { var b = new CourseEagleBird { model = root, rig = new CourseEagleRig(root) }; b.ReadTalons(); return b; }
        public string Talons => talonL.x + " " + talonL.y + " " + talonL.z;
    }
}
