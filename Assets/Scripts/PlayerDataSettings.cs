using System;
using UnityEngine;

/// <summary>
/// One place for player-account and economy settings: the Firebase database address, what new
/// accounts start with, shop prices, and the odds of the random harvest roll.
/// The settings live in the "PlayerDataSettings" asset inside Assets/Resources, so any script can
/// read them without a scene reference. Select that asset to change prices or odds.
/// </summary>
[CreateAssetMenu(fileName = "PlayerDataSettings", menuName = "Garden/Player Data Settings")]
public class PlayerDataSettings : ScriptableObject
{
    // Resources.Load finds the asset by this name inside any "Resources" folder.
    private const string ResourcePath = "PlayerDataSettings";

    /// <summary>Shop and harvest numbers for one plant species.</summary>
    [Serializable]
    public struct SpeciesEconomy
    {
        public PlantSpecies species;
        [Tooltip("Coins to buy one seed in the shop.")]
        [Min(0)] public int seedPrice;
        [Tooltip("Coins the shop pays for one average, Common-quality item, such as one banana.")]
        [Min(0)] public int sellPricePerItem;
        [Tooltip("Fewest items one harvest can give.")]
        [Min(1)] public int minYield;
        [Tooltip("Most items one harvest can give.")]
        [Min(1)] public int maxYield;
        [Tooltip("Weight of one average item in grams. Only used to show the harvest's weight.")]
        [Min(1f)] public float gramsPerItem;

        public SpeciesEconomy(PlantSpecies species, int seedPrice, int sellPricePerItem,
            int minYield, int maxYield, float gramsPerItem)
        {
            this.species = species;
            this.seedPrice = seedPrice;
            this.sellPricePerItem = sellPricePerItem;
            this.minYield = minYield;
            this.maxYield = maxYield;
            this.gramsPerItem = gramsPerItem;
        }
    }

    /// <summary>How likely one quality is, and how much it multiplies the sell price.</summary>
    [Serializable]
    public struct QualityTier
    {
        public ProduceQuality quality;
        [Tooltip("Chance compared with the other tiers. The numbers do not need to add up to 100.")]
        [Min(0f)] public float chanceWeight;
        [Tooltip("Sell price multiplier. 2 = worth twice as much as Common.")]
        [Min(0f)] public float priceMultiplier;

        public QualityTier(ProduceQuality quality, float chanceWeight, float priceMultiplier)
        {
            this.quality = quality;
            this.chanceWeight = chanceWeight;
            this.priceMultiplier = priceMultiplier;
        }
    }

    [Header("Firebase")]
    [Tooltip("The Realtime Database address from the Firebase Console, for example " +
             "https://your-project-default-rtdb.asia-southeast1.firebasedatabase.app/. " +
             "Leave empty to use the address inside google-services.json.")]
    [SerializeField] private string databaseUrl = "";

    [Header("New accounts")]
    [Tooltip("Coins a brand-new account starts with, so the player can buy a little fertiliser.")]
    [SerializeField, Min(0)] private int startingCoins = 50;
    [Tooltip("Fertiliser a brand-new account starts with, so the player can try it.")]
    [SerializeField, Min(0)] private int startingFertiliser = 1;

    [Header("Shop")]
    [Tooltip("Coins to buy one fertiliser.")]
    [SerializeField, Min(0)] private int fertiliserPrice = 20;
    [Tooltip("Seed prices, sell prices and harvest sizes for each plant.")]
    [SerializeField] private SpeciesEconomy[] speciesEconomy =
    {
        new SpeciesEconomy(PlantSpecies.Banana, 40, 10, 4, 9, 120f),
        new SpeciesEconomy(PlantSpecies.Cactus, 60, 45, 1, 3, 150f),
        new SpeciesEconomy(PlantSpecies.Chili, 25, 4, 6, 20, 15f)
    };

    [Header("Harvest roll")]
    [Tooltip("The quality tiers a harvest can roll, with their chances and price multipliers.")]
    [SerializeField] private QualityTier[] qualityTiers =
    {
        new QualityTier(ProduceQuality.Common, 60f, 1f),
        new QualityTier(ProduceQuality.Good, 25f, 1.5f),
        new QualityTier(ProduceQuality.Great, 10f, 2.5f),
        new QualityTier(ProduceQuality.Perfect, 4f, 5f),
        new QualityTier(ProduceQuality.Golden, 1f, 10f)
    };
    [Tooltip("Smallest size a harvest can be. 1 = average.")]
    [SerializeField, Min(0.1f)] private float minSize = 0.7f;
    [Tooltip("Largest size a harvest can be. Sizes near the middle are the most common.")]
    [SerializeField, Min(0.1f)] private float maxSize = 1.4f;
    [Tooltip("Reward good care: a plant that never ran out of water rolls quality twice and keeps the better one.")]
    [SerializeField] private bool carefulCareRollsTwice = true;

    [Header("Testing")]
    [Tooltip("When nobody is signed in (for example pressing Play on the game scene directly), " +
             "seeds and fertiliser are free and unlimited so the game can be tested. Nothing is saved online.")]
    [SerializeField] private bool unlimitedItemsWhenSignedOut = true;

    private static PlayerDataSettings settings;
    private static bool hasWarnedMissingSettings;

    public string DatabaseUrl => databaseUrl != null ? databaseUrl.Trim() : string.Empty;
    public int StartingCoins => startingCoins;
    public int StartingFertiliser => startingFertiliser;
    public int FertiliserPrice => fertiliserPrice;
    public QualityTier[] QualityTiers => qualityTiers;
    public float MinSize => Mathf.Min(minSize, maxSize);
    public float MaxSize => Mathf.Max(minSize, maxSize);
    public bool CarefulCareRollsTwice => carefulCareRollsTwice;
    public bool UnlimitedItemsWhenSignedOut => unlimitedItemsWhenSignedOut;

    /// <summary>The settings asset, or built-in defaults if it is missing.</summary>
    public static PlayerDataSettings Current
    {
        get
        {
            if (settings == null)
                settings = Resources.Load<PlayerDataSettings>(ResourcePath);

            if (settings == null)
            {
                if (!hasWarnedMissingSettings)
                {
                    Debug.LogWarning("No PlayerDataSettings asset was found in a Resources folder, so the " +
                                     "default prices are used. Create one with Assets > Create > Garden > Player Data Settings.");
                    hasWarnedMissingSettings = true;
                }

                // A temporary copy holds the default values written above.
                settings = CreateInstance<PlayerDataSettings>();
            }

            return settings;
        }
    }

    /// <summary>Returns the shop and harvest numbers for one species.</summary>
    public SpeciesEconomy GetSpecies(PlantSpecies species)
    {
        foreach (SpeciesEconomy entry in speciesEconomy)
        {
            if (entry.species == species)
                return entry;
        }

        Debug.LogWarning($"{species} is missing from the PlayerDataSettings species list. Using placeholder prices.");
        return new SpeciesEconomy(species, 50, 5, 1, 5, 100f);
    }
}
