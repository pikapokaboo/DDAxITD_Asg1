using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Speed Up button in the game scene. Only admin accounts see it: for everyone else it hides itself.
/// Tapping it makes the garden run much faster (see Speed Up on the Garden Manager), so a demo can show
/// a plant growing, wilting or dying without waiting. Tap again to go back to normal speed.
/// Hook the button's On Click to AdminSpeedUpButton > Toggle.
/// </summary>
public class AdminSpeedUpButton : MonoBehaviour
{
    [Header("Look while on")]
    [Tooltip("The button's picture, tinted while Speed Up is on so it is clear the garden is running fast.")]
    [SerializeField] private Image icon;
    [SerializeField] private Color offColor = Color.white;
    [SerializeField] private Color onColor = new Color(1f, 0.72f, 0.93f);

    [Tooltip("Optional text that shows the speed (for example \"x60\") while Speed Up is on.")]
    [SerializeField] private TMP_Text speedLabel;

    private void Start()
    {
        // The admin flag is loaded when signing in, before this scene opens, so checking once is enough.
        if (!PlayerProfile.Instance.IsAdmin)
        {
            gameObject.SetActive(false);
            return;
        }

        ShowState(false);
    }

    /// <summary>Called by the button's On Click.</summary>
    public void Toggle()
    {
        GardenManager garden = GardenManager.Instance;
        if (garden == null)
            return;

        ShowState(garden.ToggleSpeedUp());
    }

    private void ShowState(bool isOn)
    {
        if (icon != null)
            icon.color = isOn ? onColor : offColor;

        if (speedLabel != null)
        {
            float multiplier = GardenManager.Instance != null ? GardenManager.Instance.SpeedUpMultiplier : 0f;
            speedLabel.text = isOn ? $"x{multiplier:0}" : string.Empty;
        }
    }
}
