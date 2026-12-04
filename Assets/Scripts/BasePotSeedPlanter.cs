using System;
using UnityEngine;

/// <summary>
/// Turns the base pot into the matching planted stage when a seed is dropped into it.
/// Place this only on the Base_Pot prefab.
/// </summary>
public class BasePotSeedPlanter : MonoBehaviour
{
    [Header("Game time")]
    [SerializeField, Min(0.1f)] private float secondsPerGameDay = 30f;

    [Header("Stage prefabs")]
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
    [SerializeField, Min(0.01f)] private float bananaStage1To2Days = 120f;
    [SerializeField, Min(0.01f)] private float bananaStage2To3Days = 240f;
    [SerializeField, Min(0.01f)] private float cactusStage1To2Days = 365f;
    [SerializeField, Min(0.01f)] private float cactusStage2To3Days = 365f;
    [SerializeField, Min(0.01f)] private float chiliStage1To2Days = 56f;
    [SerializeField, Min(0.01f)] private float chiliStage2To3Days = 75f;

    [Header("Care intervals (game days per refill)")]
    [SerializeField, Min(1f)] private float bananaWaterDaysPerRefill = 28f;
    [SerializeField, Min(1f)] private float bananaFertiliserDaysPerRefill = 56f;
    [SerializeField, Min(1f)] private float cactusWaterDaysPerRefill = 120f;
    [SerializeField, Min(1f)] private float cactusFertiliserDaysPerRefill = 90f;
    [SerializeField, Min(1f)] private float chiliWaterDaysPerRefill = 18f;
    [SerializeField, Min(1f)] private float chiliFertiliserDaysPerRefill = 32f;

    private bool hasPlanted;

    public void TryPlant(GameObject detectedObject)
    {
        if (hasPlanted || detectedObject == null)
            return;

        // Use the draggable object's root when the collider belongs to a child.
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

        Transform oldPot = transform;
        Transform oldParent = oldPot.parent;
        Vector3 localPosition = oldPot.localPosition;
        Quaternion localRotation = oldPot.localRotation;
        Vector3 localScale = oldPot.localScale;
        int siblingIndex = oldPot.GetSiblingIndex();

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

        // Consume the seed and replace this pot with the plant's stage-one prefab.
        ImageTracker imageTracker = FindAnyObjectByType<ImageTracker>();
        if (imageTracker != null)
            imageTracker.ConsumePlaceable(seed);

        // Hide the packet immediately, then remove its GameObject at frame end.
        foreach (Renderer renderer in seed.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;
        foreach (Collider collider in seed.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        seed.SetActive(false);
        Destroy(seed);
        Destroy(gameObject);
    }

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
