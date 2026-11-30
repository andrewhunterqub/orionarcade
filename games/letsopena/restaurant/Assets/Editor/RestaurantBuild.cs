using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

/// Builds Let's Open A Restaurant! for WebGL (series task E15). Run headless:
///   Unity -batchmode -quit -projectPath games/letsopena/restaurant -executeMethod RestaurantBuild.BuildWebGL
/// Output goes to site/games/restaurant (relative to the repo root). Shared materials live in the engine package.
public static class RestaurantBuild
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string OutDir = "../../../site/games/restaurant"; // games/letsopena/restaurant -> repo root

    [MenuItem("Restaurant/Setup")]
    public static void Setup()
    {
        Directory.CreateDirectory("Assets/Scenes");
        const string PanelPath = "Assets/Resources/UI/PanelSettings.asset";
        if (AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath) == null)
        {
            AssetDatabase.ImportAsset("Assets/Resources/UI/LoabTheme.tss");
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Resources/UI/LoabTheme.tss");
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1366, 800);
            AssetDatabase.CreateAsset(ps, PanelPath);
        }
        if (!File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.companyName = "Orion Design";
        PlayerSettings.productName = "Let's Open A Restaurant!";
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
        PlayerSettings.SplashScreen.show = false;
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    [MenuItem("Restaurant/Build WebGL")]
    public static void BuildWebGL()
    {
        Setup();
        if (Directory.Exists(OutDir + "/Build")) Directory.Delete(OutDir + "/Build", true);
        var opts = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = OutDir, target = BuildTarget.WebGL, options = BuildOptions.None };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"Cafe build result: {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime}");
        if (File.Exists(OutDir + "/index.html")) File.Delete(OutDir + "/index.html");
        if (Directory.Exists(OutDir + "/TemplateData")) Directory.Delete(OutDir + "/TemplateData", true);
        // The arcade expects Build/<slug>.*: Unity names files after the output folder, which is "restaurant".
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
