using System;
using UnityEngine;

/// <summary>
/// The numbers that control how one plant species grows, uses up its supplies and dies.
/// They come from the Base Pot Seed Planter settings on the Base_Pot prefab.
/// </summary>
public struct PlantCareRules
{
    public float secondsPerGameDay;
    public float stage1To2Days;
    public float stage2To3Days;
    public float waterDaysPerRefill;
    // How many in-game days one dose of fertiliser keeps speeding up growth.
    public float fertiliserDaysPerRefill;
    // How much faster a fertilised plant grows, for example 2 = twice as fast.
    public float fertiliserGrowthMultiplier;
    // Real-time seconds a plant can stay without water before it dies.
    public float deathGraceSeconds;

    /// <summary>How many in-game days the given stage lasts before the next one appears.</summary>
    public float DaysToFinishStage(int stage)
    {
        if (stage == 1)
            return stage1To2Days;
        if (stage == 2)
            return stage2To3Days;
        return 0f;
    }
}

/// <summary>
/// The moments when something will happen to a plant if nobody looks after it.
/// Any value below zero means "this will not happen".
/// </summary>
public struct PlantForecast
{
    public float secondsUntilNeedsCare;
    public float secondsUntilDeath;
    public float secondsUntilFullyGrown;
}

/// <summary>The visible moments in a plant's life that the admin Speed Up button jumps between.</summary>
public enum PlantCheckpoint
{
    NeedsWater,
    GrowsStage,
    FullyGrown,
    Dies
}

/// <summary>
/// Everything that needs remembering about one planted pot: its species, stage, hidden water
/// reserve, fertiliser boost, and how long it has gone without water.
/// Water keeps the plant alive. Fertiliser is optional: it only makes the plant grow faster.
/// This is plain data (no GameObject), so it can be saved to a file and moved forward in time
/// even while the plant is not visible, such as when the app was closed.
/// </summary>
[Serializable]
public class PlantState
{
    public const int FinalStage = 3;

    // Public fields are what JsonUtility writes into the save file.
    public PlantSpecies species;
    // The species as text, such as "Banana", for the website. The game reads the species field above.
    public string speciesName;
    public int stage = 1;
    public float daysIntoStage;
    // 1 = full, 0 = empty.
    public float waterReserve = 1f;
    // How much fertiliser boost is left. New seedlings start with none: the player adds it.
    // (The name is kept as it was so older save files still load.)
    public float fertiliserReserve;
    // Real-time seconds spent with no water. The plant dies when this reaches the grace time.
    public float secondsWithoutCare;
    public bool isDead;
    // True once the water has run out at any point. Plants that never ran dry get a luckier harvest roll.
    public bool ranOutOfWater;

    // True while a watering can or fertiliser is pouring. Not saved: pouring never survives a restart.
    [NonSerialized] public bool isPaused;

    public bool IsFullyGrown => stage >= FinalStage;
    public bool IsGrowing => !isDead && !IsFullyGrown;
    public bool NeedsWater => waterReserve <= 0f;
    // Only water is required to survive, so "needs care" now just means "needs water".
    public bool NeedsCare => NeedsWater;
    public bool IsFertilised => fertiliserReserve > 0f;

    /// <summary>Creates the state for a seed that has just been planted.</summary>
    public static PlantState CreateSeedling(PlantSpecies plantSpecies)
    {
        return new PlantState { species = plantSpecies };
    }

    /// <summary>Real-time seconds until the current stage is finished, counting any fertiliser boost.</summary>
    public float SecondsUntilNextStage(PlantCareRules rules)
    {
        float growthDaysLeft = Mathf.Max(0f, rules.DaysToFinishStage(stage) - daysIntoStage);
        float multiplier = GrowthMultiplier(rules);

        // The boost lasts a set number of real game days; it covers this much growth.
        float boostDaysLeft = fertiliserReserve * rules.fertiliserDaysPerRefill;
        float growthDuringBoost = boostDaysLeft * multiplier;

        float daysLeft = growthDaysLeft <= growthDuringBoost
            ? growthDaysLeft / multiplier                          // Finishes while still fertilised.
            : boostDaysLeft + (growthDaysLeft - growthDuringBoost); // Boost runs out, then normal speed.
        return daysLeft * rules.secondsPerGameDay;
    }

    /// <summary>How many growth days pass per in-game day: faster while fertilised.</summary>
    private float GrowthMultiplier(PlantCareRules rules)
    {
        return IsFertilised ? Mathf.Max(1f, rules.fertiliserGrowthMultiplier) : 1f;
    }

    /// <summary>Real-time seconds left before a neglected plant dies.</summary>
    public float SecondsUntilDeath(PlantCareRules rules)
    {
        return Mathf.Max(0f, rules.deathGraceSeconds - secondsWithoutCare);
    }

    /// <summary>Fills the water reserve or the fertiliser boost. Watering resets the death countdown.</summary>
    public void Refill(CareSupplyType supplyType)
    {
        if (supplyType == CareSupplyType.Water)
            waterReserve = 1f;
        else
            fertiliserReserve = 1f;

        if (!NeedsCare)
            secondsWithoutCare = 0f;
    }

    /// <summary>
    /// Moves this plant forward by some real-time seconds. This works for one frame
    /// or for many hours at once, such as when the player returns to the app.
    /// </summary>
    public void Advance(float realSeconds, PlantCareRules rules)
    {
        // Spend the time in pieces, stopping at each moment where something changes:
        // a stage finishes, the water or fertiliser runs out, or the plant dies.
        int safetyLimit = 100;
        while (realSeconds > 0f && IsGrowing && safetyLimit-- > 0)
            realSeconds -= AdvanceToNextChange(realSeconds, rules);
    }

