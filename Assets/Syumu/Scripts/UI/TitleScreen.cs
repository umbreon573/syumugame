using UnityEngine;
using UnityEngine.SceneManagement;

namespace Syumu
{
    /// <summary>シーンの行き来（タイトル・ステージセレクトとステージ）</summary>
    public static class SceneFlow
    {
        public const string TitleScene = "Title";

        /// <summary>次にタイトルシーンを開いたとき、ステージセレクトから見せる</summary>
        public static bool OpenSelectOnTitle;

        public static bool CanLoad(string scene) =>
            !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene);

        public static void GoToStageSelect()
        {
            if (!CanLoad(TitleScene))
            {
                GameUI.Toast("タイトルシーンがない（Syumu → タイトルシーンを作る）", true);
                return;
            }
            // タイトルを通らずに遊んでいたときは、保存ファイルを読んでからセレクトを見せる
            if (SaveSystem.Data == null && !SaveSystem.Load()) SaveSystem.NewGame();
            OpenSelectOnTitle = true;
            SceneManager.LoadScene(TitleScene);
        }

        public static void StartStage(Stages.Info s)
        {
            if (!CanLoad(s.scene)) return;
            SceneManager.LoadScene(s.scene);
        }
    }

    /// <summary>
    /// タイトルとステージセレクト（UIだけのシーン）。
    /// ・はじめから：新しいデータでセア村から
    /// ・つづきから：保存を読んで、ステージセレクトへ
    /// ・ステージセレクト：クリアしたステージと、次のステージだけ選べる
    /// メニュー Syumu → タイトルシーンを作る で作る。
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        enum Mode { Title, ConfirmNew, Select }
        Mode mode;
        SaveData peek;
        string message;

        GUIStyle titleStyle, subStyle, button, small, info;

        void Awake()
        {
            Time.timeScale = 1f;
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.62f, 0.8f, 0.95f);
            }
            peek = SaveSystem.Peek();
            if (SceneFlow.OpenSelectOnTitle && SaveSystem.Data != null) mode = Mode.Select;
            SceneFlow.OpenSelectOnTitle = false;
        }

        void OnGUI()
        {
            MakeStyles();
            float w = Screen.width, h = Screen.height;
            Fill(new Rect(0, 0, w, h), new Color(0.97f, 0.94f, 0.87f));

            switch (mode)
            {
                case Mode.Title: DrawTitle(w, h); break;
                case Mode.ConfirmNew: DrawConfirm(w, h); break;
                case Mode.Select: DrawSelect(w, h); break;
            }

            if (!string.IsNullOrEmpty(message))
                GUI.Label(new Rect(0, h - 60, w, 30), message, small);
        }

        void DrawTitle(float w, float h)
        {
            GUI.Label(new Rect(0, h * 0.18f, w, 70), "シュムの大冒険", titleStyle);
            GUI.Label(new Rect(0, h * 0.18f + 70, w, 30), "Unity版（試作）", subStyle);

            float bw = 320, x = (w - bw) * 0.5f, y = h * 0.48f;
            if (GUI.Button(new Rect(x, y, bw, 56), "はじめから", button))
            {
                if (peek != null) mode = Mode.ConfirmNew;
                else BeginNew();
            }

            GUI.enabled = peek != null;
            if (GUI.Button(new Rect(x, y + 72, bw, 56), "つづきから", button))
            {
                if (SaveSystem.Load()) { mode = Mode.Select; message = ""; }
                else message = "保存データを読めませんでした";
            }
            GUI.enabled = true;

            if (peek != null)
                GUI.Label(new Rect(0, y + 136, w, 60), Summary(peek), info);
        }

        void DrawConfirm(float w, float h)
        {
            GUI.Label(new Rect(0, h * 0.3f, w, 60),
                "はじめから遊びますか？\n最初のステージをクリアすると、今の保存は上書きされます。", info);
            float bw = 220, y = h * 0.5f;
            if (GUI.Button(new Rect(w * 0.5f - bw - 10, y, bw, 52), "はじめから", button)) BeginNew();
            if (GUI.Button(new Rect(w * 0.5f + 10, y, bw, 52), "もどる", button)) mode = Mode.Title;
        }

        void BeginNew()
        {
            SaveSystem.NewGame();
            SceneFlow.StartStage(Stages.All[0]);
            if (!SceneFlow.CanLoad(Stages.All[0].scene))
                message = "セア村のシーンがない（Syumu → セア村シーンを作る）";
        }

        void DrawSelect(float w, float h)
        {
            var d = SaveSystem.Data;
            GUI.Label(new Rect(0, h * 0.08f, w, 50), "ステージセレクト", titleStyle);
            GUI.Label(new Rect(0, h * 0.08f + 56, w, 30), Summary(d), info);

            float bw = 380, x = (w - bw) * 0.5f, y = h * 0.3f;
            for (int i = 0; i < Stages.All.Length; i++)
            {
                var s = Stages.All[i];
                bool unlocked = Stages.Unlocked(d, i);
                bool built = SceneFlow.CanLoad(s.scene);
                string label = s.name;
                if (d != null && d.IsCleared(s.id)) label += "　★クリア";
                else if (!unlocked) label = "？？？";
                else if (string.IsNullOrEmpty(s.scene)) label += "（まだ作っていない）";

                GUI.enabled = unlocked && built;
                if (GUI.Button(new Rect(x, y + i * 66, bw, 54), label, button)) SceneFlow.StartStage(s);
                GUI.enabled = true;
            }

            if (GUI.Button(new Rect(x, h - 130, bw, 46), "タイトルへ", button))
            {
                peek = SaveSystem.Peek();
                mode = Mode.Title;
            }
        }

        static string Summary(SaveData d)
        {
            if (d == null) return "";
            int cleared = d.clearedStages != null ? d.clearedStages.Count : 0;
            int tears = d.tears != null ? d.tears.Count : 0;
            string when = string.IsNullOrEmpty(d.savedAt) ? "" : $"　{d.savedAt}";
            return $"身長 {SizeSystem.FormatHeight(d.heightCm)}　宝石 {d.gems}個　涙のかけら {tears}/{Progress.TotalTears}　クリア {cleared}{when}";
        }

        void MakeStyles()
        {
            if (titleStyle != null) return;
            var ink = new Color(0.16f, 0.13f, 0.2f);
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            titleStyle.normal.textColor = ink;
            subStyle = new GUIStyle(titleStyle) { fontSize = 18, fontStyle = FontStyle.Normal };
            button = new GUIStyle(GUI.skin.button) { fontSize = 22 };
            small = new GUIStyle(subStyle) { fontSize = 16 };
            small.normal.textColor = new Color(0.7f, 0.25f, 0.2f);
            info = new GUIStyle(subStyle) { fontSize = 17, wordWrap = true };
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
