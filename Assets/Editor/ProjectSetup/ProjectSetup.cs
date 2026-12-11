using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

/// <summary>
/// Configuracion reproducible del proyecto para OpenXR (Quest standalone + PC VR + modo escritorio) y builds.
///
/// Menu: LabVR > ...   |   Terminal (batchmode):
///   Unity -batchmode -quit -projectPath . -executeMethod ProjectSetup.ConfigureAll
///   Unity -batchmode -quit -projectPath . -buildTarget Android  -executeMethod ProjectSetup.BuildAndroid
///   Unity -batchmode -quit -projectPath . -buildTarget Win64    -executeMethod ProjectSetup.BuildWindows
/// </summary>
public static class ProjectSetup
{
    const string OpenXRLoaderType = "UnityEngine.XR.OpenXR.OpenXRLoader";
    const string AndroidPackageId = "com.LabVRFime.EnergiaCinetica";
    const string Version = "1.0.0";
    const int AndroidVersionCode = 1;

    static readonly string[] PcProfiles =
    {
        "OculusTouchControllerProfile",          // Quest 2 via Link / Air Link / Steam Link
        "MetaQuestTouchPlusControllerProfile",   // Quest 3 / 3S
        "MetaQuestTouchProControllerProfile",
        "MicrosoftMotionControllerProfile",      // Acer WMR (SteamVR + Oasis)
        "ValveIndexControllerProfile",
        "HTCViveControllerProfile",
        "KHRSimpleControllerProfile",            // respaldo generico
    };

    static readonly string[] AndroidFeatures =
    {
        "MetaQuestFeature",
        "OculusTouchControllerProfile",
        "MetaQuestTouchPlusControllerProfile",
        "MetaQuestTouchProControllerProfile",
    };

    static readonly string[] ObsoleteOculusAssets =
    {
        "Assets/VR - Config/XR/Loaders/OculusLoader.asset",
        "Assets/VR - Config/XR/Settings/OculusSettings.asset",
    };

    // ---------------- Configuracion ----------------

    [MenuItem("LabVR/1. Configurar OpenXR y Player Settings")]
    public static void ConfigureAll()
    {
        RemoveOculusLeftovers();
        ConfigureLoaders(BuildTargetGroup.Standalone, initOnStart: false); // PlatformModeBootstrap decide VR / escritorio
        ConfigureLoaders(BuildTargetGroup.Android, initOnStart: true);
        ConfigureOpenXR(BuildTargetGroup.Standalone, PcProfiles);
        ConfigureOpenXR(BuildTargetGroup.Android, AndroidFeatures);
        EnableAllQuestDevices();
        ConfigurePlayer();
        AssetDatabase.SaveAssets();
        ReportValidation(BuildTargetGroup.Standalone);
        ReportValidation(BuildTargetGroup.Android);
        Debug.Log("[ProjectSetup] Configuracion terminada.");
    }

    static void RemoveOculusLeftovers()
    {
        EditorBuildSettings.RemoveConfigObject("Unity.XR.Oculus.Settings");

        foreach (var path in ObsoleteOculusAssets)
            if (AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(path))
            {
                AssetDatabase.DeleteAsset(path);
                Debug.Log($"[ProjectSetup] Eliminado {path}");
            }

        var preloaded = PlayerSettings.GetPreloadedAssets().Where(a => a != null).ToArray();
        PlayerSettings.SetPreloadedAssets(preloaded);
    }

    static void ConfigureLoaders(BuildTargetGroup group, bool initOnStart)
    {
        XRGeneralSettings general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
        if (general == null)
            throw new Exception($"No hay XRGeneralSettings para {group}. Abre Project Settings > XR Plug-in Management una vez.");

        general.InitManagerOnStart = initOnStart;

        XRManagerSettings manager = general.Manager;
        // Limpiar loaders (incluye referencias rotas al OculusLoader ya desinstalado).
        var so = new SerializedObject(manager);
        so.FindProperty("m_Loaders").ClearArray();
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!XRPackageMetadataStore.AssignLoader(manager, OpenXRLoaderType, group))
            throw new Exception($"No se pudo asignar OpenXRLoader a {group}.");

