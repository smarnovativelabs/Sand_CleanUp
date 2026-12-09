# Tenjin debugging handoff

Date: 2026-11-30
Project: `D:\GitProjects\Can_Em_All` (Unity 6000.3.18f1)

## User request and current status

The user calls Tenjin "Tangent" and reported that its data was not reaching the server. We inspected the Unity integration, fixed the missing Android native dependency, then reviewed iOS. No iOS fixes have been made. Continue from the findings below rather than assuming delivery is verified.

## Android fix completed

The project had Tenjin Unity C# SDK 1.15.2 but no Tenjin native Android AAR/JAR or Maven dependency. Existing generated Android Gradle output also had no Tenjin dependency. AndroidTenjin loads `com.tenjin.android.TenjinSDK`, so the missing native SDK was the strongest identified cause. No device log confirmed the actual exception.

Downloaded the official Tenjin Unity 1.15.2 release package for inspection. Its dependency XML specifies `com.tenjin:android-sdk:1.16.1`; restored that exact version, without upgrading the wrapper.

Changes made:

- Added `Assets/ThirdParty/Tenjin/Editor/TenjinDependencies.xml` with `com.tenjin:android-sdk:1.16.1`.
- Added `Assets/ThirdParty/Tenjin/Editor.meta` and `Editor/TenjinDependencies.xml.meta`.
- Added matching `implementation 'com.tenjin:android-sdk:1.16.1'` to the Android Resolver Dependencies block in `Assets/Plugins/Android/mainTemplate.gradle`.

Verification completed:

- Maven POM and AAR were downloadable from Maven Central.
- `javap` confirmed the native SDK class and required initialization, connect, app-store and event methods exist.
- Dependency XML parsed successfully; targeted `git diff --check` passed apart from a line-ending warning.
- `settingsTemplate.gradle` already includes `mavenCentral()`.

Not completed: Unity Force Resolve, a fresh Android build, installation, device log inspection or server receipt verification. `adb devices` returned no connected devices. The old installed build will not include the fix.

## iOS findings: pending work

### App identity needs confirmation

`ProjectSettings/ProjectSettings.asset` around line 173 sets the iPhone application identifier to `com.Unity-Technologies.com.unity.template.urp-blank`. Confirm the intended production iOS bundle identifier and that the configured Tenjin iOS SDK key belongs to that dashboard app. Do not invent an identifier or copy the Android identifier without confirming intent. The key is populated in MainMenu; its correctness was not verified against Tenjin. Keys are intentionally omitted from this handoff.

### ATT initialization race

`Assets/_Can Em All/Scripts/Services/TenjinManager.cs`:

- `Start()` selects the iOS key and starts `GetAdvertisingId()` if no saved Device_ID exists.
- The iOS branch of `GetAdvertisingId()` requests tracking authorization.
- iOS also schedules `ConnectWithDelay()`, which waits three scaled seconds and calls `TenjinConnect()`.
- `TenjinConnect()` requests tracking authorization again, but `_canConnect` starts true and `Connect()` executes outside the asynchronous callback immediately.
- Every impression path calling `TenjinConnect()` can request authorization again.
- `IosTenjin.RequestTrackingAuthorizationWithCompletionHandler()` stores a single static callback in `Tenjin.authorizationStatusDelegate`, so overlapping requests can replace it.

Recommended direction: consolidate the authorization request and initialization flow, connect after the decision regardless of granted/denied status, and avoid repeated concurrent requests. Preserve lifecycle reconnect behavior and consider event calls arriving before initialization. This race can affect initial IDFA/attribution; it is NOT proof that all iOS data is blocked.

### AdMob impression forwarding compiled out

`ProjectSettings/ProjectSettings.asset` has `scriptingDefineSymbols: {}`. `Assets/ThirdParty/Tenjin/Scripts/TenjinAdMobIntegration.cs` guards its actual listeners with `#if tenjin_admob_enabled`. No TenjinEditorPrefs auto-detection script was found in the project. Calls from AdMobController to the wrapper therefore do not attach these listeners with the current configuration.

This affects Android too. If restoring this integration, review its shared static `_subscribed_admob` flag: the first ad subscription can prevent subscriptions for other ad formats or later ad instances. Do not just enable the define and assume all revenue paths are correct. AppLovin uses direct JSON forwarding in MaxAdsManager, a different path.

### Custom SKAdNetwork conversion thresholds unavailable

MainMenu.unity has an empty `revenueDataURL`. On iOS `GetRevenueData()` creates a request from this URL without validating it. Saved data is only attempted after a request error; an exception during request creation can bypass that fallback. A fresh installation has no downloaded conversion threshold table. `CheckToSendCallback()` depends on this table.

This affects custom revenue-based SKAdNetwork conversion updates, not necessarily ordinary Tenjin install/open or revenue API events. Add safe handling for an unconfigured URL; obtain the intended threshold source/configuration rather than inventing business thresholds.

### Custom Session event has no caller

`CallSessionEvent()` is defined in TenjinManager, but no C# call or serialized UnityEvent reference was found in scenes/prefabs. This custom event and its conversion-value update will not run. This is separate from Tenjin's built-in install/open event sent by Connect().

## iOS checks that looked present

- `Assets/Plugins/iOS/TenjinSDK.xcframework.zip` exists and contains device and simulator framework directories.
- `TenjinUnityInterface.mm` is enabled for iOS in its plugin metadata.
- `Assets/Editor/BuildPostProcessor.cs` finds the framework ZIP, extracts it, links it into UnityFramework/main targets, embeds it in the main target, adds Apple frameworks and `-ObjC`, and supplies an ATT usage description if absent.
- GoogleMobileAds also has a plist processor; verify the final exported plist if investigating prompt behavior.

These are source/configuration checks, not a successful Xcode build or runtime verification. No Mac/Xcode, iPhone logs or Tenjin dashboard/server access was used.

## Suggested continuation

1. Confirm the user's next requested scope; the latest request was to create this handoff, not to apply iOS fixes yet.
2. For an iOS fix request, address the ATT race, missing AdMob integration and safe empty-URL handling; get the intended bundle ID and threshold configuration where needed.
3. Build and validate on the target platform. Check initialization exceptions, network responses and actual events in the correct Tenjin app. Avoid logging SDK keys or device identifiers unnecessarily.
4. For Android, resolve dependencies and make a fresh build before claiming the issue is fixed end to end.

## Workspace cautions

The repository already contains many unrelated modified/untracked scenes, materials, gameplay scripts, settings and documentation. Preserve them. Do not reset or overwrite existing user work. No commit was made for the Android fix. Recheck current files/status because the user may have continued editing.

Unity Editor uses DebugTenjin and logs calls without sending production analytics; test delivery on a device build.

## References

- Official SDK and ATT example: https://github.com/tenjin/tenjin-unity-sdk
- Matching Unity package inspected: https://raw.githubusercontent.com/tenjin/tenjin-unity-sdk/1.15.2/TenjinUnityPackage.unitypackage
- Native dependency POM: https://repo.maven.apache.org/maven2/com/tenjin/android-sdk/1.16.1/android-sdk-1.16.1.pom

## Prompt to resume elsewhere

Read this Tenjin-Handoff.md and inspect the current project. The Android native dependency has been restored but device/server delivery is unverified. Review the pending iOS findings, preserve unrelated changes, and continue with the scope I request. Distinguish confirmed configuration defects from hypotheses and runtime checks still needed.
