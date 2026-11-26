using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 魔法の練習用の的。たおれると少しして元に戻る。
    /// 魔物（EnemyBase）を作るまでの仮。worldRootの子に置く。
    /// </summary>
    public class TrainingDummy : MonoBehaviour, IDamageable
    {
        public float maxHp = 100f;
        public float respawnSeconds = 3f;

        public float Hp { get; private set; }
        public Vector3 Position => transform.position; // カプセルの中心
        public float Radius => transform.lossyScale.x * 0.5f;
        public bool IsAlive => Hp > 0f;

        Renderer rend;
        Color baseColor;
        float flash;
        float deadTimer;

        void Awake()
        {
            Hp = maxHp;
            rend = GetComponentInChildren<Renderer>();
            if (rend != null) baseColor = rend.material.color;
        }

        void OnEnable() => TargetRegistry.Add(this);
        void OnDisable() => TargetRegistry.Remove(this);

        public void TakeDamage(float amount, Vector3 from)
        {
            if (!IsAlive) return;
            Hp -= amount;
            flash = 0.15f;
            if (Hp <= 0f)
            {
                Hp = 0f;
                deadTimer = respawnSeconds;
                if (rend != null) rend.enabled = false;
            }
        }

        void Update()
        {
            if (!IsAlive)
            {
                deadTimer -= Time.deltaTime;
                if (deadTimer <= 0f)
                {
                    Hp = maxHp;
                    if (rend != null) rend.enabled = true;
                }
                return;
            }

            if (rend != null)
            {
                flash -= Time.deltaTime;
                var c = flash > 0f ? Color.white : Color.Lerp(baseColor * 0.4f, baseColor, Hp / maxHp);
                rend.material.color = c;
                if (rend.material.HasProperty("_BaseColor")) rend.material.SetColor("_BaseColor", c);
            }
        }
    }
}
