using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayAnimals.Editor
{
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/RailwayAnimals/Scenes/Main.unity";
        const string ConfigPath = "Assets/RailwayAnimals/Resources/GameConfig.asset";

        [MenuItem("기찻길 동물들/시작 씬 열기")]
        public static void OpenMain()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("기찻길 동물들/밸런스 설정 선택")]
        public static void SelectConfig()
        {
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        [MenuItem("기찻길 동물들/광고 설정 선택")]
        public static void SelectAdConfig()
        {
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<AdMobConfig>("Assets/RailwayAnimals/Resources/AdMobConfig.asset");
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        [MenuItem("기찻길 동물들/시작 씬 재구성")]
        public static void RebuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Railway Animals - Game");
            root.AddComponent<GameBootstrap>();
            var cameraObject = new GameObject("Main Camera", typeof(Camera));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 8.5f;
            camera.backgroundColor = new Color(0.22f, 0.34f, 0.26f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            cameraObject.transform.position = new Vector3(14, 12, -10);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Selection.activeGameObject = root;
        }

        [InitializeOnLoadMethod]
        static void OpenInitialScene()
        {
            // Setup only: never enters Play mode, compiles a build, or invokes tests.
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                Scene scene = SceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(scene.path) && !scene.isDirty && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                    EditorSceneManager.OpenScene(ScenePath);
            };
        }
    }
}
