using System.Collections.Generic;

/// <summary>The outcome of a shop action, so the shop UI can show the right message.</summary>
public enum ShopResult
{
    Success,
    NotEnoughCoins,
    SeedNotUnlocked,
    ItemNotFound,
    InvalidAmount
}

/// <summary>
/// The in-game shop's rules: buying seeds and fertiliser with coins, and selling harvested produce.
/// There is no shop screen yet. Its buttons can call these methods directly, for example
/// GameShop.BuySeeds(PlantSpecies.Chili, 1). Seed prices come from each plant's asset in
/// Assets/Resources/Plants; the fertiliser price comes from the PlayerDataSettings asset.
/// </summary>
public static class GameShop
{
    // ---------- Prices ----------

    public static int SeedPrice(PlantSpecies species)
    {
        PlantSpeciesData plant = PlantLibrary.Get(species);
        return plant != null ? plant.SeedPrice : 0;
    }

    public static int FertiliserPrice => PlayerDataSettings.Current.FertiliserPrice;

    /// <summary>
    /// The shop only sells seeds whose real packet the player has scanned,
    /// so the game keeps sending players to the store.
    /// </summary>
    public static bool CanBuySeed(PlantSpecies species) => PlayerProfile.Instance.IsSeedUnlocked(species);

    // ---------- Buying ----------

    public static ShopResult BuySeeds(PlantSpecies species, int amount = 1)
    {
        if (amount <= 0)
            return ShopResult.InvalidAmount;
        if (!CanBuySeed(species))
            return ShopResult.SeedNotUnlocked;
        // Without the plant's asset there is no price, so do not sell it for free.
        if (PlantLibrary.Get(species) == null)
            return ShopResult.ItemNotFound;

        PlayerProfile profile = PlayerProfile.Instance;
        if (!profile.TrySpendCoins(SeedPrice(species) * amount))
            return ShopResult.NotEnoughCoins;

        profile.AddSeeds(species, amount);
        return ShopResult.Success;
    }

    public static ShopResult BuyFertiliser(int amount = 1)
    {
        if (amount <= 0)
            return ShopResult.InvalidAmount;

        PlayerProfile profile = PlayerProfile.Instance;
        if (!profile.TrySpendCoins(FertiliserPrice * amount))
            return ShopResult.NotEnoughCoins;

        profile.AddFertiliser(amount);
        return ShopResult.Success;
    }

    // ---------- Selling ----------

    /// <summary>Sells one harvest from the inventory, using the id stored on it.</summary>
    public static ShopResult SellProduce(string produceId)
    {
        PlayerProfile profile = PlayerProfile.Instance;
        if (!profile.TryRemoveProduce(produceId, out HarvestedProduce sold))
            return ShopResult.ItemNotFound;

        profile.EarnCoins(sold.sellValue);
        return ShopResult.Success;
    }

    /// <summary>Sells every harvest in the inventory. Returns the coins earned.</summary>
    public static int SellAllProduce()
    {
        PlayerProfile profile = PlayerProfile.Instance;
        int coinsEarned = 0;

        // Copy the ids first, because selling removes items from the list being read.
        List<string> produceIds = new List<string>();
        foreach (HarvestedProduce item in profile.Produce)
            produceIds.Add(item.id);

        foreach (string produceId in produceIds)
        {
            if (profile.TryRemoveProduce(produceId, out HarvestedProduce sold))
                coinsEarned += sold.sellValue;
        }

        profile.EarnCoins(coinsEarned);
        return coinsEarned;
    }
}
