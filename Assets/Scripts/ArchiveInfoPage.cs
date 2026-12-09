using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The full-screen plant info page on the Archive screen. An unlocked ArchiveCard calls Show with its
/// page picture; the page's back button calls Close to return to the cards.
/// The page starts hidden.
/// </summary>
public class ArchiveInfoPage : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The whole info page, including its back button. Hidden until a card is opened.")]
    [SerializeField] private GameObject pageRoot;
    [Tooltip("The Image that fills the screen with the plant's info picture.")]
    [SerializeField] private Image pageImage;

    private void Awake()
    {
        if (pageRoot != null)
            pageRoot.SetActive(false);
    }

    /// <summary>Opens the page with the given picture.</summary>
    public void Show(Sprite page)
    {
        if (pageRoot == null || pageImage == null || page == null)
            return;

        pageImage.sprite = page;
        pageRoot.SetActive(true);
    }

    /// <summary>Called by the page's back button. Returns to the cards.</summary>
    public void Close()
    {
        if (pageRoot != null)
            pageRoot.SetActive(false);
    }
}
