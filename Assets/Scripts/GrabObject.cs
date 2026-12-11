using UnityEngine;

/// <summary>
/// Lets the player move this object with a mouse or a finger.
/// - Pots slide along the floor while dragged and settle onto the AR floor when let go, so they never float.
/// - Seeds, watering cans and fertiliser drop into a pot when they are let go over it on screen,
///   so the player does not have to line them up with the pot in 3D.
/// Trigger colliders are ignored so pot triggers do not block picking up objects.
/// </summary>
public class GrabObject : MonoBehaviour
{
    // Ignore drag points further away than this (in metres). When the phone looks almost level,
    // the finger's ray meets the floor very far away, which would fling a pot across the room.
    private const float MaxFloorDragDistance = 6f;

    [Header("Dropping")]
    [Tooltip("When on, the object slides along the floor while dragged and drops onto the detected floor " +
             "when let go, so it never floats in the air. Used for pots. Leave off for items like seeds " +
             "and watering cans that are carried to a pot.")]
    [SerializeField] private bool snapToFloorWhenDropped;

    [Header("Dropping into pots")]
    [Tooltip("How close (as a share of the screen height) the finger must be to a pot when a seed, watering can " +
             "or fertiliser is let go, for the item to drop into that pot. 0.15 = 15% of the screen height.")]
    [SerializeField, Range(0f, 0.5f)] private float dropIntoPotScreenRadius = 0.15f;

    // Cached camera used to turn the pointer's screen position into a world ray.
    private Camera arCamera;

    // The surface the object moves along while dragged: flat on the floor for pots,
    // facing the camera for carried items.
    private Plane dragPlane;

    // Keeps the object from jumping so its centre snaps to the pointer.
    private Vector3 grabOffset;
    private bool isDragging;

    // Where the finger was last seen, used to find the pot the player let go over.
    private Vector2 lastPointerPosition;

    public bool isPickedUp = false;

    /// <summary>True while the player's finger is moving this object.</summary>
    public bool IsDragging => isDragging;

    /// <summary>
    /// Turns floor snapping on or off from code. Planted pots get this component added at runtime,
    /// so they use this to stand on the floor like the empty pot did.
    /// </summary>
    public bool SnapToFloorWhenDropped
    {
        get => snapToFloorWhenDropped;
        set => snapToFloorWhenDropped = value;
    }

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

        // Pots move along a flat, level surface so they slide across the floor instead of
        // lifting into the air. Carried items move on a surface facing the camera instead,
        // so they follow the finger up and down the screen.
        dragPlane = snapToFloorWhenDropped
            ? new Plane(Vector3.up, hit.point)
            : new Plane(-arCamera.transform.forward, hit.point);

        // Remember how far the object's pivot is from the touched point, so it does not jump.
        grabOffset = transform.position - hit.point;
        lastPointerPosition = screenPosition;
        isDragging = true;
    }

    private void Drag(Vector2 screenPosition)
    {
        lastPointerPosition = screenPosition;
        Ray ray = arCamera.ScreenPointToRay(screenPosition);

        // Move only when the pointer ray reaches the surface chosen at drag start.
        if (!dragPlane.Raycast(ray, out float distance))
            return;

        if (snapToFloorWhenDropped && distance > MaxFloorDragDistance)
            return;

        transform.position = ray.GetPoint(distance) + grabOffset;
    }

    /// <summary>Ends the drag, then sets a pot down on the floor or drops a carried item into a pot.</summary>
    private void Drop()
    {
        isDragging = false;

        if (snapToFloorWhenDropped)
            SettleOnFloor();
        else
            TryDropIntoNearbyPot();
    }

    /// <summary>Lowers or raises the object so its base touches the detected floor.</summary>
    private void SettleOnFloor()
    {
        if (!ARFloorFinder.TryGetFloorHeight(out float floorHeight))
            return;

        ARFloorFinder.RestOnFloor(gameObject, floorHeight);

        // Tell the floor follower the object now rests on this floor height.
        StayOnARFloor floorFollower = GetComponent<StayOnARFloor>();
        if (floorFollower != null)
            floorFollower.SetRestingFloorHeight(floorHeight);
    }

    /// <summary>
    /// If a seed or supply is let go close to a pot on screen, moves it into that pot's opening.
    /// The pot's trigger then notices it and plants the seed or pours the supply, exactly as if
    /// the player had lined it up perfectly in 3D.
    /// </summary>
    private void TryDropIntoNearbyPot()
    {
        // Only seeds and care supplies belong in a pot.
        bool isPotItem = GetComponentInChildren<PlantSeed>() != null || GetComponentInChildren<CareSupply>() != null;
        if (!isPotItem || arCamera == null)
            return;

        BoxCollider potOpening = FindPotOpeningNearScreenPoint(lastPointerPosition);
        if (potOpening == null)
            return;

        MoveIntoPotOpening(potOpening);
    }

    /// <summary>
    /// Finds the pot opening (its trigger box) whose centre appears closest to the finger,
    /// as long as it is within the drop radius. Returns null if no pot is close enough.
    /// </summary>
    private BoxCollider FindPotOpeningNearScreenPoint(Vector2 screenPoint)
    {
        float maxPixels = Screen.height * dropIntoPotScreenRadius;
        BoxCollider closest = null;
        float closestPixels = maxPixels;

        foreach (PotObjectDetector detector in FindObjectsByType<PotObjectDetector>(FindObjectsSortMode.None))
        {
            // Pots part-way through an animation switch their detector or trigger off. Skip those.
            if (!detector.isActiveAndEnabled)
                continue;

            BoxCollider opening = detector.GetComponent<BoxCollider>();
            if (opening == null || !opening.enabled)
                continue;

            // z is the distance in front of the camera. Pots behind the player cannot be aimed at.
            Vector3 potOnScreen = arCamera.WorldToScreenPoint(opening.bounds.center);
            if (potOnScreen.z <= 0f)
                continue;

            float pixels = Vector2.Distance(screenPoint, potOnScreen);
            if (pixels <= closestPixels)
            {
                closest = opening;
                closestPixels = pixels;
            }
        }

        return closest;
    }

    /// <summary>
    /// Moves this item so the middle of its solid colliders sits in the middle of the pot opening.
    /// Unity reports the overlap on its next physics step, which triggers planting or pouring.
    /// </summary>
    private void MoveIntoPotOpening(BoxCollider potOpening)
    {
        bool hasBounds = false;
        Bounds itemBounds = default;
        foreach (Collider itemCollider in GetComponentsInChildren<Collider>())
        {
            if (!itemCollider.enabled || itemCollider.isTrigger)
                continue;

            if (!hasBounds)
            {
                itemBounds = itemCollider.bounds;
                hasBounds = true;
            }
            else
            {
                itemBounds.Encapsulate(itemCollider.bounds);
            }
        }

        Vector3 itemCentre = hasBounds ? itemBounds.center : transform.position;
        transform.position += potOpening.bounds.center - itemCentre;
    }
}
