using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Detects objects entering or leaving the trigger volume above a pot.
/// Attach to a child trigger object under the pot and size its BoxCollider over the opening.
/// </summary>
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public class PotObjectDetector : MonoBehaviour
{
    [System.Serializable]
    public class ObjectEvent : UnityEvent<GameObject> { }

    [SerializeField] private ObjectEvent onObjectEntered = new ObjectEvent();
    [SerializeField] private ObjectEvent onObjectExited = new ObjectEvent();

    private void Awake()
    {
        BoxCollider trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;

        // A Rigidbody on either side is needed for Unity trigger callbacks.
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    private void OnTriggerEnter(Collider other)
    {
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
