using UnityEngine;

/// <summary>
/// The plant types whose harvest totals are counted separately.
/// </summary>
public enum PlantSpecies
{
    Banana,
    Cactus,
    Chili
}

/// <summary>
/// Runtime-only harvest totals. The values are kept in memory and are not saved.
/// </summary>
public static class PlantHarvestStats
{
    /// <summary>The number of banana plants harvested this Play session.</summary>
    public static int BananasHarvested { get; private set; }

    /// <summary>The number of cactus plants harvested this Play session.</summary>
    public static int CactiHarvested { get; private set; }

    /// <summary>The number of chili plants harvested this Play session.</summary>
    public static int ChiliesHarvested { get; private set; }

    /// <summary>Adds one to the total for the harvested plant type.</summary>
    public static void RecordHarvest(PlantSpecies species)
    {
        switch (species)
        {
            case PlantSpecies.Banana:
                BananasHarvested++;
                break;
            case PlantSpecies.Cactus:
                CactiHarvested++;
                break;
            case PlantSpecies.Chili:
                ChiliesHarvested++;
                break;
        }
    }

    /// <summary>Clears all harvest totals.</summary>
    public static void Reset()
    {
        BananasHarvested = 0;
        CactiHarvested = 0;
        ChiliesHarvested = 0;
    }

    // Also clear the totals at Play start, including when Unity disables domain reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAtPlayStart()
    {
        Reset();
    }
}
