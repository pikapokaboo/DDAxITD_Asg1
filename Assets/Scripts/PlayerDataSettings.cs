using System;
using UnityEngine;

/// <summary>
/// One place for game-wide account and economy settings: the Firebase database address, what new
/// accounts start with, the fertiliser price, the odds of the random harvest roll, the pity counter,
/// daily rewards and the size of everything placed in AR. Each plant's own prices are on its asset in Assets/Resources/Plants.
/// The settings live in the "PlayerDataSettings" asset inside Assets/Resources, so any script can
/// read them without a scene reference. Select that asset to change them.
/// </summary>
[CreateAssetMenu(fileName = "PlayerDataSettings", menuName = "Garden/Player Data Settings")]
public class PlayerDataSettings : ScriptableObject
{
    // Resources.Load finds the asset by this name inside any "Resources" folder.
    private const string ResourcePath = "PlayerDataSettings";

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
    [SerializeField, Min(0)] private int startingCoins = 100;
    [Tooltip("Fertiliser a brand-new account starts with, so the player can try it.")]
    [SerializeField, Min(0)] private int startingFertiliser = 1;

    [Header("Shop")]
    [Tooltip("Coins to buy one fertiliser. Seed prices are on each plant's asset.")]
    [SerializeField, Min(0)] private int fertiliserPrice = 15;
    [Tooltip("The most coins a player can hold. The coin box on screen fits 4 digits, so keep this at 9999 or less. " +
             "The database rules also check this limit, so change both together.")]
    [SerializeField, Min(1)] private int maxCoins = 9999;
    [Tooltip("The most fertiliser a player can hold. The database rules also check this limit (99), so change both together.")]
    [SerializeField, Min(1)] private int maxFertiliser = 99;

    [Header("Pots")]
    [Tooltip("Pots a brand-new account starts with. Existing accounts are raised to this too.")]
    [SerializeField, Min(1)] private int startingPots = 1;
    [Tooltip("The most pots a player can own.")]
    [SerializeField, Min(1)] private int maxPots = 5;
    [Tooltip("Each pot costs this much more than the last: the next pot costs this times the pots already owned. " +
             "With 150, the 2nd pot costs 150, the 3rd 300, the 4th 450 and the 5th 600.")]
    [SerializeField, Min(0)] private int potPriceStep = 150;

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

    [Header("Pity counter")]
    [Tooltip("After this many harvests in a row below the rare quality, the next one is guaranteed " +
             "to be at least that quality. 0 turns the pity counter off.")]
    [SerializeField, Min(0)] private int pityAfterHarvests = 8;
    [Tooltip("The quality the pity counter guarantees, and the lowest quality that resets the counter.")]
    [SerializeField] private ProduceQuality pityQuality = ProduceQuality.Great;

    [Header("Daily reward")]
    [Tooltip("Coins for signing in on a new day, on the first day of a streak.")]
    [SerializeField, Min(0)] private int dailyRewardCoins = 20;
    [Tooltip("Extra coins for each day in a row the player signs in.")]
    [SerializeField, Min(0)] private int dailyRewardBonusPerStreakDay = 5;
    [Tooltip("The streak bonus stops growing after this many days in a row.")]
    [SerializeField, Min(1)] private int dailyRewardMaxStreakDays = 7;
    [Tooltip("Hours ahead of UTC for the time zone where a new day starts. Singapore is 8.")]
    [SerializeField, Range(-12, 14)] private int dailyResetUtcOffsetHours = 8;

    [Header("AR size")]
    [Tooltip("Size of everything placed in AR (pots, plants, seeds, watering cans, fertiliser, timers and " +
             "pouring effects) compared with its prefab. 1 = prefab size, 0.5 = half size. " +
             "Everything shrinks together, so timers and pouring stay lined up with the pots.")]
    [SerializeField, Range(0.1f, 2f)] private float arObjectScale = 0.5f;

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
    public int MaxCoins => maxCoins;
    public int MaxFertiliser => maxFertiliser;
    public int MaxPots => maxPots;
    // Never more than the limit, even if the Inspector values disagree.
    public int StartingPots => Mathf.Min(startingPots, maxPots);
    public int PotPriceStep => potPriceStep;
    public QualityTier[] QualityTiers => qualityTiers;
    public float MinSize => Mathf.Min(minSize, maxSize);
    public float MaxSize => Mathf.Max(minSize, maxSize);
    public bool CarefulCareRollsTwice => carefulCareRollsTwice;
    public float ArObjectScale => arObjectScale;
    public int PityAfterHarvests => pityAfterHarvests;
    public ProduceQuality PityQuality => pityQuality;
    public int DailyRewardCoins => dailyRewardCoins;
    public int DailyRewardBonusPerStreakDay => dailyRewardBonusPerStreakDay;
    public int DailyRewardMaxStreakDays => dailyRewardMaxStreakDays;
    public int DailyResetUtcOffsetHours => dailyResetUtcOffsetHours;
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
                                     "default settings are used. Create one with Assets > Create > Garden > Player Data Settings.");
                    hasWarnedMissingSettings = true;
                }

                // A temporary copy holds the default values written above.
                settings = CreateInstance<PlayerDataSettings>();
            }

            return settings;
        }
    }
}
