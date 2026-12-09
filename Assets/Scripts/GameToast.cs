using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// A short message banner ("toast") that slides in, stays for a moment and fades away, for quick notices
/// such as "No pots left to place". Any script can call GameToast.Show("message"): the toast in the current
/// scene shows it, and if the scene has none the message goes to the Console instead.
/// Messages sent while one is showing wait their turn, so none are missed.
/// </summary>
public class GameToast : MonoBehaviour
{
    [Header("Toast parts")]
    [Tooltip("The banner that appears and disappears. It starts hidden.")]
    [SerializeField] private RectTransform banner;
    [Tooltip("The text inside the banner.")]
    [SerializeField] private TMP_Text messageText;

    [Header("Timing")]
    [Tooltip("Seconds each message stays fully visible.")]
    [SerializeField, Min(0.5f)] private float showSeconds = 2.6f;
    [Tooltip("Seconds to fade in and out.")]
    [SerializeField, Min(0.05f)] private float fadeSeconds = 0.25f;
    [Tooltip("How far the banner slides up as it appears, in canvas units.")]
    [SerializeField] private float slideDistance = 18f;

    private static GameToast current;

    private readonly Queue<string> waitingMessages = new Queue<string>();
    private CanvasGroup fader;
    private Vector2 restingPosition;
    private bool isShowing;

    /// <summary>Shows a message in the current scene's toast (or the Console if there is none).</summary>
    public static void Show(string message)
    {
        Debug.Log("Toast: " + message);
        if (current != null)
            current.Enqueue(message);
    }

    private void Awake()
    {
        current = this;
        if (banner == null)
            return;

        // A Canvas Group fades the banner and its text together.
        fader = banner.GetComponent<CanvasGroup>();
        if (fader == null)
            fader = banner.gameObject.AddComponent<CanvasGroup>();
        // The toast is only information, so taps go through it to the game.
        fader.blocksRaycasts = false;
        fader.interactable = false;

        restingPosition = banner.anchoredPosition;
        banner.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;
    }

    private void Enqueue(string message)
    {
        if (banner == null || messageText == null)
            return;

        // Skip a message that is already waiting, for example several taps on an empty pot button.
        if (waitingMessages.Contains(message))
            return;

        waitingMessages.Enqueue(message);
        if (!isShowing)
            StartCoroutine(ShowWaitingMessages());
    }

    private IEnumerator ShowWaitingMessages()
    {
        isShowing = true;
        banner.gameObject.SetActive(true);

        while (waitingMessages.Count > 0)
        {
            messageText.text = waitingMessages.Dequeue();
            yield return Fade(0f, 1f);
            yield return new WaitForSecondsRealtime(showSeconds);
            yield return Fade(1f, 0f);
        }

        banner.gameObject.SetActive(false);
        isShowing = false;
    }

    /// <summary>Fades the banner between two opacities while sliding it into or out of place.</summary>
    private IEnumerator Fade(float from, float to)
    {
        for (float time = 0f; time < fadeSeconds; time += Time.unscaledDeltaTime)
        {
            float alpha = Mathf.Lerp(from, to, time / fadeSeconds);
            SetLook(alpha);
            yield return null;
        }

        SetLook(to);
    }

    private void SetLook(float alpha)
    {
        fader.alpha = alpha;
        // Fully visible sits at the resting position; hidden sits a little lower.
        banner.anchoredPosition = restingPosition + Vector2.down * slideDistance * (1f - alpha);
    }
}
