using System;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Connects a simple email-and-password login screen to Firebase Authentication.
/// Assign the UI objects in the Inspector; this script connects the buttons for you.
/// </summary>
public class FirebaseLoginUI : MonoBehaviour
{
    [Header("Email and password fields")]
    [Tooltip("The field where the player enters their email address. Firebase uses this as the login name.")]
    [SerializeField] private TMP_InputField emailInput;
    [Tooltip("The field where the player enters their password. Set its Content Type to Password in the Inspector.")]
    [SerializeField] private TMP_InputField passwordInput;

    [Header("Buttons")]
    [Tooltip("Button that signs an existing player in.")]
    [SerializeField] private Button signInButton;
    [Tooltip("Button that creates a new player account.")]
    [SerializeField] private Button signUpButton;
    [Tooltip("Button that emails a password reset link to the address in the email field.")]
    [SerializeField] private Button forgotPasswordButton;
    [Tooltip("Button that signs the current player out.")]
    [SerializeField] private Button signOutButton;

    [Header("Panels and messages")]
    [Tooltip("Optional panel shown when the player is signed out.")]
    [SerializeField] private GameObject signedOutPanel;
    [Tooltip("Optional panel shown when the player is signed in.")]
    [SerializeField] private GameObject signedInPanel;
    [Tooltip("Text field for progress messages and friendly error messages.")]
    [SerializeField] private TMP_Text statusText;
    [Tooltip("Optional text field that shows the signed-in player's email.")]
    [SerializeField] private TMP_Text signedInPlayerText;

    [Header("Optional scene changes")]
    [Tooltip("Optional scene to open after sign-in or sign-up. Leave blank to stay here.")]
    [SerializeField] private string sceneAfterSignIn;
    [Tooltip("Optional scene to open after sign-out. Leave blank to stay here.")]
    [SerializeField] private string sceneAfterSignOut;

    private FirebaseAuth auth;
    private bool firebaseReady;
    private bool requestInProgress;

    private void Awake()
    {
        // Connect buttons here so no separate Button OnClick setup is required.
        if (signInButton != null) signInButton.onClick.AddListener(SignIn);
        if (signUpButton != null) signUpButton.onClick.AddListener(SignUp);
        if (forgotPasswordButton != null) forgotPasswordButton.onClick.AddListener(SendPasswordReset);
        if (signOutButton != null) signOutButton.onClick.AddListener(SignOut);

        UpdateButtonStates();
    }

    private void Start()
    {
        InitialiseFirebase();
    }

    private void OnDestroy()
    {
        // Stop listening before this login screen is removed or its scene changes.
        if (auth != null)
            auth.StateChanged -= OnAuthStateChanged;

        if (signInButton != null) signInButton.onClick.RemoveListener(SignIn);
        if (signUpButton != null) signUpButton.onClick.RemoveListener(SignUp);
        if (forgotPasswordButton != null) forgotPasswordButton.onClick.RemoveListener(SendPasswordReset);
        if (signOutButton != null) signOutButton.onClick.RemoveListener(SignOut);
    }

    /// <summary>
    /// Checks the Firebase SDK is ready before asking it to sign anyone in.
    /// </summary>
    private void InitialiseFirebase()
    {
        SetStatus("Connecting to Firebase...");

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                string details = task.Exception != null ? task.Exception.GetBaseException().Message : "The check was cancelled.";
                SetStatus("Firebase could not start. Check the setup guide and Unity Console. " + details);
                Debug.LogError("Firebase dependency check failed: " + details, this);
                return;
            }

            if (task.Result != DependencyStatus.Available)
            {
                SetStatus("Firebase is not ready on this device. Dependency status: " + task.Result);
                Debug.LogError("Firebase dependencies are not available: " + task.Result, this);
                return;
            }

