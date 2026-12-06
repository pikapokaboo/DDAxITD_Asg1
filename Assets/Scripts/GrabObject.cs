using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player move this object with a mouse or a finger.
/// Trigger colliders are ignored so pot triggers do not block picking up objects.
/// </summary>
public class GrabObject : MonoBehaviour
{
    // Cached camera used to turn the pointer's screen position into a world ray.
    private Camera arCamera;

    // A flat plane keeps the object at the same depth while it is dragged.
    private Plane dragPlane;

    // Keeps the object from jumping so its centre snaps to the pointer.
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

    public bool isPickedUp = false;
    
    public void PickUp()
    {
        isPickedUp = true;
    }

    private void TryBeginDrag(Vector2 screenPosition)
    {   
        Ray ray = arCamera.ScreenPointToRay(screenPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.transform.GetComponentInParent<GrabObject>() != this)
            return;

        PickUp();
        // Record the pointer's starting plane and offset so the object stays
        // at the same depth and keeps its original position under the pointer.
        dragPlane = new Plane(-arCamera.transform.forward, hit.point);
        grabOffset = transform.position - hit.point;
        isDragging = true;
        
    }

    private void Drag(Vector2 screenPosition)
    {
        Ray ray = arCamera.ScreenPointToRay(screenPosition);
        // Move only when the pointer ray reaches the plane chosen at drag start.
        if (dragPlane.Raycast(ray, out float distance))
            transform.position = ray.GetPoint(distance) + grabOffset;
    }

    /// <summary>
    /// Reads either the phone touch or the editor mouse and reports its state.
    /// </summary>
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
