using UnityEngine;

/// <summary>
/// The Speed Up button in the game scene. Only admin accounts see it: for everyone else it hides itself.
/// Each tap jumps the garden to the next thing that happens to a plant (it needs water, grows, is ready to
/// harvest, or dies), so a demo can show a plant's whole life without waiting. For example: tap once and
/// the plant needs water; tap again without watering and it dies. A toast says what was skipped.
/// Hook the button's On Click to AdminSpeedUpButton > SkipToNextCheckpoint.
/// </summary>
public class AdminSpeedUpButton : MonoBehaviour
{
    private void Start()
    {
        // The admin flag is loaded when signing in, before this scene opens, so checking once is enough.
        if (!PlayerProfile.Instance.IsAdmin)
            gameObject.SetActive(false);
    }

    /// <summary>Called by the button's On Click.</summary>
    public void SkipToNextCheckpoint()
    {
        GardenManager garden = GardenManager.Instance;
        if (garden == null)
            return;

        string whatHappened = garden.SkipToNextCheckpoint();
        if (!string.IsNullOrEmpty(whatHappened))
            GameToast.Show(whatHappened);
    }
}
