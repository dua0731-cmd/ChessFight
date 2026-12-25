using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// "복수!" (the tease loop's revenge, PawnRushTease; spec 폰러쉬-스킬-재미_12-05/04_구현/요청_놀림고리.md 4절): a big gold word
    /// over the avenger's head for RevengeStampSeconds (1.5 s), on every screen that sees that head within RevengeStampRange
    /// (40 m). Its letters are about half a metre high but never under 4% of the screen's height, so it still reads 15 m off
    /// (1080p: about 43 px). On the two players' own screens - the avenger and the one paid back - it stands at the top
    /// middle instead when the head is out of sight, with the other one's piece and name under it. Other screens leave it
    /// out as their player's settings leave out others' teases (다른 사람의 놀림, PawnRushTease.Shows).
    ///
    /// Drawn with OnGUI like the name plates (MatchNameplate), over them. Made by PawnRushBlame and switched on only while a
    /// word is up. Nothing is sent from here: each PC draws the revenge moment it heard. Not seen in Unity yet.
    /// </summary>
    public sealed class PawnRushBlameLook : MonoBehaviour
    {
        sealed class Word
        {
            public RagdollPawn By, On;
            public float Start;
        }

        const float WorldHeight = .5f;          // m, the letters over a head
        const float MinScreen = .04f, MaxScreen = .11f;   // of the screen's height
        static readonly Color Gold = new Color(1f, .8f, .22f);
        static readonly Color Ink = new Color(.16f, .07f, .02f);
        static readonly Color Ivory = new Color(.98f, .94f, .86f);

        readonly List<Word> words = new List<Word>(4);
        readonly GUIContent content = new GUIContent();
        GUIStyle lettering;

        /// <summary>"복수!" over <paramref name="by"/>, who has just paid <paramref name="on"/> back.</summary>
        public void Stamp(RagdollPawn by, RagdollPawn on)
        {
            if (!PawnRushTease.RevengeStamp || by == null) return;
            for (int i = words.Count - 1; i >= 0; i--)
                if (words[i].By == by) words.RemoveAt(i);   // (one word a head)
            words.Add(new Word { By = by, On = on, Start = Time.time });
            enabled = true;
        }

        float Life => Mathf.Max(.3f, PawnRushTease.RevengeStampSeconds);

        void Update()
        {
            for (int i = words.Count - 1; i >= 0; i--)
                if (words[i].By == null || Time.time - words[i].Start > Life) words.RemoveAt(i);
            if (words.Count == 0 || !PawnRushTease.Enabled)
            {
                words.Clear();
                enabled = false;
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || words.Count == 0 || !PawnRushTease.Enabled) return;
            if (SettingsWindow.IsOpen || LoadingScreenView.Showing) return;   // (as the name plates)
            var camera = Camera.main;
            if (!camera) return;
            if (lettering == null)
                lettering = new GUIStyle { font = RuntimePanels.KoreanFont, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                                           richText = false, wordWrap = false, clipping = TextClipping.Overflow };
            int depth = GUI.depth;
            GUI.depth = 90;   // over the name plates (100)
            var color = GUI.color;
            var me = PawnRushBlame.Self;
            var mine = me != null ? me.gameObject : null;
            int myTeam = me != null ? me.Team : -1;
            float life = Life;
            for (int i = 0; i < words.Count; i++)
            {
                var w = words[i];
                if (w.By == null) continue;
                // The settings' "다른 사람의 놀림" (PawnRushTease.Shows) leaves out others' words, as their teases; the two
                // players it is about always see it.
                bool theirs = me != null && (me == w.By || me == w.On);
                if (!theirs && !PawnRushTease.Shows(w.By.gameObject, w.By.Team, mine, myTeam)) continue;
                float t = Time.time - w.Start;
                // In with a pop (140% to 100% in 0.12 s), out over its last 0.3 s.
                float pop = t < .12f ? Mathf.Lerp(1.4f, 1f, t / .12f) : 1f;
                float alpha = Mathf.Clamp01(t / .05f) * Mathf.Clamp01((life - t) / .3f);
                bool drawn = OverHead(camera, w, pop, alpha, t / life);
                if (!drawn && theirs) OnScreen(w, me, pop, alpha, i);
            }
            GUI.color = color;
            GUI.depth = depth;
        }

        bool OverHead(Camera camera, Word w, float pop, float alpha, float k)
        {
            var headBody = w.By.bodies[(int)BodyId.Head];
            if (headBody == null) return false;
            Vector3 head = headBody.position;
            float distance = Vector3.Distance(camera.transform.position, head);
            if (distance > PawnRushTease.RevengeStampRange) return false;
            // Over the name plate (its own rise), climbing a little as it goes.
            if (!MatchNameplate.TryProject(camera, head, out var screen, w.By.NameplateRise + .55f + .2f * k)) return false;
            float view = 2f * Mathf.Max(1f, distance) * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            float size = Mathf.Clamp(WorldHeight / view, MinScreen, MaxScreen) * Screen.height * pop;
            Outlined(new Vector2(screen.x, Screen.height - screen.y - size * .5f), Loc.T("복수!"), size, Gold, alpha);
            return true;
        }

        // The two players' own screens, when the head is out of sight: the top middle, and the other one under it.
        void OnScreen(Word w, RagdollPawn me, float pop, float alpha, int which)
        {
            float still = .075f * Screen.height, size = still * pop;
            // R1174: the word and the name under it as one row of the top column (two at once: one under the other)
            float top = HudRows.Down(which == 0 ? "revenge" : "revenge " + which, HudRows.Revenge, Screen.height * .2f - still * .6f, still * 1.45f + .02f * Screen.height);
            var at = new Vector2(Screen.width * .5f, top + still * .6f);
            Outlined(at, Loc.T("복수!"), size, Gold, alpha);
            var other = me == w.By ? w.On : w.By;
            if (other == null) return;
            string who = Loc.T(ChessPieces.Name(other.Piece)) + " " + other.DisplayName;
            Outlined(at + new Vector2(0f, size * .85f), who, .028f * Screen.height, Ivory, alpha);
        }

        // A word centred on a point, with a dark ink edge.
        void Outlined(Vector2 centre, string text, float size, Color fill, float alpha)
        {
            // (font sizes in 2 px steps: a dynamic font makes a texture for each)
            lettering.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * .5f) * 2);
            lettering.normal.textColor = Color.white;
            content.text = text;
            Vector2 extent = lettering.CalcSize(content);
            var rect = new Rect(centre.x - extent.x * .5f, centre.y - extent.y * .5f, extent.x, extent.y);
            float edge = Mathf.Max(1f, lettering.fontSize / 16f);
            GUI.color = new Color(Ink.r, Ink.g, Ink.b, alpha);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) GUI.Label(new Rect(rect.x + dx * edge, rect.y + dy * edge, rect.width, rect.height), content, lettering);
            GUI.color = new Color(fill.r, fill.g, fill.b, alpha);
            GUI.Label(rect, content, lettering);
        }
    }
}
