# Environment versions

Versions used to build and verify the project on Windows.

| Component | Version |
| --- | --- |
| Windows | 10 Pro 22H2 (build 19045) |
| Unity Editor | 6000.3.25f1 LTS, Android Build Support |
| Android NDK / JDK (Unity) | r27c / OpenJDK 17.0.18 |
| PICO Unity SDK | `com.bytedance.pico.xr` 6.3.2 (Git tag `6.3.0`) |
| Unity OpenXR Plugin | 1.16.1 |
| XR Plug-in Management | 4.6.1 |
| XR Interaction Toolkit | 3.4.0 (PICO SDK dependency) |
| Input System | 1.20.1 |
| Universal RP | 17.3.0 |
| Unity Test Framework | 1.6.0 |
| PICO CLI | 1.0.1 |
| PICO Emulator | 6.3.1 (PICO OS 6 image 6.3.2, Android 16) |
| Emulator host GPU | Radeon RX 580 8 GB, Vulkan |

## Build settings

Android ARM64, IL2CPP, .NET Standard 2.1, Vulkan, URP, OpenXR loader with single-pass instanced stereo, minimum API 29, target API 35.

## Verified on this setup

| Check | Result |
| --- | --- |
| EditMode tests | 17 of 17 passed |
| APK | ARM64 IL2CPP build, 0 errors, runs in the emulator |
| Frame rate in the emulator | 60 FPS median at a 60 Hz target |
| Level 1 | Blocked lift, 90° turn, rail slide, clean lift and two resets with the controller ray |
| Levels 1 to 4 | Load and switch in order |

Not verified yet: thumbstick and left-controller input, the second eye (emulator captures show one view), and a physical headset.

## Rebuild

`ProjectSetup` and `GalleryBuilder` in `Assets/Editor` reproduce the settings, scene and APK in batch mode:

```
Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod LastCrate.EditorTools.GalleryBuilder.Scene
Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod LastCrate.EditorTools.GalleryBuilder.Apk
```

The APK is written to `Builds/LastCrate.apk`.

```
pico-cli emulator start
pico-cli app install Builds/LastCrate.apk
pico-cli app launch com.lastcrate.gallery
```
