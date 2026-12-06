using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Replaces the empty base pot with the correct plant when a matching seed enters its trigger.
/// Add this component to the Base_Pot prefab.
/// </summary>
public class BasePotSeedPlanter : MonoBehaviour
{
    private const float SeedPlantAnimationDuration = 0.55f;
    private const float SeedSinkDistance = 0.25f;
    private const float FirstSproutStartSize = 0.05f;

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
    /// Checks the seed marker, creates its first plant stage, and animates the seed into the pot.
    /// </summary>
    public void TryPlant(GameObject detectedObject)
    {
        if (hasPlanted || detectedObject == null)
            return;

        // Use the draggable root because the trigger may have touched a child collider.
        GrabObject grabObject = detectedObject.GetComponentInParent<GrabObject>();
        GameObject seed = grabObject != null ? grabObject.gameObject : detectedObject;
        // The component identifies the seed type even if a duplicate has a different name.
        PlantSeed seedMarker = seed.GetComponentInParent<PlantSeed>();
        if (seedMarker == null)
            seedMarker = seed.GetComponentInChildren<PlantSeed>();

        if (seedMarker == null || !TryGetGrowthProfile(seedMarker.Species, out GrowthProfile profile))
            return;

        if (profile.stage1 == null)
        {
            Debug.LogWarning($"No stage-one prefab is assigned for {seedMarker.Species} seeds.", this);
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

        // Create the first plant stage in the base pot's position.
        GameObject plant = Instantiate(profile.stage1, oldParent, false);
        plant.transform.localPosition = localPosition;
        plant.transform.localRotation = localRotation;
        plant.transform.localScale = localScale;
        plant.transform.SetSiblingIndex(siblingIndex);
        // Prevent either object from being dragged or triggering care during the animation.
        GrabObject seedGrab = seed.GetComponent<GrabObject>();
        if (seedGrab != null)
            seedGrab.enabled = false;
        foreach (Collider collider in seed.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        StartCoroutine(AnimateSeedPlanting(seed, plant, oldPot, profile));
    }

    /// <summary>
    /// Sinks the seed while the first plant model sprouts from the soil.
    /// </summary>
    private IEnumerator AnimateSeedPlanting(GameObject seed, GameObject plant,
        Transform oldPot, GrowthProfile profile)
    {
        Renderer[] plantPotRenderers = plant.GetComponents<Renderer>();
        foreach (Renderer renderer in plantPotRenderers)
            renderer.enabled = false;

        Collider[] plantColliders = plant.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in plantColliders)
            collider.enabled = false;

        GrabObject plantGrab = plant.GetComponent<GrabObject>();
        if (plantGrab != null)
            plantGrab.enabled = false;

        SproutPose[] sproutPoses = FindSproutRoots(plant.transform);
        foreach (SproutPose sprout in sproutPoses)
        {
            sprout.transform.localPosition = sprout.startPosition + Vector3.down * SeedSinkDistance;
            sprout.transform.localScale = sprout.startScale * FirstSproutStartSize;
        }

        Vector3 seedStartPosition = seed.transform.position;
        Vector3 seedStartScale = seed.transform.localScale;
        float animationTime = 0f;

        while (animationTime < SeedPlantAnimationDuration)
        {
            animationTime += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(animationTime / SeedPlantAnimationDuration));

            // The seed disappears into the soil as the new plant grows upward.
            seed.transform.position = seedStartPosition + Vector3.down * SeedSinkDistance * progress;
            seed.transform.localScale = Vector3.Lerp(seedStartScale, Vector3.zero, progress);

            foreach (SproutPose sprout in sproutPoses)
            {
                sprout.transform.localPosition = Vector3.Lerp(
                    sprout.startPosition + Vector3.down * SeedSinkDistance,
                    sprout.startPosition,
                    progress);
                sprout.transform.localScale = Vector3.Lerp(
                    sprout.startScale * FirstSproutStartSize,
                    sprout.startScale,
                    progress);
            }

            yield return null;
        }

        // Reveal the new pot after the sprout animation so the two pots do not overlap.
        foreach (Renderer renderer in plantPotRenderers)
            renderer.enabled = true;
        foreach (Collider collider in plantColliders)
            collider.enabled = true;

        AddPlantBehaviours(plant, oldPot, profile);

        // Keep consumed tracked seeds from respawning in this session.
        ImageTracker imageTracker = FindAnyObjectByType<ImageTracker>();
        if (imageTracker != null)
            imageTracker.ConsumePlaceable(seed);

        seed.SetActive(false);
        Destroy(seed);
        Destroy(oldPot.gameObject);
    }

    /// <summary>
    /// Finds top-level plant model objects, leaving the pot and trigger alone.
    /// </summary>
    private static SproutPose[] FindSproutRoots(Transform plantRoot)
    {
        List<Transform> sproutRoots = new List<Transform>();
        foreach (Renderer renderer in plantRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == plantRoot || renderer.GetComponent<TextMesh>() != null)
                continue;

            Transform sproutRoot = renderer.transform;
            while (sproutRoot.parent != null && sproutRoot.parent != plantRoot)
                sproutRoot = sproutRoot.parent;

            if (sproutRoot.parent != plantRoot
                || sproutRoot.GetComponentInChildren<PotObjectDetector>(true) != null
                || sproutRoot.GetComponentInChildren<TextMesh>(true) != null
                || sproutRoots.Contains(sproutRoot))
                continue;

            sproutRoots.Add(sproutRoot);
        }

        SproutPose[] poses = new SproutPose[sproutRoots.Count];
        for (int i = 0; i < sproutRoots.Count; i++)
            poses[i] = new SproutPose(sproutRoots[i]);

        return poses;
    }

    /// <summary>Adds the growth or harvest behavior after planting finishes.</summary>
    private void AddPlantBehaviours(GameObject plant, Transform oldPot, GrowthProfile profile)
    {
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
    }

    /// <summary>
    /// Selects stage prefabs and care rates based on the seed's Inspector setting.
    /// </summary>
    private bool TryGetGrowthProfile(PlantSpecies species, out GrowthProfile profile)
    {
        if (species == PlantSpecies.Banana)
        {
            profile = new GrowthProfile(bananaStage1Prefab, bananaStage2Prefab, bananaStage3Prefab,
                bananaStage1To2Days, bananaStage2To3Days,
                bananaWaterDaysPerRefill, bananaFertiliserDaysPerRefill, PlantSpecies.Banana);
            return true;
        }

        if (species == PlantSpecies.Cactus)
        {
            profile = new GrowthProfile(cactusStage1Prefab, cactusStage2Prefab, cactusStage3Prefab,
                cactusStage1To2Days, cactusStage2To3Days,
                cactusWaterDaysPerRefill, cactusFertiliserDaysPerRefill, PlantSpecies.Cactus);
            return true;
        }

        if (species == PlantSpecies.Chili)
        {
            profile = new GrowthProfile(chiliStage1Prefab, chiliStage2Prefab, chiliStage3Prefab,
                chiliStage1To2Days, chiliStage2To3Days,
                chiliWaterDaysPerRefill, chiliFertiliserDaysPerRefill, PlantSpecies.Chili);
            return true;
        }

        profile = default;
        return false;
    }

    /// <summary>Stores a plant model's original position and scale during its sprout.</summary>
    private readonly struct SproutPose
    {
        public readonly Transform transform;
        public readonly Vector3 startPosition;
        public readonly Vector3 startScale;

        public SproutPose(Transform sproutTransform)
        {
            transform = sproutTransform;
            startPosition = sproutTransform.localPosition;
            startScale = sproutTransform.localScale;
        }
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
