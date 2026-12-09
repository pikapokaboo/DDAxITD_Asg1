using UnityEngine;

/// <summary>
/// Lets the player move this object with a mouse or a finger.
/// Trigger colliders are ignored so pot triggers do not block picking up objects.
/// </summary>
public class GrabObject : MonoBehaviour
{
    [Header("Dropping")]
    [Tooltip("When on, the object drops onto the detected floor when it is let go, so it never floats in the air. " +
             "Used for pots. Leave off for items like seeds and watering cans that are carried to a pot.")]
    [SerializeField] private bool snapToFloorWhenDropped;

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

        if (arCamera == null || !PointerInput.TryGetPointer(out Vector2 screenPosition, out bool pressed, out bool justPressed))
        {
            // No finger or mouse is down (phones usually have no mouse), so any drag has ended.
            if (isDragging)
                Drop();
            return;
        }

        if (justPressed)
            TryBeginDrag(screenPosition);

        if (isDragging && pressed)
            Drag(screenPosition);

        if (isDragging && !pressed)
            Drop();
    }

    /// <summary>Ends the drag and, if this object should stand on the floor, sets it down there.</summary>
    private void Drop()
    {
        isDragging = false;

        if (snapToFloorWhenDropped && ARFloorFinder.TryGetFloorHeight(out float floorHeight))
            ARFloorFinder.RestOnFloor(gameObject, floorHeight);
    }

    public bool isPickedUp = false;
    
    public void PickUp()
    {
        isPickedUp = true;
    }

    private void TryBeginDrag(Vector2 screenPosition)
    {
        // A new press starts fresh: only the object under the finger may be dragged.
        isDragging = false;

        // Pressing a UI button should not also pick up the object behind it.
        if (PointerInput.IsOverUI(screenPosition))
            return;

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

}
