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

    // Packets that gave their free seed this session. The seed keeps showing on the packet until it is
    // planted, even if the camera loses the packet for a moment.
    private HashSet<PlantSpecies> packetSeedsGiven = new HashSet<PlantSpecies>();

    // Packets already scanned (before or this session) that have been explained to the player,
    // so the message is not repeated every frame the packet is visible.
    private HashSet<PlantSpecies> reportedPackets = new HashSet<PlantSpecies>();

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
            newPrefab.transform.localScale = prefab.transform.localScale * PlayerDataSettings.Current.ArObjectScale;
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

            // A seed packet unlocks its plant for the account on the first scan, and only that first
            // scan can show a free seed, so packets cannot be rescanned for free seeds.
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

                    // The item is shrunk to the AR size, so its distance from the packet shrinks by the same
                    // amount. Otherwise a smaller seed would float above the packet.
                    spawnedPrefab.transform.localPosition = spawnedObjects[spawnedPrefab].transform.localPosition
                        * PlayerDataSettings.Current.ArObjectScale;
                    spawnedPrefab.transform.localRotation = spawnedObjects[spawnedPrefab].transform.localRotation;

                    spawnedPrefab.SetActive(true);
                }
            }
        }
    }

    /// <summary>
    /// Decides whether the seed appears on a scanned packet:
    /// - First scan with an empty pot ready: the plant unlocks and its free seed appears on the packet.
    /// - First scan without an empty pot: the plant unlocks and the free seed waits in the shop instead.
    /// - Already unlocked: no seed. More seeds are bought in the shop.
    /// </summary>
    private bool CanShowSeed(PlantSpecies species)
    {
        if (packetSeedsGiven.Contains(species))
            return true;

        PacketScanResult result = PlayerProfile.Instance.ScanSeedPacket(species, GardenPots.FreeForNewSeed > 0);

        switch (result)
        {
            case PacketScanResult.UnlockedWithSeed:
                packetSeedsGiven.Add(species);
                reportedPackets.Add(species);
                ShowScanCard(species, true, "Your free seed is on the packet. Drop it into an empty pot!");
                return true;

            case PacketScanResult.UnlockedFreeSeedInShop:
                reportedPackets.Add(species);
                ShowScanCard(species, true, "No empty pot right now, so your free seed is waiting in the shop.");
                return false;

            default:
                // Tracking updates arrive every frame, so explain this only once per packet each session.
                if (reportedPackets.Add(species))
                    ShowScanCard(species, false, "Already unlocked. Buy more seeds in the shop.");
                return false;
        }
    }

    /// <summary>
    /// Shows a card about the scanned plant: its name, tagline, scientific name, how to care for the real
    /// plant, and what happened with the seed. This is the UI for the image-tracked packet.
    /// </summary>
    private static void ShowScanCard(PlantSpecies species, bool isNewUnlock, string seedNews)
    {
        ArchiveEntry plant = PlantArchive.Get(species);
        if (plant == null)
        {
            GameToast.Show(seedNews);
            return;
        }

        string title = isNewUnlock ? $"{plant.DisplayName} unlocked!" : plant.DisplayName;

        string message = string.Empty;
        if (!string.IsNullOrWhiteSpace(plant.Tagline))
            message += $"<b>{plant.Tagline}</b>\n";
        if (!string.IsNullOrWhiteSpace(plant.ScientificName))
            message += $"<size=85%>{plant.ScientificNameItalic}</size>\n";
        if (!string.IsNullOrWhiteSpace(plant.Sunlight))
            message += $"<size=85%>Sun: {plant.Sunlight}</size>\n";
        if (!string.IsNullOrWhiteSpace(plant.Watering))
            message += $"<size=85%>Water: {plant.Watering}</size>\n";
        message += seedNews;

        GamePopup.Show(title, message, "Let's grow!", null);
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

            // A seed placed from the player's inventory is not one of the packet seeds, so the packet keeps working.
            if (seed != null && seed.PlacedFromInventory)
                return false;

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
