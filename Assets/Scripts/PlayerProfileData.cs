using System;
using System.Collections.Generic;

/// <summary>
/// Everything saved on a player's account in the Firebase Realtime Database, at users/{user id}.
/// The website reads the same data, so each field name below is also a key in the database.
/// Renaming a field breaks the website and makes old saves lose that value, so add new fields instead.
/// </summary>
[Serializable]
public class PlayerProfileData
{
    // ---------- Account ----------
    public string email;
    public long createdAtUnixMs;
    public long lastSavedAtUnixMs;

    // ---------- Money ----------
    public int coins;
    // Every coin ever earned from selling produce, for website stats. Spending does not lower it.
    public int totalCoinsEarned;

    // ---------- Plant records ----------
    // Plants that died from lack of water.
    public int plantsKilled;
    public SpeciesCounts plantsKilledBySpecies = new SpeciesCounts();
    // Plants grown to full size and harvested. One or more also unlocks that plant's archive page.
    public SpeciesCounts fullyGrown = new SpeciesCounts();
    // The most valuable harvest of each plant so far. A sellValue of 0 means none yet.
    public SpeciesBests personalBests = new SpeciesBests();
    // The biggest harvest (largest sizeMultiplier) of any plant, for the website's leaderboard.
    // A sizeMultiplier of 0 means the player has not harvested anything yet.
    public HarvestedProduce biggestHarvest = new HarvestedProduce();
    // When the player completed the Archive (grew every plant once), the game's main goal.
    // 0 means not completed yet. The website can use it to show who has finished.
    public long archiveCompletedAtUnixMs;

    // ---------- Rewards ----------
    // Harvests in a row below the pity quality. When it reaches the limit, the next harvest is guaranteed rare.
    public int harvestsSinceRare;
    // The last day a daily reward was given, as "yyyy-MM-dd", and how many days in a row.
    public string lastDailyRewardDate;
    public int dailyStreak;

    // ---------- Inventory ----------
    // Species whose seed packet has been scanned. Only unlocked seeds can be bought in the shop.
    public SpeciesFlags unlockedSeeds = new SpeciesFlags();
    // Seeds waiting to be planted. Never more than the player's empty pots (the shop checks this).
    public SpeciesCounts seeds = new SpeciesCounts();
    // A free seed the shop owes the player: given when a packet is first scanned without an empty pot ready.
    public SpeciesFlags freeSeeds = new SpeciesFlags();
    public int fertiliser;
    // Pots the player owns, bought in the shop up to the limit in PlayerDataSettings. Pots are never used up:
    // a pot without a plant is simply not placed when the garden reloads, and goes back to the player's UI count.
    public int pots;
    // No longer filled: harvests now sell automatically. Kept so older saves still load,
    // and any harvests left in it are sold once when the account loads.
    public List<HarvestedProduce> produce = new List<HarvestedProduce>();

    /// <summary>
    /// The database leaves out empty lists and objects, so after loading some parts can be missing.
    /// This puts empty ones back so the rest of the game never has to check for null.
    /// </summary>
    public void FillMissingParts()
    {
        if (plantsKilledBySpecies == null) plantsKilledBySpecies = new SpeciesCounts();
        if (fullyGrown == null) fullyGrown = new SpeciesCounts();
        if (personalBests == null) personalBests = new SpeciesBests();
        if (biggestHarvest == null) biggestHarvest = new HarvestedProduce();
        if (unlockedSeeds == null) unlockedSeeds = new SpeciesFlags();
        if (freeSeeds == null) freeSeeds = new SpeciesFlags();
        if (seeds == null) seeds = new SpeciesCounts();
        if (produce == null) produce = new List<HarvestedProduce>();
        produce.RemoveAll(item => item == null);
    }
}

/// <summary>
/// A whole number for each species, saved as { "Banana": 2, "Cactus": 0, "Chili": 5 }
/// so the website can read it by plant name.
/// </summary>
[Serializable]
public class SpeciesCounts
{
    public int Banana;
    public int Cactus;
    public int Chili;

