# Firebase login setup

This project has a `FirebaseLoginUI` script for email-and-password accounts. It can sign players up, sign them in, sign them out, and send password reset emails.

## Before setting up the screen

Firebase Authentication and the Firebase Unity SDK are already included in this project. The project also has Firebase configuration files. You still need to make sure they belong to the Firebase project and app IDs your group intends to use.

1. Open the project in the [Firebase Console](https://console.firebase.google.com/).
2. Open **Authentication** and select **Get started** if this is the first time using Authentication.
3. Open **Sign-in method** and enable **Email/Password**.
4. The Unity project currently has Android package name `com.unity.template.ar_mobile`, while `Assets/google-services.json` is registered for `com.plantera.app`. These must match for Android. Choose one:
   - If `com.plantera.app` is the intended app ID, set Unity's Android package name to `com.plantera.app` in **Edit > Project Settings > Player > Android > Other Settings > Identification**.
   - If `com.unity.template.ar_mobile` is the intended app ID, register an Android app with that exact ID in Firebase, download its `google-services.json`, and replace `Assets/google-services.json`.
5. For an iOS build, register the iOS bundle ID in the same Firebase project and put its `GoogleService-Info.plist` in `Assets`.

The Firebase Unity setup and email/password APIs are documented in Firebase's [Unity setup guide](https://firebase.google.com/docs/unity/setup) and [Unity password authentication guide](https://firebase.google.com/docs/auth/unity/password-auth). Firebase's desktop support is intended for development workflows; test the final login on the Android or iOS build too.

## Build the UI in Unity

Use TextMeshPro input fields and labels. Make a login panel containing:

- An email input field
- A password input field
- Sign In, Sign Up, and Forgot Password buttons
- A status label for progress and error messages

Make a signed-in panel containing:

- An optional label for the signed-in email
- A Sign Out button

Then:

1. Add an empty GameObject to the login scene named `Firebase Login Controller`.
2. Add the `FirebaseLoginUI` component to it.
3. Drag the email field, password field, buttons, panels, and labels into their matching slots on the component.
4. Select the password input field and set **Content Type** to **Password** so the typed password is hidden.
5. Leave unused fields empty. For example, a separate password-reset scene only needs an email field, Forgot Password button, and status label assigned to its own controller.
6. If login or logout should open another scene, enter that scene's exact name in **Scene After Sign In** or **Scene After Sign Out**. Add those scenes to **File > Build Profiles > Scene List**.

The script connects the assigned buttons automatically. Do not also add the same functions to each button's **On Click** list, or the action may run twice.

## What the fields mean

- **Email** is the player's login name. This simple version does not create a separate username.
- **Password** is stored and checked by Firebase Authentication; the game does not store passwords itself.
- Sign-up creates the account and signs the player in.
- Forgot Password sends a reset link to the email field. The message is deliberately phrased so it does not reveal whether an account exists.
- Sign-out clears the current Firebase login. Firebase normally remembers a successful login between launches until the player signs out.

Email addresses must be unique. Firebase may report a specific error such as **email already in use** or **wrong password**. If email-enumeration protection is enabled, Firebase can combine some sign-in errors into a general **email or password was not accepted** message. This is expected and protects account privacy. See Firebase's [Auth error reference](https://firebase.google.com/docs/reference/unity/namespace/firebase/auth) and [email-enumeration guidance](https://firebase.google.com/docs/auth/unity/password-auth#recommended_enable_email_enumeration_protection).

## First test

1. Wait until the status label says Firebase is ready.
2. Sign up with an email address you can access and a password that meets the Firebase project's password policy.
3. Confirm the new account appears in **Firebase Console > Authentication > Users**.
4. Sign out, then sign in with the same details.
5. Test Forgot Password and check that email's inbox.

The Firebase Unity SDK's Windows and Unity Editor support is intended for development. If Editor sign-in fails, check that `Assets/StreamingAssets/google-services-desktop.json` exists and then test on the intended Android or iOS target.