        EditorUtility.SetDirty(manager);
        EditorUtility.SetDirty(general);
        Debug.Log($"[ProjectSetup] {group}: loader = OpenXR, InitManagerOnStart = {initOnStart}");
    }

    static void ConfigureOpenXR(BuildTargetGroup group, string[] featureTypeNames)
    {
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
        if (settings == null)
            throw new Exception($"No hay OpenXRSettings para {group}.");

        settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;

        // Las features se crean de forma diferida; forzar que existan antes de activarlas.
        FeatureHelpers.RefreshFeatures(group);

        var wanted = new HashSet<string>(featureTypeNames);
        foreach (OpenXRFeature feature in settings.GetFeatures())
        {
            string typeName = feature.GetType().Name;
            if (wanted.Remove(typeName))
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }
        }

        foreach (var missing in wanted)
            Debug.LogWarning($"[ProjectSetup] {group}: la feature {missing} no existe en esta version de OpenXR (se omite).");

        EditorUtility.SetDirty(settings);
        Debug.Log($"[ProjectSetup] {group}: features = " +
                  string.Join(", ", settings.GetFeatures().Where(f => f.enabled).Select(f => f.GetType().Name)));
    }

    static void EnableAllQuestDevices()
    {
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        var quest = settings.GetFeatures().FirstOrDefault(f => f.GetType().Name == "MetaQuestFeature");
        if (quest == null)
        {
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            quest = settings.GetFeatures().FirstOrDefault(f => f.GetType().Name == "MetaQuestFeature");
            if (quest == null) return;
        }

        var so = new SerializedObject(quest);
        var devices = so.FindProperty("targetDevices");
        if (devices == null || !devices.isArray) return;

        var names = new List<string>();
        for (int i = 0; i < devices.arraySize; i++)
        {
            var d = devices.GetArrayElementAtIndex(i);
            var enabled = d.FindPropertyRelative("enabled");
            if (enabled != null) enabled.boolValue = true;
            var visible = d.FindPropertyRelative("visibleName");
            if (visible != null) names.Add(visible.stringValue);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[ProjectSetup] Meta Quest target devices: " + string.Join(", ", names));
    }

    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "LabVR FIME";
        PlayerSettings.productName = "Energia Cinetica";
        PlayerSettings.bundleVersion = Version;
        PlayerSettings.runInBackground = true;

        // Android / Quest
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidPackageId);
        PlayerSettings.Android.bundleVersionCode = AndroidVersionCode;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan } /* OpenXR no soporta Gamma + OpenGLES */);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

        // Windows
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);

        Debug.Log("[ProjectSetup] Player Settings configurados.");
    }

    static void ReportValidation(BuildTargetGroup group)
    {
        var issues = new List<OpenXRFeature.ValidationRule>();
        OpenXRProjectValidation.GetCurrentValidationIssues(issues, group);
        foreach (var issue in issues)
        {
            string msg = $"[ProjectSetup] Validacion {group}: {issue.message}";
            if (issue.error) Debug.LogError(msg); else Debug.LogWarning(msg);
        }
        if (issues.Count == 0)
            Debug.Log($"[ProjectSetup] Validacion {group}: sin problemas.");
    }

    // ---------------- Builds ----------------

    [MenuItem("LabVR/2. Build Android (Quest APK)")]
    public static void BuildAndroid()
    {
        Build(BuildTarget.Android, BuildTargetGroup.Android, "Builds/Android/EnergiaCinetica.apk");
    }

    [MenuItem("LabVR/3. Build Windows (VR + teclado)")]
    public static void BuildWindows()
    {
        const string exe = "Builds/Windows/EnergiaCinetica.exe";
        Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, exe);
        WriteLaunchers(Path.GetDirectoryName(exe));
    }

    static void Build(BuildTarget target, BuildTargetGroup group, string path)
    {
        if (EditorUserBuildSettings.activeBuildTarget != target)
            EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = path,
            target = target,
            targetGroup = group,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        Debug.Log($"[ProjectSetup] Build {target}: {summary.result}, {summary.totalSize / (1024 * 1024)} MB, " +
                  $"{summary.totalErrors} errores, {summary.totalWarnings} advertencias -> {path}");

        if (summary.result != BuildResult.Succeeded && Application.isBatchMode)
            EditorApplication.Exit(1);
    }

    static void WriteLaunchers(string dir)
    {
        File.WriteAllText(Path.Combine(dir, "Iniciar - Teclado y mouse.bat"),
            "@echo off\r\nstart \"\" \"%~dp0EnergiaCinetica.exe\" -teclado\r\n");
        File.WriteAllText(Path.Combine(dir, "Iniciar - VR (SteamVR o Meta Link).bat"),
            "@echo off\r\nstart \"\" \"%~dp0EnergiaCinetica.exe\" -vr\r\n");
        File.WriteAllText(Path.Combine(dir, "LEEME.txt"),
            "Energia Cinetica " + Version + "\r\n\r\n" +
            "EnergiaCinetica.exe            Automatico: usa VR si hay visor, si no, teclado y mouse.\r\n" +
            "Iniciar - Teclado y mouse.bat  Fuerza modo escritorio.\r\n" +
            "Iniciar - VR (...).bat         Fuerza VR.\r\n\r\n" +
            "VR en PC: abre SteamVR (Acer WMR con Oasis) o Meta Quest Link ANTES de iniciar, y asegurate\r\n" +
            "de que ese programa sea el runtime OpenXR activo (SteamVR > Ajustes > OpenXR).\r\n");
    }
}
