using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Reads the player's finger (on a phone) or mouse (in the Editor) in one shared place,
/// and tells scripts when a press landed on a UI button, so tapping a button does not also
/// drag or harvest the 3D object behind it.
/// </summary>
public static class PointerInput
{
    // Reused every check so no new list is created each time.
    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    /// <summary>
    /// Reports the pointer's screen position, whether it is held down, and whether it was
    /// pressed this frame. Returns false when there is no finger down and no mouse.
    /// </summary>
    public static bool TryGetPointer(out Vector2 position, out bool pressed, out bool justPressed)
    {
        // Touch takes priority on a phone; the mouse supports testing in the Editor.
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
        {
            var touch = Touchscreen.current.primaryTouch;
            position = touch.position.ReadValue();
            pressed = true;
            justPressed = touch.press.wasPressedThisFrame;
            return true;
        }

        if (Mouse.current != null)
        {
            position = Mouse.current.position.ReadValue();
            pressed = Mouse.current.leftButton.isPressed;
            justPressed = Mouse.current.leftButton.wasPressedThisFrame;
            return true;
        }

        position = default;
        pressed = false;
        justPressed = false;
        return false;
    }

    /// <summary>True on the frame a new tap or click starts, with its screen position.</summary>
    public static bool PressedThisFrame(out Vector2 screenPosition)
    {
        return TryGetPointer(out screenPosition, out _, out bool justPressed) && justPressed;
    }

    /// <summary>True if a UI element, such as a button, is under this screen position.</summary>
    public static bool IsOverUI(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        // Ask every UI canvas what is under the pointer, the same way UI buttons detect taps.
        PointerEventData pointerData = new PointerEventData(eventSystem) { position = screenPosition };
        uiHits.Clear();
        eventSystem.RaycastAll(pointerData, uiHits);

        // RaycastAll can also report 3D objects if the camera has a physics raycaster,
        // so only count hits on UI elements (UI objects always use a RectTransform).
        foreach (RaycastResult hit in uiHits)
        {
            if (hit.gameObject != null && hit.gameObject.transform is RectTransform)
                return true;
        }

        return false;
    }
}
