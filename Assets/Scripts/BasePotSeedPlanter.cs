using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Replaces the empty base pot with the correct plant when a matching seed enters its trigger.
/// Add this component to the Base_Pot prefab.
/// The settings on the Base_Pot prefab are also the single list of plant settings: the
/// Garden Manager reads stage prefabs, growth times and care times from here.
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

    [Header("Dead stage prefabs")]
    [Tooltip("Shown when a plant dies at that stage. Each live stage needs a matching dead version.")]
    [SerializeField] private GameObject bananaStage1DeadPrefab;
    [SerializeField] private GameObject bananaStage2DeadPrefab;
    [SerializeField] private GameObject bananaStage3DeadPrefab;
    [SerializeField] private GameObject cactusStage1DeadPrefab;
    [SerializeField] private GameObject cactusStage2DeadPrefab;
    [SerializeField] private GameObject cactusStage3DeadPrefab;
    [SerializeField] private GameObject chiliStage1DeadPrefab;
    [SerializeField] private GameObject chiliStage2DeadPrefab;
    [SerializeField] private GameObject chiliStage3DeadPrefab;

    [Header("Plant death")]
    [Tooltip("In-game days a plant can go without water before it dies. Uses the same " +
             "game-time setting as growth (at 60 seconds per day, 30 days = 30 real minutes). " +
             "The countdown starts when the water runs out and resets once it is watered.")]
    [SerializeField, Min(0.01f)] private float daysWithoutCareBeforeDeath = 30f;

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
    [Tooltip("How many in-game days one dose of fertiliser keeps speeding up a banana plant.")]
    [SerializeField, Min(1f)] private float bananaFertiliserDaysPerRefill = 56f;
    [Tooltip("Cacti use water more slowly than the other plants.")]
    [SerializeField, Min(1f)] private float cactusWaterDaysPerRefill = 120f;
    [Tooltip("How many in-game days one dose of fertiliser keeps speeding up a cactus.")]
    [SerializeField, Min(1f)] private float cactusFertiliserDaysPerRefill = 90f;
    [Tooltip("How many in-game days a full water reserve lasts for a chili plant.")]
    [SerializeField, Min(1f)] private float chiliWaterDaysPerRefill = 18f;
    [Tooltip("How many in-game days one dose of fertiliser keeps speeding up a chili plant.")]
    [SerializeField, Min(1f)] private float chiliFertiliserDaysPerRefill = 32f;

    [Header("Fertiliser boost")]
    [Tooltip("How much faster a fertilised plant grows. 2 = twice as fast. Fertiliser is optional: " +
             "plants never die without it, and the boost does not use up any extra water.")]
    [SerializeField, Min(1f)] private float fertiliserGrowthMultiplier = 2f;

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

        if (seedMarker == null)
            return;

        // The Garden Manager keeps the plant growing, saved and sending notifications.
        if (GardenManager.Instance == null)
        {
            Debug.LogError("Add a Garden Manager to the scene before planting seeds.", this);
            return;
        }

        PlantSpecies species = seedMarker.Species;
        GameObject stage1Prefab = GetStagePrefab(species, 1, false);
        if (stage1Prefab == null)
        {
            Debug.LogWarning($"No stage-one prefab is assigned for {species} seeds.", this);
            return;
        }

        // Planting uses one seed from the player's account. More can be bought in the shop.
        if (!PlayerProfile.Instance.TryUseSeed(species))
        {
            Debug.Log($"No {species} seeds left. Buy more in the shop.", this);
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
        GameObject plant = Instantiate(stage1Prefab, oldParent, false);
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

        // The seed is used up as it shrinks into the soil.
        GameSounds.PlayPop();
        StartCoroutine(AnimateSeedPlanting(seed, plant, oldPot, species));
    }

    /// <summary>
    /// Sinks the seed while the first plant model sprouts from the soil.
    /// </summary>
    private IEnumerator AnimateSeedPlanting(GameObject seed, GameObject plant,
        Transform oldPot, PlantSpecies species)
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

        // Register the new plant with the garden so it grows, is saved, and sends reminders.
        PlantState plantState = PlantState.CreateSeedling(species);
        GardenManager.Instance.AddPlant(plantState);
        PlantGrowth.AttachTo(plant, plantState, 1, false);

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

    /// <summary>
    /// Returns the prefab for a species at a stage (1 to 3), or its dead version.
    /// Returns null if that slot is empty in the Inspector.
    /// </summary>
    public GameObject GetStagePrefab(PlantSpecies species, int stage, bool dead)
    {
        switch (species)
        {
            case PlantSpecies.Banana:
                return PickStage(stage, dead,
                    bananaStage1Prefab, bananaStage2Prefab, bananaStage3Prefab,
                    bananaStage1DeadPrefab, bananaStage2DeadPrefab, bananaStage3DeadPrefab);
            case PlantSpecies.Cactus:
                return PickStage(stage, dead,
                    cactusStage1Prefab, cactusStage2Prefab, cactusStage3Prefab,
                    cactusStage1DeadPrefab, cactusStage2DeadPrefab, cactusStage3DeadPrefab);
            case PlantSpecies.Chili:
                return PickStage(stage, dead,
                    chiliStage1Prefab, chiliStage2Prefab, chiliStage3Prefab,
                    chiliStage1DeadPrefab, chiliStage2DeadPrefab, chiliStage3DeadPrefab);
            default:
                return null;
        }
    }

    /// <summary>Returns the growth, care and death settings for a species.</summary>
    public PlantCareRules GetCareRules(PlantSpecies species)
    {
        PlantCareRules rules = new PlantCareRules
        {
            secondsPerGameDay = secondsPerGameDay,
            fertiliserGrowthMultiplier = fertiliserGrowthMultiplier,
            // Convert game days into real seconds so death follows the game-time setting.
            deathGraceSeconds = daysWithoutCareBeforeDeath * secondsPerGameDay
        };

        switch (species)
        {
            case PlantSpecies.Banana:
                rules.stage1To2Days = bananaStage1To2Days;
                rules.stage2To3Days = bananaStage2To3Days;
                rules.waterDaysPerRefill = bananaWaterDaysPerRefill;
                rules.fertiliserDaysPerRefill = bananaFertiliserDaysPerRefill;
                break;
            case PlantSpecies.Cactus:
                rules.stage1To2Days = cactusStage1To2Days;
                rules.stage2To3Days = cactusStage2To3Days;
                rules.waterDaysPerRefill = cactusWaterDaysPerRefill;
                rules.fertiliserDaysPerRefill = cactusFertiliserDaysPerRefill;
                break;
            case PlantSpecies.Chili:
                rules.stage1To2Days = chiliStage1To2Days;
                rules.stage2To3Days = chiliStage2To3Days;
                rules.waterDaysPerRefill = chiliWaterDaysPerRefill;
                rules.fertiliserDaysPerRefill = chiliFertiliserDaysPerRefill;
                break;
        }

        return rules;
    }

    private static GameObject PickStage(int stage, bool dead,
        GameObject stage1, GameObject stage2, GameObject stage3,
        GameObject deadStage1, GameObject deadStage2, GameObject deadStage3)
    {
        if (stage == 1)
            return dead ? deadStage1 : stage1;
        if (stage == 2)
            return dead ? deadStage2 : stage2;
        if (stage == 3)
            return dead ? deadStage3 : stage3;
        return null;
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
}
