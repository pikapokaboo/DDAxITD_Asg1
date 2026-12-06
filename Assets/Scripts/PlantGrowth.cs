using System;
using UnityEngine;

/// <summary>
/// Tracks a plant's growth timer and hidden water/fertiliser reserves.
/// Growth pauses when either reserve runs out and resumes after the matching item is used.
/// </summary>
public class PlantGrowth : MonoBehaviour
{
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
    /// Returns true when the item was useful and should be consumed.
    /// </summary>
    public bool ApplyCare(GameObject item)
    {
        if (item == null)
            return false;

        // Image-tracked objects have a "(Clone)" suffix while they are in the scene.
        string itemName = item.name.Replace("(Clone)", string.Empty).Trim();
        if (string.Equals(itemName, "WateringCan", StringComparison.OrdinalIgnoreCase))
        {
            if (waterReserve >= 1f)
                return false;

            waterReserve = 1f;
            UpdateCountdown(true);
            return true;
        }

        if (string.Equals(itemName, "Fertilizer", StringComparison.OrdinalIgnoreCase)
            || string.Equals(itemName, "Fertiliser", StringComparison.OrdinalIgnoreCase))
        {
            if (fertiliserReserve >= 1f)
                return false;

            fertiliserReserve = 1f;
            UpdateCountdown(true);
            return true;
        }

        return false;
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
}
