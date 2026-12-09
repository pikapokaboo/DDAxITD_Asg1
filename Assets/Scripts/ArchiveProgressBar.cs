using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows how close the player is to the game's goal: completing the Archive by growing every plant once.
/// Displays text such as "Archive 1/3" and fills a bar to match. When every plant is grown it says
/// "Archive complete!". It refreshes by itself whenever the player's data changes.
/// Put it on the progress bar in the main menu and the game scene.
/// </summary>
public class ArchiveProgressBar : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The text that shows the progress, for example \"Archive 1/3\".")]
    [SerializeField] private TMP_Text progressText;
    [Tooltip("Optional bar that fills up as plants are grown. Set its Image Type to Filled (Horizontal).")]
    [SerializeField] private Image fillImage;

    [Header("Text")]
    [Tooltip("Shown instead of the numbers once the Archive is complete.")]
    [SerializeField] private string completeText = "Archive complete!";

    private void OnEnable()
    {
        PlayerProfile.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        PlayerProfile.Changed -= Refresh;
    }

    private void Refresh()
    {
        if (progressText != null)
            progressText.text = PlantArchive.IsComplete ? completeText : PlantArchive.ProgressText;

        if (fillImage != null)
            fillImage.fillAmount = PlantArchive.Progress;
    }
}
