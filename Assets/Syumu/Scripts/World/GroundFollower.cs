using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 平らな地面の当たり判定を、いつもシュムの足元に置く。
    ///
    /// 世界を何回も10倍すると、地面の箱は何億ユニットもの大きさになり、
    /// 中心が遠くなって当たり判定の数字が粗くなる（地面でガタつく）。
    /// そこで、見た目の地面とは別に「足元だけの地面」をシュムの真下に置き続ける。
    /// このオブジェクトは worldRoot の子にしない。
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class GroundFollower : MonoBehaviour
    {
        [Tooltip("地面の上面の高さ（worldRootの座標）")]
        public float groundLocalY = 0f;
        [Tooltip("広さ（シュムの体の高さを1としたとき）")]
        public float sizeBody = 300f;

        BoxCollider box;

        void Awake()
        {
            box = GetComponent<BoxCollider>();
        }

        void LateUpdate() => Follow();

        void FixedUpdate() => Follow();

        void Follow()
        {
            var scaler = WorldScaler.Instance;
            if (scaler == null || scaler.player == null || scaler.worldRoot == null) return;

            float body = Mathf.Max(1e-6f, scaler.BodyScale * 1.2f);
            float topY = scaler.worldRoot.TransformPoint(new Vector3(0f, groundLocalY, 0f)).y;
            Vector3 p = scaler.player.position;

            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            box.size = new Vector3(sizeBody * body, body, sizeBody * body);
            box.center = Vector3.zero;
            transform.position = new Vector3(p.x, topY - body * 0.5f, p.z);
        }
    }
}