            auth = FirebaseAuth.DefaultInstance;
            auth.StateChanged += OnAuthStateChanged;
            firebaseReady = true;
            RefreshSignedInPanels();
            UpdateButtonStates();
            SetStatus(auth.CurrentUser == null ? "Ready to sign in." : "You are already signed in.");
        });
    }

    /// <summary>Signs in an existing account using the email and password fields.</summary>
    public void SignIn()
    {
        if (!TryReadCredentials(requirePassword: true, out string email, out string password))
            return;
        if (!TryStartRequest())
            return;

        SetStatus("Signing in...");
        auth.SignInWithEmailAndPasswordAsync(email, password)
            .ContinueWithOnMainThread(task => CompleteSignIn(task, "Signed in successfully."));
    }

    /// <summary>Creates a new Firebase account. Firebase signs the player in after signup.</summary>
    public void SignUp()
    {
        if (!TryReadCredentials(requirePassword: true, out string email, out string password))
            return;
        if (!TryStartRequest())
            return;

        SetStatus("Creating your account...");
        auth.CreateUserWithEmailAndPasswordAsync(email, password)
            .ContinueWithOnMainThread(task => CompleteSignIn(task, "Account created successfully."));
    }

    /// <summary>Sends a password reset email to the address currently entered.</summary>
    public void SendPasswordReset()
    {
        if (!TryReadCredentials(requirePassword: false, out string email, out _))
            return;
        if (!TryStartRequest())
            return;

        SetStatus("Sending password reset email...");
        auth.SendPasswordResetEmailAsync(email).ContinueWithOnMainThread(task =>
        {
            FinishRequest();
            if (task.IsCanceled || task.IsFaulted)
            {
                ShowFirebaseError(task.Exception, "resetting your password");
                return;
            }

            // Use neutral wording: Firebase may avoid confirming whether an email has an account.
            SetStatus("If an account uses that email, a password reset link has been sent.");
        });
    }

    /// <summary>Signs the current player out of Firebase Authentication.</summary>
    public void SignOut()
    {
        if (!TryStartRequest())
            return;

        auth.SignOut();
        FinishRequest();
        RefreshSignedInPanels();
        SetStatus("You are signed out.");
        LoadOptionalScene(sceneAfterSignOut);
    }

    private void CompleteSignIn(Task<AuthResult> task, string successMessage)
    {
        FinishRequest();
        if (task.IsCanceled || task.IsFaulted)
        {
            ShowFirebaseError(task.Exception, "signing in");
            return;
        }

        RefreshSignedInPanels();
        SetStatus(successMessage);
        LoadOptionalScene(sceneAfterSignIn);
    }

    private void OnAuthStateChanged(object sender, EventArgs eventArgs)
    {
        RefreshSignedInPanels();
        UpdateButtonStates();
    }

    private void RefreshSignedInPanels()
    {
        bool isSignedIn = auth != null && auth.CurrentUser != null;

        if (signedOutPanel != null)
            signedOutPanel.SetActive(!isSignedIn);
        if (signedInPanel != null)
            signedInPanel.SetActive(isSignedIn);
        if (signedInPlayerText != null)
            signedInPlayerText.text = isSignedIn ? auth.CurrentUser.Email : string.Empty;

        UpdateButtonStates();
    }

    private bool TryReadCredentials(bool requirePassword, out string email, out string password)
    {
        email = emailInput != null ? emailInput.text.Trim() : string.Empty;
        password = passwordInput != null ? passwordInput.text : string.Empty;

        if (emailInput == null || (requirePassword && passwordInput == null))
        {
            SetStatus(requirePassword
                ? "Assign the email and password input fields in the Inspector."
                : "Assign the email input field in the Inspector.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            SetStatus("Enter your email address.");
            return false;
        }

        if (requirePassword && string.IsNullOrEmpty(password))
        {
            SetStatus("Enter your password.");
            return false;
        }

        return true;
    }

    private bool TryStartRequest()
    {
        if (!firebaseReady || auth == null)
        {
            SetStatus("Firebase is still connecting. Please wait a moment and try again.");
            return false;
        }

        if (requestInProgress)
            return false;

        requestInProgress = true;
        UpdateButtonStates();
        return true;
    }

    private void FinishRequest()
    {
        requestInProgress = false;
        UpdateButtonStates();
    }

    private void UpdateButtonStates()
    {
        bool canUseAuth = firebaseReady && !requestInProgress;
        if (signInButton != null) signInButton.interactable = canUseAuth;
        if (signUpButton != null) signUpButton.interactable = canUseAuth;
        if (forgotPasswordButton != null) forgotPasswordButton.interactable = canUseAuth;
        if (signOutButton != null)
            signOutButton.interactable = canUseAuth && auth != null && auth.CurrentUser != null;
    }

    private void ShowFirebaseError(Exception exception, string action)
    {
        Exception baseException = exception != null ? exception.GetBaseException() : null;
        FirebaseException firebaseException = baseException as FirebaseException;
        string message = firebaseException != null
            ? GetFriendlyError((AuthError)firebaseException.ErrorCode, action, baseException.Message)
            : "Could not finish " + action + ". Check your connection and try again.";

        SetStatus(message);
        Debug.LogWarning("Firebase Authentication error: " + (baseException != null ? baseException : exception), this);
    }

    private static string GetFriendlyError(AuthError error, string action, string technicalMessage)
    {
        switch (error)
        {
            case AuthError.EmailAlreadyInUse:
                return "An account already uses this email address. Try signing in instead.";
            case AuthError.InvalidEmail:
            case AuthError.MissingEmail:
                return "Enter a valid email address.";
            case AuthError.WeakPassword:
                return "That password is too weak. Choose a stronger password that meets the Firebase password policy.";
            case AuthError.WrongPassword:
                return "The password is incorrect.";
            case AuthError.UserNotFound:
                return "No account was found for this email address.";
            case AuthError.InvalidCredential:
                return "The email or password was not accepted. Check both and try again.";
            case AuthError.UserDisabled:
                return "This account has been disabled. Contact the app team for help.";
            case AuthError.TooManyRequests:
            case AuthError.QuotaExceeded:
                return "There have been too many attempts. Wait a while, then try again.";
            case AuthError.NetworkRequestFailed:
                return "Could not reach Firebase. Check your internet connection and try again.";
            case AuthError.OperationNotAllowed:
                return "Email and password sign-in is turned off in the Firebase Console.";
            case AuthError.MissingPassword:
                return "Enter your password.";
            default:
                return "Could not finish " + action + ". " + technicalMessage;
        }
    }

    private void LoadOptionalScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SetStatus("Scene '" + sceneName + "' is not in Build Profiles. Add it there or clear the scene field.");
            Debug.LogWarning("Firebase login scene is not in the build: " + sceneName, this);
            return;
        }

        SceneManager.LoadScene(sceneName);
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }
}
