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

    // Species already reported as having no seeds left, so the message is not repeated every frame.
    private HashSet<PlantSpecies> reportedNoSeeds = new HashSet<PlantSpecies>();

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
        if (trackedImage != null)
        {
            string imageName = trackedImage.referenceImage.name;

            if (consumedPlaceables.Contains(imageName))
                return;

            if (!spawnedPrefabs.TryGetValue(imageName, out GameObject spawnedPrefab) || spawnedPrefab == null)
                return;

            // Check whether the object has been picked up
            GrabObject grabObject = spawnedPrefab.GetComponent<GrabObject>();

            if (grabObject != null && grabObject.isPickedUp)
            {
                // Detach a picked-up item from its packet, so moving or losing the packet no
                // longer moves or hides the item the player is holding.
                if (spawnedPrefab.transform.parent == trackedImage.transform)
                    spawnedPrefab.transform.SetParent(null, true);
                return;
            }

            // A seed packet unlocks its plant for the account on the first scan. The seed only
            // appears while the player owns one, so packets cannot be rescanned for free seeds.
            PlantSeed seed = spawnedPrefab.GetComponentInChildren<PlantSeed>(true);
            if (seed != null && trackedImage.trackingState == TrackingState.Tracking
                && !spawnedPrefab.activeSelf && !CanShowSeed(seed.Species))
                return;

            if (trackedImage.trackingState == TrackingState.Limited ||
                trackedImage.trackingState == TrackingState.None)
            {
                spawnedPrefab.transform.SetParent(null);
                spawnedPrefab.SetActive(false);
            }
            else if (trackedImage.trackingState == TrackingState.Tracking)
            {
                // Only log when the item first appears: tracking updates arrive every frame.
                if (spawnedPrefab.transform.parent != trackedImage.transform)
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
    /// Unlocks the species on the player's account if this is its first scan (which also gives
    /// one free seed), then returns true if the player has a seed to show.
    /// </summary>
    private bool CanShowSeed(PlantSpecies species)
    {
        PlayerProfile profile = PlayerProfile.Instance;
        profile.UnlockSeed(species);

        if (profile.HasSeed(species))
            return true;

        // Tracking updates arrive every frame, so log this only once per species each session.
        if (reportedNoSeeds.Add(species))
            Debug.Log($"{species} is unlocked, but there are no {species} seeds left. Buy more in the shop.", this);
        return false;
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
            // A copied supply keeps its type marker even when Unity changes its name.
            CareSupply supply = placeable.GetComponentInParent<CareSupply>();
            if (supply == null)
                supply = placeable.GetComponentInChildren<CareSupply>();

            PlantSeed seed = placeable.GetComponentInParent<PlantSeed>();
            if (seed == null)
                seed = placeable.GetComponentInChildren<PlantSeed>();

            string candidateName = supply != null ? supply.TrackedPrefabName
                : seed != null ? seed.TrackedPrefabName
                : RemoveUnityDuplicateSuffixes(placeable.name);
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

    /// <summary>
    /// Removes Unity's clone and duplicate-number suffixes to find the original prefab name.
    /// </summary>
    private static string RemoveUnityDuplicateSuffixes(string objectName)
    {
        string cleanName = objectName.Trim();
        bool removedSuffix;

        do
        {
            removedSuffix = false;

            if (cleanName.EndsWith("(Clone)", System.StringComparison.OrdinalIgnoreCase))
            {
                cleanName = cleanName.Substring(0, cleanName.Length - "(Clone)".Length).TrimEnd();
                removedSuffix = true;
            }
            else if (cleanName.EndsWith(")", System.StringComparison.Ordinal))
            {
                int suffixStart = cleanName.LastIndexOf('(');
                if (suffixStart >= 0)
                {
                    string copyNumber = cleanName.Substring(suffixStart + 1,
                        cleanName.Length - suffixStart - 2);
                    if (int.TryParse(copyNumber, out _))
                    {
                        cleanName = cleanName.Substring(0, suffixStart).TrimEnd();
                        removedSuffix = true;
                    }
                }
            }
        }
        while (removedSuffix);

        return cleanName;
    }
}
