using System;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251 (dy 2026-12-30: "이 게임이 원래 컨셉이 뽑기였는데 지금 프로토타입에선 그냥 원하는 거 클릭해서 할 수 있도록 하면 좋을 것 같아"): the
    /// prayer's key brings the twenty-four results up in the match itself, a click takes one, and the same key uses it. Each
    /// player's own (it is not the room's loadout: PawnRushLoadout.OpPrayPick goes to the PC that runs the skills). The draw is
    /// still there: the "기도" tab's first switch (PawnRushLoadout.prayDraw).
    /// </summary>
    public partial class PawnRushSkillWindow
    {
        /// <summary>The piece this player plays (unset: no picking here).</summary>
        public Func<RagdollPawn> Me;

        /// <summary>The twenty-four are up now, to be picked from.</summary>
        public bool Picking { get; private set; }

        const float PickIcon = 62f, PickW = 74f, PickH = 98f, PickStep = 12f, PickPad = 16f;

        int pickSlot, pickOn, pickLast;   // the prayer's slot, the one marked, the one taken last
        float pickedAt = -10f;
        Vector2 pickMouse;
        readonly int[] pickIds = new int[PawnRushPrayer.Count];
        readonly Rect[] pickAt = new Rect[PawnRushPrayer.Count];

        /// <summary>The slot whose key brings them up (-1: he has no prayer, or he prays for it).</summary>
        static int PickSlotOf(RagdollPawn me)
        {
            var lo = me != null && me.PawnRushSkills != null ? me.PawnRushSkills.loadout : null;
            if (lo == null || lo.prayDraw) return -1;
            for (int k = 0; k < PawnRushLoadout.MaxNormal; k++)
                if (me.SlotSkill(k) == PawnRushSkillIds.Prayer) return me.SlotLocked(k) ? -1 : k;
            return -1;
        }

        static bool PickKey(int slot) => !ChatBox.KeysHeld
            && (slot == 0 ? GameSettings.Pressed(GameKey.Use) : slot == 1 ? GameSettings.Pressed(GameKey.Skill) : LegacyKeys.Down(KeyCode.R));

        static bool PadPressed(ushort button)
        {
            for (int i = 0; i < XInputPad.MaxPads; i++) if (XInputPad.Pressed(i, button)) return true;
            return false;
        }

        void UpdatePick()
        {
            var me = Me?.Invoke();
            int slot = PickSlotOf(me);
            if (slot < 0 || Open || me.State != PawnState.Active || me.PrayerInUse != 0 || me.PrayerGift != 0 || GameMenu.IsOpen || SettingsWindow.IsOpen
                || LoadingScreenView.Showing)
            {
                EndPick();
                return;
            }
            if (!Picking)
            {
                // (Just taken: the PC that runs the skills has not answered yet.)
                if (Time.unscaledTime - pickedAt > 0.6f && PickKey(slot)) StartPick(slot);
                return;
            }
            GameMenu.TakeEscape();
            int step = (LegacyKeys.Down(KeyCode.RightArrow) || PadPressed(XInputPad.Right) ? 1 : 0) - (LegacyKeys.Down(KeyCode.LeftArrow) || PadPressed(XInputPad.Left) ? 1 : 0);
            if (step != 0) pickOn = (pickOn + step + PawnRushPrayer.Count) % PawnRushPrayer.Count;
            if (LegacyKeys.Down(KeyCode.UpArrow) || LegacyKeys.Down(KeyCode.DownArrow) || PadPressed(XInputPad.Up) || PadPressed(XInputPad.Down)) pickOn = OtherRow(pickOn);
            if (LegacyKeys.Down(KeyCode.Escape)) EndPick();
            else if (PickKey(slot) || PadPressed(XInputPad.A)) TakePick(pickIds[pickOn]);   // (the key again: the marked one - at first the one he took last)
        }

        /// <summary>The nearest one in the other row.</summary>
        int OtherRow(int from)
        {
            int best = from;
            float near = float.MaxValue;
            for (int i = 0; i < pickAt.Length; i++)
            {
                if (Mathf.Abs(pickAt[i].y - pickAt[from].y) < 1f || Mathf.Abs(pickAt[i].x - pickAt[from].x) >= near) continue;
                near = Mathf.Abs(pickAt[i].x - pickAt[from].x);
                best = i;
            }
            return best;
        }

        void StartPick(int slot)
        {
            int n = 0;
            for (int side = 0; side < 2; side++)
                for (int step = 1; step <= PawnRushPrayer.Steps; step++)
                    foreach (int id in PawnRushPrayer.Cell(side == 1, step)) pickIds[n++] = id;
            pickSlot = slot;
            pickOn = Mathf.Max(0, Array.IndexOf(pickIds, pickLast));
            Picking = AnyOpen = true;
        }

        void EndPick()
        {
            if (!Picking) return;
            Picking = false;
            AnyOpen = Open;
        }

        void TakePick(int id)
        {
            pickLast = id;
            pickedAt = Time.unscaledTime;
            if (Send != null) Send(PawnRushLoadout.OpPrayPick, PawnRushPrayer.IndexOf(id) + 1);
            else Me?.Invoke()?.PickPrayer(id);
            EndPick();
        }

        void DrawPick()
        {
            EnsureStyles();
            GUI.depth = -20;
            var e = Event.current;
            // Two rows (behind, ahead), each its three steps side by side.
            float w = 0f;
            for (int side = 0; side < 2; side++)
            {
                float row = PickStep * (PawnRushPrayer.Steps - 1);
                for (int step = 1; step <= PawnRushPrayer.Steps; step++) row += PickW * PawnRushPrayer.Cell(side == 1, step).Length;
                w = Mathf.Max(w, row);
            }
            var box = new Rect(0f, 0f, w + PickPad * 2f, 40f + (20f + PickH) * 2f + 58f);
            float scale = Mathf.Min(Screen.height / 900f * 1.1f, (Screen.width - 24f) / box.width);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - box.width * scale) * 0.5f, Screen.height - (box.height + 14f) * scale, 0f), Quaternion.identity, Vector3.one * scale);
            Fill(box, new Color(0.05f, 0.07f, 0.12f, 0.92f));
            Frame(box, new Color(1f, 0.85f, 0.3f, 0.6f));
            string key = KeyShort(pickSlot);
            GUI.Label(new Rect(PickPad, 8f, w, 26f), $"<b>기도</b>  <size=12><color=#9EA9BD>원하는 것을 클릭하면 손에 들어와요 · {key}로 써요 (Esc 닫기)</color></size>", title);
            int n = 0, under = -1;
            for (int side = 0; side < 2; side++)
            {
                float x = PickPad, y = 40f + side * (20f + PickH);
                for (int step = 1; step <= PawnRushPrayer.Steps; step++)
                {
                    var cell = PawnRushPrayer.Cell(side == 1, step);
                    GUI.Label(new Rect(x, y, cell.Length * PickW, 18f), step == 1 ? $"{(side == 0 ? "뒤처졌을 때" : "앞서 있을 때")} · 1단계" : $"{step}단계", smallOne);
                    foreach (int id in cell)
                    {
                        var r = pickAt[n] = new Rect(x, y + 20f, PickW - 4f, PickH - 6f);
                        if (r.Contains(e.mousePosition))
                        {
                            under = n;
                            if (e.type == EventType.Repaint && (e.mousePosition - pickMouse).sqrMagnitude > 1f) pickOn = n;   // (a mouse lying still leaves the arrow keys their mark)
                        }
                        bool on = pickOn == n;
                        Fill(r, on ? CardHover : Card);
                        Frame(r, on ? Lit : Edge, on ? 2f : 1f);
                        var icon = SkillIcon(id, MyTeam != null ? MyTeam() : Teams.White);
                        if (icon != null) GUI.DrawTexture(new Rect(r.x + (r.width - PickIcon) * 0.5f, r.y + 4f, PickIcon, PickIcon), icon, ScaleMode.ScaleToFit, true);
                        GUI.Label(new Rect(r.x + 1f, r.y + PickIcon + 5f, r.width - 2f, 22f), Fit(PawnRushSkillBook.Name(id), tiny, r.width - 2f), tiny);
                        x += PickW;
                        n++;
                    }
                    x += PickStep;
                }
            }
            int told = pickIds[Mathf.Clamp(pickOn, 0, pickIds.Length - 1)];
            float ty = 40f + (20f + PickH) * 2f + 2f;
            GUI.Label(new Rect(PickPad, ty, w, 20f), $"<b>{PawnRushSkillBook.Name(told)}</b>", label);
            GUI.Label(new Rect(PickPad, ty + 20f, w, 32f), PawnRushSkillBook.Card(told), small);
            if (e.type == EventType.Repaint) pickMouse = e.mousePosition;
            if (e.type == EventType.MouseDown)
            {
                if (e.button == 0 && under >= 0) TakePick(pickIds[under]);
                else if (e.button != 0) EndPick();
                e.Use();
            }
            GUI.matrix = old;
        }
    }
}
