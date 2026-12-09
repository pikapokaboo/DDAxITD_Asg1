using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Turns rewards into pop-ups, so the player sees what they earned:
/// - Harvests: the quality, how many, the weight and size, the coins, and any special bonus.
/// - Daily reward: the coins and how many days in a row the player has signed in.
/// - Archive: a new page opening, and completing the Archive, which is the end of the game's goal.
///   The completion pop-up's button takes the player back to the main menu.
/// Put it next to a GamePopup (it uses GamePopup.Show). The daily reward is claimed in the background
/// after signing in, so it may arrive while this scene is open or before it; both cases are covered.
/// </summary>
public class RewardPopups : MonoBehaviour
{
    [Header("Quality colours (shown in the harvest title)")]
    [SerializeField] private Color commonColor = new Color(0.55f, 0.42f, 0.35f);
    [SerializeField] private Color goodColor = new Color(0.30f, 0.62f, 0.30f);
    [SerializeField] private Color greatColor = new Color(0.25f, 0.50f, 0.85f);
    [SerializeField] private Color perfectColor = new Color(0.62f, 0.30f, 0.80f);
    [SerializeField] private Color goldenColor = new Color(0.80f, 0.53f, 0.00f);

    [Tooltip("Colour of the coins line and bonus lines.")]
    [SerializeField] private Color highlightColor = new Color(0.31f, 0.42f, 0.18f);

    [Header("Game complete")]
    [Tooltip("The scene the \"Archive complete\" pop-up sends the player back to. Must be in Build Settings.")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private void OnEnable()
    {
        PlayerProfile.HarvestRolled += ShowHarvest;
        PlayerProfile.DailyRewardClaimed += ShowDailyReward;
        PlayerProfile.ArchivePageUnlocked += ShowArchivePage;
        PlayerProfile.ArchiveCompleted += ShowArchiveComplete;
    }

    private void OnDisable()
    {
        PlayerProfile.HarvestRolled -= ShowHarvest;
        PlayerProfile.DailyRewardClaimed -= ShowDailyReward;
        PlayerProfile.ArchivePageUnlocked -= ShowArchivePage;
        PlayerProfile.ArchiveCompleted -= ShowArchiveComplete;
    }

    private void Start()
    {
        // The reward may have been claimed while another scene was open, before this one existed.
        PlayerProfile profile = PlayerProfile.Existing;
        if (profile != null && profile.PendingDailyReward != null)
            ShowDailyReward(profile.PendingDailyReward);
    }

    private void ShowHarvest(HarvestedProduce produce)
    {
        PlantSpeciesData plant = PlantLibrary.Get(produce.Species);
        string plantName = plant != null ? plant.DisplayName : produce.species;
        string quality = Colored(produce.quality, QualityColor(produce.Quality));

        string message = $"{produce.yield} x {plantName}  ·  {FormatWeight(produce.weightGrams)}  ·  size x{produce.sizeMultiplier:0.00}\n" +
                         Colored($"<b>+{produce.sellValue} coins</b>", highlightColor);

        // Extra lines for the special moments, so they feel special.
        HarvestedProduce biggest = PlayerProfile.Instance.Data.biggestHarvest;
        if (biggest != null && biggest.id == produce.id)
            message += "\n" + Colored("New biggest harvest!", highlightColor);
        else if (produce.wasPersonalBest)
            message += "\n" + Colored($"Your best {plantName} yet!", highlightColor);
        if (produce.carefulCareBonus)
            message += "\nNever thirsty: lucky second roll!";
        if (produce.pityBonus)
            message += "\nPatience paid off: a guaranteed rare harvest!";

        GamePopup.Show($"{quality} {plantName}!", message);
    }

    private void ShowDailyReward(DailyReward reward)
    {
        string days = reward.streakDays == 1 ? "Welcome back!" : $"{reward.streakDays} days in a row!";
        string message = $"{days}\n" + Colored($"<b>+{reward.coins} coins</b>", highlightColor) +
                         "\nCome back tomorrow for more.";

        GamePopup.Show("Daily reward", message);
        // Only show it once, even when another scene with a pop-up opens later.
        PlayerProfile.Instance.MarkDailyRewardShown();
    }

    private void ShowArchivePage(PlantSpecies species)
    {
        PlantSpeciesData plant = PlantLibrary.Get(species);
        string plantName = plant != null ? plant.DisplayName : species.ToString();

        string message = $"You grew your first {plantName}!\nIts page is now open in the Archive.\n" +
                         Colored($"<b>{PlantArchive.ProgressText}</b>", highlightColor);

        // The last page gets its own "complete" pop-up straight after, so only hint at the goal before then.
        if (!PlantArchive.IsComplete)
            message += "\nGrow every plant to complete the Archive.";

        GamePopup.Show("New Archive page!", message);
    }

    private void ShowArchiveComplete()
    {
        string message = "You have grown every plant in Planterra and filled the whole Archive.\n" +
                         Colored("<b>You are a Planterra Gardener!</b>", highlightColor) +
                         "\nThanks for playing. Your garden stays open if you want to keep growing.";

        // The end of the game: the button takes the player back to the start.
        GamePopup.Show("Archive complete!", message, "Main Menu", OpenMainMenu);
    }

    private void OpenMainMenu()
    {
        if (SceneManager.GetActiveScene().name == mainMenuSceneName)
            return;

        if (Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            SceneManager.LoadScene(mainMenuSceneName);
        else
            Debug.LogWarning($"Scene '{mainMenuSceneName}' is not in Build Settings, so the game cannot go back to it.", this);
    }

    private Color QualityColor(ProduceQuality quality)
    {
        switch (quality)
        {
            case ProduceQuality.Good: return goodColor;
            case ProduceQuality.Great: return greatColor;
            case ProduceQuality.Perfect: return perfectColor;
            case ProduceQuality.Golden: return goldenColor;
            default: return commonColor;
        }
    }

    // TextMeshPro "rich text" colours part of a line: <color=#RRGGBB>text</color>.
    private static string Colored(string text, Color color)
    {
        return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";
    }

    private static string FormatWeight(int grams)
    {
        return grams >= 1000 ? $"{grams / 1000f:0.0} kg" : $"{grams} g";
    }
}
