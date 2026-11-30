using UnityEditor;
using Orion.LetsOpenA.EditorTools;

/// Builds Let's Open A Bakery! for WebGL into site/games/bakery with the series' shared build (engine/Editor/SeriesBuild.cs).
///   Unity -batchmode -quit -projectPath games/letsopena/bakery -executeMethod BakeryBuild.BuildWebGL
public static class BakeryBuild
{
    [MenuItem("Bakery/Build WebGL")]
    public static void BuildWebGL() => SeriesBuild.BuildWebGL("bakery", "Let's Open A Bakery!");
}
