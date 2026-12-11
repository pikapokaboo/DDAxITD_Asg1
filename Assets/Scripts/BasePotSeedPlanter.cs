using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Replaces the empty base pot with the correct plant when a matching seed enters its trigger.
/// Add this component to the Base_Pot prefab.
/// It holds the game-wide plant settings (game time, death time, fertiliser speed). Each plant's
/// own models, growth and care times are on its asset in Assets/Resources/Plants.
/// </summary>
public class BasePotSeedPlanter : MonoBehaviour
{
    private const float SeedPlantAnimationDuration = 0.55f;
    private const float SeedSinkDistance = 0.25f;
    private const float FirstSproutStartSize = 0.05f;

    [Header("Game time")]
    [Tooltip("Real-time seconds that make up one in-game day.")]
    [SerializeField, Min(0.1f)] private float secondsPerGameDay = 30f;

    [Header("Plant death")]
    [Tooltip("In-game days a plant can go without water before it dies. Uses the same " +
             "game-time setting as growth (at 60 seconds per day, 30 days = 30 real minutes). " +
             "The countdown starts when the water runs out and resets once it is watered.")]
    [SerializeField, Min(0.01f)] private float daysWithoutCareBeforeDeath = 30f;

    [Header("Fertiliser boost")]
    [Tooltip("How much faster a fertilised plant grows. 2 = twice as fast. Fertiliser is optional: " +
             "plants never die without it, and the boost does not use up any extra water.")]
    [SerializeField, Min(1f)] private float fertiliserGrowthMultiplier = 2f;

    private bool hasPlanted;
    // True once the new plant has taken this pot's place in the garden, so the pot is not counted twice.
    private bool hasBecomePlant;

    /// <summary>True while this is an empty pot standing in the world (used by GardenPots to count pots).</summary>
    public bool IsEmptyPot => !hasBecomePlant;

    private void Awake()
    {
        // Keep the empty pot on the floor as AR fine-tunes where the floor is.
        if (GetComponent<StayOnARFloor>() == null)
            gameObject.AddComponent<StayOnARFloor>();
    }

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
            GameToast.Show($"No {species} seeds left. Buy more in the shop.");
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
        // The seed moves in world space (not inside the pot), so match its sink depth to the AR size.
        float seedSinkDistance = SeedSinkDistance * PlayerDataSettings.Current.ArObjectScale;
        float animationTime = 0f;

        while (animationTime < SeedPlantAnimationDuration)
        {
            animationTime += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(animationTime / SeedPlantAnimationDuration));

            // The seed disappears into the soil as the new plant grows upward.
            seed.transform.position = seedStartPosition + Vector3.down * seedSinkDistance * progress;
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
        // Hand the pot over before AddPlant, which tells the pot counter to recount.
        hasBecomePlant = true;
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
    /// Finds top-level plant model objects (leaving the pot and trigger alone) and records their start pose.
    /// </summary>
    private static SproutPose[] FindSproutRoots(Transform plantRoot)
    {
        List<Transform> sproutRoots = PlantGrowth.FindModelRoots(plantRoot);
        SproutPose[] poses = new SproutPose[sproutRoots.Count];
        for (int i = 0; i < sproutRoots.Count; i++)
            poses[i] = new SproutPose(sproutRoots[i]);

        return poses;
    }

    /// <summary>
    /// Returns the model for a species at a stage (1 to 3), or its dead version.
    /// The models are set on each plant's asset in Assets/Resources/Plants.
    /// </summary>
    public GameObject GetStagePrefab(PlantSpecies species, int stage, bool dead)
    {
        PlantSpeciesData plant = PlantLibrary.Get(species);
        return plant != null ? plant.GetStagePrefab(stage, dead) : null;
    }

    /// <summary>
    /// Combines this pot's game-wide settings (game time, death time, fertiliser speed)
    /// with the plant's own growth and care times from its asset.
    /// </summary>
    public PlantCareRules GetCareRules(PlantSpecies species)
    {
        PlantCareRules rules = new PlantCareRules
        {
            secondsPerGameDay = secondsPerGameDay,
            fertiliserGrowthMultiplier = fertiliserGrowthMultiplier,
            // Convert game days into real seconds so death follows the game-time setting.
            deathGraceSeconds = daysWithoutCareBeforeDeath * secondsPerGameDay
        };

        PlantSpeciesData plant = PlantLibrary.Get(species);
        if (plant != null)
        {
            rules.stage1To2Days = plant.DaysToFinishStage(1);
            rules.stage2To3Days = plant.DaysToFinishStage(2);
            rules.waterDaysPerRefill = plant.WaterDaysPerRefill;
            rules.fertiliserDaysPerRefill = plant.FertiliserDaysPerRefill;
        }
        else
        {
            // Safe placeholder numbers so a missing asset cannot divide by zero.
            rules.stage1To2Days = 60f;
            rules.stage2To3Days = 60f;
            rules.waterDaysPerRefill = 28f;
            rules.fertiliserDaysPerRefill = 28f;
        }

        return rules;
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
