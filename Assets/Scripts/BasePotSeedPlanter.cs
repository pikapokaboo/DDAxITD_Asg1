using System;
using UnityEngine;

/// <summary>
/// Replaces the empty base pot with the correct plant when a matching seed enters its trigger.
/// Add this component to the Base_Pot prefab.
/// </summary>
public class BasePotSeedPlanter : MonoBehaviour
{
    [Header("Game time")]
    [Tooltip("Real-time seconds that make up one in-game day.")]
    [SerializeField, Min(0.1f)] private float secondsPerGameDay = 30f;

    [Header("Stage prefabs")]
    [Tooltip("Visual prefabs used as the plant grows. Each seed type needs its matching stages.")]
    [SerializeField] private GameObject bananaStage1Prefab;
    [SerializeField] private GameObject bananaStage2Prefab;
    [SerializeField] private GameObject bananaStage3Prefab;
    [SerializeField] private GameObject cactusStage1Prefab;
    [SerializeField] private GameObject cactusStage2Prefab;
    [SerializeField] private GameObject cactusStage3Prefab;
    [SerializeField] private GameObject chiliStage1Prefab;
    [SerializeField] private GameObject chiliStage2Prefab;
    [SerializeField] private GameObject chiliStage3Prefab;

    [Header("Days from one visual stage to the next")]
    [Tooltip("Growth time is measured in in-game days, using the game-time setting above.")]
    [SerializeField, Min(0.01f)] private float bananaStage1To2Days = 120f;
    [SerializeField, Min(0.01f)] private float bananaStage2To3Days = 240f;
    [SerializeField, Min(0.01f)] private float cactusStage1To2Days = 365f;
    [SerializeField, Min(0.01f)] private float cactusStage2To3Days = 365f;
    [SerializeField, Min(0.01f)] private float chiliStage1To2Days = 56f;
    [SerializeField, Min(0.01f)] private float chiliStage2To3Days = 75f;

    [Header("Care intervals (game days per refill)")]
    [Tooltip("How many in-game days a full water reserve lasts. Larger values mean less frequent watering.")]
    [SerializeField, Min(1f)] private float bananaWaterDaysPerRefill = 28f;
    [Tooltip("How many in-game days a full fertiliser reserve lasts. Larger values mean less frequent fertilising.")]
    [SerializeField, Min(1f)] private float bananaFertiliserDaysPerRefill = 56f;
    [Tooltip("Cacti use water more slowly than the other plants.")]
    [SerializeField, Min(1f)] private float cactusWaterDaysPerRefill = 120f;
    [Tooltip("How many in-game days a full fertiliser reserve lasts for a cactus.")]
    [SerializeField, Min(1f)] private float cactusFertiliserDaysPerRefill = 90f;
    [Tooltip("How many in-game days a full water reserve lasts for a chili plant.")]
    [SerializeField, Min(1f)] private float chiliWaterDaysPerRefill = 18f;
    [Tooltip("How many in-game days a full fertiliser reserve lasts for a chili plant.")]
    [SerializeField, Min(1f)] private float chiliFertiliserDaysPerRefill = 32f;

    private bool hasPlanted;

