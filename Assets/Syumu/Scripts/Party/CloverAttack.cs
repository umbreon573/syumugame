using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// ピアのクローバー攻撃。MPは使わない。ピアは縮まないので威力も変わらない。
    /// 攻撃ボタン（J / Z）で、前の敵へ四つ葉のクローバーを飛ばす。
    /// </summary>
    public class CloverAttack : MonoBehaviour
    {
        public float power = 35f;
        public float cooldown = 0.35f;
        public float speed = 8f;
        public float life = 2.5f;

        PlayerController controller;
        SyumuAnimator anim;
        Material mat;
        float cd;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            anim = GetComponent<SyumuAnimator>();
            mat = Mats.Unlit(new Color(0.35f, 0.85f, 0.35f));
        }

        void Update()
        {
            cd -= Time.deltaTime;
            if (controller == null || !controller.AcceptsInput) return;
            if (cd > 0f || !InputReader.FireDown) return;
            cd = cooldown;

            float s = controller.BodyScale;
            Vector3 chest = transform.position + Vector3.up * 0.7f * s;
            var target = TargetRegistry.FindNearest(chest, transform.forward, speed * life * s, 60f);
            Vector3 dir = target != null ? target.Position - chest : transform.forward;
            if (anim != null) anim.OneShot(SyumuAnimator.Fire, 0.3f);

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Clover";
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var parent = WorldScaler.Instance != null ? WorldScaler.Instance.worldRoot : null;
            go.transform.SetParent(parent, true);
            go.transform.position = chest + transform.forward * 0.3f * s;
            go.transform.rotation = Quaternion.Euler(0f, 45f, 45f);
            MagicCaster.SetWorldScale(go.transform, 0.15f * s);
            go.AddComponent<Projectile>().Init(dir, speed * s, power, life, 0.1f * s, target);
        }
    }
}
