/// <summary>The outcome of a shop action, so the shop UI can show the right message.</summary>
public enum ShopResult
{
    Success,
    NotEnoughCoins,
    SeedNotUnlocked,
    ItemNotFound,
    InvalidAmount,
    MaxPotsReached,
    NoFreePot,
    FertiliserFull
}

/// <summary>
/// The in-game shop's rules: buying seeds, fertiliser and pots with coins. Harvests are not sold here:
/// they sell automatically when a plant is harvested (see PlayerProfile.RecordHarvest).
/// The shop scene's price tags call these methods through ShopBuyButton. Seed prices come from
/// each plant's asset in Assets/Resources/Plants; the fertiliser price comes from the PlayerDataSettings asset.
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
    /// The price of the next pot. Each pot costs more than the last, so growing a bigger garden
    /// is something to save up for.
    /// </summary>
    public static int PotPrice => PlayerDataSettings.Current.PotPriceStep * PlayerProfile.Instance.PotCount;

    /// <summary>False once the player owns the most pots allowed.</summary>
    public static bool CanBuyPot => PlayerProfile.Instance.PotCount < PlayerDataSettings.Current.MaxPots;

    /// <summary>
    /// The shop only sells seeds whose real packet the player has scanned,
    /// so the game keeps sending players to the store.
    /// </summary>
    public static bool CanBuySeed(PlantSpecies species) => PlayerProfile.Instance.IsSeedUnlocked(species);

    // ---------- Buying ----------

    /// <summary>True if the shop owes the player this seed for free (from scanning its packet with no empty pot).</summary>
    public static bool IsSeedFree(PlantSpecies species) => PlayerProfile.Instance.HasFreeSeedInShop(species);

    /// <summary>
    /// Buys seeds. They wait in front of the camera when the garden opens (see SeedDeliverySpawner).
    /// Each seed needs an empty pot to go into, so a seed cannot be bought without a free pot.
    /// A free seed owed from scanning a packet is handed over first, one per tap, without coins.
    /// </summary>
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
        bool isFree = IsSeedFree(species);
        if (isFree)
            amount = 1;
        if (GardenPots.FreeForNewSeed < amount)
            return ShopResult.NoFreePot;

        if (isFree)
            profile.UseFreeSeedInShop(species);
        else if (!profile.TrySpendCoins(SeedPrice(species) * amount))
            return ShopResult.NotEnoughCoins;

        profile.AddSeeds(species, amount);
        return ShopResult.Success;
    }

    /// <summary>False once the player holds the most fertiliser allowed.</summary>
    public static bool CanBuyFertiliser => PlayerProfile.Instance.HasRoomForFertiliser;

    public static ShopResult BuyFertiliser(int amount = 1)
    {
        if (amount <= 0)
            return ShopResult.InvalidAmount;
        if (!CanBuyFertiliser)
            return ShopResult.FertiliserFull;

        PlayerProfile profile = PlayerProfile.Instance;
        if (!profile.TrySpendCoins(FertiliserPrice * amount))
            return ShopResult.NotEnoughCoins;

        profile.AddFertiliser(amount);
        return ShopResult.Success;
    }

    /// <summary>Buys one more pot, up to the pot limit. Pots are bought one at a time because each costs more.</summary>
    public static ShopResult BuyPot()
    {
        if (!CanBuyPot)
            return ShopResult.MaxPotsReached;

        PlayerProfile profile = PlayerProfile.Instance;
        if (!profile.TrySpendCoins(PotPrice))
            return ShopResult.NotEnoughCoins;

        profile.AddPots(1);
        return ShopResult.Success;
    }
}
