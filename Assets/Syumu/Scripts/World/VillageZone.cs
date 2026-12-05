using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 村の範囲。中にいる間は縮む速さが半分になる。
    /// このオブジェクトの大きさ（1×1×1の箱）を範囲として使う。worldRootの子に置く。
    /// </summary>
    public class VillageZone : MonoBehaviour
    {
        public string villageName = "セア村";

        public static VillageZone Current { get; private set; }

        PlayerController fallback;

        /// <summary>今操作しているキャラ（仲間がいなければシーンのプレイヤー）</summary>
        PlayerController player
        {
            get
            {
                if (PartyManager.Instance != null && PartyManager.Instance.Active != null) return PartyManager.Instance.Active;
                if (fallback == null) fallback = FindFirstObjectByType<PlayerController>();
                return fallback;
            }
        }

        void Update()
        {
            if (player == null || SizeSystem.Instance == null) return;
            Vector3 p = transform.InverseTransformPoint(player.transform.position);
            bool inside = Mathf.Abs(p.x) <= 0.5f && Mathf.Abs(p.z) <= 0.5f && p.y >= -0.5f && p.y <= 0.5f;

            if (inside) Current = this;
            else if (Current == this) Current = null;
            SizeSystem.Instance.inVillage = Current != null;
        }
    }
}
