using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Gives every UI button a short "blip" when tapped, so the player always gets feedback.
///
/// Nothing needs to be set up in the scenes: when any scene loads, this finds all its buttons
/// (hidden ones included, such as pop-up OK buttons) and adds the sound to their On Click.
/// New buttons your team adds to a scene get the blip automatically too.
/// The sound itself is chosen in the GameSounds asset (Assets/Resources).
///
/// Shop buy buttons are skipped: they play the purchase "ding" instead (see ShopBuyButton).
/// </summary>
public static class ButtonSounds
{
    // Runs once when the game starts, before the first scene loads.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void StartListeningForScenes()
    {
        // Remove first so the Editor never ends up with two listeners between Play sessions.
        SceneManager.sceneLoaded -= AddSoundToButtonsInScene;
        SceneManager.sceneLoaded += AddSoundToButtonsInScene;
    }

    private static void AddSoundToButtonsInScene(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            // true = include buttons that are currently hidden.
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.GetComponent<ShopBuyButton>() != null)
                    continue;

                button.onClick.AddListener(GameSounds.PlayButtonTap);
            }
        }
    }
}
