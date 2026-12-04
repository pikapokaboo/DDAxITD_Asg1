using UnityEngine;

public enum PlantSpecies
{
    Banana,
    Cactus,
    Chili
}

/// <summary>
/// Runtime-only harvest totals. These values are intentionally not saved.
/// </summary>
public static class PlantHarvestStats
{
    public static int BananasHarvested { get; private set; }
    public static int CactiHarvested { get; private set; }
    public static int ChiliesHarvested { get; private set; }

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

    public static void Reset()
    {
        BananasHarvested = 0;
        CactiHarvested = 0;
        ChiliesHarvested = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAtPlayStart()
    {
        Reset();
    }
}
