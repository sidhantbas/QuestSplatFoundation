# QuestSplatFoundation

Foundation project for a standalone, **VR-only Meta Quest 2** app that renders Gaussian splats.
Set up and checked on an Apple Silicon Mac on 2026-12-02. It has no level content and no imported user assets.

## Exact versions

| Component | Version | Notes |
|---|---|---|
| Unity Editor | **6000.3.28f1** (Unity 6.3 LTS, arm64) | `/Applications/Unity/Hub/Editor/6000.3.28f1` |
| Universal RP | **17.3.0** | Template: `com.unity.template.urp-blank` 17.1.0 ("Universal 3D") |
| OpenXR Plugin | **1.19.0** (`com.unity.xr.openxr`) | Needs 1.13.0 or later for the Meta XR Simulator on macOS |
| Unity OpenXR: Meta | **2.7.0** (`com.unity.xr.meta-openxr`) | Provides the "Meta Quest" feature group |
| XR Plug-in Management | **4.7.0** | |
| XR Interaction Toolkit | **3.7.0** | Sample imported: **XR Device Simulator** (3.7.0) |
| Meta XR Simulator | **207.1** (build 207.1.0.49.123), standalone app, Mac ARM | `/Applications/MetaXRSimulator.app`, notarized, signed by Meta Platforms (V9WTTPBFK9) |
| Gaussian Splatting | **2.0.0** (`org.nesnausk.gaussian-splatting`), tag `v2.0.0`, commit `0cc0bf8` | `https://github.com/aras-p/UnityGaussianSplatting.git?path=/package#v2.0.0` |

Transitive packages: AR Foundation 6.6.0, XR Composition Layers 2.6.1, XR Core Utils 2.6.0,
XR Legacy Input Helpers 2.1.13, Input System 1.20.1, Burst 1.8.31, Collections 2.7.1, Mathematics 1.3.3.
AR Foundation stays installed because Unity OpenXR: Meta 2.7.0 declares it as a dependency. Nothing in the
project uses it: the scene has no AR Foundation components, none are created at runtime, and no AR
subsystems start. Tooling package: `com.unity.pipeline` 1.0.1, which lets the `unity` CLI drive the Editor.

Android toolchain, all installed through Unity Hub as Editor modules:

| Tool | Version | Path (under `.../6000.3.28f1/PlaybackEngines/AndroidPlayer/`) |
|---|---|---|
| Android SDK | platforms 34, 35, 36, 37.0; build-tools 36.0.0 | `SDK/` |
| Android NDK | r27c (27.2.12479018) | `NDK/` |
| OpenJDK | Temurin 17.0.18+8 | `OpenJDK/` |
| Gradle | 9.3.1 (bundled) | `Tools/gradle/` |

Unity's External Tools preferences point to these Hub-installed copies.

## Stereo rendering mode: Multi-Pass

Both XR targets, **Android** and **Standalone (macOS)**, use the OpenXR **Multi-Pass** render mode.

Why: the splat plugin (2.0.0) does not support Single Pass Instanced (SPI). Its documentation says *"For XR, use
OpenXR's **Multi-Pass** render mode!"* Its composite pass (`Shaders/Resources/GaussianComposite.shader`) isn't
stereo-instancing aware. It reads a plain `Texture2D`, has no instance or eye-index setup, and doesn't write the
render-target array slice. Under SPI the shader fails to compile (`cannot assign to variable
'unity_StereoEyeIndex'`) and the splat is invisible in both eyes. This was verified in the Meta XR Simulator;
see `Screenshots/sim_spi_*.png`. Cost of Multi-Pass: the scene is drawn once per eye, so the splats are drawn
twice and CPU/GPU load is higher than with SPI.

## Project configuration

**Platform:** Android. ARM64 only, IL2CPP, graphics APIs **Vulkan only** (OpenGLES3 removed, auto
graphics off), texture compression **ASTC**, output **APK** (not AAB). Minimum API is **32 (Android 12L)**.
Validation first required 32 for the Meta Quest Camera feature. That feature is now disabled, but 32 was kept,
and Quest 2 supports it. Target API is Auto (36 in this build). App ID: `com.DefaultCompany.QuestSplatFoundation`.

