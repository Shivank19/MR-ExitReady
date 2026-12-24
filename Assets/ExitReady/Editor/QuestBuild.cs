using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Meta.XR;
using Meta.XR.MRUtilityKit;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace ExitReady.Editor
{
    public static class QuestBuild
    {
        const string ScenePath = "Assets/Scenes/QuestStudy.unity";
        const string SettingsPath = "Assets/Settings/ExitReadyXRSettings.asset";
        const BuildTargetGroup Group = BuildTargetGroup.Android;

        [MenuItem("ExitReady/Configure Quest project")]
        public static void Configure()
        {
            ConfigureAndroid();
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) CreateScene();
            Debug.Log("ExitReady Quest scene and Android XR settings are ready.");
        }

        [MenuItem("ExitReady/Build Quest APK")]
        public static void Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                Debug.Log("Android selected. Run ExitReady > Build Quest APK after Unity finishes importing.");
                return;
            }
            Configure();
            bool clean = Environment.GetCommandLineArgs().Contains("-exitReadyClean");
            bool replayCheck = Environment.GetCommandLineArgs().Contains("-exitReadyReplay");
            bool compare = Environment.GetCommandLineArgs().Contains("-exitReadyCompare");
            bool assist = compare || Environment.GetCommandLineArgs().Contains("-exitReadyAssist");
            bool models = assist || Environment.GetCommandLineArgs().Contains("-exitReadyModels");
            if(models) OccupantMotion.Verify();
            bool guided = models || Environment.GetCommandLineArgs().Contains("-exitReadyGuided");
            bool auto = guided || Environment.GetCommandLineArgs().Contains("-exitReadyAuto");
            bool beam = auto || Environment.GetCommandLineArgs().Contains("-exitReadyBeam");
            bool core = beam || Environment.GetCommandLineArgs().Contains("-exitReadyCore");
            bool doors = core || Environment.GetCommandLineArgs().Contains("-exitReadyDoors");
            bool adaptive = doors || Environment.GetCommandLineArgs().Contains("-exitReadyAdaptive");
            bool local = adaptive || Environment.GetCommandLineArgs().Contains("-exitReadyLocal");
            bool drills = local || Environment.GetCommandLineArgs().Contains("-exitReadyDrills");
            if (drills) EvacuationStudy.CheckDrillInput();
            if (replayCheck || drills)
                typeof(StudyRun).Assembly.GetType("ExitReady.QuestReplay", true)
                    .GetMethod("CheckPlayback").Invoke(null, null);
            string output = compare ? "Builds/Quest/ExitReady-Compare.apk"
                : assist ? "Builds/Quest/ExitReady-Assist.apk"
                : models ? "Builds/Quest/ExitReady-Models.apk"
                : guided ? "Builds/Quest/ExitReady-Guided.apk"
                : auto ? "Builds/Quest/ExitReady-Auto.apk"
                : beam ? "Builds/Quest/ExitReady-Beam.apk"
                : core ? "Builds/Quest/ExitReady-Core.apk"
                : doors ? "Builds/Quest/ExitReady-Doors.apk"
                : adaptive ? "Builds/Quest/ExitReady-Adaptive.apk"
                : local ? "Builds/Quest/ExitReady-Local.apk"
                : drills ? "Builds/Quest/ExitReady-Drills.apk"
                : replayCheck ? "Builds/Quest/ExitReady-Replay.apk"
                : Environment.GetCommandLineArgs().Contains("-exitReadyTrapped")
                ? "Builds/Quest/ExitReady-Trapped.apk"
                : Environment.GetCommandLineArgs().Contains("-exitReadySpread")
                ? "Builds/Quest/ExitReady-Spread.apk"
                : Environment.GetCommandLineArgs().Contains("-exitReadySmoke")
                ? "Builds/Quest/ExitReady-Smoke.apk"
                : Environment.GetCommandLineArgs().Contains("-exitReadyVisuals")
                ? "Builds/Quest/ExitReady-Visuals.apk"
                : clean ? "Builds/Quest/ExitReady-Particles.apk" : "Builds/Quest/ExitReady.apk";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] {ScenePath}, locationPathName = output, target = BuildTarget.Android,
                options = clean ? BuildOptions.CleanBuildCache : BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"ExitReady APK build {report.summary.result}.");
            VerifyMetaBootConfig(output);
            Debug.Log($"ExitReady APK built at {Path.GetFullPath(output)}.");
        }

        internal static void VerifyMetaBootConfig(string apkPath)
        {
            using var archive = new ZipArchive(File.OpenRead(apkPath));
            var config = archive.GetEntry("assets/bin/Data/boot.config");
            if (config != null)
            {
                using var reader = new StreamReader(config.Open());
                while (reader.ReadLine() is { } line)
                    if (line == "xr-meta-enabled=1") return;
            }
            throw new BuildFailedException("The Quest APK was packaged with Meta XR disabled.");
        }

        static void ConfigureAndroid()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,
                    out XRGeneralSettingsPerBuildTarget xr))
            {
                xr = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(SettingsPath);
                if (!xr)
                {
                    xr = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(xr, SettingsPath);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, xr, true);
            }
            if (!xr.HasSettingsForBuildTarget(Group)) xr.CreateDefaultSettingsForBuildTarget(Group);
            if (!xr.HasManagerSettingsForBuildTarget(Group)) xr.CreateDefaultManagerSettingsForBuildTarget(Group);
            var settings = xr.SettingsForBuildTarget(Group);
            settings.InitManagerOnStart = true;
            if (!settings.Manager.activeLoaders.Any(loader => loader is OpenXRLoader) &&
                !XRPackageMetadataStore.AssignLoader(settings.Manager, typeof(OpenXRLoader).FullName, Group))
                throw new BuildFailedException("Could not assign the Android OpenXR loader.");
            EditorUtility.SetDirty(xr);
            EditorUtility.SetDirty(settings);

            FeatureHelpers.RefreshFeatures(Group);
            var openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(Group);
            if (!openXR) throw new BuildFailedException("Android OpenXR settings were not created.");
            var required = new[] {MetaQuestFeature.featureId, MetaXRFeature.featureId,
                OculusTouchControllerProfile.featureId, MetaQuestTouchPlusControllerProfile.featureId};
            var features = FeatureHelpers.GetFeaturesWithIdsForBuildTarget(Group, required);
            if (features.Length != required.Length)
                throw new BuildFailedException("One or more Quest OpenXR features are unavailable.");
            foreach (var feature in features)
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }
            openXR.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(openXR);

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "edu.csci5629.exitready");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] {GraphicsDeviceType.Vulkan});
            var meta = OVRProjectConfig.CachedProjectConfig;
            meta.sceneSupport = OVRProjectConfig.FeatureSupport.Required;
            meta.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Required;
            OVRProjectConfig.CommitProjectConfig(meta);
            AssetDatabase.SaveAssets();
        }

        static void CreateScene()
        {
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(previous.path) && previous.isDirty &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new BuildFailedException("Save the open scene before creating the Quest study scene.");
            previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            bool additive = !string.IsNullOrEmpty(previous.path);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                additive ? NewSceneMode.Additive : NewSceneMode.Single);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            try
            {
                var rig = AddPrefab<OVRCameraRig>("Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab");
                var manager = rig.GetComponent<OVRManager>();
                manager.isInsightPassthroughEnabled = true;
                var managerProperties = new SerializedObject(manager);
                managerProperties.FindProperty("requestScenePermissionOnStartup").boolValue = true;
                managerProperties.ApplyModifiedPropertiesWithoutUndo();

                new GameObject("Quest passthrough", typeof(OVRPassthroughLayer));
                var scan = AddPrefab<MRUK>("Packages/com.meta.xr.mrutilitykit/Core/Tools/MRUK.prefab");
                scan.SceneSettings.LoadSceneOnStartup = false;
                scan.SceneSettings.DataSource = MRUK.SceneDataSource.Device;
                scan.EnableWorldLock = true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(scan);
                PrefabUtility.RecordPrefabInstancePropertyModifications(manager);

                var studyObject = new GameObject("ExitReady study", typeof(QuestStudyRig), typeof(EvacuationStudy));
                var bridge = studyObject.GetComponent<QuestStudyRig>();
                SetReferences(bridge, ("rig", rig), ("scan", scan));
                SetReferences(studyObject.GetComponent<EvacuationStudy>(), ("headset", bridge));
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("Could not save the ExitReady Quest scene.");
            }
            finally
            {
                if (additive)
                {
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        static T AddPrefab<T>(string path) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new BuildFailedException($"Required package prefab not found at {path}.");
            return ((GameObject)PrefabUtility.InstantiatePrefab(prefab)).GetComponent<T>();
        }

        static void SetReferences(UnityEngine.Object target, params (string property, UnityEngine.Object value)[] refs)
        {
            var serialized = new SerializedObject(target);
            foreach (var reference in refs)
                serialized.FindProperty(reference.property).objectReferenceValue = reference.value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    sealed class QuestMetaBootConfig : OpenXRFeatureBuildHooks
    {
        // OpenXR's SpaceWarp hook writes this same flag at order 2, even when SpaceWarp is off.
        public override int callbackOrder => 3;
        public override Type featureType => typeof(MetaXRFeature);

        protected override void OnProcessBootConfigExt(BuildReport report, BootConfigBuilder builder)
        {
            if (report.summary.platform == BuildTarget.Android)
                builder.SetBootConfigBoolean("xr-meta-enabled", true);
        }

        protected override void OnPreprocessBuildExt(BuildReport report) {}
        protected override void OnPostprocessBuildExt(BuildReport report) {}
        protected override void OnPostGenerateGradleAndroidProjectExt(string path) {}
    }
}
