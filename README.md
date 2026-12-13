# PHYSICS: BREAKPOINT — Meta Quest 3 Unity Project

A self-contained Unity source project for a standalone Android/OpenXR VR arena prototype. The world, weapons, enemies, decals, and destructible cover are created from Unity primitives at runtime. No paid assets or external art files are required.

## What is included

- Native OpenXR VR camera and tracked left/right controller poses.
- Spring-driven physical hands with collision, grip-to-grab, and throw/release velocity.
- Two physical, grabbable BP-9 pistols with hitscan fire, recoil, ammo counters, and reload.
- Three physical ragdoll enemies with connected rigidbody body parts, pursuit, damage, detachable joints, and hit reactions.
- Procedural blood impact marks with a fixed 56-decal reuse pool.
- Two breakable cover walls made from a fixed pool of chunks. Chunks receive impulses, settle, and reset after 16 seconds.
- Grabbable physics crates, arena, training board, and a simple physical combat loop.
- Android ARM64 / IL2CPP settings and an editor APK build command.

This is a playable vertical-slice prototype, not a complete BONELAB-sized campaign or a verified final release. It intentionally limits the number of enemies, rigidbodies, decals, and breakable chunks to keep the standalone headset workload controlled.

## Required tools

Use a PC or Mac with:

1. **Unity 6.0 (6000.0.x)** with Android Build Support, Android SDK & NDK Tools, and OpenJDK installed through Unity Hub.
2. An internet connection the first time Unity resolves the OpenXR packages.
3. A Meta Quest 3, a USB data cable, and Developer Mode enabled on the headset.

The ZIP is the editable Unity project source. It is **not** a precompiled APK. Unity must compile the project to produce the installable `.apk`.

## First-time setup

1. Extract the ZIP.
2. In Unity Hub, choose **Add > Add project from disk** and select the extracted `BreakpointQuest` folder.
3. Open the project with Unity 6.0. Let Package Manager finish resolving `XR Plug-in Management` and `OpenXR`.
4. Open **Edit > Project Settings > XR Plug-in Management**. Install XR Plug-in Management if Unity prompts you.
5. In the **Android** tab, enable **OpenXR**.
6. Open **Project Settings > XR Plug-in Management > OpenXR** (Android tab). Enable the **Oculus Touch Controller Profile** under Interaction Profiles. Enable the **Meta Quest Support** feature group if it is available in the installed OpenXR package.
7. For the Meta Quest Support / OpenXR rendering options, select **Multi-View**. Use Vulkan if supported by the installed Unity/OpenXR setup; otherwise test the default Android graphics API before changing it.
8. In the Unity menu, run **Breakpoint > Create Quest Scene + Prepare Android**. This creates the arena scene and Android player settings.
9. Open **File > Build Settings**, confirm Android is selected, and make sure `BreakpointArena` is enabled in Scenes In Build.
10. Connect the Quest 3 with Developer Mode enabled. Accept the USB debugging prompt inside the headset.
11. Use **Breakpoint > Build Quest APK**. The APK is written to `Build/BreakpointQuest.apk`.
12. Install the APK using Meta Quest Developer Hub, or use `adb install -r Build/BreakpointQuest.apk` from a computer with Android platform-tools installed.

Unity and Meta update their XR settings periodically. The specific package versions are declared in `Packages/manifest.json`; if Unity offers a compatible patch update, allow the package resolver to use the compatible version.

## Controls

| Input | Action |
|---|---|
| Left thumbstick | Smooth movement |
| Right thumbstick left/right | 45-degree snap turn |
| Grip (either hand) | Grab / hold / release physics objects, guns, and ragdoll body sections |
| Trigger (holding a pistol) | Fire |
| A (right controller) / X (left controller) | Reload held pistol |
| Physical hand contact | Push objects and punch NPC body parts (punches can add impact marks) |

The training board in the arena repeats the controls.

## Performance design

The simulation uses a 72 Hz fixed physics step, low-cost built-in materials, no real-time shadows, short view distance, limited ragdoll count, a fixed decal pool, and reusable destructible chunks. In VR, the headset/OpenXR runtime controls display pacing; the code's `Application.targetFrameRate` value does not force the headset to 72 Hz. Destruction is local to the impact area; it does not create unlimited debris.

**72 FPS is a target, not a guarantee.** The actual frame rate must be profiled on a Quest 3 after building. Heat, battery state, headset OS, Unity/OpenXR package versions, and runtime physics/rendering behavior all affect sustained frame time. If performance dips, reduce enemy count, reduce the two barricades' chunk count, or simplify NPC body parts before adding visual effects.

## Notes / known prototype limits

- The enemies use simple physical pursuit and joint constraints, not full animation-driven locomotion or advanced AI.
- Guns use hitscan projectiles rather than simulated bullet rigidbodies.
- The blood marks are small pooled transparent meshes, not high-cost full-screen gore effects.
- The current arena is one compact test level. It does not include a save system, campaign, menus, multiplayer, or audio content.
- The project source has not been built or frame-time tested on a physical Quest 3 in this environment.
