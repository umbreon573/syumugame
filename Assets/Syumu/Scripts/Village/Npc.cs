using System.Collections.Generic;
using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 村の住人。近づくと振り向き、F で話す。
    /// せりふはシュムの大きさで変わる（大・中・小、それより小さいと声が届かない）。
    /// worldRoot の子に置く（世界といっしょに大きくなる）。
    /// </summary>
    public class Npc : MonoBehaviour
    {
        public enum Habit { None, Hop, WingWind }

        public string npcName = "村人";
        [Tooltip("身長(cm)")]
        public float heightCm = 150f;
        [TextArea] public string lineLarge;   // 80cm以上
        [TextArea] public string lineMedium;  // 30〜80cm
        [TextArea] public string lineSmall;   // 10〜30cm
        public Habit habit;

        [Tooltip("見た目。空なら自分自身")]
        public Transform body;

        /// <summary>今いちばん近くで話せる住人</summary>
        public static Npc Nearest { get; private set; }
        static readonly List<Npc> all = new List<Npc>();

        float baseYaw;
        float habitCd = 2f;
        float hopT = -1f;
        int windLeft;
        float windT;
        static bool windTold;

        /// <summary>身長（世界ユニット）。worldRoot の大きさで変わる</summary>
        public float WorldHeight => heightCm / 100f * (transform.parent != null ? transform.parent.lossyScale.y : 1f);

        void OnEnable() => all.Add(this);
        void OnDisable() { all.Remove(this); if (Nearest == this) Nearest = null; }

        void Start()
        {
            baseYaw = transform.eulerAngles.y;
            if (body == null) body = transform;
        }

        PlayerController Player => PartyManager.Instance != null ? PartyManager.Instance.Active : null;

        void Update()
        {
            var p = Player;
            if (p == null) return;
            float h = WorldHeight;
            Vector3 to = p.transform.position - transform.position;
            to.y = 0f;
            float d = to.magnitude;

            // 振り向く
            float face = d < h * 3f && d > 1e-6f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : baseYaw;
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, face, 240f * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            UpdateHabit(p, d, h);
        }

        void LateUpdate()
        {
            // いちばん近い住人だけが「話す」を出す
            var p = Player;
            if (p == null || !p.AcceptsInput) return;
            Npc best = null;
            float bestD = float.MaxValue;
            foreach (var n in all)
            {
                float range = n.WorldHeight * 0.9f + p.WorldHeight * 0.8f;
                float d = Vector3.Distance(n.transform.position, p.transform.position);
                if (d < range && d < bestD) { best = n; bestD = d; }
            }
            Nearest = best;
            if (best != this) return;

            GameUI.Prompt($"F  {npcName}と話す");
            if (InputReader.InteractDown) Talk(p);
        }

        public void Talk(PlayerController p)
        {
            int band = p.IsShumu ? BandIndex(p.HeightCm) : 0;
            string text = band == 0 ? lineLarge : band == 1 ? lineMedium : band == 2 ? lineSmall : null;
            if (string.IsNullOrEmpty(text))
                GameUI.Say(new Line("", $"声が届かない。{npcName}は足もとのシュムに気づいていない。"));
            else
                GameUI.Say(new Line(npcName, text));
        }

        static int BandIndex(double cm) => cm >= 80 ? 0 : cm >= 30 ? 1 : cm >= 10 ? 2 : 3;

        // ---------------- くせ ----------------

        void UpdateHabit(PlayerController p, float d, float h)
        {
            float dt = Time.deltaTime;
            habitCd -= dt;
            bool small = p.IsShumu && p.HeightCm < 60.0;

            if (habit == Habit.Hop)
            {
                // ぴょんぴょん跳ねる。着地のゆれで、小さいシュムが跳ね上がる
                if (hopT < 0f && habitCd <= 0f) { hopT = 0f; habitCd = 1.8f + Random.Range(0f, 2.5f); }
                if (hopT >= 0f)
                {
                    float u0 = hopT / 0.6f;
                    hopT += dt;
                    float u = hopT / 0.6f;
                    body.localPosition = new Vector3(body.localPosition.x, Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * 0.25f * heightCm / 100f, body.localPosition.z);
                    if (u0 < 1f && u >= 1f)
                    {
                        hopT = -1f;
                        if (p.IsShumu && p.HeightCm < 15.0 && d < h * 1.0f && p.IsGrounded)
                            p.Knockback(Vector3.up * Mathf.Sqrt(2f * p.gravity * p.BodyScale * 1.5f * p.WorldHeight));
                    }
                }
            }
            else if (habit == Habit.WingWind)
            {
                // 小さいシュムが近いと羽ばたく。風でとばされる
                if (windLeft == 0 && habitCd <= 0f && small && d < h * 2f)
                {
                    windLeft = 2;
                    windT = 0.45f;
                    habitCd = 7f + Random.Range(0f, 4f);
                }
                if (windLeft > 0)
                {
                    windT -= dt;
                    if (windT <= 0f)
                    {
                        windLeft--;
                        windT = 0.4f;
                        float k = Mathf.Clamp01(1f - d / (h * 2.1f)) * Mathf.Clamp((float)(60.0 / p.HeightCm), 0.3f, 2.5f);
                        if (k > 0.02f)
                        {
                            Vector3 away = (p.transform.position - transform.position);
                            away.y = 0f;
                            away = away.sqrMagnitude > 0f ? away.normalized : transform.forward;
                            p.Knockback(away * 3f * k * p.BodyScale + Vector3.up * 2f * k * p.BodyScale);
                            if (!windTold)
                            {
                                windTold = true;
                                GameUI.Toast($"{npcName}の羽ばたきの風で、小さい体がとばされる！", true);
                            }
                        }
                    }
                }
            }
        }
    }
}
