using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Stops the game from getting stuck. A player who has no coins for a seed, no seeds waiting and no living
/// plants would have no way to earn coins again. When that happens, the shop gives them one free seed of
/// their cheapest unlocked plant (shown as "FREE" on its price tag), and a pop-up explains it.
///
/// Nothing needs to be set up in a scene: this checks by itself whenever the player's data or garden changes,
/// and whenever a scene opens. Admins never need it, because their items are unlimited.
/// </summary>
public static class SoftLockRescue
{
    // Giving the seed changes the player's data, which runs the check again; this stops it repeating itself.
    private static bool isGivingSeed;

    // Runs once when the game starts, before the first scene loads.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void StartWatching()
    {
        // Remove first so the Editor never ends up with two listeners between Play sessions.
        PlayerProfile.Changed -= CheckForSoftLock;
        PlayerProfile.Changed += CheckForSoftLock;
        GardenPots.Changed -= CheckForSoftLock;
        GardenPots.Changed += CheckForSoftLock;
        SceneManager.sceneLoaded -= CheckWhenSceneOpens;
        SceneManager.sceneLoaded += CheckWhenSceneOpens;
    }

    private static void CheckWhenSceneOpens(Scene scene, LoadSceneMode mode)
    {
        CheckForSoftLock();
    }

    private static void CheckForSoftLock()
    {
        if (isGivingSeed)
            return;

        PlayerProfile profile = PlayerProfile.Existing;
        if (profile == null || !profile.IsSignedIn || profile.IsAdmin)
            return;

        // While the garden is still being placed back in the world, the plant count is not final yet.
        if (GardenManager.Instance != null && GardenManager.Instance.IsRestoring)
            return;

        // The cheap checks come first; counting living plants may read the saved garden.
        if (profile.TotalSeedsWaiting > 0)
            return;

        PlantSpeciesData cheapest = FindCheapestUnlockedPlant(profile);
        if (cheapest == null || profile.Coins >= cheapest.SeedPrice)
            return;

        // A living plant can still be harvested for coins, so the player is not stuck.
        if (GardenPots.Living > 0)
            return;

        GiveRescueSeed(profile, cheapest);
    }

    /// <summary>
    /// The cheapest plant this player has unlocked by scanning, or null if they have none yet
    /// (then they can still scan a packet) or the shop already owes them a free seed.
    /// </summary>
    private static PlantSpeciesData FindCheapestUnlockedPlant(PlayerProfile profile)
    {
        PlantSpeciesData cheapest = null;
        foreach (PlantSpeciesData plant in PlantLibrary.All)
        {
            if (profile.HasFreeSeedInShop(plant.Species))
                return null;

            bool isUnlocked = profile.Data.unlockedSeeds.Get(plant.Species);
            if (isUnlocked && (cheapest == null || plant.SeedPrice < cheapest.SeedPrice))
                cheapest = plant;
        }

        return cheapest;
    }

    private static void GiveRescueSeed(PlayerProfile profile, PlantSpeciesData plant)
    {
        isGivingSeed = true;
        profile.GiveFreeSeedInShop(plant.Species);
        isGivingSeed = false;

        Debug.Log($"Soft-lock rescue: no coins, seeds or living plants, so the shop gives a free {plant.DisplayName} seed.");
        GamePopup.Show("A helping hand",
            $"You ran out of coins and plants, so the shop has a free {plant.DisplayName} seed for you!\n" +
            "If a dead plant is still in its pot, tap it to clear the pot first.");
    }
}
