using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Everything the Archive screen needs, ready to show.
///
/// The game's overall goal is to complete the Archive: grow every kind of plant to full size once.
/// Each plant's page unlocks the first time the player fully grows it.
///
/// How to use it from a UI script:
///   - PlantArchive.Entries       the list of pages, one per plant, in a fixed order
///   - PlantArchive.Get(species)  one page
///   - PlantArchive.UnlockedCount / TotalCount / Progress / IsComplete   for progress bars and the ending
///   - PlantArchive.ProgressText  ready-made text such as "Archive 2/3"
/// Every page (ArchiveEntry) combines the fixed plant facts from the plant asset (Assets/Resources/Plants)
/// with this player's own records (times grown, plants lost, best harvest).
/// Read the values again after PlayerProfile.Changed fires, because they change as the player plays.
/// </summary>
public static class PlantArchive
{
    /// <summary>One page per plant asset, in the order of the PlantSpecies list.</summary>
    public static List<ArchiveEntry> Entries
    {
        get
        {
            List<ArchiveEntry> entries = new List<ArchiveEntry>();
            foreach (PlantSpeciesData plant in PlantLibrary.All)
                entries.Add(new ArchiveEntry(plant));
            return entries;
        }
    }

    /// <summary>The page for one plant, or null if that plant has no asset.</summary>
    public static ArchiveEntry Get(PlantSpecies species)
    {
        PlantSpeciesData plant = PlantLibrary.Get(species);
        return plant != null ? new ArchiveEntry(plant) : null;
    }

    /// <summary>How many plants exist in the game.</summary>
    public static int TotalCount => PlantLibrary.All.Count;

    /// <summary>
    /// How many plants this player has grown to full size at least once.
    /// Admins count the same way, so the ending can be shown in a demo.
    /// </summary>
    public static int UnlockedCount
    {
        get
        {
            int count = 0;
            foreach (PlantSpeciesData plant in PlantLibrary.All)
            {
                if (TimesGrown(plant.Species) > 0)
                    count++;
            }
            return count;
        }
    }

    /// <summary>Progress from 0 to 1, for a progress bar's fill amount.</summary>
    public static float Progress => TotalCount > 0 ? (float)UnlockedCount / TotalCount : 0f;

    /// <summary>True once every plant has been grown to full size: the game's goal is reached.</summary>
    public static bool IsComplete => TotalCount > 0 && UnlockedCount >= TotalCount;

    /// <summary>Short progress text, for example "Archive 2/3".</summary>
    public static string ProgressText => $"Archive {UnlockedCount}/{TotalCount}";

    // Shared helper so the count and the pages read the records the same way.
    internal static int TimesGrown(PlantSpecies species)
    {
        PlayerProfile profile = PlayerProfile.Existing;
        return profile != null ? profile.Data.fullyGrown.Get(species) : 0;
    }
}

/// <summary>
/// One Archive page: the plant's facts plus this player's records for it.
/// Text properties are ready to put straight into TextMeshPro labels.
/// </summary>
public class ArchiveEntry
{
    public ArchiveEntry(PlantSpeciesData plant)
    {
        Plant = plant;
    }

    /// <summary>The plant asset, if a UI needs something not listed here (such as a stage model).</summary>
    public PlantSpeciesData Plant { get; }

    // ---------- Locked or unlocked ----------

    public PlantSpecies Species => Plant.Species;

    /// <summary>
    /// True when the page can be read: the player has grown this plant to full size at least once.
    /// </summary>
    public bool IsUnlocked
    {
        get
        {
            PlayerProfile profile = PlayerProfile.Existing;
            return profile != null && profile.IsArchiveUnlocked(Species);
        }
    }

    /// <summary>True once the player has scanned this plant's seed packet.</summary>
    public bool IsSeedUnlocked
    {
        get
        {
            PlayerProfile profile = PlayerProfile.Existing;
            return profile != null && profile.IsSeedUnlocked(Species);
        }
    }

    /// <summary>
    /// What a locked page should say, telling the player the next step:
    /// scan the packet first, then grow the plant.
    /// </summary>
    public string LockedHint => IsSeedUnlocked
        ? $"Grow a {DisplayName} to full size to unlock this page."
        : $"Scan a {DisplayName} seed packet to start growing it.";

    // ---------- Plant facts (from the plant asset) ----------

