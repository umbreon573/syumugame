using System;
using UnityEngine;

namespace Syumu
{
    /// <summary>縮む速さの選択（120cm→10cmにかかる時間）</summary>
    public enum ShrinkSpeed { Slow, Normal, Fast, Stop }

    /// <summary>設計書「大きさごとの変化」のサイズ帯</summary>
    public enum SizeBand { Large, Medium, Small, Tiny, Micro, SuperMicro, Nano }

    /// <summary>
    /// シュムの本当の身長（cm）を持ち、縮む呪い・宝石・消える判定を扱う。
    /// 身長は「同じ時間に同じ割合」で縮む（指数的に減る）。
    /// 見た目や当たり判定の大きさは WorldScaler が身長から計算する。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class SizeSystem : MonoBehaviour
    {
        public static SizeSystem Instance { get; private set; }

        public const double StartHeightCm = 120.0;
        public const double MaxHeightCm = 120.0;
        public const double DangerCm = 1.0;          // これを切ると「消えかけの時間」
        public const double VanishCm = 0.001;        // 0.01mm
        public const double GapVanishCm = 0.0001;    // すき間の中は0.001mm
        public const double GemGainCm = 8.0;
        public const double DeathShrinkCm = 5.0;
        public const double HpTradeCm = 5.0;

        [Header("縮み方")]
        public ShrinkSpeed speed = ShrinkSpeed.Normal;
        [Tooltip("1cm→0.1mmにかかる時間を、120cm→10cmの時間の何割にするか")]
        public float dangerTimeRatio = 0.05f;

        [Header("状態（他のスクリプトが切りかえる）")]
        [Tooltip("縮む呪いにかかっているか。セア村ではリオンに呪いをかけられるまで false")]
        public bool cursed = true;
        public bool inVillage;       // 村の中は半分の速さ
        public bool inConversation;  // 会話中は止める
        public bool inGap;           // すき間の中は消える身長が変わる
        public bool paused;          // ポーズ・メニュー

        [SerializeField] double heightCm = StartHeightCm;

        public double HeightCm => heightCm;
        public bool IsVanished { get; private set; }
        public int Gems { get; private set; }

        public event Action<double> HeightChanged;
        public event Action Vanished;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>120cm→10cmにかかる分数（Stopなら0）</summary>
        public static float MinutesFor(ShrinkSpeed s)
        {
            switch (s)
            {
                case ShrinkSpeed.Slow: return 30f;
                case ShrinkSpeed.Normal: return 20f;
                case ShrinkSpeed.Fast: return 12f;
                default: return 0f;
            }
        }

        /// <summary>今の縮む速さ（1秒あたりの対数の減り。0なら止まっている）</summary>
        public double CurrentRate
        {
            get
            {
                float minutes = MinutesFor(speed);
                if (!cursed || minutes <= 0f || paused || inConversation || IsVanished) return 0.0;
                double seconds = minutes * 60.0;
                // すき間の中：ふつうの速さで150秒ごとに半分（試作6と同じ）。村・消えかけの補正はなし
                if (inGap) return Math.Log(2.0) / 150.0 * (20.0 / minutes);
                double rate = heightCm < DangerCm
                    ? Math.Log(100.0) / (seconds * dangerTimeRatio)   // 1cm→0.1mm
                    : Math.Log(StartHeightCm / 10.0) / seconds;       // 120cm→10cm
                if (inVillage) rate *= 0.5;
                return rate;
            }
        }

        void Update()
        {
            double rate = CurrentRate;
            if (rate <= 0.0) return;
            SetHeight(heightCm * Math.Exp(-rate * Time.deltaTime));
        }

        public void SetHeight(double cm)
        {
            if (IsVanished) return;
            heightCm = Math.Min(MaxHeightCm, cm);
            HeightChanged?.Invoke(heightCm);

            double limit = inGap ? GapVanishCm : VanishCm;
            if (heightCm < limit)
            {
                IsVanished = true;
                Vanished?.Invoke();
            }
        }

        // ---- 宝石 ----

        public void AddGem() => Gems++;

        /// <summary>保存から読んだ宝石の数にする</summary>
        public void SetGems(int n) => Gems = Mathf.Max(0, n);

        /// <summary>宝石を1個使って8cm大きくなる（最大120cm）</summary>
        public bool UseGem()
        {
            if (Gems <= 0 || IsVanished || heightCm >= MaxHeightCm) return false;
            Gems--;
            SetHeight(heightCm + GemGainCm);
            return true;
        }

        /// <summary>宝石を拾ってすぐ使う（試作と同じ動き）</summary>
        public void PickUpGem()
        {
            AddGem();
            UseGem();
        }

        /// <summary>宝石を n 個へらす（すき間から出たときの自動使用）</summary>
        public bool SpendGems(int n)
        {
            if (n < 0 || n > Gems) return false;
            Gems -= n;
            return true;
        }

        /// <summary>身長に関係なく消える（宝石なしで、すき間から出たときなど）</summary>
        public void Vanish()
        {
            if (IsVanished) return;
            IsVanished = true;
            Vanished?.Invoke();
        }

        // ---- 倒れたとき・HP交換 ----

        /// <summary>倒れたとき：5cm縮む。ただし身長の25%まで</summary>
        public void ApplyDeathPenalty()
        {
            SetHeight(heightCm - Math.Min(DeathShrinkCm, heightCm * 0.25));
        }

        /// <summary>身長を5cmわたしてHP全回復。5cmより小さいときはできない</summary>
        public bool TryTradeForHp()
        {
            if (heightCm <= HpTradeCm + 1.0) return false;
            SetHeight(heightCm - HpTradeCm);
            return true;
        }

        // ---- 便利な値 ----

        /// <summary>120cmを1としたときの体の大きさ</summary>
        public double BodyRatio => heightCm / StartHeightCm;

        /// <summary>攻撃の強さの倍率（体の大きさの1.5乗）</summary>
        public float AttackMultiplier => (float)Math.Pow(BodyRatio, 1.5);

        /// <summary>魔物に気づかれるきょりの倍率（身長の平方根に比例、最小5%）</summary>
        public float NoticeMultiplier => Mathf.Max(0.05f, (float)Math.Sqrt(BodyRatio));

        public SizeBand Band => GetBand(heightCm);

        public static SizeBand GetBand(double cm)
        {
            if (cm >= 80) return SizeBand.Large;
            if (cm >= 30) return SizeBand.Medium;
            if (cm >= 10) return SizeBand.Small;
            if (cm >= 1) return SizeBand.Tiny;
            if (cm >= 0.1) return SizeBand.Micro;
            if (cm >= 0.01) return SizeBand.SuperMicro;
            return SizeBand.Nano;
        }

        public static string BandName(SizeBand b)
        {
            switch (b)
            {
                case SizeBand.Large: return "大";
                case SizeBand.Medium: return "中";
                case SizeBand.Small: return "小";
                case SizeBand.Tiny: return "極小";
                case SizeBand.Micro: return "ミクロ";
                case SizeBand.SuperMicro: return "超ミクロ";
                default: return "ナノ";
            }
        }

        public static string FormatHeight(double cm)
        {
            if (cm >= 1.0) return $"{cm:0.0}cm";
            double mm = cm * 10.0;
            if (mm >= 0.1) return $"{mm:0.00}mm";
            return $"{mm * 1000.0:0.0}µm";
        }
    }
}
