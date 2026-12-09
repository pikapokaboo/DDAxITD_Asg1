using UnityEngine;

/// <summary>
/// Opens the Planterra website in the phone's browser.
/// Put it on a button and call OpenWebsite() from the button's On Click list.
/// </summary>
public class OpenWebsiteButton : MonoBehaviour
{
    [Header("Website")]
    [Tooltip("The full address of the team's website, starting with https://")]
    [SerializeField] private string websiteUrl = "https://pikapokaboo.github.io/DDAxITD_Website/";

    /// <summary>Called by the button. Leaves the game open in the background.</summary>
    public void OpenWebsite()
    {
        if (string.IsNullOrWhiteSpace(websiteUrl))
        {
            Debug.LogWarning("No website address is set on OpenWebsiteButton.", this);
            return;
        }

        Application.OpenURL(websiteUrl);
    }
}
