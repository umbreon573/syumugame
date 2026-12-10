using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 保存する中身（設計書「保存」：試作6と同じ内容を JSON にする）。
    /// 足すときは version を上げて、古いファイルも読めるようにする。
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int version = SaveSystem.Version;
        public string savedAt = "";

        [Header("シュム")]
        public double heightCm = SizeSystem.StartHeightCm;
        public int gems;
        [Tooltip("縮む速さ（ShrinkSpeed の番号）。-1 はシーンの設定のまま")]
        public int shrinkSpeed = -1;
        [Tooltip("縮む呪いにかかっているか（セア村でリオンにかけられる）")]
        public bool cursed;

        [Header("仲間")]
        public bool piaJoined;

        [Header("進み具合")]
        public List<string> clearedStages = new List<string>();
        public string lastStage = "";
        [Tooltip("リオンの涙のかけら（TearShard.id）")]
        public List<string> tears = new List<string>();
        [Tooltip("拾った宝石（Gem.id）。もう一度来ても出てこない")]
        public List<string> pickedGems = new List<string>();

        public bool IsCleared(string stageId) => clearedStages.Contains(stageId);

        public SaveData Clone() => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(this));
    }

    /// <summary>ステージの一覧（攻略順）。scene が空のステージはまだ作っていない</summary>
    public static class Stages
    {
        public struct Info
        {
            public string id, name, scene;
            public Info(string id, string name, string scene) { this.id = id; this.name = name; this.scene = scene; }
        }

        public const string SeaVillage = "sea_village";
        public const string HectareForest = "hectare_forest";

        public static readonly Info[] All =
        {
            new Info(SeaVillage, "セア村", "SeaVillage"),
            new Info(HectareForest, "ヘクタールの森", ""),
        };

        public static int IndexOf(string id) => Array.FindIndex(All, s => s.id == id);

        /// <summary>選べるか：クリアしたステージと、その次のステージだけ</summary>
        public static bool Unlocked(SaveData d, int index)
        {
            if (index <= 0) return true;
            return d != null && d.IsCleared(All[index - 1].id);
        }
    }

    /// <summary>
    /// 保存と読みこみ。
    /// ・Data：ファイルにある最後の保存（ステージをクリアしたときだけ書く）
    /// ・Run ：今遊んでいるステージの作業用コピー。ステージを始めるたびに Data から作り直すので、
    ///         クリアせずにやめたり、消えてやり直したりしたら、その間に拾ったものは保存されない
    /// タイトルを通らずにシーンを直接再生したときは、まっさらな Run で始まる（今までと同じ動き）。
    /// </summary>
    public static class SaveSystem
    {
        public const int Version = 1;
        const string FileName = "syumu_save.json";

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static SaveData Data { get; private set; }
        public static SaveData Run { get; private set; }

        public static bool HasSaveFile => File.Exists(FilePath);

        // ---------------- タイトルから ----------------

        /// <summary>はじめから：保存は消さず、新しいデータで始める（最初にクリアしたとき上書きされる）</summary>
        public static void NewGame()
        {
            Data = new SaveData();
            Run = null;
        }

        /// <summary>つづきから：ファイルを読む。読めなければ false</summary>
        public static bool Load()
        {
            try
            {
                if (!HasSaveFile) return false;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (d == null) return false;
                Upgrade(d);
                Data = d;
                Run = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"保存データを読めませんでした: {e.Message}");
                return false;
            }
        }

        /// <summary>ファイルを読まずに、中身だけ見る（タイトルの「つづきから」の表示用）</summary>
        public static SaveData Peek()
        {
            try
            {
                return HasSaveFile ? JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) : null;
            }
            catch { return null; }
        }

        public static void Delete()
        {
            try { if (HasSaveFile) File.Delete(FilePath); }
            catch (Exception e) { Debug.LogWarning($"保存データを消せませんでした: {e.Message}"); }
            Data = null;
            Run = null;
        }

        static void Upgrade(SaveData d)
        {
            if (d.clearedStages == null) d.clearedStages = new List<string>();
            if (d.tears == null) d.tears = new List<string>();
            if (d.pickedGems == null) d.pickedGems = new List<string>();
            d.version = Version;
        }

        // ---------------- ステージの中 ----------------

        /// <summary>ステージを始める（GameRig が呼ぶ）。Data の作業用コピーを作り、かけらを戻す</summary>
        public static SaveData BeginStage()
        {
            Run = Data != null ? Data.Clone() : new SaveData();
            Progress.Tears.Clear();
            foreach (var t in Run.tears) Progress.Tears.Add(t);
            return Run;
        }

        /// <summary>ステージをクリアした：今の状態を Run に集めて、ファイルに書く</summary>
        public static bool ClearStage(string stageId)
        {
            if (Run == null) BeginStage();
            var size = SizeSystem.Instance;
            if (size != null)
            {
                Run.heightCm = size.HeightCm;
                Run.gems = size.Gems;
                Run.shrinkSpeed = (int)size.speed;
                Run.cursed = size.cursed;
            }
            var party = PartyManager.Instance;
            if (party != null) Run.piaJoined |= party.piaJoined;
            Run.tears = new List<string>(Progress.Tears);
            if (!Run.clearedStages.Contains(stageId)) Run.clearedStages.Add(stageId);
            Run.lastStage = stageId;
            Run.savedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm");

            Data = Run.Clone();
            return Write(Data);
        }

        public static void MarkGemPicked(string gemId)
        {
            if (string.IsNullOrEmpty(gemId) || Run == null) return;
            if (!Run.pickedGems.Contains(gemId)) Run.pickedGems.Add(gemId);
        }

        public static bool GemPicked(string gemId) =>
            !string.IsNullOrEmpty(gemId) && Run != null && Run.pickedGems.Contains(gemId);

        static bool Write(SaveData d)
        {
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(d, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"保存できませんでした: {e.Message}");
                return false;
            }
        }
    }
}
