using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One plant card on the Archive screen.
/// The card shows its "locked" picture until the player has grown that plant to full size once,
/// then switches to its unlocked picture. Tapping an unlocked card opens the plant's full info page;
/// tapping a locked card shows a short tip on how to unlock it.
/// Put it on the card's button and hook the button's On Click to ArchiveCard > Open.
/// </summary>
public class ArchiveCard : MonoBehaviour
{
    [Header("Plant")]
    [Tooltip("Which plant this card is for.")]
    [SerializeField] private PlantSpecies species;

    [Header("Card pictures")]
    [Tooltip("The Image on this card that shows the locked or unlocked picture.")]
    [SerializeField] private Image cardImage;
    [SerializeField] private Sprite lockedSprite;
    [SerializeField] private Sprite unlockedSprite;

    [Header("Info page")]
    [Tooltip("The full-screen page shown when the unlocked card is tapped.")]
    [SerializeField] private Sprite infoPageSprite;
    [Tooltip("The info page viewer in this scene, which shows the picture above.")]
    [SerializeField] private ArchiveInfoPage infoPage;

    private void OnEnable()
    {
        // A card unlocks once the plant has been grown to full size (admins included, to show it in demos).
        PlayerProfile.Changed += ShowLockState;
        ShowLockState();
    }

    private void OnDisable()
    {
        PlayerProfile.Changed -= ShowLockState;
    }

    /// <summary>Called by the card's button.</summary>
    public void Open()
    {
        ArchiveEntry entry = PlantArchive.Get(species);
        if (entry == null)
            return;

        if (!entry.IsUnlocked)
        {
            // Tells the player the next step: scan the packet first, then grow the plant.
            GameToast.Show(entry.LockedHint);
            return;
        }

        if (infoPage != null)
            infoPage.Show(infoPageSprite);
    }

    private void ShowLockState()
    {
        if (cardImage == null)
            return;

        PlayerProfile profile = PlayerProfile.Existing;
        bool isUnlocked = profile != null && profile.IsArchiveUnlocked(species);
        cardImage.sprite = isUnlocked ? unlockedSprite : lockedSprite;
    }
}
