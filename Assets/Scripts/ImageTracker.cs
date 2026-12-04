using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;


public class ImageTracker : MonoBehaviour
{
    [SerializeField]
    private ARTrackedImageManager trackedImageManager;

    [SerializeField]
    private GameObject[] placeablePrefabs;

    private Dictionary<string, GameObject> spawnedPrefabs = new Dictionary<string, GameObject>();

    private Dictionary<GameObject, GameObject> spawnedObjects = new Dictionary<GameObject, GameObject>();

    private HashSet<string> consumedPlaceables = new HashSet<string>();

    private string[] someArray = new string[]{"Image1", "Image2", "Image3"};

    private void Start()
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnImageChanged);
            SetupPrefabs();
        }
    }

    void SetupPrefabs()
    {
        foreach (GameObject prefab in placeablePrefabs)
        {
            GameObject newPrefab = Instantiate(prefab);
            newPrefab.name = prefab.name;
            newPrefab.SetActive(false);
            spawnedPrefabs.Add(prefab.name, newPrefab);
            spawnedObjects.Add(newPrefab, prefab);
        }
    }

    void OnImageChanged(ARTrackablesChangedEventArgs<ARTrackedImage> eventArgs)
    {
        foreach (ARTrackedImage trackedImage in eventArgs.added)
        {
            UpdateImage(trackedImage);
        }

        foreach (ARTrackedImage trackedImage in eventArgs.updated)
        {
            UpdateImage(trackedImage);
        }

        foreach (KeyValuePair<TrackableId, ARTrackedImage> lostObj in eventArgs.removed)
        {
            UpdateImage(lostObj.Value);
        }
    }

    void UpdateImage(ARTrackedImage trackedImage)
    {
        if(trackedImage != null)
        {
            string imageName = trackedImage.referenceImage.name;
            if (consumedPlaceables.Contains(imageName))
                return;

            if (!spawnedPrefabs.TryGetValue(imageName, out GameObject spawnedPrefab) || spawnedPrefab == null)
                return;

            if (trackedImage.trackingState == TrackingState.Limited || trackedImage.trackingState == TrackingState.None)
            {
                //Disable the associated content
                spawnedPrefab.transform.SetParent(null);
                spawnedPrefab.SetActive(false);
            }
            else if (trackedImage.trackingState == TrackingState.Tracking)
            {
                Debug.Log(trackedImage.gameObject.name + " is being tracked.");
                //Enable the associated content
                if(spawnedPrefab.transform.parent != trackedImage.transform)
                {
                    Debug.Log("Enabling associated content: " + spawnedPrefab.name);
                    spawnedPrefab.transform.SetParent(trackedImage.transform);
                    spawnedPrefab.transform.localPosition = spawnedObjects[spawnedPrefab].transform.localPosition;
                    spawnedPrefab.transform.localRotation = spawnedObjects[spawnedPrefab].transform.localRotation;

                    spawnedPrefab.SetActive(true);
                }
            }
        }
    }

    public bool ConsumePlaceable(GameObject placeable)
    {
        if (placeable == null)
            return false;

        string consumedName = null;
        foreach (KeyValuePair<string, GameObject> entry in spawnedPrefabs)
        {
            if (entry.Value == placeable)
            {
                consumedName = entry.Key;
                break;
            }
        }

        // Fall back to the prefab name if the collider supplied a nested object
        // rather than the exact GameObject stored by this tracker.
        if (consumedName == null)
        {
            string candidateName = placeable.name.Replace("(Clone)", string.Empty).Trim();
            if (spawnedPrefabs.ContainsKey(candidateName))
                consumedName = candidateName;
        }

        if (consumedName == null)
            return false;

        GameObject trackedPlaceable = spawnedPrefabs[consumedName];
        consumedPlaceables.Add(consumedName);
        spawnedPrefabs.Remove(consumedName);
        spawnedObjects.Remove(placeable);

        // If the collider came from another instance, also remove the tracked copy.
        if (trackedPlaceable != null && trackedPlaceable != placeable)
        {
            spawnedObjects.Remove(trackedPlaceable);
            trackedPlaceable.SetActive(false);
            Destroy(trackedPlaceable);
        }

        return true;
    }
}
