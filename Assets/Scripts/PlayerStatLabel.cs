using TMPro;
using UnityEngine;

/// <summary>Which of the player's numbers a PlayerStatLabel shows.</summary>
public enum PlayerStat
{
    Coins,
    Fertiliser,
    Seeds,
    // Every pot the player owns (for the shop).
    PotsOwned,
    // Owned pots not standing in the garden yet, so they can be placed (for the game screen).
    PotsToPlace
}

/// <summary>
/// Shows one of the player's numbers (coins, fertiliser, seeds of one species, or pots) in a text label,
/// and updates it whenever the player profile or the garden's pots change, for example after buying something.
/// Put it on the same object as the TextMeshPro text, such as "Money Amount".
/// For admin accounts, coins, fertiliser and seeds show "∞" because they never run out.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class PlayerStatLabel : MonoBehaviour
{
    [Header("What to show")]
    [SerializeField] private PlayerStat statToShow = PlayerStat.Coins;

    [Tooltip("Only used when Stat To Show is Seeds: which plant's seeds to count.")]
    [SerializeField] private PlantSpecies seedSpecies = PlantSpecies.Chili;

    private TMP_Text label;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        // PlayerProfile.Changed runs after any value changes, so the label never shows an old number.
        PlayerProfile.Changed += Refresh;
        // Placing, planting or harvesting a pot does not always change the profile, so listen to the garden too.
        GardenPots.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        PlayerProfile.Changed -= Refresh;
        GardenPots.Changed -= Refresh;
    }

    private void Refresh()
    {
        label.text = IsUnlimited() ? UnlimitedSymbol : GetCurrentValue().ToString();
    }

    // Shown instead of a number when the value never runs out.
    private const string UnlimitedSymbol = "∞";

    /// <summary>
    /// Admins never run out of coins, fertiliser or seeds. When testing signed out (pressing Play on the game
    /// scene without logging in), fertiliser and seeds are free too, so their count would never go down:
    /// showing "infinity" makes that clear instead of looking like a bug.
    /// </summary>
    private bool IsUnlimited()
    {
        PlayerProfile profile = PlayerProfile.Instance;
        if (statToShow == PlayerStat.Coins)
            return profile.IsAdmin;

        bool isItemStat = statToShow == PlayerStat.Fertiliser || statToShow == PlayerStat.Seeds;
        return isItemStat && profile.HasUnlimitedItems;
    }

    private int GetCurrentValue()
    {
        PlayerProfile profile = PlayerProfile.Instance;

        switch (statToShow)
        {
            case PlayerStat.Fertiliser:
                return profile.FertiliserCount;
            case PlayerStat.Seeds:
                return profile.SeedCount(seedSpecies);
            case PlayerStat.PotsOwned:
                return profile.PotCount;
            case PlayerStat.PotsToPlace:
                return GardenPots.Available;
            default:
                return profile.Coins;
        }
    }
}
