using UnityEditor;
using Orion.LetsOpenA.EditorTools;

/// Builds Let's Open A Hotel! for WebGL into site/games/hotel with the series' shared build (engine/Editor/SeriesBuild.cs).
///   Unity -batchmode -quit -projectPath games/letsopena/hotel -executeMethod HotelBuild.BuildWebGL
public static class HotelBuild
{
    [MenuItem("Hotel/Build WebGL")]
    public static void BuildWebGL() => SeriesBuild.BuildWebGL("hotel", "Let's Open A Hotel!");
}
