using ChessFight.Network;
using UnityEditor;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// Pawn Rush's fun test switch in the editor (PawnRushFunTest, 12-05): ChessFight > Pawn Rush > Fun Test > On or Off.
    /// Takes at once, in Play too (the numbers and the CC part follow at the next frame, the cooldowns at the next one
    /// started), and again after every script reload (entering Play included) until the editor closes (SessionState: a
    /// new editor session starts at this branch's default, on). A build takes "-funTest off" instead. Online the host's
    /// switch is the game's (it runs the pieces); a client's only changes what it draws for itself.
    /// </summary>
    [InitializeOnLoad]
    public static class PawnRushFunTestMenu
    {
        const string Key = "ChessFight.PawnRushFunTest.On";   // -1 not picked here, 0 off, 1 on
        const string Root = "ChessFight/Pawn Rush/Fun Test/";
        const string OnItem = Root + "On (this branch's default)", OffItem = Root + "Off (as origin/main)";

        static PawnRushFunTestMenu()
        {
            int saved = SessionState.GetInt(Key, -1);
            if (saved < 0) return;
            PawnRushFunTest.On = saved == 1;
            Debug.Log($"[FunTest] editor menu: {PawnRushFunNumbers.Describe()}");
        }

        static void Pick(bool on)
        {
            SessionState.SetInt(Key, on ? 1 : 0);
            PawnRushFunTest.On = on;
            Debug.Log($"[FunTest] editor menu: {PawnRushFunNumbers.Describe()}");
        }

        [MenuItem(OnItem, false, 30)] static void PickOn() => Pick(true);
        [MenuItem(OffItem, false, 31)] static void PickOff() => Pick(false);

        [MenuItem(OnItem, true)] static bool CheckOn() => Check(OnItem, true);
        [MenuItem(OffItem, true)] static bool CheckOff() => Check(OffItem, false);

        static bool Check(string item, bool on)
        {
            Menu.SetChecked(item, PawnRushFunTest.On == on);
            return true;
        }
    }
}