**XR Plug-in Management:** the OpenXR loader is enabled for Android and Standalone, with "Initialize XR on Startup" on.

Enabled OpenXR features, **Android**, with the "Meta Quest" feature group on:
- Meta Quest Support. Target devices include Quest 2.
- Oculus Touch Controller Profile.
- Composition Layers Support. The feature group requires it, so it can't be disabled.
- Meta Quest: Display Utilities, for the refresh-rate API. It isn't a mixed-reality feature and adds no permissions.
- `OpenXRLifeCycleFeature`, a hidden internal feature managed by the Meta package.

**Mixed-reality features disabled on Android** (VR-only app). They were all on by default when the Meta Quest group was enabled:

| Feature | Android manifest entries it added (now gone) |
|---|---|
| Meta Quest: Camera (Passthrough) | `uses-feature com.oculus.feature.PASSTHROUGH` |
| Meta Quest: Session | (AR session; required by the other AR features) |
| Meta Quest: Planes | `com.oculus.permission.USE_SCENE` |
| Meta Quest: Bounding Boxes | `com.oculus.permission.USE_SCENE` |
| Meta Quest: Meshing | `com.oculus.permission.USE_SCENE` |
| Meta Quest: Occlusion | (depth / environment occlusion) |
| Meta Quest: Raycasts | (none listed) |
| Meta Quest: Anchors | `com.oculus.permission.USE_ANCHOR_API`, `com.oculus.permission.IMPORT_EXPORT_IOT_MAP_DATA` |
| Meta Quest: Colocation Discovery | `com.oculus.permission.USE_COLOCATION_DISCOVERY_API` |
| Meta Quest: Boundary Visibility | `com.oculus.permission.BOUNDARY_VISIBILITY` |

The project has no custom `AndroidManifest.xml`. These entries were injected by the features at build time, so
disabling the features removed them. Permissions left in the built APK:
- `org.khronos.openxr.permission.OPENXR` and `OPENXR_SYSTEM`, which OpenXR requires.
- `android.permission.INTERNET`, a Unity default and not mixed-reality related. Meta Quest Support has a "Force Remove Internet Permission" option if you want it gone.
- An app-private `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` added by AndroidX.

`libUnityARFoundationMeta.so` (about 0.8 MB) is still packaged, because it ships with the Meta package. It is inactive.

**Standalone (macOS, used for Editor Play mode):** Oculus Touch Controller Profile and Composition Layers
Support. No mixed-reality features are enabled.

**URP:** `GaussianSplatURPFeature` is added to `Mobile_Renderer` (used on Android) and `PC_Renderer`.
MSAA is off on both URP assets, which the splat plugin requires. Render Graph compatibility mode is off.
The Screen Space Ambient Occlusion (SSAO) feature was removed from `PC_Renderer`. Both renderers now have the same
feature list, so the Mac preview matches the Quest build.
The Editor's current quality level is set to **Mobile**, so Play mode uses the same URP asset as the Quest build.

**Scene:** `Assets/Scenes/SplatTest.unity` is the only scene in the build. It contains:
- `XR Origin (VR)`, created with XRI's GameObject > XR > XR Origin (VR): XROrigin, Camera Offset, Main Camera with TrackedPoseDriver, and InputActionManager.
- `TestSplat` at (0, 0, 2), a `GaussianSplatRenderer` with source path `Splats/test_sphere_60k.ply`.

**Sample splat:** `Assets/StreamingAssets/Splats/test_sphere_60k.ply` has **60,000 splats** in the standard
3DGS binary PLY layout. It is a **synthetic** test object made by `Tools/make_test_splat.py`: a rainbow
sphere, red/green/blue +X/+Y/+Z axis bars, and a grey ground ring. It is deterministic and has no license
encumbrance. To swap in a real capture, drop a `.ply` into `Assets/StreamingAssets/` and change `m_SourcePath`.

## Using the Meta XR Simulator (Mac)

The deprecated `com.meta.xr.simulator` package is **not** used. The standalone app is driven through
Unity's OpenXR runtime selector:

1. Open **Project Settings > XR Plug-in Management > OpenXR** (Standalone tab).
2. Set **Play Mode OpenXR Runtime** to **Other…** and pick
   `/Applications/MetaXRSimulator.app/Contents/Resources/MetaXRSimulator/meta_openxr_simulator.json`.
