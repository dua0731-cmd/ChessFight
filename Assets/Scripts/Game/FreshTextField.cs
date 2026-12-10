using System;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1024 (12-07 build test, the user: "채팅친 후에 한 글자 밖에 안쳐지는 버그"): after a line was sent, the chat's text field
    // took only one character - each new letter replaced the one before. The field was cleared in code (value = "") right
    // after the Korean IME committed its last syllable into it, and UI Toolkit kept that composition as if still open,
    // so the next letters were typed over it (Unity has fixed cases of this, UUM-102003 / UUM-122283, but not every path).
    //
    // A sent or dropped line therefore never clears the field it was typed in: the field is replaced by a new one, with no
    // editing state at all, in the same place (name, classes, length). The owner wires the new field again (`wire`) and
    // keeps the returned one. Called from Update, never from the field's own event, so the old one is not mid-dispatch.
    public static class FreshTextField
    {
        public static TextField Replace(TextField old, string keep, Action<TextField> wire)
        {
            if (old == null) return null;
            var parent = old.parent;
            if (parent == null) { old.value = keep ?? ""; return old; }
            var field = new TextField { name = old.name, maxLength = old.maxLength };
            foreach (var style in old.GetClasses()) field.AddToClassList(style);
            field.selectAllOnFocus = false;
            field.selectAllOnMouseUp = false;
            int at = parent.IndexOf(old);
            old.RemoveFromHierarchy();
            parent.Insert(at, field);
            field.SetValueWithoutNotify(keep ?? "");
            ImeGuard.Watch(field);
            wire?.Invoke(field);
            return field;
        }
    }
}
