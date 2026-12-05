using System.Linq;
using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 火・水・雷の魔法。威力は体の大きさの1.5乗で下がる。
    /// きょりや範囲は BodyScale に合わせる（どの大きさでも同じ感覚で当てられる）。
    /// </summary>
    public class MagicCaster : MonoBehaviour
    {
        [Header("火（前の敵へ飛ぶ）")]
        public float fireMp = 10f;
        public float firePower = 40f;
        public float fireLife = 4.5f;
        public float fireSpeed = 9f;

        [Header("水（まわりに広がる）")]
        public float waterMp = 30f;
        public float waterPower = 55f;
        public float waterRadius = 2.5f;

        [Header("雷（いちばん強い）")]
        public float thunderMp = 50f;
        public float thunderPower = 70f;
        public float thunderRange = 10f;

        [Tooltip("弾や効果を置く親。空なら WorldScaler.worldRoot")]
        public Transform effectParent;

        [Tooltip("すき間の中では火だけ使える（C はしゃがむ）")]
        public bool onlyFire;

        public float LastDamage { get; private set; }

        /// <summary>火の魔法を撃ったとき（すき間の中で、撃つ音として使う）</summary>
        public static event System.Action<MagicCaster> FireCast;

        PlayerStats stats;
        PlayerController controller;
        SyumuAnimator anim;
        Material fireMat, waterMat, thunderMat;

        void Awake()
        {
            stats = GetComponent<PlayerStats>();
            controller = GetComponent<PlayerController>();
            anim = GetComponent<SyumuAnimator>();
            fireMat = Mats.Unlit(new Color(1f, 0.45f, 0.1f));
            waterMat = Mats.Transparent(new Color(0.3f, 0.6f, 1f, 0.35f));
            thunderMat = Mats.Unlit(new Color(1f, 0.95f, 0.3f));
        }

        Transform Parent => effectParent != null ? effectParent
            : (WorldScaler.Instance != null ? WorldScaler.Instance.worldRoot : null);

        float S => controller != null ? controller.BodyScale : 1f;
        float Power => SizeSystem.Instance != null ? SizeSystem.Instance.AttackMultiplier : 1f;
        Vector3 Chest => transform.position + Vector3.up * 0.7f * S;

        void Update()
        {
            if (SizeSystem.Instance != null && SizeSystem.Instance.IsVanished) return;
            if (controller != null && !controller.AcceptsInput) return;
            if (stats != null && stats.BarrierActive) return;   // バリア中は魔法を使わない

            if (InputReader.FireDown) CastFire();
            else if (!onlyFire && InputReader.WaterDown) CastWater();
            else if (!onlyFire && InputReader.ThunderDown) CastThunder();
        }

        bool Spend(float mp) => stats == null || stats.TrySpendMp(mp);

        public void CastFire()
        {
            if (!Spend(fireMp)) return;
            if (anim != null) anim.OneShot(SyumuAnimator.Fire, 0.35f);

            float s = S;
            var target = TargetRegistry.FindNearest(Chest, transform.forward, fireSpeed * fireLife * s, 60f);
            Vector3 dir = target != null ? (target.Position - Chest) : transform.forward;

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Fire";
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = fireMat;
            go.transform.SetParent(Parent, true);
            go.transform.position = Chest + transform.forward * 0.3f * s;
            go.transform.localScale = Vector3.one; // 一度そろえてから世界の大きさで決める
            SetWorldScale(go.transform, 0.18f * s);

            var p = go.AddComponent<Projectile>();
            p.Init(dir, fireSpeed * s, firePower * Power, fireLife, 0.09f * s, target);
            LastDamage = firePower * Power;
            FireCast?.Invoke(this);
        }

        public void CastWater()
        {
            if (!Spend(waterMp)) return;
            if (anim != null) anim.OneShot(SyumuAnimator.Magic, 0.5f);

            float s = S;
            float r = waterRadius * s;
            float dmg = waterPower * Power;
            foreach (var d in TargetRegistry.All.ToArray())
            {
                if (d == null || !d.IsAlive) continue;
                if ((d.Position - transform.position).magnitude - d.Radius <= r) d.TakeDamage(dmg, transform.position);
            }
            LastDamage = dmg;

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Water";
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = waterMat;
            go.transform.SetParent(Parent, true);
            go.transform.position = transform.position + Vector3.up * 0.3f * s;
            var fx = go.AddComponent<ExpandFx>();
            fx.Init(r * 2f, 0.35f);
        }

        public void CastThunder()
        {
            float s = S;
            var target = TargetRegistry.FindNearest(transform.position, transform.forward, thunderRange * s, 75f);
            if (target == null) return;           // 相手がいないときはMPを使わない
            if (!Spend(thunderMp)) return;
            if (anim != null) anim.OneShot(SyumuAnimator.Magic, 0.5f);

            float dmg = thunderPower * Power;
            target.TakeDamage(dmg, transform.position);
            LastDamage = dmg;

            var go = new GameObject("Thunder");
            go.transform.SetParent(Parent, true);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = thunderMat;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.08f * s;
            Vector3 top = target.Position + Vector3.up * 6f * s;
            lr.positionCount = 6;
            for (int i = 0; i < 6; i++)
            {
                Vector3 pnt = Vector3.Lerp(top, target.Position, i / 5f);
                if (i > 0 && i < 5) pnt += new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f)) * s;
                lr.SetPosition(i, pnt);
            }
            Object.Destroy(go, 0.2f);
        }

        /// <summary>親の大きさに関係なく、世界での大きさを size にする</summary>
        public static void SetWorldScale(Transform t, float size)
        {
            float parentScale = t.parent != null ? t.parent.lossyScale.x : 1f;
            t.localScale = Vector3.one * (size / parentScale);
        }
    }

    /// <summary>水の魔法の広がる見た目</summary>
    public class ExpandFx : MonoBehaviour
    {
        float targetLocal, duration, t;

        public void Init(float worldDiameter, float duration)
        {
            float parentScale = transform.parent != null ? transform.parent.lossyScale.x : 1f;
            targetLocal = worldDiameter / parentScale;
            this.duration = duration;
            transform.localScale = Vector3.zero;
        }

        void Update()
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.one * Mathf.Lerp(0f, targetLocal, t / duration);
            if (t >= duration) Destroy(gameObject);
        }
    }
}
