using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// シュムの移動・走る・ジャンプ。
    /// 速さ・重力・当たり判定はすべて BodyScale（0.1〜1.2）に合わせるので、
    /// どの大きさでも操作感は同じ。小さいほど遅いが、体の大きさに対しては速い。
    ///
    /// このオブジェクト自体の localScale は 1 のまま。
    /// 見た目（model）の大きさと CharacterController の寸法を BodyScale から決める。
    /// 原点は足元に置く。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("見た目（FBXモデルをここに入れる）")]
        public Transform model;

        [Header("120cmのときの寸法（ユニット＝m）")]
        public float baseHeight = 1.2f;
        public float baseRadius = 0.25f;
        public float baseStepOffset = 0.3f;

        [Header("動き（120cmのとき）")]
        public float walkSpeed = 2.4f;
        public float runMultiplier = 1.7f;
        [Tooltip("小さいほど遅くなる度合い。1なら体の大きさに比例、0なら変わらない")]
        public float speedScaleExponent = 0.7f;
        public float jumpHeight = 0.8f;
        public float gravity = 18f;
        public float turnSpeed = 720f;

        [Header("落下")]
        [Tooltip("世界の中での高さがこれより下になったら落ちたことにする（worldRootの座標）")]
        public float fallLimitLocalY = -10f;

        public Transform cameraTransform;

        public float BodyScale { get; private set; } = 1f;
        public bool IsRunning { get; private set; }
        public bool IsMoving { get; private set; }
        public bool IsGrounded => cc != null && cc.isGrounded;
        public Vector3 Velocity => velocity;

        /// <summary>移動を止める（会話・ボス演出など）</summary>
        public bool inputLocked;

        CharacterController cc;
        SyumuAnimator anim;
        PlayerStats stats;
        Vector3 velocity;   // 世界ユニット/秒
        bool wasGrounded = true;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            anim = GetComponent<SyumuAnimator>();
            stats = GetComponent<PlayerStats>();
            cc.minMoveDistance = 0f;
        }

        void Start()
        {
            if (WorldScaler.Instance != null) WorldScaler.Instance.Rescaled += OnRescaled;
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            ApplyBodyScale(WorldScaler.Instance != null ? WorldScaler.Instance.BodyScale : 1f);
        }

        void OnDestroy()
        {
            if (WorldScaler.Instance != null) WorldScaler.Instance.Rescaled -= OnRescaled;
        }

        void OnRescaled(float f)
        {
            velocity *= f;
            ApplyBodyScale(WorldScaler.Instance.BodyScale);
        }

        void ApplyBodyScale(float s)
        {
            BodyScale = s;
            float h = baseHeight * s;
            float r = baseRadius * s;
            cc.height = h;
            cc.radius = r;
            cc.center = new Vector3(0f, h * 0.5f, 0f);
            cc.skinWidth = Mathf.Max(0.00001f, r * 0.1f);
            cc.stepOffset = Mathf.Min(baseStepOffset * s, h * 0.5f);
            if (model != null) model.localScale = Vector3.one * s;
        }

        void Update()
        {
            var size = SizeSystem.Instance;
            if (size != null && size.IsVanished) return;

            if (WorldScaler.Instance != null) ApplyBodyScale(WorldScaler.Instance.BodyScale);
            float s = BodyScale;
            float dt = Time.deltaTime;

            // ---- 水平の移動 ----
            Vector2 input = inputLocked ? Vector2.zero : InputReader.Move;
            Vector3 dir = Vector3.zero;
            if (input.sqrMagnitude > 0.0001f)
            {
                Vector3 fwd = Vector3.forward, right = Vector3.right;
                if (cameraTransform != null)
                {
                    fwd = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                    right = Vector3.Cross(Vector3.up, fwd);
                }
                dir = (fwd * input.y + right * input.x);
                if (dir.sqrMagnitude > 1f) dir.Normalize();
            }

            IsMoving = dir.sqrMagnitude > 0.0001f;
            IsRunning = IsMoving && InputReader.Run && !inputLocked;
            float speed = walkSpeed * Mathf.Pow(s, speedScaleExponent) * (IsRunning ? runMultiplier : 1f);
            Vector3 horizontal = dir * speed;

            // ---- ジャンプと重力（大きさに比例。どの大きさでも滞空時間は同じ） ----
            float g = gravity * s;
            bool grounded = cc.isGrounded;
            if (grounded && velocity.y < 0f) velocity.y = -2f * s;
            if (grounded && !inputLocked && InputReader.JumpDown)
            {
                velocity.y = Mathf.Sqrt(2f * g * jumpHeight * s);
                if (anim != null) anim.OneShot(SyumuAnimator.JumpUp, 0.25f);
            }
            velocity.y -= g * dt;

            velocity.x = horizontal.x;
            velocity.z = horizontal.z;
            cc.Move(velocity * dt);

            // ---- 向き ----
            if (IsMoving)
            {
                Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
            }

            // ---- アニメ ----
            bool nowGrounded = cc.isGrounded;
            if (anim != null)
            {
                if (nowGrounded && !wasGrounded) anim.OneShot(SyumuAnimator.FallLand, 0.15f);
                else if (!nowGrounded && velocity.y < 0f) anim.Loop(SyumuAnimator.Fall);
                else if (nowGrounded && IsMoving) anim.Loop(SyumuAnimator.Run, IsRunning ? 1.4f : 1f);
                else if (nowGrounded) anim.Loop(SyumuAnimator.Idle);
            }
            wasGrounded = nowGrounded;

            // ---- 落ちた ----
            var world = WorldScaler.Instance != null ? WorldScaler.Instance.worldRoot : null;
            if (world != null && world.InverseTransformPoint(transform.position).y < fallLimitLocalY)
            {
                if (stats != null) stats.Die();
                else Teleport(world.position);
            }
        }

        /// <summary>CharacterControllerを一度止めてワープする</summary>
        public void Teleport(Vector3 position)
        {
            cc.enabled = false;
            transform.position = position;
            velocity = Vector3.zero;
            cc.enabled = true;
        }

        /// <summary>はじかれる（バリアで防いだときなど）</summary>
        public void Knockback(Vector3 worldImpulse)
        {
            velocity += worldImpulse;
        }
    }
}
