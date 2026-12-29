using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;

/// <summary>
/// Builds the game for PC VR headsets on Windows (OpenXR: SteamVR, Meta Quest Link / Air Link, Windows Mixed Reality,
/// Pico Connect, Virtual Desktop...). Before building it sets up and checks everything the headset build needs:
/// <list type="bullet">
/// <item>the "PC VR (Windows)" build profile with only the Casino scene, product name "Kasyno VR";</item>
/// <item>XR Plug-in Management: OpenXR loader for Windows, XR started with the game;</item>
/// <item>OpenXR: Single Pass Instanced, the controller profiles of the common headsets, no mock runtime, and the
/// OpenXR project validation;</item>
/// <item>XR Interaction Toolkit: one XR Interaction Manager, the input actions enabled by the rig's Input Action
/// Manager, the "Teleport" interaction layer on every floor and teleport interactor, the interaction simulator
/// only in the editor (tag EditorOnly, and the XRI setting that creates it automatically limited to the editor);</item>
/// <item>the scene is optimised (<see cref="VrOptimizer"/>): light bulb meshes, fresh occlusion culling;</item>
/// <item>the tester console in the kitchen is part of every build; the test build is a development build.</item>
/// </list>
/// The build lands in Builds/PC VR/ (ignored by git). Problems are listed in the console; errors stop the build.
/// </summary>
public static class VRBuildTool
{
    const string ScenePath = "Assets/Scenes/Casino.unity";
    const string ProfileName = "PC VR (Windows)";
    const string ProfileFolder = "Assets/Settings/Build Profiles";
    const string OutputFolder = "Builds/PC VR";
    const string ExeName = "KasynoVR.exe";
    const string Product = "Kasyno VR";
    const string WindowsPlatformGuid = "4e3c793746204150860bf175a9a41a05";

    [MenuItem("Casino/Build/Sprawdź gotowość do buildu VR")]
    static void CheckOnly()
    {
        var report = new Report();
        Prepare(report, apply: false);
        report.Log("Sprawdzenie buildu VR");
    }

    [MenuItem("Casino/Build/Zbuduj grę na gogle (PC VR, Windows)")]
    static void BuildRelease() => Run(testBuild: false);

    [MenuItem("Casino/Build/Zbuduj wersję testową (development)")]
    static void BuildTest() => Run(testBuild: true);

