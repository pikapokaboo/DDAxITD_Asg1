using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tracks a plant's growth timer and hidden water/fertiliser reserves.
/// Growth pauses when either reserve runs out and resumes after the matching item is used.
/// </summary>
public class PlantGrowth : MonoBehaviour
{
    private const float OldPlantSinkDuration = 0.25f;
    private const float NewPlantSproutDuration = 0.4f;
    private const float PlantSinkDistance = 0.2f;
    private const float NewPlantStartSize = 0.05f;

    // Prefabs and timers for the next one or two visual stages.
    private GameObject nextStagePrefab;
    private GameObject stageAfterNextPrefab;
    private float secondsPerGameDay;
    private float daysUntilNextStage;
    private float daysUntilFollowingStage;
    // A full reserve lasts this many in-game days before it must be refilled.
    private float waterDaysPerRefill;
    private float fertiliserDaysPerRefill;
    private PlantSpecies species;

    // These private values are the plant's hidden supplies (1 = full, 0 = empty).
    private float waterReserve = 1f;
    private float fertiliserReserve = 1f;
    private float elapsedGameDays;
    private bool hasAdvanced;
    // Stops growth from changing stages while a supply is being poured.
    private bool careAnimationInProgress;
    // The displayed timer follows the Timer Location on the original base pot.
    private Vector3 timerLocalPosition;
    private Quaternion timerLocalRotation;
    private TextMesh countdownText;
    private int lastDisplayedSecond = -1;

    /// <summary>
    /// Sets up growth, care intervals, and the timer location for this stage.
    /// </summary>
    public void Configure(GameObject nextStage, GameObject stageAfterNext,
        float dayLengthSeconds, float daysToNextStage, float daysToFollowingStage,
        Vector3 timerPosition, Quaternion timerRotation,
        float waterIntervalDays, float fertiliserIntervalDays,
        PlantSpecies plantSpecies,
        float initialWaterReserve = 1f, float initialFertiliserReserve = 1f)
    {
        nextStagePrefab = nextStage;
        stageAfterNextPrefab = stageAfterNext;
        secondsPerGameDay = Mathf.Max(0.1f, dayLengthSeconds);
        daysUntilNextStage = Mathf.Max(0.01f, daysToNextStage);
        daysUntilFollowingStage = Mathf.Max(0.01f, daysToFollowingStage);
        timerLocalPosition = timerPosition;
        timerLocalRotation = timerRotation;
        waterDaysPerRefill = Mathf.Max(1f, waterIntervalDays);
        fertiliserDaysPerRefill = Mathf.Max(1f, fertiliserIntervalDays);
        species = plantSpecies;
        waterReserve = Mathf.Clamp01(initialWaterReserve);
        fertiliserReserve = Mathf.Clamp01(initialFertiliserReserve);
        CreateCountdown();
    }

    private void Update()
    {
        if (hasAdvanced || nextStagePrefab == null)
            return;

        if (careAnimationInProgress)
            return;

        // Convert this frame's real time into in-game days.
        float gameDaysPassed = Time.deltaTime / secondsPerGameDay;
        if (waterReserve > 0f && fertiliserReserve > 0f)
        {
            // Only grow for the part of this frame before the first supply empties.
            float activeDays = Mathf.Min(gameDaysPassed,
                Mathf.Min(waterReserve * waterDaysPerRefill,
                    fertiliserReserve * fertiliserDaysPerRefill));
            elapsedGameDays += activeDays;
            waterReserve = Mathf.Max(0f, waterReserve - activeDays / waterDaysPerRefill);
            fertiliserReserve = Mathf.Max(0f, fertiliserReserve - activeDays / fertiliserDaysPerRefill);
        }

        UpdateCountdown();

        if (elapsedGameDays >= daysUntilNextStage)
            AdvanceStage();
    }

    private void LateUpdate()
    {
        if (countdownText != null)
            PlantGrowthTimerVisual.FaceCamera(countdownText.transform, Camera.main);
    }

    /// <summary>
    /// Refills the matching reserve when a watering can or fertilizer enters the pot.
    /// Returns true for a recognized item so the pot can consume it.
    /// </summary>
    public bool ApplyCare(GameObject item)
    {
        CareSupply supply = FindCareSupply(item);
        if (supply == null)
            return false;

        if (supply.SupplyType == CareSupplyType.Water)
        {
            waterReserve = 1f;
            UpdateCountdown(true);
            return true;
        }

        if (supply.SupplyType == CareSupplyType.Fertiliser)
        {
            fertiliserReserve = 1f;
            UpdateCountdown(true);
            return true;
        }

        return false;
    }

    /// <summary>Checks a supply without refilling the plant before its pour animation.</summary>
    public bool CanApplyCare(GameObject item)
    {
        return FindCareSupply(item) != null;
    }

