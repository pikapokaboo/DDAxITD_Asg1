using Firebase.Auth;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Signs the player out and goes back to the login screen. Used by the menu button on the main menu.
/// Hook the button's On Click to SignOutButton > SignOut.
/// </summary>
public class SignOutButton : MonoBehaviour
{
    [Tooltip("The scene to open after signing out.")]
    [SerializeField] private string loginSceneName = "Login";

    public void SignOut()
    {
        // Save anything waiting, then forget the account in the game.
        PlayerProfile.Instance.SignOut();

        // Firebase remembers who signed in on this phone, so sign out there too.
        try
        {
            FirebaseAuth.DefaultInstance.SignOut();
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("Could not sign out of Firebase: " + exception.Message, this);
        }

        if (Application.CanStreamedLevelBeLoaded(loginSceneName))
            SceneManager.LoadScene(loginSceneName);
        else
            Debug.LogWarning($"Scene '{loginSceneName}' is not in Build Profiles.", this);
    }
}
