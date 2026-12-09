using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// A pop-up card with a title, a message and one button, used for moments worth stopping for, such as a
/// harvest result, the daily reward or finishing the game. It pops in with a small bounce. If another
/// pop-up is asked for while one is open, it waits and appears after the button is pressed.
/// Any script can call GamePopup.Show("Title", "Message"). To change the button's words or do something
/// when it is pressed (for example open another scene), use the longer Show with buttonText and onClosed.
/// The button calls Close.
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
    [Tooltip("The text on the button. Optional: without it the button always keeps its own text.")]
    [SerializeField] private TMP_Text buttonText;

    [Header("Animation")]
    [Tooltip("Seconds the bounce-in takes.")]
    [SerializeField, Min(0.01f)] private float popSeconds = 0.25f;

    // The words the button shows when a pop-up does not ask for different ones.
    private const string DefaultButtonText = "OK";

    // Everything one pop-up needs, kept together while it waits its turn.
    private class PopupRequest
    {
        public string title;
        public string message;
        public string buttonText;
        public Action onClosed;
    }

    private static GamePopup current;

    private readonly Queue<PopupRequest> waitingPopups = new Queue<PopupRequest>();
    private PopupRequest showing;

    /// <summary>True while a pop-up is on screen.</summary>
    public bool IsOpen => popupRoot != null && popupRoot.activeSelf;

    /// <summary>Shows a pop-up in the current scene, or writes it to the Console if the scene has none.</summary>
    public static void Show(string title, string message)
    {
        Show(title, message, DefaultButtonText, null);
    }

    /// <summary>
    /// Shows a pop-up whose button has its own words, and runs onClosed when the button is pressed.
    /// If the scene has no pop-up, onClosed runs straight away so the game never gets stuck.
    /// </summary>
    public static void Show(string title, string message, string buttonText, Action onClosed)
    {
        if (current == null)
        {
            Debug.Log($"Pop-up: {title} - {message}");
            onClosed?.Invoke();
            return;
        }

        current.waitingPopups.Enqueue(new PopupRequest
        {
            title = title,
            message = message,
            buttonText = string.IsNullOrEmpty(buttonText) ? DefaultButtonText : buttonText,
            onClosed = onClosed
        });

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

    /// <summary>Called by the button. Closes this pop-up, runs its action, and opens the next waiting one.</summary>
    public void Close()
    {
        popupRoot.SetActive(false);

        PopupRequest closed = showing;
        showing = null;
        closed?.onClosed?.Invoke();

        // The action may have opened another scene, which destroys this pop-up.
        if (this != null)
            ShowNext();
    }

    private void ShowNext()
    {
        if (waitingPopups.Count == 0)
            return;

        showing = waitingPopups.Dequeue();
        titleText.text = showing.title;
        messageText.text = showing.message;
        if (buttonText != null)
            buttonText.text = showing.buttonText;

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
