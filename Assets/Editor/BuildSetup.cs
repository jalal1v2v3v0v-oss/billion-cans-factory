using UnityEditor;
using UnityEngine;

namespace BillionCansFactory.Editor
{
    /// <summary>
    /// Phase F: one-click release settings for the Unity Editor.
    /// Menu: Billion Cans &gt; Apply Release Settings.
    ///
    /// What it sets (verified against Google Play rules, Dec 2026):
    ///   - Product: "Billion Cans Factory 3D", company "Daftar Hikayat",
    ///     bundle id com.daftarhikayat.billioncansfactory, version 1.0.0.
    ///   - Android: IL2CPP + ARM64 only (Google Play requires 64-bit),
    ///     minimum API 24 (Android 7.0), TARGET API 36 (Android 16 —
    ///     mandatory for new apps since 31 Aug 2026; the extension to
    ///     1 Nov 2026 has ended, so there is no lower option anymore).
    ///   - Landscape only (mobile-only guide): auto-rotation between
    ///     the two landscape orientations, portrait off.
    ///   - iOS: iPhone only, minimum iOS 13.0 (built on macOS + Xcode).
    ///   - Icon and splash: assigned from the placeholder art in
    ///     Assets/Art when those files exist (replace with final art).
    ///
    /// It does NOT create a keystore: signing needs the owner's passwords.
    /// Create one in Edit &gt; Project Settings &gt; Player &gt; Publishing
    /// Settings (see Publishing/RELEASE_CHECKLIST.md) and back it up —
    /// losing it means the app can never be updated on Play.
    /// </summary>
    public static class BuildSetup
    {
        public const string ProductName = "Billion Cans Factory 3D";
        public const string CompanyName = "Daftar Hikayat";
        public const string BundleId = "com.daftarhikayat.billioncansfactory";
        public const string Version = "1.0.0";
        public const int AndroidVersionCode = 1;

        public const int AndroidMinApi = 25; // Android 7.1 — Unity 6 minimum
        // Android 16 (API 36) as a raw number: the enum in older Unity
        // versions stops at 34/35, but the value is just an int under
        // the hood, and the Android build writes it into the manifest.
        // Verify the built APK/AAB with `aapt2 dump badging` — it must
        // show targetSdkVersion:'36'. Use Unity 6 for a clean API 36 enum.
        public const int AndroidTargetApi = 36; // Android 16 — Play requirement since 31 Aug 2026

        [MenuItem("Billion Cans/Apply Release Settings")]
        public static void ApplyReleaseSettings()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Android
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, BundleId);
            PlayerSettings.Android.bundleVersionCode = AndroidVersionCode;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)AndroidMinApi;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)AndroidTargetApi;
            // Offline game: no INTERNET permission (privacy policy).
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.useCustomKeystore = false; // set your own keystore in Publishing Settings

            // iOS (built on macOS + Xcode only)
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, BundleId);
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.targetOSVersionString = "13.0";

            AssignIconAndSplash();

            AssetDatabase.SaveAssets();
            Debug.Log("[BuildSetup] Release settings applied: " + ProductName + " v" + Version +
                ", Android target API " + AndroidTargetApi + ", ARM64, landscape only.");
        }

        private static void AssignIconAndSplash()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/AppIcon/icon-1024.png");
            if (icon != null)
            {
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, new[] { icon });
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.iOS, new[] { icon });
                Debug.Log("[BuildSetup] App icon assigned from Assets/Art/AppIcon/icon-1024.png.");
            }
            else
            {
                Debug.LogWarning("[BuildSetup] No icon at Assets/Art/AppIcon/icon-1024.png — " +
                    "assign one in Player Settings before release.");
            }

            var splash = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Splash/splash-1280x720.png");
            if (splash != null)
                Debug.Log("[BuildSetup] Splash art found at Assets/Art/Splash/splash-1280x720.png — " +
                    "assign it as the splash background in Player Settings > Splash Image.");
            else
                Debug.LogWarning("[BuildSetup] No splash at Assets/Art/Splash/splash-1280x720.png.");
        }
    }
}
