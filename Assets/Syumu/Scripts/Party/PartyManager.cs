using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 仲間の切りかえ（Q）。
    /// ・ピアを操作している間、シュムはピアに背負われる
    /// ・シュムが1cm未満だと、ピアにはシュムが見えないので直接は交代できない
    ///   （アクトの仲介は、アクトが仲間になってから足す）
    /// ・ピアが倒れたら15秒休み、シュムに戻る
    /// </summary>
    public class PartyManager : MonoBehaviour
    {
        public static PartyManager Instance { get; private set; }

        public PlayerController shumu;
        public PlayerController pia;
        public CameraRig cameraRig;

        [Tooltip("ピアが仲間になっているか（セア村で仲間になる）")]
        public bool piaJoined;
        public float piaRestSeconds = 15f;
        [Tooltip("これより小さいとピアにシュムが見えない（cm）")]
        public double piaSeesShumuCm = 1.0;

        public PlayerController Active { get; private set; }
        public float PiaRest { get; private set; }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            SetActive(shumu);
            if (pia != null)
            {
                var stats = pia.GetComponent<PlayerStats>();
                if (stats != null) stats.Died += OnPiaDown;
                var f = pia.GetComponent<FollowerAI>();
                if (f != null) f.leader = piaJoined ? shumu : null;   // 仲間になるまでは、その場で待つ
            }
        }

        /// <summary>ピアが仲間になる（ピアはシュムのそばに来る）</summary>
        public void JoinPia()
        {
            if (pia == null || piaJoined) return;
            piaJoined = true;
            var f = pia.GetComponent<FollowerAI>();
            if (f != null) f.leader = shumu;
        }

        void Update()
        {
            if (PiaRest > 0f) PiaRest -= Time.deltaTime;
            if (Active == null || !Active.AcceptsInput) return;
            if (InputReader.SwitchDown) Switch();
        }

        public void Switch()
        {
            if (Active == shumu) TrySwitchToPia();
            else SetActive(shumu);
        }

        void TrySwitchToPia()
        {
            if (pia == null || !piaJoined) { GameUI.Toast("まだ仲間がいない"); return; }
            if (PiaRest > 0f) { GameUI.Toast($"ピアは休んでいる（あと{Mathf.CeilToInt(PiaRest)}秒）", true); return; }
            if (shumu.HeightCm < piaSeesShumuCm) { GameUI.Toast("ピアにはシュムが見えていない", true); return; }
            SetActive(pia);
            GameUI.Toast("ピアに交代。シュムを背負って進む");
        }

        void SetActive(PlayerController next)
        {
            if (next == null) return;
            var prev = Active;
            Active = next;

            shumu.controlled = next == shumu;
            if (pia != null) pia.controlled = next == pia;

            if (next == pia)
            {
                // ピアのそばにいなければ、ピアがシュムのところへ来る
                float unit = pia.WorldHeight;
                if ((pia.transform.position - shumu.transform.position).magnitude > unit * 3f)
                    pia.Teleport(shumu.transform.position - shumu.transform.forward * unit);
                shumu.carriedBy = pia.transform;
            }
            else if (prev == pia && shumu.carriedBy != null)
            {
                // ピアの横におりる
                shumu.carriedBy = null;
                Vector3 side = pia.transform.position + pia.transform.right * (pia.WorldRadius + shumu.WorldRadius * 2f)
                               + Vector3.up * shumu.WorldHeight * 0.1f;
                shumu.Teleport(side);
            }

            if (cameraRig != null) cameraRig.target = next;
        }

        void OnPiaDown()
        {
            PiaRest = piaRestSeconds;
            if (Active == pia) SetActive(shumu);
            // 落ちたときなどのため、シュムのうしろへもどる
            pia.Teleport(shumu.transform.position - shumu.transform.forward * pia.WorldHeight + Vector3.up * pia.WorldHeight * 0.1f);
            GameUI.Toast($"ピアが力尽きた。{piaRestSeconds:0}秒休む", true);
        }
    }
}