    /// <summary>Pauses or resumes the growth timer during a care supply animation.</summary>
    public void SetCareAnimationInProgress(bool isInProgress)
    {
        careAnimationInProgress = isInProgress;

        if (countdownText == null)
            return;

        // Keep the timer clear of the supply and its particles while they pour.
        MeshRenderer textRenderer = countdownText.GetComponent<MeshRenderer>();
        if (textRenderer != null)
            textRenderer.enabled = !isInProgress;

        // Refresh the countdown or care message before showing it again.
        if (!isInProgress)
            UpdateCountdown(true);
    }

    /// <summary>Returns the world position used to center a supply above this plant's pot.</summary>
    public Vector3 CarePourTargetPosition => transform.TransformPoint(timerLocalPosition);

    /// <summary>Returns the pot mesh bounds so pouring particles can stop at the soil height.</summary>
    public Bounds CarePotBounds
    {
        get
        {
            Collider potCollider = GetComponent<Collider>();
            if (potCollider != null && !potCollider.isTrigger)
                return potCollider.bounds;

            Renderer potRenderer = GetComponent<Renderer>();
            return potRenderer != null
                ? potRenderer.bounds
                : new Bounds(transform.position + Vector3.up * 0.4f, new Vector3(0.8f, 0.8f, 0.8f));
        }
    }

    /// <summary>Finds the care marker on the supplied object or one of its children.</summary>
    private static CareSupply FindCareSupply(GameObject item)
    {
        if (item == null)
            return null;

        // Read the supply type from its component so renamed and copied objects still work.
        CareSupply supply = item.GetComponentInParent<CareSupply>();
        return supply != null ? supply : item.GetComponentInChildren<CareSupply>();
    }

    private void CreateCountdown()
    {
        // The timer is a child so it moves with this plant as it is dragged.
        GameObject timerObject = new GameObject("Plant Growth Timer");
        timerObject.transform.SetParent(transform, false);
        timerObject.transform.localPosition = timerLocalPosition;
        timerObject.transform.localRotation = timerLocalRotation;
        PlantGrowthTimerVisual.KeepWorldScaleIndependentOfParent(timerObject.transform);

        countdownText = timerObject.AddComponent<TextMesh>();
        PlantGrowthTimerVisual.Configure(countdownText);
        UpdateCountdown(true);
    }

    private void UpdateCountdown(bool force = false)
    {
        if (countdownText == null)
            return;

        // Show the care request instead of a countdown whenever growth is paused.
        if (waterReserve <= 0f || fertiliserReserve <= 0f)
        {
            string careMessage = waterReserve <= 0f && fertiliserReserve <= 0f
                ? "Needs Water\nNeeds Fertiliser"
                : waterReserve <= 0f ? "Needs Water" : "Needs Fertiliser";
            if (force || countdownText.text != careMessage)
                countdownText.text = careMessage;
            lastDisplayedSecond = -1;
            return;
        }

        float secondsRemaining = Mathf.Max(0f, (daysUntilNextStage - elapsedGameDays) * secondsPerGameDay);
        int wholeSecondsRemaining = Mathf.CeilToInt(secondsRemaining);
        if (!force && wholeSecondsRemaining == lastDisplayedSecond)
            return;

        lastDisplayedSecond = wholeSecondsRemaining;
        TimeSpan remaining = TimeSpan.FromSeconds(wholeSecondsRemaining);
        string timeText = remaining.TotalDays >= 1
            ? $"{(int)remaining.TotalDays}d {remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}"
            : $"{remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
        countdownText.text = $"Next stage\n{timeText}";
        countdownText.alignment = TextAlignment.Center;
        countdownText.anchor = TextAnchor.MiddleCenter;
    }

    private void AdvanceStage()
    {
        hasAdvanced = true;

        // Replace this stage in the same place and keep the pot's current scale.
        Transform current = transform;
        GameObject nextStage = Instantiate(nextStagePrefab, current.parent, false);
        nextStage.transform.localPosition = current.localPosition;
        nextStage.transform.localRotation = current.localRotation;
        nextStage.transform.localScale = current.localScale;
        nextStage.transform.SetSiblingIndex(current.GetSiblingIndex());

        VisualRootPose[] oldPlantVisuals = FindPlantVisualRoots(current);
        VisualRootPose[] newPlantVisuals = FindPlantVisualRoots(nextStage.transform);
        if (oldPlantVisuals.Length == 0 || newPlantVisuals.Length == 0)
        {
            // If a prefab has no separate plant model, use the safe instant swap.
            FinishStageReplacement(nextStage);
            return;
        }

        HideOldPotAndInteractions();
        foreach (VisualRootPose visual in newPlantVisuals)
        {
            visual.transform.localPosition = visual.localPosition + Vector3.down * PlantSinkDistance;
            visual.transform.localScale = visual.localScale * NewPlantStartSize;
        }

        StartCoroutine(AnimatePlantSwap(nextStage, oldPlantVisuals, newPlantVisuals));
    }