    static void Run(bool testBuild)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Casino] Zakończ tryb Play przed buildem."); return; }
        var report = new Report();
        Prepare(report, apply: true);
        if (report.errors.Count > 0) { report.Log("Build przerwany"); return; }
        WithProfile(profile => Build(profile, testBuild, report));
    }

    // ---------------------------------------------------------------- setup and checks

    class Report
    {
        public readonly List<string> done = new List<string>(), warnings = new List<string>(), errors = new List<string>();
        public void Log(string title)
        {
            var sb = new StringBuilder("[Casino] " + title + ":\n");
            foreach (var s in done) sb.Append("  ✓ ").Append(s).Append('\n');
            foreach (var s in warnings) sb.Append("  ! ").Append(s).Append('\n');
            foreach (var s in errors) sb.Append("  ✗ ").Append(s).Append('\n');
            if (errors.Count > 0) Debug.LogError(sb.ToString()); else if (warnings.Count > 0) Debug.LogWarning(sb.ToString()); else Debug.Log(sb.ToString());
        }
    }

    static void Prepare(Report r, bool apply)
    {
        // Scene: the build reads the scene file, so it is opened and saved.
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!apply) { r.errors.Add("Otwarta scena to nie " + ScenePath); return; }
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            scene = EditorSceneManager.OpenScene(ScenePath);
        }

        Player(r, apply);
        XrManagement(r, apply);
        OpenXr(r, apply);
        InteractionToolkit(r, apply);

        if (apply && r.errors.Count == 0) { r.done.Add(VrOptimizer.Optimize()); EditorSceneManager.MarkSceneDirty(scene); }
        if (apply && scene.isDirty) { EditorSceneManager.SaveScene(scene); r.done.Add("scena zapisana"); }
    }

    static void Player(Report r, bool apply)
    {
        if (PlayerSettings.productName != Product || PlayerSettings.companyName != Product)
        {
            if (apply) { PlayerSettings.productName = Product; PlayerSettings.companyName = Product; r.done.Add("nazwa gry: " + Product); }
            else r.warnings.Add("nazwa produktu to \"" + PlayerSettings.productName + "\" (build ustawi \"" + Product + "\")");
        }
        if (apply)
        {
            PlayerSettings.runInBackground = true;      // the game keeps running when the desktop window loses focus
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; // the headset shows the game; the window is only a mirror
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
        }
        if (PlayerSettings.colorSpace != ColorSpace.Linear) r.warnings.Add("przestrzeń kolorów nie jest Linear");
        var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64);
        if (!apis.Contains(UnityEngine.Rendering.GraphicsDeviceType.Direct3D11) && !apis.Contains(UnityEngine.Rendering.GraphicsDeviceType.Direct3D12))
            r.errors.Add("OpenXR na Windows wymaga Direct3D 11 lub 12 w Graphics APIs");
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            r.errors.Add("brak modułu Windows Build Support");
    }

    static void XrManagement(Report r, bool apply)
    {
        var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (general == null || general.Manager == null) { r.errors.Add("XR Plug-in Management nie jest skonfigurowany dla Windows (Project Settings > XR Plug-in Management)"); return; }
        if (!general.Manager.activeLoaders.Any(l => l != null && l.GetType().Name == "OpenXRLoader"))
        {
            if (apply && XRPackageMetadataStore.AssignLoader(general.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Standalone))
                r.done.Add("włączony loader OpenXR");
            else r.errors.Add("loader OpenXR nie jest włączony dla Windows");
        }
        else r.done.Add("loader OpenXR dla Windows");
        if (!general.InitManagerOnStart)
        {
            if (apply) { general.InitManagerOnStart = true; EditorUtility.SetDirty(general); r.done.Add("XR startuje razem z grą"); }
            else r.errors.Add("\"Initialize XR on Startup\" jest wyłączone");
        }
    }

    // Controller profiles of the headsets people use with a PC.
    static readonly Type[] ControllerProfiles =
    {
        typeof(OculusTouchControllerProfile), typeof(MetaQuestTouchProControllerProfile), typeof(MetaQuestTouchPlusControllerProfile),
        typeof(ValveIndexControllerProfile), typeof(HTCViveControllerProfile), typeof(MicrosoftMotionControllerProfile),
        typeof(HPReverbG2ControllerProfile), typeof(KHRSimpleControllerProfile),
    };

    static void OpenXr(Report r, bool apply)
    {
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
        if (settings == null) { r.errors.Add("brak ustawień OpenXR dla Windows"); return; }
        if (settings.renderMode != OpenXRSettings.RenderMode.SinglePassInstanced)
        {
            if (apply) { settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced; r.done.Add("OpenXR: Single Pass Instanced"); }
            else r.warnings.Add("OpenXR nie renderuje w trybie Single Pass Instanced (wolniej)");
        }
        var enabled = new List<string>();
        foreach (var type in ControllerProfiles)
        {
            var feature = settings.GetFeature(type);
            if (feature == null) continue;
            if (!feature.enabled && apply) feature.enabled = true;
            if (feature.enabled) enabled.Add(feature.name.Replace(" Standalone", ""));
            else r.warnings.Add("profil kontrolera wyłączony: " + feature.name);
        }
        r.done.Add("profile kontrolerów: " + string.Join(", ", enabled));
        var mock = settings.GetFeatures().FirstOrDefault(f => f.GetType().Name == "MockRuntime");
        if (mock != null && mock.enabled)
        {
            if (apply) { mock.enabled = false; r.done.Add("wyłączony Mock Runtime"); } else r.errors.Add("włączony Mock Runtime (tylko do testów)");
        }
        EditorUtility.SetDirty(settings);

        var issues = new List<OpenXRFeature.ValidationRule>();
        UnityEditor.XR.OpenXR.OpenXRProjectValidation.GetCurrentValidationIssues(issues, BuildTargetGroup.Standalone);
        foreach (var issue in issues)
        {
            if (issue.fixIt != null && issue.fixItAutomatic && apply) { issue.fixIt(); r.done.Add("OpenXR naprawione: " + issue.message); continue; }
            (issue.error ? r.errors : r.warnings).Add("OpenXR: " + issue.message);
        }
    }

    static void InteractionToolkit(Report r, bool apply)
    {
        var managers = UnityEngine.Object.FindObjectsByType<XRInteractionManager>(FindObjectsInactive.Include);
        if (managers.Length == 1) r.done.Add("jeden XR Interaction Manager");
        else r.errors.Add("XR Interaction Manager w scenie: " + managers.Length + " (ma być dokładnie jeden)");
        foreach (var i in UnityEngine.Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(FindObjectsInactive.Include))
            if (i.interactionManager != null && managers.Length == 1 && i.interactionManager != managers[0])
                r.errors.Add("interaktor " + i.name + " wskazuje inny XR Interaction Manager");

        var origin = UnityEngine.Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origin == null) { r.errors.Add("brak XR Origin w scenie"); return; }
        var actions = origin.GetComponent<UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager>();
        if (actions == null || !actions.actionAssets.Any(a => a != null && a.name == "XRI Default Input Actions"))
            r.errors.Add("Input Action Manager na XR Origin nie włącza akcji \"XRI Default Input Actions\" (kontrolery nie zadziałają)");
        else r.done.Add("akcje XRI włączane przez Input Action Manager");
        var modality = origin.GetComponent<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>();
        if (modality == null || modality.leftController == null || modality.rightController == null)
            r.warnings.Add("XR Input Modality Manager nie ma przypisanych kontrolerów");

        var teleportLayer = InteractionLayerMask.GetMask("Teleport");
        if (teleportLayer == 0) r.errors.Add("brak warstwy interakcji \"Teleport\" (Project Settings > XR Interaction Toolkit)");
        else
        {
            int wrong = UnityEngine.Object.FindObjectsByType<BaseTeleportationInteractable>(FindObjectsInactive.Include).Count(t => (t.interactionLayers & teleportLayer) == 0);
            if (wrong > 0) r.errors.Add(wrong + " miejsc teleportu poza warstwą Teleport - uruchom Casino > Ustaw teleportację");
            else r.done.Add("teleport: podłogi i kotwice na warstwie Teleport");
        }
        if (UnityEngine.Object.FindAnyObjectByType<CasinoTeleportationProvider>() == null)
            r.warnings.Add("rig nie ma CasinoTeleportationProvider (blink/dash) - uruchom Casino > Ustaw teleportację");

        // The desktop simulator only in the editor.
        var simulator = GameObject.Find("XR Interaction Simulator");
        if (simulator != null && !simulator.CompareTag("EditorOnly"))
        {
            if (apply) { Undo.RecordObject(simulator, "Build"); simulator.tag = "EditorOnly"; r.done.Add("symulator XR tylko w edytorze (EditorOnly)"); }
            else r.errors.Add("XR Interaction Simulator trafi do buildu (brak tagu EditorOnly)");
        }
        LimitSimulatorSetting(r, apply);

        // Tester console (free money and tokens): in every build.
        var tester = GameObject.Find("Tester Console");
        if (tester != null)
        {
            if (tester.CompareTag("EditorOnly") && apply) { Undo.RecordObject(tester, "Build"); tester.tag = "Untagged"; }
            if (!tester.CompareTag("EditorOnly")) r.done.Add("konsola testera w buildzie");
            else r.warnings.Add("konsola testera ma tag EditorOnly (build go zdejmie)");
        }
    }

    // XRI can create the simulator in every scene by itself; keep that to the editor.
    static void LimitSimulatorSetting(Report r, bool apply)
    {
        Type type = TypeCache.GetTypesDerivedFrom<ScriptableObject>().FirstOrDefault(t => t.FullName == "UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRDeviceSimulatorSettings");
        var instance = type?.GetProperty("Instance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(null) as UnityEngine.Object;
        if (instance == null) return;
        var auto = type.GetProperty("automaticallyInstantiateSimulatorPrefab");
        var editorOnly = type.GetProperty("automaticallyInstantiateInEditorOnly");
        if (auto == null || editorOnly == null) return;
        if ((bool)auto.GetValue(instance) && !(bool)editorOnly.GetValue(instance))
        {
            if (apply) { editorOnly.SetValue(instance, true); EditorUtility.SetDirty(instance); r.done.Add("automatyczny symulator XRI tylko w edytorze"); }
            else r.errors.Add("XRI tworzy symulator także w buildzie (Project Settings > XR Interaction Toolkit)");
        }
    }

    // ---------------------------------------------------------------- profile and build

    static BuildProfile FindProfile() => BuildProfile.GetAllBuildProfiles().FirstOrDefault(p => p != null && p.name == ProfileName);

    static void WithProfile(Action<BuildProfile> then)
    {
        var profile = FindProfile();
        if (profile != null) { ConfigureProfile(profile); then(profile); return; }
        if (!AssetDatabase.IsValidFolder(ProfileFolder)) { Directory.CreateDirectory(ProfileFolder); AssetDatabase.Refresh(); }
        // The callback of CreateBuildProfile must be a method of a Unity object (a lambda is refused), so the new
        // asset is looked up instead, for a few editor frames.
        BuildProfile.CreateBuildProfile(new GUID(WindowsPlatformGuid), ProfileName, null);
        int tries = 0;
        void Wait()
        {
            AssetDatabase.Refresh();
            var created = FindProfile();
            if (created != null) { ConfigureProfile(created); then(created); return; }
            if (++tries > 50) { Debug.LogError("[Casino] Nie udało się utworzyć profilu buildu " + ProfileName); return; }
            EditorApplication.delayCall += Wait;
        }
        EditorApplication.delayCall += Wait;
    }

    static void ConfigureProfile(BuildProfile profile)
    {
        profile.overrideGlobalScenes = true;
        profile.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        if (BuildProfile.GetActiveBuildProfile() != profile) BuildProfile.SetActiveBuildProfile(profile);
    }

    static void Build(BuildProfile profile, bool testBuild, Report report)
    {
        string folder = OutputFolder + (testBuild ? " (test)" : "");
        Directory.CreateDirectory(folder);
        var options = new BuildPlayerWithProfileOptions
        {
            buildProfile = profile,
            locationPathName = Path.Combine(folder, ExeName),
            options = testBuild ? BuildOptions.Development : BuildOptions.None,
        };
        report.done.Add("profil buildu: " + AssetDatabase.GetAssetPath(profile));
        var result = BuildPipeline.BuildPlayer(options);
        var s = result.summary;
        if (s.result == BuildResult.Succeeded)
        {
            report.done.Add("build gotowy: " + Path.GetFullPath(options.locationPathName) + " (" + (s.totalSize / (1024f * 1024f)).ToString("F0") +
                            " MB, " + s.totalTime.TotalMinutes.ToString("F1") + " min)");
            report.Log("Build VR zakończony");
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(options.locationPathName);
        }
        else
        {
            report.errors.Add("build nieudany: " + s.result + ", błędów: " + s.totalErrors + " (szczegóły w konsoli)");
            report.Log("Build VR");
        }
    }

    /// <summary>For the command line: Unity.exe -batchmode -quit -projectPath . -executeMethod VRBuildTool.BuildFromCommandLine</summary>
    public static void BuildFromCommandLine()
    {
        var report = new Report();
        Prepare(report, apply: true);
        if (report.errors.Count > 0) { report.Log("Build przerwany"); EditorApplication.Exit(1); return; }
        var profile = FindProfile();
        if (profile == null) { report.errors.Add("najpierw utwórz profil buildu z menu Casino > Build w edytorze"); report.Log("Build przerwany"); EditorApplication.Exit(1); return; }
        ConfigureProfile(profile);
        Build(profile, false, report);
    }
}
