using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Orion.LetsOpenA.EditorTools
{
    /// The WebGL build every series game uses (series task E15): sets up the scene, panel settings and player
    /// settings, builds to site/games/<slug> and tidies Unity's template files away. Each game's own build script
    /// is one line: SeriesBuild.BuildWebGL("cafe", "Let's Open A Café!").
    public static class SeriesBuild
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        public static void Setup(string productName)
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
            PlayerSettings.productName = productName;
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

        /// Builds the open project for WebGL into site/games/<slug> (the project lives at games/letsopena/<folder>).
        public static void BuildWebGL(string slug, string productName)
        {
            string OutDir = "../../../site/games/" + slug;
            Setup(productName);
            if (Directory.Exists(OutDir + "/Build")) Directory.Delete(OutDir + "/Build", true);
            var opts = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = OutDir, target = BuildTarget.WebGL, options = BuildOptions.None };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"{slug} build result: {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime}");
            if (File.Exists(OutDir + "/index.html")) File.Delete(OutDir + "/index.html");
            if (Directory.Exists(OutDir + "/TemplateData")) Directory.Delete(OutDir + "/TemplateData", true);
            // The arcade expects Build/<slug>.*: Unity names files after the output folder, which is the slug.
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
