using TMPro;
using UnityEngine;

/// <summary>
/// A simple message pop-up for the shop, such as "No empty pot for this seed!". Put this on an object that
/// stays active (like the shop's canvas), point Popup Root at the pop-up panel (hidden at the start) and
/// Message Text at its text. The pop-up's OK button calls Hide.
/// </summary>
public class ShopPopup : MonoBehaviour
{
    [Header("Pop-up parts")]
    [Tooltip("The whole pop-up, including the dark background behind it. Hidden until a message is shown.")]
    [SerializeField] private GameObject popupRoot;
    [Tooltip("The text that shows the message.")]
    [SerializeField] private TMP_Text messageText;

    private void Awake()
    {
        Hide();
    }

    /// <summary>Shows the pop-up with a message.</summary>
    public void Show(string message)
    {
        if (messageText != null)
            messageText.text = message;
        if (popupRoot != null)
            popupRoot.SetActive(true);
    }

    /// <summary>Hides the pop-up. Called by its OK button.</summary>
    public void Hide()
    {
        if (popupRoot != null)
            popupRoot.SetActive(false);
    }
}