    /// <summary>
    /// Finds plant model objects under the pot, without including the pot root or its trigger.
    /// </summary>
    private static VisualRootPose[] FindPlantVisualRoots(Transform stageRoot)
    {
        List<Transform> visualRoots = new List<Transform>();
        foreach (Renderer renderer in stageRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == stageRoot || renderer.GetComponent<TextMesh>() != null)
                continue;

            Transform visualRoot = renderer.transform;
            while (visualRoot.parent != null && visualRoot.parent != stageRoot)
                visualRoot = visualRoot.parent;

            if (visualRoot.parent != stageRoot
                || visualRoot.GetComponentInChildren<PotObjectDetector>(true) != null
                || visualRoot.GetComponentInChildren<TextMesh>(true) != null
                || visualRoots.Contains(visualRoot))
                continue;

            visualRoots.Add(visualRoot);
        }

        VisualRootPose[] poses = new VisualRootPose[visualRoots.Count];
        for (int i = 0; i < visualRoots.Count; i++)
            poses[i] = new VisualRootPose(visualRoots[i]);

        return poses;
    }

    /// <summary>
    /// Hides the old pot's duplicate mesh and stops its colliders during the swap.
    /// </summary>
    private void HideOldPotAndInteractions()
    {
        foreach (Renderer renderer in GetComponents<Renderer>())
            renderer.enabled = false;

        foreach (Collider collider in GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        foreach (PotObjectDetector detector in GetComponentsInChildren<PotObjectDetector>(true))
            detector.enabled = false;

        GrabObject grabObject = GetComponent<GrabObject>();
        if (grabObject != null)
            grabObject.enabled = false;

        if (countdownText != null)
            countdownText.GetComponent<MeshRenderer>().enabled = false;
    }

    /// <summary>
    /// Sinks the old plant first, then grows the next model from the soil.
    /// </summary>
    private IEnumerator AnimatePlantSwap(GameObject nextStage,
        VisualRootPose[] oldPlantVisuals, VisualRootPose[] newPlantVisuals)
    {
        float animationTime = 0f;
        float totalDuration = OldPlantSinkDuration + NewPlantSproutDuration;

        while (animationTime < totalDuration)
        {
            animationTime += Time.deltaTime;

            float sinkProgress = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(animationTime / OldPlantSinkDuration));
            foreach (VisualRootPose visual in oldPlantVisuals)
            {
                visual.transform.localPosition = visual.localPosition
                    + Vector3.down * PlantSinkDistance * sinkProgress;
                visual.transform.localScale = Vector3.Lerp(visual.localScale, Vector3.zero, sinkProgress);
            }

            float sproutProgress = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((animationTime - OldPlantSinkDuration) / NewPlantSproutDuration));
            foreach (VisualRootPose visual in newPlantVisuals)
            {
                visual.transform.localPosition = visual.localPosition
                    + Vector3.down * PlantSinkDistance * (1f - sproutProgress);
                visual.transform.localScale = visual.localScale * (NewPlantStartSize
                    + (1f - NewPlantStartSize) * sproutProgress);
            }

            yield return null;
        }

        foreach (VisualRootPose visual in newPlantVisuals)
        {
            visual.transform.localPosition = visual.localPosition;
            visual.transform.localScale = visual.localScale;
        }

        FinishStageReplacement(nextStage);
    }

    /// <summary>
    /// Adds dragging or growth behavior to the new stage, then removes the old stage.
    /// </summary>
    private void FinishStageReplacement(GameObject nextStage)
    {
        if (stageAfterNextPrefab != null)
        {
            if (nextStage.GetComponent<GrabObject>() == null)
                nextStage.AddComponent<GrabObject>();

            nextStage.AddComponent<PlantGrowth>().Configure(
                stageAfterNextPrefab,
                null,
                secondsPerGameDay,
                daysUntilFollowingStage,
                0f,
                timerLocalPosition,
                timerLocalRotation,
                waterDaysPerRefill,
                fertiliserDaysPerRefill,
                species,
                waterReserve,
                fertiliserReserve);
        }
        else
        {
            nextStage.AddComponent<PlantHarvestable>().Configure(species);
        }

        Destroy(gameObject);
    }

    /// <summary>Stores a plant model's original local position and scale for animation.</summary>
    private readonly struct VisualRootPose
    {
        public readonly Transform transform;
        public readonly Vector3 localPosition;
        public readonly Vector3 localScale;

        public VisualRootPose(Transform visualTransform)
        {
            transform = visualTransform;
            localPosition = visualTransform.localPosition;
            localScale = visualTransform.localScale;
        }
    }
}
