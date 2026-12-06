using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Detects items placed inside a pot so seeds can be planted and plants can be cared for.
/// Attach this to the pot's trigger child and size its BoxCollider to cover the pot opening.
/// </summary>
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public class PotObjectDetector : MonoBehaviour
{
    [System.Serializable]
    public class ObjectEvent : UnityEvent<GameObject> { }

    [Header("Optional trigger events")]
    [Tooltip("Called after an item enters the pot trigger.")]
    [SerializeField] private ObjectEvent onObjectEntered = new ObjectEvent();
    [Tooltip("Called after an item leaves the pot trigger.")]
    [SerializeField] private ObjectEvent onObjectExited = new ObjectEvent();

    private void Awake()
    {
        // Mark the box as a trigger so it detects items without physically blocking them.
        BoxCollider trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;

        // Unity needs a Rigidbody for trigger callbacks. Keeping it kinematic
        // makes sure the trigger does not fall or push other objects.
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        // Colliders may be on a child. Use the draggable root when available
        // so item names and one-use consumption work on the whole item.
        GrabObject draggable = other.GetComponentInParent<GrabObject>();
        GameObject detectedObject = draggable != null
            ? draggable.gameObject
            : other.attachedRigidbody != null
                ? other.attachedRigidbody.gameObject
                : other.gameObject;

        Debug.Log($"{detectedObject.name} entered the pot trigger.", detectedObject);

        // Only the base pot has this component. Trigger copies in planted pots
        // can still report objects, but cannot plant another object.
        BasePotSeedPlanter planter = GetComponentInParent<BasePotSeedPlanter>();
        if (planter != null)
            planter.TryPlant(detectedObject);

        PlantGrowth plantGrowth = GetComponentInParent<PlantGrowth>();
        if (plantGrowth != null && plantGrowth.ApplyCare(detectedObject))
        {
            // A successful watering or fertilising action uses up that item.
            Debug.Log($"{detectedObject.name} replenished the plant.", detectedObject);
            ImageTracker imageTracker = FindAnyObjectByType<ImageTracker>();
            if (imageTracker != null)
                imageTracker.ConsumePlaceable(detectedObject);

            foreach (Renderer renderer in detectedObject.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            foreach (Collider collider in detectedObject.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;

            detectedObject.SetActive(false);
            Destroy(detectedObject);
        }

        onObjectEntered.Invoke(detectedObject);
    }

    private void OnTriggerExit(Collider other)
    {
        GameObject detectedObject = other.attachedRigidbody != null
            ? other.attachedRigidbody.gameObject
            : other.gameObject;

        Debug.Log($"{detectedObject.name} left the pot trigger.", detectedObject);
        onObjectExited.Invoke(detectedObject);
    }
}
