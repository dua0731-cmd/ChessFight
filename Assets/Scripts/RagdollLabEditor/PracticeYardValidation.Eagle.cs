using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R1151: the yard eagle's face and its answers, offline: the model has a face and shows the one asked for, one brow climbs
    /// as it glares slowly, the ridges swell as it is angry, and a perched eagle answers each of a pawn's five emotes done in
    /// front of it with its own gesture (YardEagle.AnswerEmote, from GameEmotes.Shown - the same on every screen, nothing sent).
    /// Pictures 70 - 77. How it looks is for people to judge (EagleFilm makes a film of it).
    /// </summary>
    public static partial class PracticeYardValidation
    {
        static void AddEagleAnswerSteps()
        {
            bool boards = false;
            Add("by the eagle's perch", 0.2f, () =>
            {
                // Standing in the ring without being put on the eagle.
                boards = YardEagle.AutoBoardForTest;
                YardEagle.AutoBoardForTest = false;
                var e = Eagle(0);
                Put(e.RingCentre + Quaternion.Euler(0f, e.Perch.yaw, 0f) * Vector3.forward * 0.2f, e.Perch.yaw + 180f);
            }, () => Eagle(0) != null && Eagle(0).Now == YardEagle.Mode.Perched && !Eagle(0).Settling, 14f);
            // (Left alone this long it has dozed off, and a pawn coming wakes it with a start: the surprised face goes first.)
            Add("the eagle's face", 1.4f, () => Eagle(0).FeelForTest(EagleMood.Displeased, 1.5f));
            Add("the eagle's face, shown", 0.6f, () =>
            {
                var e = Eagle(0);
                Check("EF1 the eagle has a face and shows the one asked for (R1151)", e.HasFace && e.Feeling == EagleMood.Displeased, (e.HasFace ? "face, " : "no face, ") + e.Feeling);
                FacePicture("70_eagle_displeased", e);
            });
            // (A step waits first and acts then. The glare is awaited by the game's own clock: slow frames leave it behind the steps' one.)
            float glares = 0f;
            Add("the eagle glares slowly", 0.2f, () =>
            {
                glares = Time.time;
                Eagle(0).GlareForTest(EagleBody.GlareTakes + 2f);
            });
            Add("the slow glare, all there", 0.2f, () =>
            {
                var e = Eagle(0);
                float over = BrowOverBrow(e);
                Check("EF7 as it glares one brow climbs well over the other (R1151)", e.Feeling == EagleMood.Displeased && over > 0.04f,
                      e.Feeling + " " + F(Time.time - glares) + " s on, one ridge " + F(over * 1000f) + " mm further up over its eye than the other over its own");
                FacePicture("76_eagle_glares", e);
            }, () => Time.time > glares + EagleBody.GlareTakes + 0.2f, 20f);
            Add("the eagle's angry face", 1.4f, () => Eagle(0).FeelForTest(EagleMood.Angry, 1.5f));
            Add("the eagle's angry face, shown", 0.6f, () =>
            {
                var e = Eagle(0);
                float pads = PadsOut(e);
                Check("EF8 the ridges swell on its angry face: the model came in with both pads (R1151)", e.HasPads && pads > 50f, "pads " + F(pads) + " % out");
                FacePicture("77_eagle_angry", e);
            });
            string[] names = { "basic", "taunt", "joy", "dismay", "rage" };
            for (int i = 0; i < names.Length; i++)
            {
                int emote = i;
                var answer = (EagleGesture)(1 + i);
                bool done = false;
                Add("the pawn's " + names[i] + " by the perch", 0.9f, () => done = GameEmotes.Show(Pawn, Pawn.Piece, emote, GameEmotes.GroundUnder(Pawn), Pawn.Facing));
                Add("the eagle's answer to " + names[i], 1.25f, () =>
                {
                    var e = Eagle(0);
                    Check("EF" + (2 + emote) + " a perched eagle answers a pawn's " + names[emote] + " emote (R1151)", done && e.Answering == answer, (done ? "" : "the emote did not play, ") + "answering " + e.Answering);
                    var turn = Quaternion.Euler(0f, e.Perch.yaw, 0f);
                    Picture("7" + (1 + emote) + "_eagle_answers_" + names[emote], e.Home + turn * new Vector3(-4.4f, 0.9f, 1.8f), e.Home + turn * new Vector3(0f, 0.2f, 0.5f), 48f);
                    GameEmotes.Stop(Pawn);
                });
            }
            Add("back from the perch", 0.5f, () =>
            {
                Put(Spawner.StartPosition, Spawner.StartRotation.eulerAngles.y);
                YardEagle.AutoBoardForTest = boards;
            });
        }

        // How much further up one ridge lies over its eye than the other over its own (m), whichever way the head is turned: at rest
        // the two are each other's mirror image, so all that is left across the line between the eyes is what sets them apart.
        static float BrowOverBrow(YardEagle e)
        {
            Transform browL = null, browR = null, eyeL = null, eyeR = null;
            foreach (var t in e.GetComponentsInChildren<Transform>(true))
                if (t.name == "Brow_L") browL = t;
                else if (t.name == "Brow_R") browR = t;
                else if (t.name == "Eye_L") eyeL = t;
                else if (t.name == "Eye_R") eyeR = t;
            if (browL == null || browR == null || eyeL == null || eyeR == null) return 0f;
            Vector3 apart = (browL.position - eyeL.position) - (browR.position - eyeR.position);
            return Vector3.ProjectOnPlane(apart, (eyeL.position - eyeR.position).normalized).magnitude;
        }

        // How far the less swollen of the ridges' pads is out (%, -1: none).
        static float PadsOut(YardEagle e)
        {
            float least = -1f;
            foreach (var skin in e.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                for (int i = 0; skin.sharedMesh != null && i < skin.sharedMesh.blendShapeCount; i++)
                    if (skin.sharedMesh.GetBlendShapeName(i).Contains("Pad_")) least = least < 0f ? skin.GetBlendShapeWeight(i) : Mathf.Min(least, skin.GetBlendShapeWeight(i));
            return least;
        }

        static void FacePicture(string name, YardEagle e)
        {
            var turn = Quaternion.Euler(0f, e.Heading, 0f);
            Picture(name, e.HeadNow + turn * new Vector3(-0.75f, 0.15f, 1.4f), e.HeadNow + turn * new Vector3(0f, 0f, 0.12f), 36f);
        }
    }
}
