using UnityEngine;

/// <summary>
/// Keeps a pot standing on the real floor in AR.
/// AR's idea of where the floor is keeps changing: it may not have found the floor yet when a pot appears
/// (so the pot uses a guessed height), and it keeps fine-tuning the height as the player moves the phone.
/// Without this, pots stay at the old height and look like they float above or sink into the floor.
/// It is added automatically to empty pots and planted pots.
/// </summary>
public class StayOnARFloor : MonoBehaviour
{
    [Header("Following the floor")]
    [Tooltip("How far the detected floor must move, in metres, before the pot moves with it. " +
             "Tiny changes are ignored so the pot does not jitter.")]
    [SerializeField, Min(0f)] private float minimumFloorChange = 0.02f;

    [Tooltip("How often, in seconds, the floor height is checked.")]
    [SerializeField, Min(0.05f)] private float secondsBetweenChecks = 0.5f;

    // The floor height the pot's base is resting on. Only valid when hasRestingFloor is true.
    private float restingFloorHeight;
    private bool hasRestingFloor;
    private float nextCheckTime;
    private GrabObject grabObject;

    /// <summary>Records that the pot's base now touches this floor height (for example after it is dropped).</summary>
    public void SetRestingFloorHeight(float floorHeight)
    {
        restingFloorHeight = floorHeight;
        hasRestingFloor = true;
    }

    private void Start()
    {
        grabObject = GetComponent<GrabObject>();

        // Pots are placed on the detected floor when it is known, so start from that height.
        // If AR has not found the floor yet, the pot is on a guessed height and is moved once the floor appears.
        if (!hasRestingFloor && ARFloorFinder.TryGetFloorHeight(out float floorHeight))
            SetRestingFloorHeight(floorHeight);
    }

    private void Update()
    {
        if (Time.time < nextCheckTime)
            return;
        nextCheckTime = Time.time + secondsBetweenChecks;

        // Never move a pot out from under the player's finger.
        if (grabObject != null && grabObject.enabled && grabObject.IsDragging)
            return;

        if (!ARFloorFinder.TryGetFloorHeight(out float floorHeight))
            return;

        if (!hasRestingFloor)
        {
            // The floor was just found: set the pot down on it properly, measuring its model.
            ARFloorFinder.RestOnFloor(gameObject, floorHeight);
            SetRestingFloorHeight(floorHeight);
            return;
        }

        // The floor estimate moved: move the pot by the same amount so it stays on the floor.
        float floorChange = floorHeight - restingFloorHeight;
        if (Mathf.Abs(floorChange) < minimumFloorChange)
            return;

        transform.position += Vector3.up * floorChange;
        SetRestingFloorHeight(floorHeight);
    }
}
