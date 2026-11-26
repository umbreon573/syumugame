using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 火の魔法の弾。worldRootの子に置くので、世界を戻すと位置と大きさは自動でついてくる。
    /// 速さと当たりの半径だけ Rescaled で合わせる。
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        Vector3 direction;
        float speed;
        float damage;
        float hitRadius;
        float lifeLeft;
        IDamageable homingTarget;
        Vector3 shooter;

        public void Init(Vector3 dir, float speed, float damage, float life, float hitRadius, IDamageable target)
        {
            direction = dir.normalized;
            this.speed = speed;
            this.damage = damage;
            this.hitRadius = hitRadius;
            lifeLeft = life;
            homingTarget = target;
            shooter = transform.position;
        }

        void Start()
        {
            if (WorldScaler.Instance != null) WorldScaler.Instance.Rescaled += OnRescaled;
        }

        void OnDestroy()
        {
            if (WorldScaler.Instance != null) WorldScaler.Instance.Rescaled -= OnRescaled;
        }

        void OnRescaled(float f)
        {
            speed *= f;
            hitRadius *= f;
            shooter = WorldScaler.Instance.ScaleAroundPlayer(shooter, f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            lifeLeft -= dt;
            if (lifeLeft <= 0f) { Destroy(gameObject); return; }

            // 前の敵へ飛ぶ（ゆるく曲がる）
            if (homingTarget != null && homingTarget.IsAlive)
            {
                Vector3 want = (homingTarget.Position - transform.position).normalized;
                direction = Vector3.RotateTowards(direction, want, 4f * dt, 0f).normalized;
            }

            transform.position += direction * speed * dt;

            foreach (var d in TargetRegistry.All)
            {
                if (d == null || !d.IsAlive) continue;
                if ((d.Position - transform.position).sqrMagnitude <= Sq(d.Radius + hitRadius))
                {
                    d.TakeDamage(damage, shooter);
                    Destroy(gameObject);
                    return;
                }
            }
        }

        static float Sq(float x) => x * x;
    }
}
