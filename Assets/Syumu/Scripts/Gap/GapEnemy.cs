using System.Collections.Generic;
using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// すき間の中の見張り役。
    /// ・ダニ：目がない。足音の輪（GapStage.NoiseRadius）で気づく。綿ぼこりの中なら見つからない。火3回でたおせる
    /// ・クマムシ：目で見る（扇形の視界）。花粉やカビのかげに入れば見えない。たおせないが火で約1.8秒ひるみ、その後4秒はひるまない
    ///
    /// 動きはすべて親（ミクロかナノの台）の座標で計算する。世界を何倍にしても数字は変わらない。
    /// </summary>
    public class GapEnemy : MonoBehaviour, IDamageable
    {
        public enum Kind { Mite, Tardigrade }

        public Kind kind;
        public List<Vector2> waypoints = new List<Vector2>();
        public bool loop = true;
        public int startIndex;
        public float patrolSpeed = 1.5f;

        [Header("親の座標での値")]
        public float radius = 1.4f;
        public float chaseSpeed = 3f;
        public float catchRadius = 2.2f;
        public float loseTime = 2.4f;
        [Tooltip("向きを変える速さ（度/秒）")]
        public float turnSpeed = 170f;

        [Header("クマムシの目")]
        public float sightRange = 24f;
        public float sightRangeCrouch = 12f;
        public float sightHalfAngle = 35f;

        public bool Chasing { get; private set; }
        public bool Alive { get; private set; } = true;

        int index, dir = 1;
        float sus, lose, stun, immune;
        int hp;
        Renderer[] renderers;

        // ---- IDamageable ----
        public Vector3 Position => transform.TransformPoint(0f, radius * 0.6f, 0f);
        public float Radius => radius * transform.lossyScale.x;
        public bool IsAlive => Alive && GapStage.Instance != null && GapStage.Instance.Inside;

        void Awake() => renderers = GetComponentsInChildren<Renderer>();
        void OnEnable() => TargetRegistry.Add(this);
        void OnDisable() => TargetRegistry.Remove(this);

        public void ResetState()
        {
            index = Mathf.Clamp(startIndex, 0, Mathf.Max(0, waypoints.Count - 1));
            dir = 1;
            if (waypoints.Count > 0)
            {
                var w = waypoints[index];
                transform.localPosition = new Vector3(w.x, 0f, w.y);
            }
            Chasing = false;
            sus = lose = stun = immune = 0f;
            hp = 3;
            Alive = true;
            foreach (var r in renderers) r.enabled = true;
        }

        public void TakeDamage(float amount, Vector3 from)
        {
            if (!Alive) return;
            if (kind == Kind.Mite)
            {
                hp--;
                Chasing = true;     // 当たると怒って追ってくる
                lose = 0f;
                if (hp <= 0)
                {
                    Alive = false;
                    Chasing = false;
                    foreach (var r in renderers) r.enabled = false;
                    GameUI.Toast("ダニをたおした");
                }
            }
            else if (immune <= 0f)
            {
                // クマムシはたおせない。ひるんで見失う
                stun = 1.8f;
                immune = 1.8f + 4f;
                Chasing = false;
                sus = 0f;
                GameUI.Toast("クマムシがひるんだ！");
            }
        }

        /// <summary>バリアにはじかれる</summary>
        public void Bounce(Vector2 away)
        {
            transform.localPosition += new Vector3(away.x, 0f, away.y) * radius * 1.5f;
            stun = 1f;
        }

        void Update()
        {
            var stage = GapStage.Instance;
            if (stage == null || !stage.Inside || !Alive || GameUI.BlocksInput) return;
            float dt = Time.deltaTime;

            Vector3 lp = transform.localPosition;
            Vector3 sl = stage.ShumuLocal(transform.parent);
            Vector2 me = new Vector2(lp.x, lp.z), target = new Vector2(sl.x, sl.z);
            float d = Vector2.Distance(me, target);

            if (immune > 0f) immune -= dt;
            if (stun > 0f)
            {
                stun -= dt;
                transform.localRotation = Quaternion.Euler(0f, transform.localEulerAngles.y + Mathf.Sin(Time.time * 30f) * 3f, 0f);
                return;
            }

            bool senses = kind == Kind.Mite ? stage.MiteHears(this, d) : stage.TardigradeSees(this, me, target, d);
            if (senses) sus += dt * (kind == Kind.Mite ? 3f : 2f);
            else sus = Mathf.Max(0f, sus - dt * 0.6f);

            if (!Chasing && sus >= 1f) { Chasing = true; lose = 0f; stage.OnSpotted(this); }

            if (Chasing)
            {
                lose = senses ? 0f : lose + dt;
                if (lose > loseTime) { Chasing = false; sus = 0f; GoToNearestWaypoint(me); return; }
                MoveToward(target, chaseSpeed, dt);
                if (d < catchRadius) stage.OnTouched(this, (me - target).normalized);
            }
            else if (waypoints.Count > 0)
            {
                var w = waypoints[index];
                MoveToward(w, patrolSpeed, dt);
                if (Vector2.Distance(me, w) < 0.3f) NextWaypoint();
            }
        }

        void MoveToward(Vector2 goal, float speed, float dt)
        {
            Vector3 lp = transform.localPosition;
            Vector2 to = goal - new Vector2(lp.x, lp.z);
            if (to.sqrMagnitude < 1e-6f) return;
            float want = Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg;
            float yaw = Mathf.MoveTowardsAngle(transform.localEulerAngles.y, want, turnSpeed * dt);
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = transform.localRotation * Vector3.forward;
            // 向きがだいたい合うまでは、ゆっくり進む（クマムシは曲がるのがおそい）
            float k = Mathf.Clamp01(1f - Mathf.Abs(Mathf.DeltaAngle(yaw, want)) / 90f);
            float step = Mathf.Min(speed * dt * (0.3f + 0.7f * k), to.magnitude);
            transform.localPosition = lp + fwd * step;
        }

        void NextWaypoint()
        {
            if (loop) { index = (index + 1) % waypoints.Count; return; }
            if (index + dir >= waypoints.Count || index + dir < 0) dir = -dir;
            index += dir;
        }

        void GoToNearestWaypoint(Vector2 me)
        {
            float best = float.MaxValue;
            for (int i = 0; i < waypoints.Count; i++)
            {
                float d = Vector2.Distance(me, waypoints[i]);
                if (d < best) { best = d; index = i; }
            }
        }

        /// <summary>クマムシの向き（親の座標のXZ）</summary>
        public Vector2 Forward
        {
            get
            {
                Vector3 f = transform.localRotation * Vector3.forward;
                return new Vector2(f.x, f.z).normalized;
            }
        }
    }
}
