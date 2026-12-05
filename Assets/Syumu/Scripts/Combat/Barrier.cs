using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// バリア（切りかえ）。MP20以上で張れて、張っている間は毎秒MP25減る。
    /// 防ぐもの・防げないものは PlayerStats.BarrierBlocks で決める。
    /// </summary>
    public class Barrier : MonoBehaviour
    {
        public float minMpToRaise = 20f;
        public float mpPerSecond = 25f;
        [Tooltip("見た目の球の直径（120cmのとき）")]
        public float visualDiameter = 1.7f;

        public bool Active => stats != null && stats.BarrierActive;

        PlayerStats stats;
        PlayerController controller;
        SyumuAnimator anim;
        Transform visual;

        void Awake()
        {
            stats = GetComponent<PlayerStats>();
            controller = GetComponent<PlayerController>();
            anim = GetComponent<SyumuAnimator>();

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "BarrierVisual";
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(0.55f, 0.9f, 1f, 0.28f));
            visual = go.transform;
            visual.SetParent(transform, false);
            go.SetActive(false);
        }

        void Update()
        {
            if (stats == null) return;
            bool locked = controller != null && !controller.AcceptsInput;

            if (!locked && InputReader.BarrierDown)
            {
                if (stats.BarrierActive) stats.BarrierActive = false;
                else if (stats.Mp >= minMpToRaise)
                {
                    stats.BarrierActive = true;
                    if (anim != null) anim.OneShot(SyumuAnimator.Barrier, 0.3f);
                }
            }

            if (stats.BarrierActive)
            {
                stats.DrainMp(mpPerSecond * Time.deltaTime);
                if (stats.Mp <= 0f) stats.BarrierActive = false;
            }

            float s = controller != null ? controller.BodyScale : 1f;
            visual.gameObject.SetActive(stats.BarrierActive);
            visual.localScale = Vector3.one * visualDiameter * s;
            visual.localPosition = Vector3.up * 0.6f * s;
        }
    }
}
