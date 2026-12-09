using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The harvest "gacha": when a fully grown plant is harvested, this rolls a random quality,
/// size and number of items, then works out how many coins the produce sells for.
/// The odds come from the PlayerDataSettings asset; prices and harvest sizes come from
/// each plant's asset in Assets/Resources/Plants.
/// </summary>
public static class HarvestRoller
{
    /// <summary>
    /// Rolls a new harvest for one plant.
    /// hadCarefulCare: the plant never ran out of water, so it rolls quality twice and keeps the better.
    /// pityGuaranteed: the player has gone a long time without a rare harvest, so this one is at least
    /// the pity quality set in PlayerDataSettings.
    /// </summary>
    public static HarvestedProduce Roll(PlantSpecies species, bool hadCarefulCare, bool pityGuaranteed)
    {
        PlayerDataSettings settings = PlayerDataSettings.Current;
        PlantSpeciesData plant = PlantLibrary.Get(species);

        // Placeholder numbers keep the game running if a plant asset is missing.
        int minYield = plant != null ? plant.MinYield : 1;
        int maxYield = plant != null ? plant.MaxYield : 3;
        int pricePerItem = plant != null ? plant.SellPricePerItem : 5;
        float gramsPerItem = plant != null ? plant.GramsPerItem : 100f;

        bool rollsTwice = hadCarefulCare && settings.CarefulCareRollsTwice;
        PlayerDataSettings.QualityTier tier = RollQuality(settings.QualityTiers);
        if (rollsTwice)
        {
            // Keep whichever roll is rarer. The enum lists qualities from common to rare.
            PlayerDataSettings.QualityTier secondTier = RollQuality(settings.QualityTiers);
            if (secondTier.quality > tier.quality)
                tier = secondTier;
        }

        bool pityUsed = false;
        if (pityGuaranteed && tier.quality < settings.PityQuality)
        {
            tier = FindTier(settings.QualityTiers, settings.PityQuality);
            pityUsed = true;
        }

        // Random.Range with whole numbers never returns the maximum, so add 1 to include it.
        int yield = Random.Range(minYield, maxYield + 1);
        float size = RollSize(settings.MinSize, settings.MaxSize);

        float value = pricePerItem * yield * size * tier.priceMultiplier;

        return new HarvestedProduce
        {
            id = Guid.NewGuid().ToString("N"),
            species = species.ToString(),
            quality = tier.quality.ToString(),
            yield = yield,
            sizeMultiplier = (float)Math.Round(size, 2),
            weightGrams = Mathf.RoundToInt(gramsPerItem * yield * size),
            carefulCareBonus = rollsTwice,
            pityBonus = pityUsed,
            // Every harvest is worth at least 1 coin.
            sellValue = Mathf.Max(1, Mathf.RoundToInt(value)),
            harvestedAtUnixMs = GameClock.UnixTimeMilliseconds
        };
    }

    /// <summary>Picks one quality tier, where a tier with a bigger chance weight is picked more often.</summary>
    private static PlayerDataSettings.QualityTier RollQuality(PlayerDataSettings.QualityTier[] tiers)
    {
        if (tiers == null || tiers.Length == 0)
            return new PlayerDataSettings.QualityTier(ProduceQuality.Common, 1f, 1f);

        float totalWeight = 0f;
        foreach (PlayerDataSettings.QualityTier tier in tiers)
            totalWeight += tier.chanceWeight;

        // Pick a point along all the weights laid end to end, then find which tier it landed in.
        float roll = Random.value * totalWeight;
        foreach (PlayerDataSettings.QualityTier tier in tiers)
        {
            if (roll < tier.chanceWeight)
                return tier;
            roll -= tier.chanceWeight;
        }

        return tiers[tiers.Length - 1];
    }

    /// <summary>Finds the settings for one quality, so its price multiplier can be used.</summary>
    private static PlayerDataSettings.QualityTier FindTier(PlayerDataSettings.QualityTier[] tiers, ProduceQuality quality)
    {
        if (tiers != null)
        {
            foreach (PlayerDataSettings.QualityTier tier in tiers)
            {
                if (tier.quality == quality)
                    return tier;
            }
        }

        Debug.LogWarning($"{quality} is missing from the quality tiers in PlayerDataSettings.");
        return new PlayerDataSettings.QualityTier(quality, 0f, 1f);
    }

    /// <summary>
    /// Averages two random numbers so sizes near the middle are common and very small or
    /// very large harvests are rare, which makes a big one feel special.
    /// </summary>
    private static float RollSize(float min, float max)
    {
        return (Random.Range(min, max) + Random.Range(min, max)) * 0.5f;
    }
}
