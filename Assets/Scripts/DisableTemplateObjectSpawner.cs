using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Turns off the AR template's "Object Spawner", which places sample objects (cubes and other
/// shapes) wherever the player taps a detected surface. This game spawns its own objects with
/// buttons instead, so the template version is not wanted.
/// Runs automatically in every scene; it does not need to be added to a GameObject.
/// </summary>
public static class DisableTemplateObjectSpawner
{
    // Unity calls this once when the game starts, before the first scene loads.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ListenForSceneLoads()
    {
        // Remove first so the listener is never added twice (for example with domain reload off).
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (ObjectSpawner spawner in Object.FindObjectsByType<ObjectSpawner>(FindObjectsSortMode.None))
        {
            // Deactivate the whole object (instead of deleting it) so the template's menu scripts,
            // which still reference the spawner, keep working without errors.
            spawner.gameObject.SetActive(false);
            Debug.Log("Turned off the AR template's tap-to-place Object Spawner.", spawner);
        }
    }
}
