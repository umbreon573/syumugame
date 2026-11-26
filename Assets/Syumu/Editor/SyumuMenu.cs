using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Syumu.EditorTools
{
    public static class SyumuMenu
    {
        const string ScenePath = "Assets/Syumu/Scenes/SizeTest.unity";

        [MenuItem("Syumu/大きさテストシーンを作る")]
        public static void CreateSizeTestScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("SizeTestBootstrap");
            go.AddComponent<SizeTestBootstrap>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Selection.activeGameObject = go;
            Debug.Log("大きさテストシーンを作りました: " + ScenePath + "（再生ボタンで遊べます）");
        }
    }
}
