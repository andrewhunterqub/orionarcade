using UnityEditor;
using Orion.LetsOpenA.EditorTools;

/// Builds Let's Open A Shop! for WebGL into site/games/grocer with the series' shared build (engine/Editor/SeriesBuild.cs).
///   Unity -batchmode -quit -projectPath games/letsopena/grocer -executeMethod ShopBuild.BuildWebGL
public static class ShopBuild
{
    [MenuItem("Shop/Build WebGL")]
    public static void BuildWebGL() => SeriesBuild.BuildWebGL("grocer", "Let's Open A Shop!");
}
