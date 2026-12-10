using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Syumu.EditorTools
{
    public static class SyumuMenu
    {
        /// <summary>タイトルとステージセレクト。いちばん最初に読まれるよう Build Settings の先頭に入れる</summary>
        [MenuItem("Syumu/タイトルシーンを作る")]
        public static void CreateTitleScene() =>
            CreateScene<TitleScreen>("Assets/Syumu/Scenes/Title.unity", "タイトル", first: true);

        [MenuItem("Syumu/保存データを消す")]
        public static void DeleteSave()
        {
            SaveSystem.Delete();
            Debug.Log($"保存データを消しました: {SaveSystem.FilePath}");
        }

        [MenuItem("Syumu/セア村シーンを作る")]
        public static void CreateSeaVillageScene() =>
            CreateScene<SeaVillageBuilder>("Assets/Syumu/Scenes/SeaVillage.unity", "セア村");

        [MenuItem("Syumu/大きさテストシーンを作る")]
        public static void CreateSizeTestScene() =>
            CreateScene<SizeTestBootstrap>("Assets/Syumu/Scenes/SizeTest.unity", "大きさテスト");

        static void CreateScene<T>(string path, string label, bool first = false) where T : MonoBehaviour
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(typeof(T).Name);
            var builder = go.AddComponent<T>();
            SyumuModelSetup.AssignModels(builder); // モデルを作ってあれば自動で入れる

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            EditorSceneManager.SaveScene(scene, path);
            AddToBuildSettings(path, first);
            AssetDatabase.Refresh();
            Selection.activeGameObject = go;
            Debug.Log($"{label}シーンを作りました: {path}（再生ボタンで遊べます）");
        }

        /// <summary>R のやり直しやステージセレクトでシーンを名前で読むので、Build Settings に入れておく</summary>
        static void AddToBuildSettings(string path, bool first)
        {
            var list = EditorBuildSettings.scenes.ToList();
            list.RemoveAll(s => s.path == path && first);
            if (list.Any(s => s.path == path)) return;
            var entry = new EditorBuildSettingsScene(path, true);
            if (first) list.Insert(0, entry);
            else list.Add(entry);
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
