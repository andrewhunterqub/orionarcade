using UnityEditor;
using Orion.LetsOpenA.EditorTools;

/// Builds Let's Open A Café! for WebGL into site/games/cafe with the series' shared build (engine/Editor/SeriesBuild.cs).
///   Unity -batchmode -quit -projectPath games/letsopena/cafe -executeMethod CafeBuild.BuildWebGL
public static class CafeBuild
{
    [MenuItem("Cafe/Build WebGL")]
    public static void BuildWebGL() => SeriesBuild.BuildWebGL("cafe", "Let's Open A Café!");
}
