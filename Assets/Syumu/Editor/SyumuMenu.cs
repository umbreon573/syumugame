using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Syumu.EditorTools
{
    public static class SyumuMenu
    {
        [MenuItem("Syumu/セア村シーンを作る")]
        public static void CreateSeaVillageScene() =>
            CreateScene<SeaVillageBuilder>("Assets/Syumu/Scenes/SeaVillage.unity", "セア村");

        [MenuItem("Syumu/大きさテストシーンを作る")]
        public static void CreateSizeTestScene() =>
            CreateScene<SizeTestBootstrap>("Assets/Syumu/Scenes/SizeTest.unity", "大きさテスト");

        static void CreateScene<T>(string path, string label) where T : MonoBehaviour
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(typeof(T).Name);
            var builder = go.AddComponent<T>();
            SyumuModelSetup.AssignModels(builder); // モデルを作ってあれば自動で入れる

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            EditorSceneManager.SaveScene(scene, path);
            AddToBuildSettings(path);
            AssetDatabase.Refresh();
            Selection.activeGameObject = go;
            Debug.Log($"{label}シーンを作りました: {path}（再生ボタンで遊べます）");
        }

        /// <summary>R で最初からやり直すときにシーンを読み直すので、Build Settings に入れておく</summary>
        static void AddToBuildSettings(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
