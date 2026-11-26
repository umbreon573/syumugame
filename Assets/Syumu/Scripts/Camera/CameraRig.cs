using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 後ろから追うカメラ。距離は体の大きさに合わせる。
    /// 本当の身長が小さいほど低く・広く映して、大きなものを見上げる。
    /// 壁にはめりこまない。切り取り距離も体の大きさに合わせる。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        public PlayerController target;

        [Header("距離と角度（体の高さを1としたとき）")]
        public float distance = 3.2f;
        public float focusHeight = 0.75f;
        public float pitchLarge = 16f;   // 120cmのとき
        public float pitchSmall = 6f;    // とても小さいとき（低く見上げる）
        public float fovLarge = 55f;
        public float fovSmall = 70f;

        [Header("操作")]
        public float yawSpeed = 120f;
        public float pitchSpeed = 80f;
        public float minPitch = -20f;
        public float maxPitch = 60f;

        [Header("切り取り距離")]
        public float nearPerBody = 0.03f;
        public float farClip = 4000f;
        public float collisionRadius = 0.15f;

        Camera cam;
        float yaw;
        float pitchOffset;
        float currentDistance = -1f; // 体の高さ単位

        void Awake()
        {
            cam = GetComponent<Camera>();
        }

        void Start()
        {
            if (target != null) yaw = target.transform.eulerAngles.y;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float s = target.BodyScale;
            float dt = Time.deltaTime;

            Vector2 look = InputReader.Look;
            yaw += look.x * yawSpeed * dt;
            pitchOffset = Mathf.Clamp(pitchOffset - look.y * pitchSpeed * dt, minPitch - pitchLarge, maxPitch - pitchLarge);

            // 本当の身長での小ささ（120cm→0、0.01mm付近→1）
            double h = SizeSystem.Instance != null ? SizeSystem.Instance.HeightCm : 120.0;
            float small = Mathf.Clamp01((float)(System.Math.Log10(120.0 / System.Math.Max(h, 1e-6)) / 5.0));

            float pitch = Mathf.Clamp(Mathf.Lerp(pitchLarge, pitchSmall, small) + pitchOffset, minPitch, maxPitch);
            cam.fieldOfView = Mathf.Lerp(fovLarge, fovSmall, small);

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            float bodyHeight = target.baseHeight * s;
            Vector3 focus = target.transform.position + Vector3.up * focusHeight * bodyHeight;

            // 壁にめりこまない
            float wanted = distance;
            float maxDist = wanted * bodyHeight;
            Vector3 back = rot * Vector3.back;
            float r = collisionRadius * bodyHeight;
            var hits = Physics.SphereCastAll(focus, r, back, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float allowed = maxDist;
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(target.transform)) continue;
                if (hit.distance <= 0f) continue; // 始めから重なっているものは無視
                allowed = Mathf.Min(allowed, hit.distance);
            }
            float allowedBody = allowed / Mathf.Max(bodyHeight, 1e-6f);

            // 近づくときはすぐ、離れるときはゆっくり
            if (currentDistance < 0f) currentDistance = allowedBody;
            currentDistance = allowedBody < currentDistance
                ? allowedBody
                : Mathf.MoveTowards(currentDistance, allowedBody, 3f * dt);

            transform.position = focus + back * currentDistance * bodyHeight;
            transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);

            cam.nearClipPlane = Mathf.Max(0.0001f, nearPerBody * bodyHeight);
            cam.farClipPlane = farClip;
        }
    }
}
