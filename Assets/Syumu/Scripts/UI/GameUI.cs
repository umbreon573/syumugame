using System;
using System.Collections.Generic;
using UnityEngine;

namespace Syumu
{
    /// <summary>会話の1行。speaker が空ならナレーション</summary>
    [Serializable]
    public struct Line
    {
        public string speaker;
        [TextArea] public string text;
        public Line(string speaker, string text) { this.speaker = speaker; this.text = text; }
    }

    /// <summary>
    /// 会話・お知らせ（トースト）・「F 話す」などの案内・ステージクリアの画面。
    /// 仮のUI（OnGUI）。本番のUIができたら、同じ呼び方のまま中身を差し替える。
    /// 会話中は縮む呪いが止まり、キャラは動かない。
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public static GameUI Instance { get; private set; }

        /// <summary>会話や画面が開いていて、キャラを動かせない</summary>
        public static bool BlocksInput => PauseMenu.IsOpen || (Instance != null && (Instance.lines != null || Instance.panelTitle != null));
        /// <summary>このフレームで会話を閉じた（同じキーでジャンプしないように）</summary>
        public static bool ClosedThisFrame => Instance != null && Instance.closedFrame == Time.frameCount;

        List<Line> lines;
        int index;
        Action onDone;
        int openedFrame = -1, closedFrame = -1;
        float typeT;

        string toast;
        float toastT;
        bool toastBad;

        string prompt;
        int promptFrame = -1;

        string panelTitle, panelBody;
        Action panelClosed;
        int panelFrame = -1;

        GUIStyle box, nameStyle, textStyle, toastStyle, promptStyle, titleStyle;
        Texture2D white;