    public string DisplayName => Plant.DisplayName;
    public Sprite Icon => Plant.Icon;
    public string ScientificName => Plant.ScientificName;
    /// <summary>The scientific name in italics, for TextMeshPro.</summary>
    public string ScientificNameItalic => string.IsNullOrWhiteSpace(ScientificName) ? string.Empty : $"<i>{ScientificName}</i>";
    public string Tagline => Plant.Tagline;
    public string Description => Plant.Description;
    public string CareTips => Plant.CareTips;
    public string Origin => Plant.Origin;
    public string PlantType => Plant.PlantType;
    public string PotSize => Plant.PotSize;
    public string Temperature => Plant.Temperature;
    public string PestPrevention => Plant.PestPrevention;
    public string Sunlight => Plant.Sunlight;
    public string Watering => Plant.Watering;
    public string RealGrowTime => Plant.RealGrowTime;
    public string UsefulPart => Plant.UsefulPart;
    public CareDifficulty Difficulty => Plant.CareDifficulty;

    /// <summary>Difficulty as words, for example "Easy".</summary>
    public string DifficultyText => Difficulty.ToString();

    /// <summary>Difficulty as a number from 1 (easy) to 3 (hard), for example for 1 to 3 star images.</summary>
    public int DifficultyLevel => (int)Difficulty + 1;

    /// <summary>The fun facts as one block of text, one "- " point per line (a plain dash works in every font).</summary>
    public string FunFactsText
    {
        get
        {
            string[] facts = Plant.FunFacts;
            if (facts == null || facts.Length == 0)
                return string.Empty;

            StringBuilder text = new StringBuilder();
            foreach (string fact in facts)
                text.AppendLine("- " + fact);
            return text.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// The care facts as one block, for a single label, in the same order as the Archive info pages:
    /// pot size, growth time, watering, temperature, sunlight and pest prevention.
    /// </summary>
    public string CareSheetText
    {
        get
        {
            StringBuilder text = new StringBuilder();
            AddFactLine(text, "Pot size", PotSize);
            AddFactLine(text, "Growth time", RealGrowTime);
            AddFactLine(text, "Watering", Watering);
            AddFactLine(text, "Temperature", Temperature);
            AddFactLine(text, "Sunlight", Sunlight);
            AddFactLine(text, "Pest prevention", PestPrevention);
            return text.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// Extra background facts that are not on the info pages, for a single label:
    /// origin, type, difficulty and what the plant is used for.
    /// </summary>
    public string FactSheetText
    {
        get
        {
            StringBuilder text = new StringBuilder();
            AddFactLine(text, "Origin", Origin);
            AddFactLine(text, "Type", PlantType);
            AddFactLine(text, "Difficulty", $"{DifficultyText} ({DifficultyLevel}/3)");
            AddFactLine(text, "Used for", UsefulPart);
            return text.ToString().TrimEnd();
        }
    }

    // ---------- This player's records ----------

    /// <summary>How many times this player has grown the plant to full size.</summary>
    public int TimesGrown => PlantArchive.TimesGrown(Species);

    /// <summary>How many of this plant the player has let die.</summary>
    public int TimesLost
    {
        get
        {
            PlayerProfile profile = PlayerProfile.Existing;
            return profile != null ? profile.Data.plantsKilledBySpecies.Get(Species) : 0;
        }
    }

    /// <summary>The player's best harvest of this plant, or null if they have not harvested one yet.</summary>
    public HarvestedProduce PersonalBest
    {
        get
        {
            PlayerProfile profile = PlayerProfile.Existing;
            return profile != null ? profile.Data.personalBests.Get(Species) : null;
        }
    }

    /// <summary>The player's records as one block of text, for a "Your garden" section.</summary>
    public string RecordsText
    {
        get
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine($"Grown: {TimesGrown}");
            text.AppendLine($"Lost: {TimesLost}");

            HarvestedProduce best = PersonalBest;
            text.Append(best != null
                ? $"Best harvest: {best.quality}, {best.yield} items, size x{best.sizeMultiplier:0.00}"
                : "Best harvest: none yet");
            return text.ToString();
        }
    }

    // Skips empty facts, so a plant without a value does not show a blank line.
    private static void AddFactLine(StringBuilder text, string label, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            text.AppendLine($"<b>{label}:</b> {value}");
    }
}
