using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace LastCrate.EditorTools
{
    /// <summary>Reproducible project configuration: Android, URP and PICO through Unity OpenXR.</summary>
    public static class ProjectSetup
    {
        // Only features the PICO OS 6 emulator supports; tracking and passthrough features stay off.
        static readonly string[] Features =
        {
            "com.unity.openxr.feature.pico",
            "com.unity.openxr.pico.features",
            "com.unity.openxr.feature.input.PICO4touch",
            "com.unity.openxr.feature.input.PICO4Ultratouch",
        };

        /// <summary>First pass: the define unlocks the PICO OpenXR code, so it must compile before Configure.</summary>
        public static void Player()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Last Crate";
            PlayerSettings.productName = "LAST CRATE";
            PlayerSettings.SetApplicationIdentifier(android, "com.lastcrate.gallery");
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(android, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetScriptingDefineSymbols(android, "ENABLE_PICO_OPENXR_SDK;PICO_SPATIALIZER");
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity; // required by the PICO SDK
            PlayerSettings.Android.optimizedFramePacing = false; // the XR runtime paces frames
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.runInBackground = true;
            UseInputSystem();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Second pass: render pipeline, OpenXR loader and PICO features.</summary>
        public static void Configure()
        {
            Pipeline();
            OpenXr();
            AssetDatabase.SaveAssets();
        }

        static void UseInputSystem()
        {
            var settings = new SerializedObject(
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            settings.FindProperty("activeInputHandler").intValue = 1;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Pipeline()
        {
            const string rendererPath = "Assets/Settings/GalleryRenderer.asset", assetPath = "Assets/Settings/GalleryURP.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (!asset)
            {
                Directory.CreateDirectory("Assets/Settings");
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
                asset = UniversalRenderPipelineAsset.Create(renderer);
                asset.msaaSampleCount = 4;
                asset.supportsHDR = false;
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            GraphicsSettings.defaultRenderPipeline = asset;
            for (int i = 0; i < QualitySettings.count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
        }

        static void OpenXr()
        {
            const BuildTargetGroup android = BuildTargetGroup.Android;
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget))
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasManagerSettingsForBuildTarget(android))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(android);
            if (!XRPackageMetadataStore.AssignLoader(perTarget.ManagerSettingsForBuildTarget(android), typeof(OpenXRLoader).FullName, android))
                throw new InvalidOperationException("OpenXR loader was not assigned");

            FeatureHelpers.RefreshFeatures(android);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(android);
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            foreach (var feature in settings.GetFeatures())
            {
                var info = (OpenXRFeatureAttribute)Attribute.GetCustomAttribute(feature.GetType(), typeof(OpenXRFeatureAttribute));
                feature.enabled = info != null && Features.Contains(info.FeatureId);
                EditorUtility.SetDirty(feature);
            }
            EditorUtility.SetDirty(settings);
            var on = settings.GetFeatures().Where(f => f.enabled).Select(f => f.GetType().Name).ToArray();
            if (on.Length != Features.Length)
                throw new InvalidOperationException("PICO features enabled: " + string.Join(", ", on));
            Debug.Log("PICO OpenXR features: " + string.Join(", ", on));
        }
    }
}
