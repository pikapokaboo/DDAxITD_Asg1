using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Lets a UI button open another scene, such as the Shop button on the main menu or a Back button.
/// Add this to the button, then in the button's On Click list pick SceneLoader > LoadScene
/// and type the scene's name (for example "Shop" or "MainMenu").
/// </summary>
public class SceneLoader : MonoBehaviour
{
    /// <summary>Opens the scene with this name. The scene must be listed in Build Profiles.</summary>
    public void LoadScene(string sceneName)
    {
        // Unity can only open scenes that are in the build list, so warn clearly instead of failing silently.
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"Scene '{sceneName}' is not in Build Profiles, so it cannot be opened.", this);
            return;
        }

        SceneManager.LoadScene(sceneName);
    }
}
