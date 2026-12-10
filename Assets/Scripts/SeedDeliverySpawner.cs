using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Places every seed the player owns in front of the camera when the game scene opens (for example one just
/// bought in the shop, or one left unplanted last time), so the player can pick it up and drop it into an
/// empty pot. Add one to the game scene and fill in Seed Prefabs with each plant's seed prefab (the same
/// prefabs the seed packets show).
/// </summary>
public class SeedDeliverySpawner : MonoBehaviour
{
    [Header("Seeds")]
    [Tooltip("One seed prefab per plant. Each must have a Plant Seed component that says which plant it grows.")]
    [SerializeField] private GameObject[] seedPrefabs;

    [Header("Placement")]
    [Tooltip("Camera used to place the seeds in front of the player. Leave empty to use the main camera.")]
    [SerializeField] private Transform arCamera;
    [Tooltip("How far in front of the camera the seeds appear on the floor, in metres. Closer than restored " +
             "plants (Garden Manager) so the seeds are not hidden among the pots.")]
    [SerializeField, Min(0.1f)] private float spawnDistance = 0.4f;
    [Tooltip("Space between seeds when more than one arrives, in metres.")]
    [SerializeField, Min(0.02f)] private float spacing = 0.12f;
    [Tooltip("Used only if AR has not found the floor in time: the floor is assumed to be this far below the camera, in metres.")]
    [SerializeField, Min(0f)] private float fallbackFloorBelowCamera = 1.2f;
    [Tooltip("Longest time to wait for AR to find the floor before placing the seeds anyway, in seconds.")]
    [SerializeField, Min(0f)] private float maxWaitForTracking = 10f;

    private IEnumerator Start()
    {
        List<PlantSpecies> seeds = SeedsToPlace();
        if (seeds.Count == 0)
            yield break;

        // Placing seeds before AR knows where the floor is would leave them floating or underground.
        yield return WaitForFloor();
        PlaceSeeds(seeds);
    }

    /// <summary>
    /// One entry per owned seed. Older saves could hold more seeds than empty pots, so only as many
    /// as there are empty pots are placed. The rest stay saved for when a pot is free.
    /// </summary>
    private static List<PlantSpecies> SeedsToPlace()
    {
        PlayerProfile profile = PlayerProfile.Instance;
        int emptyPots = Mathf.Max(0, GardenPots.Owned - GardenPots.Planted);

        List<PlantSpecies> seeds = new List<PlantSpecies>();
        foreach (PlantSpecies species in System.Enum.GetValues(typeof(PlantSpecies)))
        {
            for (int i = 0; i < profile.SeedCount(species) && seeds.Count < emptyPots; i++)
                seeds.Add(species);
        }

        return seeds;
    }

    private IEnumerator WaitForFloor()
    {
        ARFloorFinder.EnsurePlaneDetection();
        if (FindAnyObjectByType<ARSession>() == null)
            yield break;

        float stopWaitingTime = Time.realtimeSinceStartup + maxWaitForTracking;
        while ((ARSession.state != ARSessionState.SessionTracking || !ARFloorFinder.HasFoundFloor)
               && Time.realtimeSinceStartup < stopWaitingTime)
            yield return null;

        // Wait one more frame so the camera has its tracked position.
        yield return null;
    }

    /// <summary>Places the seeds in a short row on the floor in front of the camera.</summary>
    private void PlaceSeeds(List<PlantSpecies> seeds)
    {
        Transform cameraTransform = arCamera != null ? arCamera
            : Camera.main != null ? Camera.main.transform : null;
        if (cameraTransform == null)
        {
            Debug.LogWarning("No camera found, so the bought seeds could not be placed.", this);
            return;
        }

        Vector3 rowCentre = ARFloorFinder.FindFloorPointAhead(cameraTransform, spawnDistance, fallbackFloorBelowCamera);
        Quaternion facing = ARFloorFinder.FacingSameWayAsCamera(cameraTransform);
        Vector3 right = facing * Vector3.right;
        // Smaller seeds sit closer together, so the gaps between them look the same.
        float arScale = PlayerDataSettings.Current.ArObjectScale;

        for (int i = 0; i < seeds.Count; i++)
        {
            GameObject prefab = FindSeedPrefab(seeds[i]);
            if (prefab == null)
            {
                Debug.LogWarning($"No seed prefab for {seeds[i]} in Seed Prefabs, so it was not placed.", this);
                continue;
            }

            float offsetAlongRow = (i - (seeds.Count - 1) * 0.5f) * spacing * arScale;
            Vector3 position = rowCentre + right * offsetAlongRow;
            GameObject seed = Instantiate(prefab, position, facing * prefab.transform.rotation);
            seed.transform.localScale = prefab.transform.localScale * arScale;
            ARFloorFinder.RestOnFloor(seed, rowCentre.y);

            // Mark it as an owned seed, so planting it does not hide the seed on that plant's packet this session.
            PlantSeed marker = seed.GetComponentInChildren<PlantSeed>();
            if (marker != null)
                marker.PlacedFromInventory = true;
        }

        GameSounds.PlayPop();
    }

    private GameObject FindSeedPrefab(PlantSpecies species)
    {
        foreach (GameObject prefab in seedPrefabs)
        {
            if (prefab == null)
                continue;

            PlantSeed seed = prefab.GetComponentInChildren<PlantSeed>(true);
            if (seed != null && seed.Species == species)
                return prefab;
        }

        return null;
    }
}
