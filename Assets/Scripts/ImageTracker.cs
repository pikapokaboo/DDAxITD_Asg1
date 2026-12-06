using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
/// <summary>
/// Shows an assigned prefab when its matching AR image is visible.
/// Also remembers items that have been consumed so they do not respawn.
/// </summary>
public class ImageTracker : MonoBehaviour
{
    [Header("AR image tracking")]
    [Tooltip("The AR Foundation component that reports which reference images are visible.")]
    [SerializeField]
    private ARTrackedImageManager trackedImageManager;

    [Header("Objects to show for tracked images")]
    [Tooltip("Each prefab name must match the name of its reference image.")]
    [SerializeField]
    private GameObject[] placeablePrefabs;

    // The live object for each reference-image name.
    private Dictionary<string, GameObject> spawnedPrefabs = new Dictionary<string, GameObject>();

    // Maps each live object back to its prefab, which stores its starting position.
    private Dictionary<GameObject, GameObject> spawnedObjects = new Dictionary<GameObject, GameObject>();

    // Names in this set are not shown again after the player uses those items.
    private HashSet<string> consumedPlaceables = new HashSet<string>();

    private void Start()
    {
        if (trackedImageManager != null)
        {
            // Listen for AR image updates, then prepare one hidden live copy per prefab.
            trackedImageManager.trackablesChanged.AddListener(OnImageChanged);
            SetupPrefabs();
        }
    }

    /// <summary>
    /// Makes inactive copies so each can be positioned under its tracked image.
    /// </summary>
    private void SetupPrefabs()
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

    /// <summary>
    /// Updates copies when AR Foundation adds, moves, or loses a tracked image.
    /// </summary>
    private void OnImageChanged(ARTrackablesChangedEventArgs<ARTrackedImage> eventArgs)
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

    /// <summary>
    /// Shows the matching object while its image is tracked and hides it when lost.
    /// </summary>
    private void UpdateImage(ARTrackedImage trackedImage)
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
                // Detach and hide the object so it no longer follows a lost image.
                spawnedPrefab.transform.SetParent(null);
                spawnedPrefab.SetActive(false);
            }
            else if (trackedImage.trackingState == TrackingState.Tracking)
            {
                Debug.Log(trackedImage.gameObject.name + " is being tracked.");
                    // Attach it to the image so it moves with the AR marker.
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

    /// <summary>
    /// Marks a tracked seed or supply as used so it cannot respawn this session.
    /// </summary>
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

        // A trigger may report a child collider instead of the tracked root.
        // Use its name as a fallback to find the matching tracked item.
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

        // If a different instance was used, also remove the copy managed here.
        if (trackedPlaceable != null && trackedPlaceable != placeable)
        {
            spawnedObjects.Remove(trackedPlaceable);
            trackedPlaceable.SetActive(false);
            Destroy(trackedPlaceable);
        }

        return true;
    }
}
