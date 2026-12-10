using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// ポーズ画面（Esc）。縮みも時間も止まる。
    /// ここからステージセレクトへ行ける（設計書：開く場所はクリア後の画面とポーズ画面）。
    /// ステージの途中でやめたときは保存しない（前にクリアしたときのまま）。
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        GUIStyle title, button, note;

        void OnDestroy()
        {
            if (IsOpen) Close();
        }

        void Update()
        {
            if (!InputReader.Down(KeyCode.Escape)) return;
            if (IsOpen) Close();
            else if (SizeSystem.Instance == null || !SizeSystem.Instance.IsVanished) Open();
        }

        void Open()
        {
            IsOpen = true;
            Time.timeScale = 0f;
            if (SizeSystem.Instance != null) SizeSystem.Instance.paused = true;
        }

        void Close()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            if (SizeSystem.Instance != null) SizeSystem.Instance.paused = false;
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            if (title == null)
            {
                var ink = new Color(0.16f, 0.13f, 0.2f);
                title = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
                title.normal.textColor = ink;
                button = new GUIStyle(GUI.skin.button) { fontSize = 20 };
                note = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                note.normal.textColor = ink;
            }

            float w = Screen.width, h = Screen.height;
            Fill(new Rect(0, 0, w, h), new Color(0.16f, 0.13f, 0.2f, 0.5f));
            var r = new Rect(w * 0.5f - 200, h * 0.5f - 150, 400, 300);
            Fill(r, new Color(0.97f, 0.94f, 0.87f));
            GUI.Label(new Rect(r.x, r.y + 16, r.width, 44), "ポーズ", title);

            if (GUI.Button(new Rect(r.x + 60, r.y + 80, r.width - 120, 48), "つづける", button)) Close();
            if (GUI.Button(new Rect(r.x + 60, r.y + 140, r.width - 120, 48), "ステージセレクトへ", button))
            {
                Close();
                SceneFlow.GoToStageSelect();
            }
            GUI.Label(new Rect(r.x + 20, r.y + 200, r.width - 40, 80),
                "途中でやめると、このステージで手に入れたものは保存されません（最後にクリアしたときのまま）。\nEsc でもどる", note);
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
