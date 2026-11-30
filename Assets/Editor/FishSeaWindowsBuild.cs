using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FishSeaLive
{
    public static class FishSeaWindowsBuild
    {
        private const string ScenePath = "Assets/Scenes/FishSeaLive.unity";
        private const string PlayerPath = "Builds/Windows/FishSeaLive.exe";
        private const string OptimizedFishPath = "Assets/Art/Generated/LittleGeneral_Runtime.glb";

        [MenuItem("FISH SEA LIVE/2 - Build Windows Player")]
        public static void BuildPlayer()
        {
            if (!Application.isBatchMode && EditorSceneManager.GetActiveScene().path != ScenePath &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
            var game = UnityEngine.Object.FindAnyObjectByType<FishSeaGame>();
            if (game == null) throw new InvalidOperationException("The FishSeaLive scene has no game root.");

            GameObject optimized = AssetDatabase.LoadAssetAtPath<GameObject>(OptimizedFishPath);
            if (optimized != null && game.fishModels != null && game.fishModels.Length > 2 &&
                AssetDatabase.GetAssetPath(game.fishModels[2]).EndsWith("Fishes_Little_general_2_Base.glb",StringComparison.Ordinal))
            {
                game.fishModels[2] = optimized;
                EditorSceneManager.MarkSceneDirty(scene);
            }
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                throw new IOException("Could not save FishSeaLive before building.");

            Directory.CreateDirectory(Path.GetDirectoryName(PlayerPath));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build " + report.summary.result + ".");
            Debug.Log("FISH SEA LIVE: Windows player built at " + Path.GetFullPath(PlayerPath));
        }

        [MenuItem("FISH SEA LIVE/2 - Build Windows Player", true)]
        private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
    }
}
