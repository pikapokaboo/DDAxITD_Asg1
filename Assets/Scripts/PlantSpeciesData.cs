using UnityEngine;

/// <summary>
/// Everything about one kind of plant in a single asset: its models, how fast it grows, how
/// often it needs care, its shop prices, its harvest size, and the information shown in the archive.
/// One asset per plant lives in Assets/Resources/Plants. To add a plant, duplicate an asset,
/// change its values, and add the new name to the PlantSpecies list (PlantSpecies.cs).
/// </summary>
[CreateAssetMenu(fileName = "NewPlant", menuName = "Garden/Plant Species")]
public class PlantSpeciesData : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Which plant this asset describes. Each plant needs exactly one asset.")]
    [SerializeField] private PlantSpecies species;
    [Tooltip("The name shown to players, for example in the shop and archive.")]
    [SerializeField] private string displayName;

    [Header("Archive (unlocked after the first full grow)")]
    [Tooltip("Picture for the shop and archive pages. Optional.")]
    [SerializeField] private Sprite icon;
    [Tooltip("A short introduction to the plant.")]
    [SerializeField, TextArea(3, 8)] private string description;
    [Tooltip("How to look after the real plant at home.")]
    [SerializeField, TextArea(3, 8)] private string careTips;
    [Tooltip("Short fun facts, one per line in the list.")]
    [SerializeField, TextArea(2, 4)] private string[] funFacts;

    [Header("Archive fact sheet (real-life plant)")]
    [Tooltip("The plant's scientific (Latin) name, for example \"Capsicum annuum\". Shown in italics on the archive page.")]
    [SerializeField] private string scientificName;
    [Tooltip("A short catchy line under the name, for example \"Small plant, big heat\".")]
    [SerializeField] private string tagline;
    [Tooltip("Where the plant first comes from.")]
    [SerializeField] private string origin;
    [Tooltip("What kind of plant it is, for example herb, shrub or succulent.")]
    [SerializeField] private string plantType;
    [Tooltip("How hard the real plant is to grow at home.")]
    [SerializeField] private CareDifficulty careDifficulty = CareDifficulty.Easy;
    [Tooltip("What size of pot the real plant needs. Matches the plant's Archive info page.")]
    [SerializeField] private string potSize;
    [Tooltip("The best temperature for the real plant. Matches the plant's Archive info page.")]
    [SerializeField] private string temperature;
    [Tooltip("How to keep pests away from the real plant. Matches the plant's Archive info page.")]
    [SerializeField, TextArea(2, 4)] private string pestPrevention;
    [Tooltip("How much light the real plant needs.")]
    [SerializeField] private string sunlight;
    [Tooltip("How often to water the real plant.")]
    [SerializeField] private string watering;
    [Tooltip("Roughly how long the real plant takes from seed to harvest.")]
    [SerializeField] private string realGrowTime;
    [Tooltip("Which part people eat or use.")]
    [SerializeField] private string usefulPart;

    [Header("Stage models")]
    [Tooltip("The model for each growth stage, from seedling (1) to fully grown (3).")]
    [SerializeField] private GameObject stage1Prefab;
    [SerializeField] private GameObject stage2Prefab;
    [SerializeField] private GameObject stage3Prefab;
    [Tooltip("Shown when the plant dies at that stage. Each live stage needs a dead version.")]
    [SerializeField] private GameObject stage1DeadPrefab;
    [SerializeField] private GameObject stage2DeadPrefab;
    [SerializeField] private GameObject stage3DeadPrefab;

    [Header("Growth (in-game days)")]
    [Tooltip("In-game days from stage 1 to stage 2. The game-time setting on the Base_Pot prefab " +
             "decides how long one day lasts in real time.")]
    [SerializeField, Min(0.01f)] private float stage1To2Days = 60f;
    [Tooltip("In-game days from stage 2 to fully grown.")]
    [SerializeField, Min(0.01f)] private float stage2To3Days = 60f;

    [Header("Care (in-game days per refill)")]
    [Tooltip("How long a full water reserve lasts. Larger values mean less frequent watering.")]
    [SerializeField, Min(1f)] private float waterDaysPerRefill = 28f;
    [Tooltip("How long one dose of fertiliser keeps speeding up growth.")]
    [SerializeField, Min(1f)] private float fertiliserDaysPerRefill = 56f;

    [Header("Shop")]
    [Tooltip("Coins to buy one seed.")]
    [SerializeField, Min(0)] private int seedPrice = 40;
    [Tooltip("Coins the shop pays for one average, Common-quality item, such as one banana.")]
    [SerializeField, Min(0)] private int sellPricePerItem = 10;

    [Header("Harvest")]
    [Tooltip("Fewest items one harvest can give.")]
    [SerializeField, Min(1)] private int minYield = 1;
    [Tooltip("Most items one harvest can give.")]
    [SerializeField, Min(1)] private int maxYield = 5;
    [Tooltip("Weight of one average item in grams. Only used to show the harvest's weight.")]
    [SerializeField, Min(1f)] private float gramsPerItem = 100f;

    public PlantSpecies Species => species;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? species.ToString() : displayName;
    public Sprite Icon => icon;
    public string Description => description;
    public string CareTips => careTips;
    public string[] FunFacts => funFacts;
    public string ScientificName => scientificName;
    public string Tagline => tagline;
    public string Origin => origin;
    public string PlantType => plantType;
    public CareDifficulty CareDifficulty => careDifficulty;
    public string PotSize => potSize;
    public string Temperature => temperature;
    public string PestPrevention => pestPrevention;
    public string Sunlight => sunlight;
    public string Watering => watering;
    public string RealGrowTime => realGrowTime;
    public string UsefulPart => usefulPart;

    public float WaterDaysPerRefill => waterDaysPerRefill;
    public float FertiliserDaysPerRefill => fertiliserDaysPerRefill;
    public int SeedPrice => seedPrice;
    public int SellPricePerItem => sellPricePerItem;
    public int MinYield => minYield;
    // Never smaller than the minimum, even if the Inspector values are swapped.
    public int MaxYield => Mathf.Max(minYield, maxYield);
    public float GramsPerItem => gramsPerItem;

    /// <summary>How many in-game days the given stage lasts before the next one appears.</summary>
    public float DaysToFinishStage(int stage)
    {
        if (stage == 1)
            return stage1To2Days;
        if (stage == 2)
            return stage2To3Days;
        return 0f;
    }

    /// <summary>
    /// Returns the model for a stage (1 to 3), or its dead version.
    /// Returns null if that slot is empty in the Inspector.
    /// </summary>
    public GameObject GetStagePrefab(int stage, bool dead)
    {
        if (stage == 1)
            return dead ? stage1DeadPrefab : stage1Prefab;
        if (stage == 2)
            return dead ? stage2DeadPrefab : stage2Prefab;
        if (stage == 3)
            return dead ? stage3DeadPrefab : stage3Prefab;
        return null;
    }
}

/// <summary>How hard a real plant is to grow at home, shown on its archive page.</summary>
public enum CareDifficulty
{
    Easy,
    Medium,
    Hard
}
