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

    // ---------- Inventory ----------
    // Species whose seed packet has been scanned. Only unlocked seeds can be bought in the shop.
    public SpeciesFlags unlockedSeeds = new SpeciesFlags();
    public SpeciesCounts seeds = new SpeciesCounts();
    public int fertiliser;
    // Harvested produce waiting to be sold in the shop.
    public List<HarvestedProduce> produce = new List<HarvestedProduce>();

    /// <summary>
    /// The database leaves out empty lists and objects, so after loading some parts can be missing.
    /// This puts empty ones back so the rest of the game never has to check for null.
    /// </summary>
    public void FillMissingParts()
    {
        if (plantsKilledBySpecies == null) plantsKilledBySpecies = new SpeciesCounts();
        if (fullyGrown == null) fullyGrown = new SpeciesCounts();
        if (unlockedSeeds == null) unlockedSeeds = new SpeciesFlags();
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
/// It waits in the player's inventory until it is sold in the shop.
/// </summary>
[Serializable]
public class HarvestedProduce
{
    // Unique id, so the shop can sell this exact harvest.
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
    // Coins the shop pays for this harvest.
    public int sellValue;
    public long harvestedAtUnixMs;

    public PlantSpecies Species =>
        Enum.TryParse(species, out PlantSpecies parsed) ? parsed : default;

    public ProduceQuality Quality =>
        Enum.TryParse(quality, out ProduceQuality parsed) ? parsed : ProduceQuality.Common;
}
