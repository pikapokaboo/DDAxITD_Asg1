using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The harvest "gacha": when a fully grown plant is harvested, this rolls a random quality,
/// size and number of items, then works out how many coins the produce sells for.
/// The chances and prices come from the PlayerDataSettings asset.
/// </summary>
public static class HarvestRoller
{
    /// <summary>
    /// Rolls a new harvest for one plant.
    /// hadCarefulCare is true when the plant never ran out of water, which can give a luckier roll.
    /// </summary>
    public static HarvestedProduce Roll(PlantSpecies species, bool hadCarefulCare)
    {
        PlayerDataSettings settings = PlayerDataSettings.Current;
        PlayerDataSettings.SpeciesEconomy economy = settings.GetSpecies(species);

        bool rollsTwice = hadCarefulCare && settings.CarefulCareRollsTwice;
        PlayerDataSettings.QualityTier tier = RollQuality(settings.QualityTiers);
        if (rollsTwice)
        {
            // Keep whichever roll is rarer. The enum lists qualities from common to rare.
            PlayerDataSettings.QualityTier secondTier = RollQuality(settings.QualityTiers);
            if (secondTier.quality > tier.quality)
                tier = secondTier;
        }

        // Random.Range with whole numbers never returns the maximum, so add 1 to include it.
        int yield = Random.Range(economy.minYield, Mathf.Max(economy.minYield, economy.maxYield) + 1);
        float size = RollSize(settings.MinSize, settings.MaxSize);

        float value = economy.sellPricePerItem * yield * size * tier.priceMultiplier;

        return new HarvestedProduce
        {
            id = Guid.NewGuid().ToString("N"),
            species = species.ToString(),
            quality = tier.quality.ToString(),
            yield = yield,
            sizeMultiplier = (float)Math.Round(size, 2),
            weightGrams = Mathf.RoundToInt(economy.gramsPerItem * yield * size),
            carefulCareBonus = rollsTwice,
            // Every harvest is worth at least 1 coin.
            sellValue = Mathf.Max(1, Mathf.RoundToInt(value)),
            harvestedAtUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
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

    /// <summary>
    /// Averages two random numbers so sizes near the middle are common and very small or
    /// very large harvests are rare, which makes a big one feel special.
    /// </summary>
    private static float RollSize(float min, float max)
    {
        return (Random.Range(min, max) + Random.Range(min, max)) * 0.5f;
    }
}