    /// <summary>
    /// Checks the item's name, creates its first plant stage, then removes the used seed and empty pot.
    /// </summary>
    public void TryPlant(GameObject detectedObject)
    {
        if (hasPlanted || detectedObject == null)
            return;

        // Use the draggable root because the trigger may have touched a child collider.
        GrabObject grabObject = detectedObject.GetComponentInParent<GrabObject>();
        GameObject seed = grabObject != null ? grabObject.gameObject : detectedObject;
        string seedName = seed.name.Replace("(Clone)", string.Empty).Trim();

        if (!TryGetGrowthProfile(seedName, out GrowthProfile profile))
            return;

        if (profile.stage1 == null)
        {
            Debug.LogWarning($"No stage-one prefab is assigned for seed '{seedName}'.", this);
            return;
        }

        hasPlanted = true;

        // Remember the pot's placement so the plant replaces it in the same spot.
        Transform oldPot = transform;
        Transform oldParent = oldPot.parent;
        Vector3 localPosition = oldPot.localPosition;
        Quaternion localRotation = oldPot.localRotation;
        Vector3 localScale = oldPot.localScale;
        int siblingIndex = oldPot.GetSiblingIndex();

        // Create the first visual stage and copy the pot's transform values.
        GameObject plant = Instantiate(profile.stage1, oldParent, false);
        plant.transform.localPosition = localPosition;
        plant.transform.localRotation = localRotation;
        plant.transform.localScale = localScale;
        plant.transform.SetSiblingIndex(siblingIndex);
        if (profile.stage2 != null)
        {
            if (plant.GetComponent<GrabObject>() == null)
                plant.AddComponent<GrabObject>();

            Transform timerLocation = oldPot.Find("Timer Location");
            // Pass the chosen plant type's growth, care, and timer settings to its component.
            plant.AddComponent<PlantGrowth>().Configure(
                profile.stage2,
                profile.stage3,
                secondsPerGameDay,
                profile.stage1To2Days,
                profile.stage2To3Days,
                timerLocation != null ? timerLocation.localPosition : Vector3.up,
                timerLocation != null ? timerLocation.localRotation : Quaternion.identity,
                profile.waterDaysPerRefill,
                profile.fertiliserDaysPerRefill,
                profile.species);
        }
        else
        {
            plant.AddComponent<PlantHarvestable>().Configure(profile.species);
        }

        // Tell the AR tracker not to respawn the used seed.
        ImageTracker imageTracker = FindAnyObjectByType<ImageTracker>();
        if (imageTracker != null)
            imageTracker.ConsumePlaceable(seed);

        // Hide the seed immediately so it cannot be grabbed again this frame.
        foreach (Renderer renderer in seed.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;
        foreach (Collider collider in seed.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        seed.SetActive(false);
        Destroy(seed);
        Destroy(gameObject);
    }

    /// <summary>
    /// Selects stage prefabs and care rates based on the seed item's name.
    /// </summary>
    private bool TryGetGrowthProfile(string seedName, out GrowthProfile profile)
    {
        if (string.Equals(seedName, "Banana_Seeds", StringComparison.OrdinalIgnoreCase))
        {
            profile = new GrowthProfile(bananaStage1Prefab, bananaStage2Prefab, bananaStage3Prefab,
                bananaStage1To2Days, bananaStage2To3Days,
                bananaWaterDaysPerRefill, bananaFertiliserDaysPerRefill, PlantSpecies.Banana);
            return true;
        }

        if (string.Equals(seedName, "Cactus_Seeds", StringComparison.OrdinalIgnoreCase))
        {
            profile = new GrowthProfile(cactusStage1Prefab, cactusStage2Prefab, cactusStage3Prefab,
                cactusStage1To2Days, cactusStage2To3Days,
                cactusWaterDaysPerRefill, cactusFertiliserDaysPerRefill, PlantSpecies.Cactus);
            return true;
        }

        if (string.Equals(seedName, "Chili_Seeds", StringComparison.OrdinalIgnoreCase))
        {
            profile = new GrowthProfile(chiliStage1Prefab, chiliStage2Prefab, chiliStage3Prefab,
                chiliStage1To2Days, chiliStage2To3Days,
                chiliWaterDaysPerRefill, chiliFertiliserDaysPerRefill, PlantSpecies.Chili);
            return true;
        }

        profile = default;
        return false;
    }

    /// <summary>
    /// Keeps all settings for one plant type together after it is selected.
    /// </summary>
    private struct GrowthProfile
    {
        public readonly GameObject stage1;
        public readonly GameObject stage2;
        public readonly GameObject stage3;
        public readonly float stage1To2Days;
        public readonly float stage2To3Days;
        public readonly float waterDaysPerRefill;
        public readonly float fertiliserDaysPerRefill;
        public readonly PlantSpecies species;

        public GrowthProfile(GameObject stage1, GameObject stage2, GameObject stage3,
            float stage1To2Days, float stage2To3Days,
            float waterDaysPerRefill, float fertiliserDaysPerRefill, PlantSpecies species)
        {
            this.stage1 = stage1;
            this.stage2 = stage2;
            this.stage3 = stage3;
            this.stage1To2Days = stage1To2Days;
            this.stage2To3Days = stage2To3Days;
            this.waterDaysPerRefill = waterDaysPerRefill;
            this.fertiliserDaysPerRefill = fertiliserDaysPerRefill;
            this.species = species;
        }
    }
}
