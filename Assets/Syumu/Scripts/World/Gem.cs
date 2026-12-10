using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 宝石。拾うと身長が8cm増える（最大120cm）。
    /// 世界を戻しても当たりがずれないよう、物理ではなく距離で拾う。
    /// worldRootの子に置く。
    /// </summary>
    public class Gem : MonoBehaviour
    {
        [Tooltip("保存用の名前。同じステージで重ならないようにする。空なら保存しない（毎回出てくる）")]
        public string id = "";
        public float spinSpeed = 90f;
        [Tooltip("拾える距離（シュムの体の高さを1としたとき）")]
        public float pickupRangeBody = 0.6f;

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

        void Start()
        {
            if (SaveSystem.GemPicked(id)) Destroy(gameObject);
        }

        void Update()
        {
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            if (player == null || SizeSystem.Instance == null) return;

            float body = player.baseHeight * player.BodyScale;
            float myRadius = transform.lossyScale.x * 0.5f;
            Vector3 center = player.transform.position + Vector3.up * body * 0.5f;
            if ((transform.position - center).magnitude <= myRadius + pickupRangeBody * body)
            {
                SizeSystem.Instance.PickUpGem();
                SaveSystem.MarkGemPicked(id);
                Destroy(gameObject);
            }
        }
    }
}
