using UnityEditor;
using Orion.LetsOpenA.EditorTools;

/// Builds Let's Open A Restaurant! for WebGL into site/games/restaurant with the series' shared build (engine/Editor/SeriesBuild.cs).
///   Unity -batchmode -quit -projectPath games/letsopena/restaurant -executeMethod RestaurantBuild.BuildWebGL
public static class RestaurantBuild
{
    [MenuItem("Restaurant/Build WebGL")]
    public static void BuildWebGL() => SeriesBuild.BuildWebGL("restaurant", "Let's Open A Restaurant!");
}