        void Awake()
        {
            Instance = this;
            white = Texture2D.whiteTexture;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------- 会話 ----------------

        public static void Say(IEnumerable<Line> say, Action done = null)
        {
            if (Instance == null) { done?.Invoke(); return; }
            Instance.Open(new List<Line>(say), done);
        }

        public static void Say(params Line[] say) => Say((IEnumerable<Line>)say);

        void Open(List<Line> l, Action done)
        {
            if (l.Count == 0) { done?.Invoke(); return; }
            lines = l;
            index = 0;
            onDone = done;
            openedFrame = Time.frameCount;
            typeT = 0f;
            if (SizeSystem.Instance != null) SizeSystem.Instance.inConversation = true;
        }

        void Next()
        {
            string t = lines[index].text;
            if (typeT * CharsPerSec < t.Length) { typeT = 999f; return; }   // 文字送りの途中なら全部出す
            index++;
            typeT = 0f;
            if (index < lines.Count) return;

            lines = null;
            closedFrame = Time.frameCount;
            if (SizeSystem.Instance != null) SizeSystem.Instance.inConversation = false;
            var d = onDone;
            onDone = null;
            d?.Invoke();
        }

        const float CharsPerSec = 40f;

        // ---------------- お知らせ・案内・画面 ----------------

        public static void Toast(string text, bool bad = false, float seconds = 2.6f)
        {
            if (Instance == null) return;
            Instance.toast = text;
            Instance.toastBad = bad;
            Instance.toastT = seconds;
        }

        /// <summary>毎フレーム呼ぶと、その間だけ画面下に案内を出す（「F 話す」など）</summary>
        public static void Prompt(string text)
        {
            if (Instance == null) return;
            Instance.prompt = text;
            Instance.promptFrame = Time.frameCount;
        }

        /// <summary>ステージクリアなどの画面。閉じるまでキャラは動かない</summary>
        public static void Panel(string title, string body, Action closed = null)
        {
            if (Instance == null) return;
            Instance.panelTitle = title;
            Instance.panelBody = body;
            Instance.panelClosed = closed;
            Instance.panelFrame = Time.frameCount;
        }

        public static void ClosePanel()
        {
            if (Instance == null || Instance.panelTitle == null) return;
            Instance.panelTitle = null;
            Instance.closedFrame = Time.frameCount;
            var c = Instance.panelClosed;
            Instance.panelClosed = null;
            c?.Invoke();
        }

        // ---------------- 毎フレーム ----------------

        void Update()
        {
            if (toastT > 0f) toastT -= Time.deltaTime;
            if (PauseMenu.IsOpen) return;

            if (lines != null)
            {
                typeT += Time.unscaledDeltaTime;
                if (Time.frameCount != openedFrame && AdvancePressed()) Next();
            }
            else if (panelTitle != null && Time.frameCount != panelFrame && AdvancePressed())
            {
                ClosePanel();
            }
        }

        static bool AdvancePressed()
        {
            return InputReader.InteractDown || InputReader.Down(KeyCode.Space) || InputReader.Down(KeyCode.Return)
                || InputReader.Down(KeyCode.Mouse0);
        }

        void OnGUI()
        {
            if (box == null) MakeStyles();
            float w = Screen.width, h = Screen.height;

            if (prompt != null && promptFrame >= Time.frameCount - 1 && lines == null && panelTitle == null)
            {
                var r = new Rect(w * 0.5f - 160, h - 150, 320, 40);
                Fill(r, new Color(0.95f, 0.72f, 0.2f, 0.95f));
                GUI.Label(r, prompt, promptStyle);
            }

            if (toastT > 0f && !string.IsNullOrEmpty(toast))
            {
                var r = new Rect(w * 0.5f - 260, h * 0.42f, 520, 60);
                Fill(r, toastBad ? new Color(1f, 0.88f, 0.85f, 0.97f) : new Color(0.97f, 0.94f, 0.87f, 0.97f));
                GUI.Label(r, toast, toastStyle);
            }

            if (lines != null)
            {
                var line = lines[index];
                float bw = Mathf.Min(760, w - 24);
                var r = new Rect((w - bw) * 0.5f, h - 170, bw, 150);
                Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), new Color(0.16f, 0.13f, 0.2f));
                Fill(r, new Color(0.97f, 0.94f, 0.87f));
                if (!string.IsNullOrEmpty(line.speaker))
                {
                    var nr = new Rect(r.x + 14, r.y - 18, 160, 32);
                    Fill(nr, new Color(0.16f, 0.13f, 0.2f));
                    GUI.Label(nr, line.speaker, nameStyle);
                }
                int n = Mathf.Min(line.text.Length, Mathf.FloorToInt(typeT * CharsPerSec));
                GUI.Label(new Rect(r.x + 20, r.y + 22, r.width - 40, r.height - 40), line.text.Substring(0, n), textStyle);
                GUI.Label(new Rect(r.xMax - 200, r.yMax - 28, 190, 24), "F / Space で次へ ▶", promptStyle);
            }

            if (panelTitle != null)
            {
                Fill(new Rect(0, 0, w, h), new Color(0.16f, 0.13f, 0.2f, 0.45f));
                var r = new Rect(w * 0.5f - 230, h * 0.5f - 120, 460, 240);
                Fill(r, new Color(0.97f, 0.94f, 0.87f));
                GUI.Label(new Rect(r.x, r.y + 20, r.width, 50), panelTitle, titleStyle);
                GUI.Label(new Rect(r.x + 24, r.y + 80, r.width - 48, 110), panelBody, textStyle);
                GUI.Label(new Rect(r.x, r.yMax - 36, r.width, 26), "F / Space で とじる", promptStyle);
            }
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void MakeStyles()
        {
            var ink = new Color(0.16f, 0.13f, 0.2f);
            box = new GUIStyle(GUI.skin.box);
            nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            nameStyle.normal.textColor = new Color(0.97f, 0.94f, 0.87f);
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, richText = true };
            textStyle.normal.textColor = ink;
            toastStyle = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            promptStyle.normal.textColor = ink;
            titleStyle = new GUIStyle(textStyle) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
        }
    }
}
