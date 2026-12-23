using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R1151: the yard eagle's face and its answers, offline: the model has a face and shows the one asked for, and a perched
    /// eagle answers each of a pawn's five emotes done in front of it with its own gesture (YardEagle.AnswerEmote, from
    /// GameEmotes.Shown - the same on every screen, nothing sent). Pictures 70 - 75. How it looks is for people to judge
    /// (EagleFilm makes a film of it).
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

        static void FacePicture(string name, YardEagle e)
        {
            var turn = Quaternion.Euler(0f, e.Heading, 0f);
            Picture(name, e.HeadNow + turn * new Vector3(-0.75f, 0.15f, 1.4f), e.HeadNow + turn * new Vector3(0f, 0f, 0.12f), 36f);
        }
    }
}