    public int Get(PlantSpecies species)
    {
        switch (species)
        {
            case PlantSpecies.Banana: return Banana;
            case PlantSpecies.Cactus: return Cactus;
            case PlantSpecies.Chili: return Chili;
            default: return 0;
        }
    }

    public void Set(PlantSpecies species, int value)
    {
        switch (species)
        {
            case PlantSpecies.Banana: Banana = value; break;
            case PlantSpecies.Cactus: Cactus = value; break;
            case PlantSpecies.Chili: Chili = value; break;
        }
    }

    public void Add(PlantSpecies species, int amount)
    {
        Set(species, Get(species) + amount);
    }
}

/// <summary>A yes/no value for each species, saved as { "Banana": true, ... }.</summary>
[Serializable]
public class SpeciesFlags
{
    public bool Banana;
    public bool Cactus;
    public bool Chili;

    public bool Get(PlantSpecies species)
    {
        switch (species)
        {
            case PlantSpecies.Banana: return Banana;
            case PlantSpecies.Cactus: return Cactus;
            case PlantSpecies.Chili: return Chili;
            default: return false;
        }
    }

    public void Set(PlantSpecies species, bool value)
    {
        switch (species)
        {
            case PlantSpecies.Banana: Banana = value; break;
            case PlantSpecies.Cactus: Cactus = value; break;
            case PlantSpecies.Chili: Chili = value; break;
        }
    }
}

/// <summary>
/// One harvest for each species, saved as { "Banana": { ...harvest... }, ... }.
/// Used for personal bests. An empty harvest (sellValue 0) means that plant has no record yet.
/// </summary>
[Serializable]
public class SpeciesBests
{
    public HarvestedProduce Banana;
    public HarvestedProduce Cactus;
    public HarvestedProduce Chili;

    /// <summary>Returns the record for a species, or null if there is none yet.</summary>
    public HarvestedProduce Get(PlantSpecies species)
    {
        HarvestedProduce best;
        switch (species)
        {
            case PlantSpecies.Banana: best = Banana; break;
            case PlantSpecies.Cactus: best = Cactus; break;
            case PlantSpecies.Chili: best = Chili; break;
            default: best = null; break;
        }

        // The save format cannot store "nothing", so an empty record comes back with a value of 0.
        return best != null && best.sellValue > 0 ? best : null;
    }

    public void Set(PlantSpecies species, HarvestedProduce harvest)
    {
        switch (species)
        {
            case PlantSpecies.Banana: Banana = harvest; break;
            case PlantSpecies.Cactus: Cactus = harvest; break;
            case PlantSpecies.Chili: Chili = harvest; break;
        }
    }
}

/// <summary>Produce quality, from most common to rarest. The harvest roll picks one.</summary>
public enum ProduceQuality
{
    Common,
    Good,
    Great,
    Perfect,
    Golden
}

/// <summary>
/// One harvest's random result: what grew, how good, how big and how many.
/// It is sold automatically as soon as the plant is harvested.
/// </summary>
[Serializable]
public class HarvestedProduce
{
    // Unique id for this harvest.
    public string id;
    // Saved as text (for example "Banana" and "Golden") so the website can show them directly.
    public string species;
    public string quality;
    // How many items the plant gave, for example 7 bananas.
    public int yield;
    // 1 = average size. Bigger produce is worth more.
    public float sizeMultiplier;
    // Total weight of the harvest, for showing to the player.
    public int weightGrams;
    // True when the plant never ran out of water, which gave it a second quality roll.
    public bool carefulCareBonus;
    // True when the pity counter raised this harvest to a guaranteed rare quality.
    public bool pityBonus;
    // True when this harvest beat the player's previous best for this plant.
    public bool wasPersonalBest;
    // Coins the player received when this harvest was sold.
    public int sellValue;
    public long harvestedAtUnixMs;

    public PlantSpecies Species =>
        Enum.TryParse(species, out PlantSpecies parsed) ? parsed : default;

    public ProduceQuality Quality =>
        Enum.TryParse(quality, out ProduceQuality parsed) ? parsed : ProduceQuality.Common;
}
