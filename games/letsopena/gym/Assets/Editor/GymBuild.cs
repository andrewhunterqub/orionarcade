using UnityEditor;
using Orion.LetsOpenA.EditorTools;

/// Builds Let's Open A Gym! for WebGL into site/games/gym with the series' shared build (engine/Editor/SeriesBuild.cs).
///   Unity -batchmode -quit -projectPath games/letsopena/gym -executeMethod GymBuild.BuildWebGL
public static class GymBuild
{
    [MenuItem("Gym/Build WebGL")]
    public static void BuildWebGL() => SeriesBuild.BuildWebGL("gym", "Let's Open A Gym!");
}
