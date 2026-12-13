#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using BreakpointVR;

namespace BreakpointVR.EditorTools
{
    public static class QuestBuildSetup
    {
        private const string ScenePath = "Assets/Scenes/BreakpointArena.unity";
        private const string PackageId = "com.breakpoint.physics";
        private const string XrSettingsPath = "Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset";

        [MenuItem("Breakpoint/Create Quest Scene + Prepare Android")]
        public static void CreateSceneAndPrepare()
        {
            CreateSceneAndPrepareInternal(true);
        }

        // Unity Build Automation calls this method from Advanced Settings > Pre-export Method.
        // It creates the procedural arena scene and configures Android/OpenXR before the cloud build.
        public static void PreExport()
        {
            Debug.Log("[PHYSICS: BREAKPOINT] Preparing the Quest 3 Android/OpenXR build...");
            CreateSceneAndPrepareInternal(false);
            Debug.Log("[PHYSICS: BREAKPOINT] Cloud build preparation completed.");
        }

        private static void CreateSceneAndPrepareInternal(bool showDialog)
        {
            Directory.CreateDirectory("Assets/Scenes");

            // The original project intentionally creates its only game scene from code.
            // Create it if missing; retain the existing scene on later cloud builds.
            if (!File.Exists(ScenePath))
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject bootstrap = new GameObject("PHYSICS BREAKPOINT - Game Bootstrap");
                bootstrap.AddComponent<BreakpointGame>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PrepareAndroidSettings();
            ConfigureOpenXRForQuest();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (showDialog)
            {
                EditorUtility.DisplayDialog("Breakpoint Quest Setup",
                    "Created/verified the arena scene and prepared Android + OpenXR for Quest.\n\nFor cloud builds, set this method as the Unity Build Automation Pre-export Method:\nBreakpointVR.EditorTools.QuestBuildSetup.PreExport", "OK");
            }
        }

        [MenuItem("Breakpoint/Prepare Android Player Settings")]
        public static void PrepareAndroidSettings()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            PlayerSettings.productName = "PHYSICS: BREAKPOINT";
            PlayerSettings.companyName = "Breakpoint VR";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.MTRendering = true;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.ScriptOnly);
            PlayerSettings.SetStackTraceLogType(LogType.Warning, StackTraceLogType.ScriptOnly);
            PlayerSettings.SetStackTraceLogType(LogType.Error, StackTraceLogType.ScriptOnly);
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            // Quest 3 supports Vulkan; using it avoids a GLES-only fallback on the headset.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        }

        private static XRGeneralSettingsPerBuildTarget GetOrCreateXrSettingsContainer()
        {
            MethodInfo getOrCreate = typeof(XRGeneralSettingsPerBuildTarget).GetMethod(
                "GetOrCreate", BindingFlags.Static | BindingFlags.NonPublic);
            if (getOrCreate != null)
            {
                var result = getOrCreate.Invoke(null, null) as XRGeneralSettingsPerBuildTarget;
                if (result != null) return result;
            }

            // Fallback for XR Management versions where the internal helper is unavailable.
            XRGeneralSettingsPerBuildTarget container = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(XrSettingsPath);
            if (container == null)
            {
                Directory.CreateDirectory("Assets/XR/Settings");
                container = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(container, XrSettingsPath);
            }

            FieldInfo keyField = typeof(XRGeneralSettings).GetField("k_SettingsKey", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (keyField == null)
                throw new BuildFailedException("Could not locate the XR Management settings key. Please check the XR Plug-in Management package version.");
            string key = keyField.GetValue(null) as string;
            EditorBuildSettings.AddConfigObject(key, container, true);
            return container;
        }

        private static void ConfigureOpenXRForQuest()
        {
            XRGeneralSettingsPerBuildTarget container = GetOrCreateXrSettingsContainer();
            if (!container.HasSettingsForBuildTarget(BuildTargetGroup.Android))
                container.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            if (!container.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
                container.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);

            XRGeneralSettings general = container.SettingsForBuildTarget(BuildTargetGroup.Android);
            XRManagerSettings manager = container.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            if (general == null || manager == null)
                throw new BuildFailedException("Could not create Android XR Management settings.");

            // InitManagerOnStart is exposed as a read-only property by XR Management;
            // update its serialized backing field so XR initializes automatically in the Player.
            FieldInfo initField = typeof(XRGeneralSettings).GetField(
                "m_InitManagerOnStart", BindingFlags.Instance | BindingFlags.NonPublic);
            if (initField != null)
                initField.SetValue(general, true);
            else
            {
                SerializedObject serializedGeneral = new SerializedObject(general);
                SerializedProperty initProperty = serializedGeneral.FindProperty("m_InitManagerOnStart");
                if (initProperty == null)
                    throw new BuildFailedException("Could not enable XR Manager initialization on startup.");
                initProperty.boolValue = true;
                serializedGeneral.ApplyModifiedPropertiesWithoutUndo();
            }

            manager.automaticLoading = true;
            manager.automaticRunning = true;

            bool loaderAssigned = XRPackageMetadataStore.AssignLoader(
                manager, typeof(OpenXRLoader).FullName, BuildTargetGroup.Android);
            if (!loaderAssigned)
                throw new BuildFailedException("Unity could not assign the OpenXR loader for Android.");

            OpenXRSettings openXrSettings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (openXrSettings == null)
                throw new BuildFailedException("OpenXR settings were not created. Check that com.unity.xr.openxr is installed.");

            OculusTouchControllerProfile touchProfile = openXrSettings.GetFeature<OculusTouchControllerProfile>();
            if (touchProfile == null)
                throw new BuildFailedException("The Oculus Touch Controller Profile is missing from OpenXR settings.");

            touchProfile.enabled = true;
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(container);
            EditorUtility.SetDirty(openXrSettings);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Breakpoint/Build Quest APK")]
        public static void BuildQuestApk()
        {
            CreateSceneAndPrepareInternal(false);
            if (!Directory.Exists("Build")) Directory.CreateDirectory("Build");
            System.Collections.Generic.List<string> scenePaths = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                if (scene.enabled) scenePaths.Add(scene.path);
            string[] scenes = scenePaths.ToArray();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("No Scene", "Run Breakpoint > Create Quest Scene + Prepare Android first.", "OK");
                return;
            }
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = "Build/BreakpointQuest.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
                EditorUtility.DisplayDialog("Quest APK Built", "APK created at Build/BreakpointQuest.apk\n\nInstall it with a Quest-compatible sideloading method.", "OK");
            else
                EditorUtility.DisplayDialog("Build Failed", "Unity did not complete the Android build. Check the Console and confirm Android Build Support and OpenXR are installed/enabled.", "OK");
        }
    }
}
#endif
