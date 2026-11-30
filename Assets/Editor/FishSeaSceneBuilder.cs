#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using FishSeaLive;

/// <summary>
/// Initialises a working scene on first open; also available in Tools menu.
/// Imported source fish/bird models are references, not fake placeholders.
/// </summary>
[InitializeOnLoad]
public static class FishSeaSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/FishSeaLive.unity";
    private const string Generated = "Assets/Art/Generated";

    static FishSeaSceneBuilder()
    {
        EditorApplication.delayCall += TrySetup;
    }
    private static void TrySetup()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.delayCall += TrySetup; return;
        }
        if (!File.Exists(ScenePath)) BuildScene();
    }

    [MenuItem("FISH SEA LIVE/1 - Build or Rebuild Game Scene")]
    public static void BuildScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play Mode first."); return; }
        if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");
        if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder("Assets/Art", "Generated");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject cameraObject = new GameObject("CAMERA - OBS Landscape 16:9");
        Camera camera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        cameraObject.tag = "MainCamera";
        camera.orthographic = true;
        camera.orthographicSize = 9f;
        camera.transform.position = new Vector3(0f,0f,-40f);
        camera.transform.rotation = Quaternion.identity;
        camera.nearClipPlane = .2f;
        camera.farClipPlane = 130f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.02f,.17f,.34f);
        camera.allowHDR = true;

        GameObject sun = new GameObject("SUNLIGHT - Ocean Lighting");
        Light sunlight = sun.AddComponent<Light>();
        sunlight.type = LightType.Directional;
        sunlight.intensity = 1.32f;
        sunlight.color = new Color(1f,.95f,.86f);
        sun.transform.rotation = Quaternion.Euler(55,-30,-15);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.44f,.66f,.80f);
        RenderSettings.fog = false;

        GameObject root = new GameObject("FISH SEA LIVE - Game Root");
        FishSeaGame game = root.AddComponent<FishSeaGame>();
        string[] paths = {
            "Assets/Art/Imported/Clownfish/source/Clownfish (animated).fbx",
            "Assets/Art/Imported/BlueTang/scene.gltf",
            AssetDatabase.LoadAssetAtPath<GameObject>(Generated + "/LittleGeneral_Runtime.glb") != null
                ? Generated + "/LittleGeneral_Runtime.glb"
                : "Assets/Art/Imported/LittleGeneral/source/Fishes_Little_general_2_Base.glb"
        };
        game.fishModels = paths.Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).Where(g => g!=null).ToArray();
        // Controller alignment: fishModels may omit a GLB if glTFast has not imported it yet.
        string[] availablePaths = paths.Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p) != null).ToArray();
        game.fishTextures = availablePaths.Select(p => p.Contains("Clownfish") ?
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Imported/Clownfish/textures/texture_pbr_20250901.png") : null).ToArray();
        game.fishAnimators = availablePaths.Select((p,i) => BuildAnimator(p,"Fish"+i, "swim")).ToArray();
        game.kingfisherModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Imported/Kingfisher/source/updated_bird_alex.glb");
        game.kingfisherAnimator = BuildAnimator("Assets/Art/Imported/Kingfisher/source/updated_bird_alex.glb", "Kingfisher", "fly1");
        game.oceanMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ocean_Ambient_Original.wav");
        game.eatSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Eat.wav");
        game.fightSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Fight.wav");
        game.catchSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Catch.wav");
        game.evolveSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Evolve.wav");
        game.minimumWildFish = 10;
        game.maximumViewerFish = 90;
        game.inactivitySeconds = 180f;
        game.enableStreamerBotBridge = true;
        game.enableKeyboardTesting = true;

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Unable to save game scene to " + ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath,true) };
        Selection.activeGameObject = root;
        AssetDatabase.SaveAssets();
        Debug.Log("FISH SEA LIVE scene created! Press Play. Model imports: " + game.fishModels.Length + " fish models, bird: " + (game.kingfisherModel != null));
    }

    private static RuntimeAnimatorController BuildAnimator(string assetPath, string name, string preferredClip)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(assetPath) == null) return null;
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview") && !c.legacy).ToArray();
        if (clips.Length == 0) return null;
        AnimationClip clip = clips.FirstOrDefault(c => c.name.IndexOf(preferredClip,StringComparison.OrdinalIgnoreCase)>=0) ?? clips[0];
        string path = Generated + "/" + name + ".controller";
        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (ctrl != null) return ctrl;
        ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorState state = ctrl.layers[0].stateMachine.AddState("Swim or Fly - Loop");
        state.motion = clip;
        state.speed = 1f;
        ctrl.layers[0].stateMachine.defaultState = state;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }
}
#endif
