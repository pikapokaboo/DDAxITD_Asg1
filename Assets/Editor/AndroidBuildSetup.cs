using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Adds a menu item (Tools > Prepare Android Build) that applies the Player Settings
/// this app needs before building an Android APK.
/// Running it more than once is safe: it simply sets the same values again.
/// </summary>
public static class AndroidBuildSetup
{
    // Must match "package_name" in Assets/google-services.json, otherwise Firebase cannot start on the phone.
    private const string PackageName = "com.plantera.app";
    private const string AppName = "Plantera";
    private const string CompanyName = "Plantera";

    // Android 7.0 (API 24) is the oldest version ARCore supports, so this lets the most phones install the app.
    private const AndroidSdkVersions MinimumAndroidVersion = AndroidSdkVersions.AndroidApiLevel24;

    [MenuItem("Tools/Prepare Android Build")]
    public static void ApplyAndroidSettings()
    {
        ApplyAppIdentity();
        ApplyAndroidRequirements();

        // Write the changes to ProjectSettings.asset straight away so they are not lost if Unity closes.
        AssetDatabase.SaveAssets();

        Debug.Log($"Android build settings applied: package '{PackageName}', app name '{AppName}', " +
                  $"minimum Android API {(int)MinimumAndroidVersion}, internet access required.");
    }

    /// <summary>Sets the names shown on the phone and the unique package ID Firebase checks.</summary>
    private static void ApplyAppIdentity()
    {
        PlayerSettings.productName = AppName;
        PlayerSettings.companyName = CompanyName;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName);
    }

    /// <summary>Sets which phones can install the app and makes sure it can reach Firebase online.</summary>
    private static void ApplyAndroidRequirements()
    {
        PlayerSettings.Android.minSdkVersion = MinimumAndroidVersion;
        PlayerSettings.Android.forceInternetPermission = true;
    }
}
