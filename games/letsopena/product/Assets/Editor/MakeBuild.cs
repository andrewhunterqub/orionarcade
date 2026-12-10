using UnityEditor;
using Orion.LetsOpenA.EditorTools;

/// Builds Let's Make A Product! for WebGL into site/games/product with the series' shared build (engine/Editor/SeriesBuild.cs).
///   Unity -batchmode -quit -projectPath games/letsopena/product -executeMethod MakeBuild.BuildWebGL
public static class MakeBuild
{
    [MenuItem("Make/Build WebGL")]
    public static void BuildWebGL() => SeriesBuild.BuildWebGL("product", "Let's Make A Product!");
}
