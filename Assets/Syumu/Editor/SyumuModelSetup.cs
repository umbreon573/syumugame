using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Syumu.EditorTools
{
    /// <summary>
    /// Assets の中のシュム・ピアのFBXから、ゲームで使うプレハブ（足元が原点・高さ1.2・前が+Z）と
    /// アニメの状態名＝FBXのアニメ名の Animator Controller を作り、開いているシーンにセットする。
    /// </summary>
    public static class SyumuModelSetup
    {
        const string OutDir = "Assets/Syumu/Models";
        public const string SyumuPrefabPath = OutDir + "/SyumuModel.prefab";
        public const string PiaPrefabPath = OutDir + "/PiaModel.prefab";

        const string SyumuFbx = "Assets/Image/Character/Syumu_for_Game 1.fbx";
        const string PiaFbx = "Assets/Image/FBX/ピアちゃん/pia.fbx";
        const string PiaTexture = "Assets/Image/FBX/ピアちゃん/pia-tx.png";

        /// <summary>モデルの向きの補正（FBXの前が+Zでなければここを変える）</summary>
        const float SyumuYaw = 0f;
        const float PiaYaw = 0f;

        [MenuItem("Syumu/シュムとピアのモデルを設定する")]
        public static void Setup()
        {
            Directory.CreateDirectory(OutDir);

            var syumuCtrl = BuildController(SyumuFbx, OutDir + "/Syumu.controller");
            var piaCtrl = BuildController(PiaFbx, OutDir + "/Pia.controller");

            BuildPrefab(SyumuFbx, SyumuPrefabPath, "SyumuModel", syumuCtrl, SyumuYaw, null);
            BuildPrefab(PiaFbx, PiaPrefabPath, "PiaModel", piaCtrl, PiaYaw, PiaTexture);
            AssetDatabase.SaveAssets();

            int n = AssignToOpenScene();
            Debug.Log($"シュムとピアのモデルを作りました: {OutDir}（開いているシーンの {n} か所にセット）");
        }

        /// <summary>FBXの中のアニメを、同じ名前の状態として並べた Animator Controller</summary>
        static AnimatorController BuildController(string fbxPath, string path)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToArray();

            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = null;
            foreach (var clip in clips)
            {
                var st = sm.AddState(clip.name);
                st.motion = clip;
                if (clip.name == SyumuAnimator.Idle) idle = st;
            }
            if (idle == null && clips.Length == 0)
                idle = sm.AddState(SyumuAnimator.Idle); // アニメがないモデルは立ちポーズのまま
            if (idle != null) sm.defaultState = idle;
            return ctrl;
        }

        static void BuildPrefab(string fbxPath, string prefabPath, string name,
            RuntimeAnimatorController ctrl, float yaw, string fallbackTexture)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) { Debug.LogError($"FBXが見つかりません: {fbxPath}"); return; }

            var root = new GameObject(name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // 大きさ：高さ1.2ユニット（120cm）、足元を原点に
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float s = b.size.y > 0.0001f ? 1.2f / b.size.y : 1f;
                model.transform.localScale *= s;
                b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                model.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            }

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>(); // Unityの null は ?? で判定できない
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

            // 色が付いていない（テクスチャなし）なら、フォルダのテクスチャで材質を作る
            if (!string.IsNullOrEmpty(fallbackTexture))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(fallbackTexture);
                if (tex != null)
                {
                    Material mat = null;
                    foreach (var r in renderers)
                    {
                        var mats = r.sharedMaterials;
                        bool changed = false;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (mats[i] != null && mats[i].mainTexture != null) continue;
                            if (mat == null) mat = MakeMaterial(tex, Path.ChangeExtension(prefabPath, null) + ".mat");
                            mats[i] = mat;
                            changed = true;
                        }
                        if (changed) r.sharedMaterials = mats;
                    }
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        static Material MakeMaterial(Texture2D tex, string path)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { mainTexture = tex };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>開いているシーンの SeaVillageBuilder・SizeTestBootstrap にプレハブを入れる</summary>
        static int AssignToOpenScene()
        {
            int n = 0;
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (AssignModels(mb)) n++;
            if (n > 0) EditorSceneManager.SaveOpenScenes();
            return n;
        }

        /// <summary>syumuModelPrefab・piaModelPrefab という欄があれば、作ったプレハブを入れる</summary>
        public static bool AssignModels(Object target)
        {
            var so = new SerializedObject(target);
            bool any = false;
            any |= Set(so, "syumuModelPrefab", SyumuPrefabPath);
            any |= Set(so, "piaModelPrefab", PiaPrefabPath);
            if (any) so.ApplyModifiedPropertiesWithoutUndo();
            return any;
        }

        static bool Set(SerializedObject so, string field, string prefabPath)
        {
            var p = so.FindProperty(field);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (p == null || prefab == null) return false;
            p.objectReferenceValue = prefab;
            return true;
        }
    }
}
