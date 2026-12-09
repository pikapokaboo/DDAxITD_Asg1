using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Restarts AR each time the game scene closes, so the camera works when the player comes back.
///
/// Why this is needed: Unity starts the AR system once when the app launches and keeps it running.
/// When the game scene is closed (going to the shop or main menu), its AR objects are destroyed but the
/// AR system still holds on to them, so the next visit shows a black camera (in the Editor's XR Simulation
/// you also get "SimulatedTrackedImage has been destroyed" errors).
///
/// Fix: once the game scene has fully closed, stop AR and start it again fresh. By the time the player
/// returns, AR is clean and ready. (AR has to be ready before the scene opens, because AR Foundation's
/// own components switch on before any of our scripts get the chance to run.)
///
/// Put it on any object in the AR scene (it is on the Garden Manager).
/// </summary>
public class ARSessionRestarter : MonoBehaviour
{
    // True once the app is closing (or Play mode is stopping in the Editor): then AR must not be restarted.
    private static bool isQuitting;

    // Runs when the game starts, even if the Editor skips reloading scripts between Play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnGameStart()
    {
        isQuitting = false;
        SceneManager.sceneUnloaded -= RestartARAfterSceneCloses;
        Application.quitting -= MarkQuitting;
        Application.quitting += MarkQuitting;
    }

    private static void MarkQuitting()
    {
        isQuitting = true;
    }

    private void OnDestroy()
    {
        if (isQuitting)
            return;

        // Wait until the whole scene (including the AR Session) has closed before restarting AR,
        // otherwise the AR objects would try to stop parts of AR that are already gone.
        SceneManager.sceneUnloaded += RestartARAfterSceneCloses;
    }

    private static void RestartARAfterSceneCloses(Scene closedScene)
    {
        SceneManager.sceneUnloaded -= RestartARAfterSceneCloses;

        // Nothing to restart if the app is closing or no AR provider (ARCore, ARKit or XR Simulation) is set up.
        if (isQuitting || LoaderUtility.GetActiveLoader() == null)
            return;

        LoaderUtility.Deinitialize();
        bool started = LoaderUtility.Initialize();
        Debug.Log(started ? "Restarted AR so the camera is ready for the next visit." : "Could not restart AR.");
    }
}
