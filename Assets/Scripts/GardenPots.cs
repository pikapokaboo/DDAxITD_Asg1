using System;
using UnityEngine;

/// <summary>
/// Keeps track of the player's pots in the AR garden.
/// - Owned: pots bought in the shop (saved on the player's account).
/// - In use: pots with a plant in them, plus empty pots standing in the scene right now.
/// - Available: owned pots not in use. These show on the game UI and can be placed with the pot button.
/// Empty pots are not saved, so when the player comes back they appear as Available again instead of in the world.
/// </summary>
public static class GardenPots
{
    /// <summary>Runs when the number of pots in use or owned may have changed, so UI counters can refresh.</summary>
    public static event Action Changed;

    public static int Owned => PlayerProfile.Instance.PotCount;

    public static int InUse => Planted + CountEmptyPotsInScene();

    /// <summary>Pots the player can still place. Never below zero.</summary>
    public static int Available => Mathf.Max(0, Owned - InUse);

    /// <summary>
    /// Pots with a plant in them. Outside the game scene (for example in the shop) there is no
    /// Garden Manager, so the number comes from the saved garden instead.
    /// </summary>
    public static int Planted => GardenManager.Instance != null
        ? GardenManager.Instance.PlantCount
        : GardenManager.CountSavedPlants();

    /// <summary>Plants still alive (growing or ready to harvest), in the garden or, outside it, in the save.</summary>
    public static int Living => GardenManager.Instance != null
        ? GardenManager.Instance.LivingPlantCount
        : GardenManager.CountSavedLivingPlants();

    /// <summary>
    /// Empty pots ready for a new seed: pots not yet placed plus empty pots standing in the garden, minus
    /// pots already saved for seeds the player owns. Players can only hold as many seeds as they have
    /// empty pots, so the shop only sells a seed (and a packet only gives one) when this is above zero.
    /// </summary>
    public static int FreeForNewSeed => Mathf.Max(0, Owned - Planted - PlayerProfile.Instance.TotalSeedsWaiting);

    /// <summary>Call after a pot is placed, planted, harvested or cleared, so the UI shows the new count.</summary>
    public static void NotifyChanged()
    {
        Changed?.Invoke();
    }

    private static int CountEmptyPotsInScene()
    {
        // Every empty pot carries a Base Pot Seed Planter. A pot that just became a plant still exists
        // until the end of the frame, so it is skipped here: the garden already counts it as a plant.
        int count = 0;
        foreach (BasePotSeedPlanter pot in UnityEngine.Object.FindObjectsByType<BasePotSeedPlanter>(FindObjectsSortMode.None))
        {
            if (pot.IsEmptyPot)
                count++;
        }

        return count;
    }
}