    /// <summary>
    /// Works out when the plant will next need care, die, or finish growing, assuming
    /// nobody looks after it. Used to schedule phone notifications.
    /// </summary>
    public PlantForecast Forecast(PlantCareRules rules)
    {
        PlantForecast forecast = new PlantForecast
        {
            secondsUntilNeedsCare = -1f,
            secondsUntilDeath = -1f,
            secondsUntilFullyGrown = -1f
        };

        // Simulate a copy so the real plant is not changed.
        PlantState future = (PlantState)MemberwiseClone();
        float secondsFromNow = 0f;
        int safetyLimit = 100;

        while (future.IsGrowing && safetyLimit-- > 0)
        {
            bool neededCareBefore = future.NeedsCare;
            secondsFromNow += future.AdvanceToNextChange(float.PositiveInfinity, rules);

            if (!neededCareBefore && future.NeedsCare && future.IsGrowing)
                forecast.secondsUntilNeedsCare = secondsFromNow;
        }

        if (future.isDead)
            forecast.secondsUntilDeath = secondsFromNow;
        else if (future.IsFullyGrown && !IsFullyGrown)
        {
            forecast.secondsUntilFullyGrown = secondsFromNow;
        }

        return forecast;
    }

    /// <summary>
    /// Real-time seconds until the next moment worth showing, assuming nobody looks after the plant:
    /// it runs out of water, grows a stage, becomes fully grown, or dies. Fertiliser running out is skipped,
    /// because nothing visible happens then. Used by the admin Speed Up button. Returns -1 if nothing is left
    /// to happen (the plant is dead or already fully grown).
    /// </summary>
    public float SecondsUntilNextCheckpoint(PlantCareRules rules, out PlantCheckpoint checkpoint)
    {
        checkpoint = PlantCheckpoint.Dies;
        if (!IsGrowing)
            return -1f;

        // Simulate a copy so the real plant is not changed.
        PlantState future = (PlantState)MemberwiseClone();
        float secondsFromNow = 0f;
        int safetyLimit = 100;

        while (future.IsGrowing && safetyLimit-- > 0)
        {
            bool neededWaterBefore = future.NeedsCare;
            int stageBefore = future.stage;
            secondsFromNow += future.AdvanceToNextChange(float.PositiveInfinity, rules);

            if (future.isDead)
                checkpoint = PlantCheckpoint.Dies;
            else if (future.IsFullyGrown)
                checkpoint = PlantCheckpoint.FullyGrown;
            else if (future.stage != stageBefore)
                checkpoint = PlantCheckpoint.GrowsStage;
            else if (!neededWaterBefore && future.NeedsCare)
                checkpoint = PlantCheckpoint.NeedsWater;
            else
                continue;

            return secondsFromNow;
        }

        return -1f;
    }

    /// <summary>
    /// Moves forward until the next change or until the time runs out.
    /// Returns how many real-time seconds were used.
    /// </summary>
    private float AdvanceToNextChange(float realSeconds, PlantCareRules rules)
    {
        // With no water the plant does not grow; only the death countdown runs.
        if (NeedsCare)
        {
            float secondsUsed = Mathf.Min(realSeconds, SecondsUntilDeath(rules));
            secondsWithoutCare += secondsUsed;
            if (secondsWithoutCare >= rules.deathGraceSeconds)
                isDead = true;
            return secondsUsed;
        }

        // The plant has water, so no death countdown is running.
        secondsWithoutCare = 0f;

        // "days" below are in-game days on the clock. Water and fertiliser drain by clock time,
        // but growth is multiplied while fertilised. So fertiliser shortens the growing time
        // without using up any extra water.
        bool wasFertilised = IsFertilised;
        float multiplier = GrowthMultiplier(rules);
        float daysAvailable = realSeconds / rules.secondsPerGameDay;
        float daysUntilStageDone = (rules.DaysToFinishStage(stage) - daysIntoStage) / multiplier;
        float daysUntilWaterEmpty = waterReserve * rules.waterDaysPerRefill;
        // Only stop at the moment the boost ends if there is a boost to end.
        float daysUntilFertiliserEmpty = wasFertilised
            ? fertiliserReserve * rules.fertiliserDaysPerRefill
            : float.PositiveInfinity;

        float days = Mathf.Min(Mathf.Min(daysAvailable, daysUntilStageDone),
            Mathf.Min(daysUntilWaterEmpty, daysUntilFertiliserEmpty));
        days = Mathf.Max(0f, days);

        daysIntoStage += days * multiplier;
        waterReserve = Mathf.Max(0f, waterReserve - days / rules.waterDaysPerRefill);
        if (wasFertilised)
            fertiliserReserve = Mathf.Max(0f, fertiliserReserve - days / rules.fertiliserDaysPerRefill);

        // Snap exactly to the limit so rounding errors cannot leave tiny leftovers.
        if (days >= daysUntilWaterEmpty)
        {
            waterReserve = 0f;
            ranOutOfWater = true;
        }
        if (days >= daysUntilFertiliserEmpty)
            fertiliserReserve = 0f;
        if (days >= daysUntilStageDone)
        {
            stage++;
            daysIntoStage = 0f;
        }

        return days * rules.secondsPerGameDay;
    }
}
