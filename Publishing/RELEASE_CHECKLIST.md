# Release Checklist — Billion Cans Factory 3D (Phase F)

Work through this list in order. Nothing here needs the game code to
change — it is build, test, and store work.

## 0. Rules verified (10 December 2026)

- **Google Play, new apps/updates: target Android 16 (API level 36) is
  mandatory since 31 Aug 2026.** The one-time extension to 1 Nov 2026
  has ended — there is no lower option anymore. `BuildSetup.cs` sets 36.
- **64-bit is mandatory**: ARM64 only, IL2CPP. `BuildSetup.cs` sets it.
- **AAB only**: Play accepts no APK for new apps. The APK is for the
  trial on your own phone only.
- **16 KB memory pages**: from 1 Feb 2027 Play blocks updates to apps
  targeting API 35+ without 16 KB page support on 64-bit devices.
  Use **Unity 6** (it supports 16 KB pages); if you use Unity 2022.3
  LTS, confirm its version supports 16 KB pages before release.
- **iOS is macOS-only**: the Xcode project is built in Unity, but the
  archive/upload needs a Mac with Xcode and an Apple Developer account
  (99 USD/year). This environment has no macOS, so iOS cannot be built
  here — the project is delivered ready for that step on a Mac.

## 1. Unity setup (once, on the machine that builds)

1. Install **Unity 6 LTS** (recommended) or Unity 2022.3 LTS, with the
   **Android Build Support** module (SDK + NDK + OpenJDK) and URP.
2. Open the project, let Unity import it, fix any import errors.
3. Menu **Billion Cans → Apply Release Settings** (sets product name,
   bundle id `com.daftarhikayat.billioncansfactory`, version 1.0.0,
   target API 36, ARM64, landscape only, icon/splash if present).
4. Confirm the icon/splash were assigned in Player Settings; replace
   the placeholder art in `Assets/Art/` with final art if you have it.

## 2. Trial APK — test on a real phone

1. Menu **Billion Cans → Build Android APK (Trial)**.
2. Copy `Builds/Android/billion-cans-factory.apk` to your phone
   (USB/`adb install`, or tap the file) and install it.
3. Run the phone test checklist from the main README (screen sizes,
   notch/safe area, rotation, multi-touch, calls/notifications,
   background/return, heat, battery, save persistence).
4. Verify in the game: walk, pick up, feed the sorter, watch the line
   flow, sell from the packer, buy an upgrade, unlock the South Yard,
   finish the 7 missions, change settings and restart the game (they
   must persist).
5. Take **at least 2 landscape screenshots** for the store listing.
6. Fix anything found, rebuild, retest. Only then build the AAB.

## 3. Release keystore (do this once, carefully)

1. In Unity: Edit → Project Settings → Player → Publishing Settings →
   **Create a new keystore** (choose a strong password, note the alias
   and both passwords).
2. **Back it up in two places** (for example a USB stick and a password
   manager). Losing the keystore means the app can NEVER be updated on
   Google Play — you would have to publish a new app.
3. Never commit the keystore or its passwords to git.

## 4. Google Play (AAB)

1. Create a **Google Play developer account** (25 USD one-time) at
   Play Console and create the app: name **مصنع المليار علبة 3D**
   (or Billion Cans Factory 3D), default language Arabic, category
   Simulation, free app.
2. Menu **Billion Cans → Build Android AAB (Google Play)** in Unity.
   The build stops with an error if no keystore is set — that is
   intentional.
3. Verify the AAB before uploading: `aapt2 dump badging` on the APK
   inside it must show `targetSdkVersion:'36'` and 64-bit native code.
4. Upload the `.aab` to Play Console → **Internal testing** track first;
   add yourself as a tester, install from the Play link, play once.
5. Fill in the store listing from `Publishing/STORE_LISTING.md`
   (texts, icon, feature graphic, screenshots).
6. App content: complete the **content rating questionnaire**,
   the **Data safety** form ("No data collected"), and paste the
   **privacy policy URL** (host `Publishing/PRIVACY_POLICY.md` first,
   and replace the `[ضع بريدك]` contact placeholder).
7. Promote Internal testing → **Closed testing** (optional, a few
   testers) → **Production**. Play reviews the app (usually a few days).

## 5. iOS (on a Mac only)

1. On the Mac, open the same Unity project, menu
   **Billion Cans → Build iOS Xcode Project**.
2. Open `Builds/iOS` in Xcode, sign with the Apple Developer account,
   set the same bundle id and version 1.0.0.
3. Archive → upload to **TestFlight**, test, then submit to the App Store
   with the same listing texts (App Store Connect) and the privacy
   policy URL.

## 6. After release

- Version the next update: bump `Version` and `AndroidVersionCode` in
  `BuildSetup.cs` (1.0.1 / 2, …) and rebuild the AAB.
- Keep the keystore backup with the version it signed.
- If a crash report comes from Play Console, reproduce it on the trial
  APK first — never ship an untested fix.
