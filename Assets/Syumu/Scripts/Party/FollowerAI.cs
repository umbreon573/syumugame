using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 操作していない仲間が、リーダー（操作しているキャラ）について歩く。
    /// NavMeshは世界を戻すとずれるので、「相手の方へ向きを変えて進む」だけの簡単な動き。
    /// 引っかかったらジャンプし、離れすぎたら近くへ移る。
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class FollowerAI : MonoBehaviour
    {
        public PlayerController leader;

        [Tooltip("これより離れたら歩き出す（大きい方の体の高さを1としたとき）")]
        public float startDistance = 1.6f;
        public float stopDistance = 1.0f;
        public float runDistance = 4f;
        public float warpDistance = 25f;

        PlayerController self;
        Vector3 lastPos;
        float stuckT;
        bool walking;

        void Awake()
        {
            self = GetComponent<PlayerController>();
        }

        void Update()
        {
            if (self.controlled || leader == null || self.carriedBy != null)
            {
                self.aiMove = Vector2.zero;
                return;
            }

            float unit = Mathf.Max(self.WorldHeight, leader.WorldHeight);
            Vector3 to = leader.transform.position - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float d = flat.magnitude / Mathf.Max(unit, 1e-6f);

            if (d > warpDistance)
            {
                // 遠すぎる：リーダーの後ろへ移る
                Vector3 back = leader.transform.position - leader.transform.forward * unit * 1.5f + Vector3.up * unit * 0.2f;
                self.Teleport(back);
                return;
            }

            if (d > startDistance) walking = true;
            else if (d < stopDistance) walking = false;

            if (!walking)
            {
                self.aiMove = Vector2.zero;
                stuckT = 0f;
                lastPos = transform.position;
                return;
            }

            Vector3 dir = flat.normalized;
            self.aiMove = new Vector2(dir.x, dir.z);
            self.aiRun = d > runDistance;

            // 引っかかっていたらジャンプ
            float moved = (transform.position - lastPos).magnitude;
            lastPos = transform.position;
            if (moved < 0.2f * self.WorldHeight * Time.deltaTime) stuckT += Time.deltaTime;
            else stuckT = 0f;
            if (stuckT > 0.4f || to.y > self.WorldHeight * 0.3f)
            {
                self.aiJump = true;
                stuckT = 0f;
            }
        }
    }
}
