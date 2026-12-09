using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// A pop-up card with a title, a message and an OK button, used for moments worth stopping for, such as a
/// harvest result or the daily reward. It pops in with a small bounce. If another pop-up is asked for while
/// one is open, it waits and appears after OK is pressed.
/// Any script can call GamePopup.Show("Title", "Message"). The OK button calls Close.
/// </summary>
public class GamePopup : MonoBehaviour
{
    [Header("Pop-up parts")]
    [Tooltip("The whole pop-up, including the dark backdrop. Hidden until a pop-up is shown.")]
    [SerializeField] private GameObject popupRoot;
    [Tooltip("The card itself, which bounces in when shown.")]
    [SerializeField] private RectTransform card;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text messageText;

    [Header("Animation")]
    [Tooltip("Seconds the bounce-in takes.")]
    [SerializeField, Min(0.01f)] private float popSeconds = 0.25f;

    private static GamePopup current;

    private readonly Queue<KeyValuePair<string, string>> waitingPopups = new Queue<KeyValuePair<string, string>>();

    /// <summary>True while a pop-up is on screen.</summary>
    public bool IsOpen => popupRoot != null && popupRoot.activeSelf;

    /// <summary>Shows a pop-up in the current scene, or writes it to the Console if the scene has none.</summary>
    public static void Show(string title, string message)
    {
        if (current == null)
        {
            Debug.Log($"Pop-up: {title} - {message}");
            return;
        }

        current.waitingPopups.Enqueue(new KeyValuePair<string, string>(title, message));
        if (!current.IsOpen)
            current.ShowNext();
    }

    private void Awake()
    {
        current = this;
        if (popupRoot != null)
            popupRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;
    }

    /// <summary>Called by the OK button. Closes this pop-up and opens the next waiting one, if any.</summary>
    public void Close()
    {
        popupRoot.SetActive(false);
        ShowNext();
    }

    private void ShowNext()
    {
        if (waitingPopups.Count == 0)
            return;

        KeyValuePair<string, string> next = waitingPopups.Dequeue();
        titleText.text = next.Key;
        messageText.text = next.Value;
        popupRoot.SetActive(true);
        StopAllCoroutines();
        StartCoroutine(PopIn());
    }

    /// <summary>Grows the card from slightly small to a little too big and back, like a soft bounce.</summary>
    private IEnumerator PopIn()
    {
        for (float time = 0f; time < popSeconds; time += Time.unscaledDeltaTime)
        {
            card.localScale = Vector3.one * EaseOutBack(time / popSeconds);
            yield return null;
        }

        card.localScale = Vector3.one;
    }

    // Starts at 0.8, overshoots to about 1.05, and settles at 1.
    private static float EaseOutBack(float progress)
    {
        const float overshoot = 1.7f;
        float t = progress - 1f;
        float eased = 1f + t * t * ((overshoot + 1f) * t + overshoot);
        return Mathf.Lerp(0.8f, 1f, eased);
    }
}
