using UnityEngine;

namespace UniCom.Prototype
{
    // Shared helpers for IMGUI styles.
    public sealed partial class SpaceMovementPrototype
    {
        // Makes plain text look the same under the mouse as it does at rest (#72).
        // Only text that is a link or button should react to the mouse. Call this after the
        // style's normal colour is set, because the other states keep their own colour.
        private static GUIStyle StillText(GUIStyle style)
        {
            Color colour=style.normal.textColor;
            style.hover.textColor=colour;
            style.active.textColor=colour;
            style.focused.textColor=colour;
            style.onNormal.textColor=colour;
            style.onHover.textColor=colour;
            style.onActive.textColor=colour;
            style.onFocused.textColor=colour;
            return style;
        }
    }
}
