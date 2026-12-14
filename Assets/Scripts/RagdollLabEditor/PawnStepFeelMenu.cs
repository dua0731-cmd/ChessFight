using UnityEditor;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The pawn's 첫 두걸음 knobs in the editor (PawnStepFeel, 12-05): ChessFight > Pawn Rush > Pawn Step Feel > Now, Mid
    /// or Old. Takes at once, in Play too, and again after every script reload (entering Play included) until the editor
    /// closes (SessionState: a new editor session starts at Now, origin/main). A build takes "-pawnStep now|mid|old"
    /// instead. Online only the host's choice is played.
    /// </summary>
    [InitializeOnLoad]
    public static class PawnStepFeelMenu
    {
        const string Key = "ChessFight.PawnStepFeel.Feel";
        const string Root = "ChessFight/Pawn Rush/Pawn Step Feel/";
        const string NowItem = Root + "Now (default)", MidItem = Root + "Mid", OldItem = Root + "Old (before R965 feel)";

        static PawnStepFeelMenu()
        {
            var feel = Saved;
            if (feel == PawnStepFeel.Feel.Now) return;
            PawnStepFeel.Use(feel);
            Debug.Log($"[PawnStepFeel] editor menu: {PawnStepFeel.Describe()}");
        }

        static PawnStepFeel.Feel Saved => (PawnStepFeel.Feel)Mathf.Clamp(SessionState.GetInt(Key, 0), 0, 2);

        static void Pick(PawnStepFeel.Feel feel)
        {
            SessionState.SetInt(Key, (int)feel);
            PawnStepFeel.Use(feel);
            Debug.Log($"[PawnStepFeel] editor menu: {PawnStepFeel.Describe()}");
        }

        [MenuItem(NowItem, false, 40)] static void PickNow() => Pick(PawnStepFeel.Feel.Now);
        [MenuItem(MidItem, false, 41)] static void PickMid() => Pick(PawnStepFeel.Feel.Mid);
        [MenuItem(OldItem, false, 42)] static void PickOld() => Pick(PawnStepFeel.Feel.Old);

        [MenuItem(NowItem, true)] static bool CheckNow() => Check(NowItem, PawnStepFeel.Feel.Now);
        [MenuItem(MidItem, true)] static bool CheckMid() => Check(MidItem, PawnStepFeel.Feel.Mid);
        [MenuItem(OldItem, true)] static bool CheckOld() => Check(OldItem, PawnStepFeel.Feel.Old);

        static bool Check(string item, PawnStepFeel.Feel feel)
        {
            Menu.SetChecked(item, PawnStepFeel.Current == feel);
            return true;
        }
    }
}
