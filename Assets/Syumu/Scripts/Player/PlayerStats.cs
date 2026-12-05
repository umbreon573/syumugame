using System;
using UnityEngine;

namespace Syumu
{
    /// <summary>何で受けた攻撃か。バリアで防げるかどうかが変わる</summary>
    public enum DamageKind { Contact, Bullet, Shockwave, Dive, ShrinkCurse, Swallow, Absorb, Fall }

    /// <summary>
    /// HPとMP。MPは魔法とバリアで共通（攻めるか守るかを選ぶ）。
    /// 倒れると5cm縮んでチェックポイントから。
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        public float maxHp = 100f;
        public float maxMp = 100f;
        public float mpRegenPerSec = 9f;
        [Tooltip("シュムなら倒れたとき縮む。仲間（ピア）なら休むだけ")]
        public bool isShumu = true;

        [Tooltip("倒れたときに戻る場所。worldRootの子にしておくと、世界を戻しても位置がずれない")]
        public Transform checkpoint;

        public float Hp { get; private set; }
        public float Mp { get; private set; }
        public bool BarrierActive { get; set; }

        public event Action Died;
        public event Action<float> Damaged;

        PlayerController controller;
        SyumuAnimator anim;

        void Awake()
        {
            Hp = maxHp;
            Mp = maxMp;
        }

        void Start()
        {
            // 同じオブジェクトに後から足されることがあるので、Startで探す
            controller = GetComponent<PlayerController>();
            anim = GetComponent<SyumuAnimator>();
        }

        void Update()
        {
            if (!BarrierActive) Mp = Mathf.Min(maxMp, Mp + mpRegenPerSec * Time.deltaTime);

            // 身長5cm → HP全回復
            if (isShumu && controller != null && controller.AcceptsInput && InputReader.Down(KeyCode.H)) TradeHeightForHp();
        }

        public bool TrySpendMp(float amount)
        {
            if (Mp < amount) return false;
            Mp -= amount;
            return true;
        }

        /// <summary>バリアが毎秒MPを減らす用。足りなければ0になる</summary>
        public void DrainMp(float amount)
        {
            Mp = Mathf.Max(0f, Mp - amount);
        }

        public static bool BarrierBlocks(DamageKind kind)
        {
            // 時間で縮む呪い・落ちることは防げない（Fallはここに来る）
            return kind != DamageKind.Fall;
        }

        /// <summary>ダメージを受ける。バリアで防いだら false</summary>
        public bool TakeDamage(float amount, DamageKind kind, Vector3 from)
        {
            float s = controller != null ? controller.BodyScale : 1f;
            if (BarrierActive && BarrierBlocks(kind))
            {
                Vector3 away = transform.position - from;
                away.y = 0f;
                if (away.sqrMagnitude > 0f && controller != null) controller.Knockback(away.normalized * 3f * s + Vector3.up * 2f * s);
                return false;
            }

            Hp -= amount;
            Damaged?.Invoke(amount);
            if (anim != null) anim.OneShot(SyumuAnimator.Damage, 0.4f);
            if (Hp <= 0f) Die();
            return true;
        }

        public void Die()
        {
            if (!isShumu)
            {
                // 仲間は縮まない。PartyManager が休ませる
                Hp = maxHp;
                Died?.Invoke();
                return;
            }
            if (SizeSystem.Instance != null) SizeSystem.Instance.ApplyDeathPenalty();
            Hp = maxHp;
            Mp = maxMp;
            BarrierActive = false;
            Died?.Invoke();
            if (controller != null && checkpoint != null) controller.Teleport(checkpoint.position);
        }

        public void TradeHeightForHp()
        {
            if (!isShumu || Hp >= maxHp) return;
            if (SizeSystem.Instance != null && SizeSystem.Instance.TryTradeForHp()) Hp = maxHp;
        }
    }
}
