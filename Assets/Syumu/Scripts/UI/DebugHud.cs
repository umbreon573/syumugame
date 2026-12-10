using UnityEngine;
using UnityEngine.SceneManagement;

namespace Syumu
{
    /// <summary>
    /// テスト用の画面表示とデバッグキー。本番のUIができたら外す。
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        public PlayerController player;
        public bool showHelp = true;

        PlayerStats stats;
        MagicCaster caster;
        GUIStyle label, big;
        Texture2D white;

        void Start()
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                stats = player.GetComponent<PlayerStats>();
                caster = player.GetComponent<MagicCaster>();
            }
            white = Texture2D.whiteTexture;
        }

        void Update()
        {
            var size = SizeSystem.Instance;
            if (size == null) return;

            if (size.IsVanished)
            {
                if (InputReader.Down(KeyCode.R))
                {
                    Progress.Reset();
                    SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                }
                return;
            }

            // デバッグ：保存を消す
            if (InputReader.Down(KeyCode.F9))
            {
                SaveSystem.Delete();
                GameUI.Toast("保存データを消した");
            }
            if (InputReader.Down(KeyCode.F1)) size.speed = (ShrinkSpeed)(((int)size.speed + 1) % 4);
            if (InputReader.Down(KeyCode.F2)) showHelp = !showHelp;
            if (InputReader.Down(KeyCode.F3)) size.inConversation = !size.inConversation;
            // デバッグ：一気に縮む／大きくなる
            if (InputReader.Down(KeyCode.PageDown)) size.SetHeight(size.HeightCm * 0.5);
            if (InputReader.Down(KeyCode.PageUp)) size.SetHeight(size.HeightCm * 2.0);
            if (InputReader.Down(KeyCode.F5) && stats != null) stats.Die();
            // 宝石を1個使って8cm大きくなる
            if (InputReader.Down(KeyCode.U) && !GameUI.BlocksInput)
            {
                if (size.UseGem()) GameUI.Toast("宝石を使った。8cm大きくなった");
                else GameUI.Toast(size.Gems <= 0 ? "宝石を持っていない" : "これ以上大きくなれない");
            }
        }

        void OnGUI()
        {
            var size = SizeSystem.Instance;
            var scaler = WorldScaler.Instance;
            if (size == null) return;

            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 18, richText = true };
                label.normal.textColor = Color.white;
                big = new GUIStyle(label) { fontSize = 40, alignment = TextAnchor.MiddleCenter };
            }

            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(8, 8, 360, showHelp ? 544 : 225), white);
            GUI.color = Color.white;

            float y = 14;
            void Line(string s) { GUI.Label(new Rect(18, y, 360, 26), s, label); y += 24; }

            Line($"身長  {SizeSystem.FormatHeight(size.HeightCm)}  [{SizeSystem.BandName(size.Band)}]");
            if (scaler != null) Line($"段階 {scaler.Stage}   体の大きさ {scaler.BodyScale:0.000}");
            string mode = size.speed switch
            {
                ShrinkSpeed.Slow => "おそい（30分）",
                ShrinkSpeed.Normal => "ふつう（20分）",
                ShrinkSpeed.Fast => "はやい（12分）",
                _ => "止める",
            };
            string state = size.inConversation ? "  会話中（停止）" : size.inVillage ? "  村の中（半分）" : "";
            Line($"縮む速さ {mode}{state}");
            if (size.HeightCm < SizeSystem.DangerCm) Line("<color=#ff7070>消えかけ！ 縮みが速い</color>");
            Line($"攻撃の強さ ×{size.AttackMultiplier:0.000}");
            var party = PartyManager.Instance;
            string who = party != null && party.Active != null ? party.Active.displayName : "シュム";
            Line($"操作 {who}   宝石 {size.Gems}個" + (size.cursed ? "" : "   （呪いはまだ）"));

            if (stats != null)
            {
                Bar(ref y, "HP", stats.Hp / stats.maxHp, new Color(0.4f, 0.9f, 0.4f));
                Bar(ref y, stats.BarrierActive ? "MP(バリア)" : "MP", stats.Mp / stats.maxMp, new Color(0.4f, 0.6f, 1f));
            }
            if (caster != null) Line($"最後の魔法の威力 {caster.LastDamage:0.0}");
            var gap = GapStage.Instance;
            if (gap != null && gap.Inside)
            {
                Line($"かけら {Progress.Tears.Count}/{Progress.TotalTears}   {(gap.InNano ? "ナノ" : "ミクロ")}");
                if (!string.IsNullOrEmpty(GapStage.Status)) Line(GapStage.Status);
            }

            if (showHelp)
            {
                y += 6;
                Line("WASD 移動 / Shift 走る / Space ジャンプ");
                Line("J火 K水 L雷 / B バリア");
                Line("右ドラッグ・矢印 カメラ");
                Line("H 身長5cm→HP全回復 / U 宝石を使う");
                Line("Q 交代 / F 話す / G すき間・出る / C しゃがむ");
                Line("F1 縮む速さ / F3 会話中のまね");
                Line("PageDown 半分 / PageUp 2倍（デバッグ）");
                Line("F5 倒れる / F2 説明を消す");
                Line("Esc ポーズ / F9 保存を消す（デバッグ）");
            }

            if (size.IsVanished)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
                GUI.color = Color.white;
                GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 60), "シュムは消えてしまった…", big);
                GUI.Label(new Rect(0, Screen.height * 0.4f + 60, Screen.width, 40), "R で最初から", label);
            }
        }

        void Bar(ref float y, string name, float t, Color c)
        {
            GUI.Label(new Rect(18, y, 120, 24), name, label);
            GUI.color = new Color(1f, 1f, 1f, 0.2f);
            GUI.DrawTexture(new Rect(130, y + 5, 220, 14), white);
            GUI.color = c;
            GUI.DrawTexture(new Rect(130, y + 5, 220 * Mathf.Clamp01(t), 14), white);
            GUI.color = Color.white;
            y += 24;
        }
    }
}
