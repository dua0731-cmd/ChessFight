using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1135: the blinking line of the menus' text fields (the name, a room's number, the 1:1 chat). UI Toolkit's own takes
    // its height from whatever text was laid out last until it is drawn again - beside the name screen's big letters it came
    // out a stub or a pole, another each time the screen opened - and it never blinks. This one asks the field only where
    // its letters end. The style sheets give these fields a clear --unity-cursor-color, so there is never a second line.
    public static class FieldCaret
    {
        const float Blink = .53f, Wide = 2f, Tall = 1.12f;   // seconds on and off; units; of the letters' size

        /// <summary>Once for each field (a fresh one after a sent line too, FreshTextField).</summary>
        public static void Attach(TextField field, Color color)
        {
            var text = field?.Q<TextElement>(className: "unity-text-element");
            var box = text?.parent;
            if (box == null) return;
            var line = new VisualElement { name = "field-caret", pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.width = Wide;
            line.style.backgroundColor = color;
            line.style.display = DisplayStyle.None;
            box.Add(line);

            float movedAt = 0f;
            int seen = -1;
            string words = null;
            bool shown = false;
            field.schedule.Execute(() =>
            {
                var at = field.textSelection;
                bool here = ImeGuard.Focused(field) && at.cursorIndex == at.selectIndex;
                if (!here) { seen = -1; Turn(line, ref shown, false); return; }
                // It stands still for a moment after each letter, as everywhere on a PC.
                string now = text.text;
                if (at.cursorIndex != seen || now != words) { seen = at.cursorIndex; words = now; movedAt = Time.unscaledTime; }
                float tall = Mathf.Round(text.resolvedStyle.fontSize * Tall);
                line.style.height = tall;
                line.style.left = Mathf.Max(0f, text.ChangeCoordinatesTo(box, at.cursorPosition).x - box.resolvedStyle.borderLeftWidth);
                line.style.top = text.layout.center.y - tall / 2f - box.resolvedStyle.borderTopWidth;
                Turn(line, ref shown, (int)((Time.unscaledTime - movedAt) / Blink) % 2 == 0);
            }).Every(16);
        }

        static void Turn(VisualElement line, ref bool shown, bool on)
        {
            if (shown == on) return;
            shown = on;
            line.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
