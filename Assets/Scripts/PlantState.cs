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
    public float fertiliserDaysPerRefill;
    // Real-time seconds a plant can stay without water or fertiliser before it dies.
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
    public bool willNeedWater;
    public bool willNeedFertiliser;
    public float secondsUntilDeath;
    public bool diesWithoutWater;
    public bool diesWithoutFertiliser;
    public float secondsUntilFullyGrown;
}

/// <summary>
/// Everything that needs remembering about one planted pot: its species, stage, hidden water and
/// fertiliser reserves, and how long it has gone without care.
/// This is plain data (no GameObject), so it can be saved to a file and moved forward in time
/// even while the plant is not visible, such as when the app was closed.
/// </summary>
[Serializable]
public class PlantState
{
    public const int FinalStage = 3;

    // Public fields are what JsonUtility writes into the save file.
    public PlantSpecies species;
    public int stage = 1;
    public float daysIntoStage;
    // 1 = full, 0 = empty.
    public float waterReserve = 1f;
    public float fertiliserReserve = 1f;
    // Real-time seconds spent with an empty reserve. The plant dies when this reaches the grace time.
    public float secondsWithoutCare;
    public bool isDead;

    // True while a watering can or fertiliser is pouring. Not saved: pouring never survives a restart.
    [NonSerialized] public bool isPaused;

    public bool IsFullyGrown => stage >= FinalStage;
    public bool IsGrowing => !isDead && !IsFullyGrown;
    public bool NeedsWater => waterReserve <= 0f;
    public bool NeedsFertiliser => fertiliserReserve <= 0f;
    public bool NeedsCare => NeedsWater || NeedsFertiliser;

    /// <summary>Creates the state for a seed that has just been planted.</summary>
    public static PlantState CreateSeedling(PlantSpecies plantSpecies)
    {
        return new PlantState { species = plantSpecies };
    }

    /// <summary>Real-time seconds until the current stage is finished.</summary>
    public float SecondsUntilNextStage(PlantCareRules rules)
    {
        float daysLeft = Mathf.Max(0f, rules.DaysToFinishStage(stage) - daysIntoStage);
        return daysLeft * rules.secondsPerGameDay;
    }

    /// <summary>Real-time seconds left before a neglected plant dies.</summary>
    public float SecondsUntilDeath(PlantCareRules rules)
    {
        return Mathf.Max(0f, rules.deathGraceSeconds - secondsWithoutCare);
    }

    /// <summary>Fills one reserve. The death countdown resets once neither reserve is empty.</summary>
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
        // a stage finishes, a reserve runs out, or the plant dies.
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
            {
                forecast.secondsUntilNeedsCare = secondsFromNow;
                forecast.willNeedWater = future.NeedsWater;
                forecast.willNeedFertiliser = future.NeedsFertiliser;
            }
        }

        if (future.isDead)
        {
            forecast.secondsUntilDeath = secondsFromNow;
            forecast.diesWithoutWater = future.NeedsWater;
            forecast.diesWithoutFertiliser = future.NeedsFertiliser;
        }
        else if (future.IsFullyGrown && !IsFullyGrown)
        {
            forecast.secondsUntilFullyGrown = secondsFromNow;
        }

        return forecast;
    }

    /// <summary>
    /// Moves forward until the next change or until the time runs out.
    /// Returns how many real-time seconds were used.
    /// </summary>
    private float AdvanceToNextChange(float realSeconds, PlantCareRules rules)
    {
        // With an empty reserve the plant does not grow; only the death countdown runs.
        if (NeedsCare)
        {
            float secondsUsed = Mathf.Min(realSeconds, SecondsUntilDeath(rules));
            secondsWithoutCare += secondsUsed;
            if (secondsWithoutCare >= rules.deathGraceSeconds)
                isDead = true;
            return secondsUsed;
        }

        // Growing: both reserves drain while the stage timer counts up.
        float daysAvailable = realSeconds / rules.secondsPerGameDay;
        float daysLeftInStage = rules.DaysToFinishStage(stage) - daysIntoStage;
        float daysUntilWaterEmpty = waterReserve * rules.waterDaysPerRefill;
        float daysUntilFertiliserEmpty = fertiliserReserve * rules.fertiliserDaysPerRefill;

        float days = Mathf.Min(Mathf.Min(daysAvailable, daysLeftInStage),
            Mathf.Min(daysUntilWaterEmpty, daysUntilFertiliserEmpty));
        days = Mathf.Max(0f, days);

        daysIntoStage += days;
        waterReserve = Mathf.Max(0f, waterReserve - days / rules.waterDaysPerRefill);
        fertiliserReserve = Mathf.Max(0f, fertiliserReserve - days / rules.fertiliserDaysPerRefill);

        // Snap exactly to the limit so rounding errors cannot leave tiny leftovers.
        if (days >= daysUntilWaterEmpty)
            waterReserve = 0f;
        if (days >= daysUntilFertiliserEmpty)
            fertiliserReserve = 0f;
        if (days >= daysLeftInStage)
        {
            stage++;
            daysIntoStage = 0f;
        }

        return days * rules.secondsPerGameDay;
    }
}
