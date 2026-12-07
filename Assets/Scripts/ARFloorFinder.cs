using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// Finds the real floor in AR and places objects so they rest on it instead of floating.
/// The floor is the lowest flat, upward-facing surface AR has detected (AR "plane detection").
/// If the scene has no AR Plane Manager, one is added to the XR Origin automatically.
/// </summary>
public static class ARFloorFinder
{
    private static ARPlaneManager planeManager;

    /// <summary>
    /// Makes sure AR is looking for flat surfaces. Plane detection must be running
    /// before any floor can be found, so call this early (for example in Start).
    /// </summary>
    public static void EnsurePlaneDetection()
    {
        if (planeManager != null)
            return;

        planeManager = Object.FindAnyObjectByType<ARPlaneManager>();
        if (planeManager != null)
            return;

        // AR managers must live on the XR Origin, which holds the AR camera.
        XROrigin origin = Object.FindAnyObjectByType<XROrigin>();
        if (origin == null)
            return;

        planeManager = origin.gameObject.AddComponent<ARPlaneManager>();
        // Only floors and tables are needed, not walls.
        planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
        Debug.Log("Added an AR Plane Manager to the XR Origin so objects can be placed on the floor.", origin);
    }

    /// <summary>True once AR has detected at least one floor-like surface.</summary>
    public static bool HasFoundFloor => TryGetFloorHeight(out _);

    /// <summary>
    /// Returns the height of the lowest detected upward-facing surface, which is usually the floor.
    /// </summary>
    public static bool TryGetFloorHeight(out float floorHeight)
    {
        floorHeight = 0f;
        EnsurePlaneDetection();
        if (planeManager == null)
            return false;

        bool found = false;
        foreach (ARPlane plane in planeManager.trackables)
        {
            if (plane.alignment != PlaneAlignment.HorizontalUp)
                continue;

            float planeHeight = plane.transform.position.y;
            if (!found || planeHeight < floorHeight)
            {
                floorHeight = planeHeight;
                found = true;
            }
        }

        return found;
    }

    /// <summary>
    /// Picks a spot on the floor in front of the camera. If the camera is aimed at the floor
    /// within maxAimDistance, the spot is where it points. Otherwise the spot is
    /// fallbackDistance in front of the camera.
    /// If no floor has been detected yet, the floor is assumed to be fallbackFloorBelowCamera below the camera.
    /// </summary>
    public static Vector3 FindFloorPointInFront(Transform cameraTransform, float maxAimDistance,
        float fallbackDistance, float fallbackFloorBelowCamera)
    {
        Vector3 cameraPosition = cameraTransform.position;
        float floorHeight = GetFloorHeightOrEstimate(cameraTransform, fallbackFloorBelowCamera);

        // Where does the camera's aim line meet the floor? Only possible when looking downwards.
        Vector3 aim = cameraTransform.forward;
        if (aim.y < -0.05f)
        {
            float distanceToFloor = (floorHeight - cameraPosition.y) / aim.y;
            if (distanceToFloor > 0f && distanceToFloor <= maxAimDistance)
                return cameraPosition + aim * distanceToFloor;
        }

        return FindFloorPointAhead(cameraTransform, fallbackDistance, fallbackFloorBelowCamera);
    }

    /// <summary>
    /// The spot on the floor straight ahead of the camera at the given distance along the ground.
    /// </summary>
    public static Vector3 FindFloorPointAhead(Transform cameraTransform, float distance,
        float fallbackFloorBelowCamera)
    {
        Vector3 ahead = cameraTransform.position + FlatForward(cameraTransform) * distance;
        ahead.y = GetFloorHeightOrEstimate(cameraTransform, fallbackFloorBelowCamera);
        return ahead;
    }

    private static float GetFloorHeightOrEstimate(Transform cameraTransform, float fallbackFloorBelowCamera)
    {
        if (TryGetFloorHeight(out float floorHeight))
            return floorHeight;

        Debug.Log("No floor detected yet, so the floor height was estimated. Move the phone around " +
                  "slowly so AR can find the floor.");
        return cameraTransform.position.y - fallbackFloorBelowCamera;
    }

    /// <summary>
    /// The camera's direction along the ground, ignoring how far the phone is tilted up or down.
    /// </summary>
    public static Vector3 FlatForward(Transform cameraTransform)
    {
        Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
        // Looking straight down has no forward direction, so use the phone's top edge instead.
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
        return forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
    }

    /// <summary>
    /// A rotation that turns an object to match the camera's facing direction,
    /// so it looks the same in AR as it does from the default Editor view.
    /// </summary>
    public static Quaternion FacingSameWayAsCamera(Transform cameraTransform)
    {
        return Quaternion.LookRotation(FlatForward(cameraTransform), Vector3.up);
    }

    /// <summary>
    /// Moves an object up or down so the bottom of its visible model touches floorHeight.
    /// Needed because a model's pivot point is not always at its base.
    /// </summary>
    public static void RestOnFloor(GameObject placedObject, float floorHeight)
    {
        bool hasBounds = false;
        Bounds bounds = default;
        foreach (Renderer renderer in placedObject.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || renderer is ParticleSystemRenderer)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (hasBounds)
            placedObject.transform.position += Vector3.up * (floorHeight - bounds.min.y);
    }
}
