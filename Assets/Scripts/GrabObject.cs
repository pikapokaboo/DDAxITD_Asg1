using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Drag this object's collider with the mouse in the Editor or a finger on a phone.
/// </summary>
public class GrabObject : MonoBehaviour
{
    private Camera arCamera;
    private Plane dragPlane;
    private Vector3 grabOffset;
    private bool isDragging;

    private void Awake()
    {
        arCamera = Camera.main;
    }

    private void Update()
    {
        if (arCamera == null)
            arCamera = Camera.main;

        if (arCamera == null || !TryGetPointer(out Vector2 screenPosition, out bool pressed, out bool justPressed))
            return;

        if (justPressed)
            TryBeginDrag(screenPosition);

        if (isDragging && pressed)
            Drag(screenPosition);

        if (isDragging && !pressed)
            isDragging = false;
    }

    private void TryBeginDrag(Vector2 screenPosition)
    {
        Ray ray = arCamera.ScreenPointToRay(screenPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.transform.GetComponentInParent<GrabObject>() != this)
            return;

        // Keep the object at its current depth while moving it across the screen.
        dragPlane = new Plane(-arCamera.transform.forward, hit.point);
        grabOffset = transform.position - hit.point;
        isDragging = true;
    }

    private void Drag(Vector2 screenPosition)
    {
        Ray ray = arCamera.ScreenPointToRay(screenPosition);
        if (dragPlane.Raycast(ray, out float distance))
            transform.position = ray.GetPoint(distance) + grabOffset;
    }

    private static bool TryGetPointer(out Vector2 position, out bool pressed, out bool justPressed)
    {
        // Touch takes priority on a phone; mouse supports PC testing in the Editor.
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
}
