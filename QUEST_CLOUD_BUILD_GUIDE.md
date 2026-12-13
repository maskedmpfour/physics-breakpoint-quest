# PHYSICS: BREAKPOINT — Quest-only cloud build guide

This project is source code, not an APK. The following workflow uses a browser on Quest 3 plus Unity Build Automation to compile it remotely. It does not require installing Unity Editor on the headset.

## What this prepared copy changes

- Uses Unity 6000.0.66f2, meeting Meta's currently documented Unity minimum for Quest development.
- Adds a Unity Build Automation pre-export method that creates the runtime arena scene (the original ZIP only created this scene by running an Editor menu item), configures Android ARM64, assigns the OpenXR loader, and enables the Oculus Touch Controller Profile.
- Keeps the gameplay scripts and the original project identity.

## Part 1 — Put the project in GitHub (browser workflow)

1. In Quest Browser, sign in to GitHub and create a new repository named `physics-breakpoint-quest`. For the simplest Build Automation connection, set it to **Public**. Do not upload passwords, access tokens, or private keys.
2. Upload this ZIP file to the new repository as a single file and commit it.
3. Open the repository's **Code** menu, choose **Create codespace on main**, and wait for the browser editor to open.
4. In the Codespaces terminal, run:

   ```bash
   unzip Physics_Breakpoint_Quest3_CloudReady.zip -d .
   git rm Physics_Breakpoint_Quest3_CloudReady.zip
   git add .
   git commit -m "Add Quest Unity project files"
   git push
   ```

   The repository root should then contain `Assets`, `Packages`, and `ProjectSettings` (not an extra nested project folder).

## Part 2 — Configure Unity Build Automation

1. In another Quest Browser tab, sign in to the Unity Dashboard and create/select a Unity project and organization.
2. Open **Development → Build Automation → Configurations** and connect the GitHub repository. Because this guide uses a public repository, Build Automation can read it without a GitHub token.
3. Create an **Android** build target with branch `main`, project subfolder path blank, and Unity version `6000.0.66f2` (or turn on Auto-detect Unity version).
4. Choose the **Windows 11 24H2** builder. Select Android SDK **36** if that option is shown for this Unity patch.
5. In Advanced Settings, set **Pre-export Method** to exactly:

   `BreakpointVR.EditorTools.QuestBuildSetup.PreExport`

6. Make sure **Build app bundles (.aab)** is OFF so the output is an `.apk`. Save the configuration and run a build.
7. When it succeeds, open the build result and download the APK artifact.

## Important cost and limitations notes

- Unity Build Automation uses the shared Unity DevOps free allowance, then may bill for build minutes, concurrency, and artifact storage. Check the organization usage allowance and set a spend limit/budget alert before running repeated builds.
- Unity currently lists Android builds as supported on Windows 11 24H2 builders and Build Automation supports Unity 6000.0 LTS. Builder availability and pricing can change.
- This project has not been compiled or tested on a physical Quest 3 here. A successful cloud compile is not a guarantee of correct runtime behavior or target frame rate.
- The cloud build makes the APK. Installing that APK from inside Quest without a PC is a separate sideloading step and depends on a Quest-compatible installer / developer workflow.