3. Press Play. The simulator launches by itself.

Unity keeps this choice **for the current Editor session only**, so repeat it after each restart. For a
persistent setting, use the "XR Simulator runtime" toggle in the simulator app, which sets the
system-wide OpenXR active runtime. Unity's built-in "Meta XR Simulator" entry in that dropdown stays
"not detected" because it looks for the deprecated package.

The simulator emulates a Meta Quest 3 by default. To match the target hardware, change **Device** to
Quest 2 in the simulator window.

If you update the OpenXR package while the Editor is open, restart the Editor before using the simulator again.

## Status (Multi-Pass)

| Check | Result |
|---|---|
| Packages resolve, scripts compile | ✅ |
| OpenXR project validation | ✅ 0 issues on Android and Standalone, now that SSAO is removed from `PC_Renderer` |
| Simulator connects in Play mode | ✅ `Meta XR Simulator 207.1.0` runtime, Metal, Multi-Pass (2 render passes), 1344×1408 per eye, about 70 fps |
| Splat visible in both eyes | ✅ Visible in both eyes with correct parallax (`Screenshots/sim_multipass_botheyes.png`, `sim_multipass_pose3.png`) |
| No flicker | ✅ Two frames at each of 3 head poses are pixel-identical (max difference 0) |
| Console | ✅ 0 errors, 0 warnings during Play mode |
| No AR activity | ✅ No AR Foundation components in the scene or at runtime. Only the XR Display and XR Input subsystems run. |
| Android build | ✅ `Builds/Android/QuestSplatFoundation.apk`, **65,353,592 bytes (about 62.3 MiB)**, from a clean build. arm64-v8a, minSdk 32, Vulkan, debug-signed. Contains the `.ply`. **0 errors** and no splat-shader messages. |

That APK build logged one warning, *"Using the Screen Space Ambient Occlusion render feature…"*. It came from
the OpenXR Meta Quest validator, which scans **every** URP asset in Quality Settings. SSAO has since been removed
from `PC_Renderer`, and validation now reports 0 issues. The APK has not been rebuilt since that change. The change
doesn't affect the Android build, which uses `Mobile_Renderer`.

## Known open questions

**(a) Quest 2 hardware is not verified yet.** Everything above was checked in the Meta XR Simulator on macOS
(Metal) and by building the APK. On-device Vulkan rendering, performance and comfort are untested. The splat
plugin's README says some Android GPUs don't work, and it lists Quest 3 and Quest Pro, but not Quest 2, as
reported working. First on-device checks:
- the splat renders in both eyes;
- the frame rate holds at 72 Hz with Multi-Pass;
- there are no Vulkan validation or shader errors in `adb logcat`.

**(b) Single Pass Instanced is not supported by the splat plugin (2.0.0).** That's why the project uses Multi-Pass.
If Multi-Pass performance falls short on Quest 2, the fallback is the ninjamode fork,
[ninjamode/Unity-VR-Gaussian-Splatting](https://github.com/ninjamode/Unity-VR-Gaussian-Splatting).
Its description is "VR-capable version of Gaussian Splatting for Unity". It is MIT-licensed and was last updated
2026-11-17. Before switching, check its SPI support, its Unity 6.3/URP compatibility, and its Quest performance. It
is a separate codebase, not a drop-in package version bump.

## Paths

- Project: `/Users/sid/UnityProjects/QuestSplatFoundation`. It isn't stored under `~/Desktop/AR:VR project`
  because Unity rejects project paths that contain `:`, and Gradle doesn't handle colons or spaces in paths. That
  folder contains a symlink to this project.
- Evidence screenshots: `Screenshots/`
  - `editmode_gameview.png`
  - `sim_multipass_botheyes.png`
  - `sim_multipass_pose3.png`
  - `sim_multipass_botheyes_nossao.png`: after removing SSAO
  - `sim_spi_botheyes_near.png` and `sim_window_spi.png`: the earlier SPI failure, kept for reference
- APK: `Builds/Android/QuestSplatFoundation.apk`. The `*_BurstDebugInformation_DoNotShip` folder next to it is a build by-product.
