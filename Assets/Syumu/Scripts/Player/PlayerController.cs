using System;
using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 操作できるキャラ（シュム・ピア・アクト）の移動・走る・ジャンプ。
    /// 速さ・重力・当たり判定はすべて BodyScale に合わせるので、どの大きさでも操作感は同じ。
    /// 小さいほど遅いが、体の大きさに対しては速い。
    ///
    /// ・シュム：fixedHeightCm = 0。大きさは SizeSystem（縮む呪い）で決まる
    /// ・ピア：fixedHeightCm = 120。世界が10倍になると、ピアも10倍になる
    ///
    /// このオブジェクト自体の localScale は 1 のまま。
    /// 見た目（model）の大きさと CharacterController の寸法を BodyScale から決める。原点は足元。
    /// worldRoot の子にはしない（世界を戻すときは Rescaled で位置を合わせる）。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("だれか")]
        public string displayName = "シュム";
        [Tooltip("0ならシュム（縮む呪いの身長）。0より大きければ、その身長(cm)のまま変わらない")]
        public float fixedHeightCm = 0f;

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

        [Header("すき間の中で使う")]
        [Tooltip("C / 左Ctrl でしゃがめる（すき間の中だけ）")]
        public bool allowCrouch;
        [Tooltip("しゃがんだときの速さ（歩きに対して）")]
        public float crouchMultiplier = 1.5f / 3.6f;
        [NonSerialized] public float speedMultiplier = 1f;

        /// <summary>プレイヤーが今動かしているキャラか。false なら aiMove などで動く</summary>
        public bool controlled = true;
        /// <summary>移動を止める（ボス演出など）。会話中は自動で止まる</summary>
        public bool inputLocked;

        [NonSerialized] public Vector2 aiMove;      // カメラではなく世界のXZで向きを指定する
        [NonSerialized] public bool aiRun;
        [NonSerialized] public bool aiJump;

        /// <summary>だれかに背負われている（ピアがシュムを背負う）。null なら自分で歩く</summary>
        [NonSerialized] public Transform carriedBy;

        public float BodyScale { get; private set; } = 1f;
        public bool IsRunning { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsMoving { get; private set; }
        public bool IsGrounded => cc != null && cc.enabled && cc.isGrounded;
        public bool IsShumu => fixedHeightCm <= 0f;
        public Vector3 Velocity => velocity;
        /// <summary>体の高さ（世界ユニット）</summary>
        public float WorldHeight => baseHeight * BodyScale;
        public float WorldRadius => baseRadius * BodyScale;

        /// <summary>本当の身長(cm)</summary>
        public double HeightCm => IsShumu
            ? (SizeSystem.Instance != null ? SizeSystem.Instance.HeightCm : SizeSystem.StartHeightCm)
            : fixedHeightCm;

        /// <summary>入力を受けつけるか（会話中・背負われ中は受けつけない）</summary>
        public bool AcceptsInput => controlled && !inputLocked && carriedBy == null && !GameUI.BlocksInput && !GameUI.ClosedThisFrame;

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
            ApplyBodyScale(ComputeBodyScale());
        }

        void OnDestroy()
        {
            if (WorldScaler.Instance != null) WorldScaler.Instance.Rescaled -= OnRescaled;
        }

        float ComputeBodyScale()
        {
            var scaler = WorldScaler.Instance;
            if (IsShumu) return scaler != null ? scaler.BodyScale : 1f;
            double stageFactor = scaler != null ? Math.Pow(10, scaler.Stage) : 1.0;
            return (float)(fixedHeightCm / SizeSystem.StartHeightCm * stageFactor);
        }

        void OnRescaled(float f)
        {
            velocity *= f;
            var scaler = WorldScaler.Instance;
            // 世界を戻す中心（シュム）でなければ、中心から f 倍の場所へ動く
            if (scaler.player != transform && carriedBy == null)
                Teleport(scaler.ScaleAroundPlayer(transform.position, f), keepVelocity: true);
            ApplyBodyScale(ComputeBodyScale());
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
            if (model != null) model.localScale = new Vector3(s, IsCrouching ? s * 0.82f : s, s);
        }

        void Update()
        {
            var size = SizeSystem.Instance;
            if (size != null && size.IsVanished) return;

            ApplyBodyScale(ComputeBodyScale());
            if (carriedBy != null) { cc.enabled = false; velocity = Vector3.zero; return; }
            if (!cc.enabled) cc.enabled = true;

            float s = BodyScale;
            float dt = Time.deltaTime;
            bool input = AcceptsInput;

            // ---- 水平の移動 ----
            Vector3 dir = Vector3.zero;
            bool run, jump;
            if (controlled)
            {
                Vector2 move = input ? InputReader.Move : Vector2.zero;
                if (move.sqrMagnitude > 0.0001f)
                {
                    Vector3 fwd = Vector3.forward, right = Vector3.right;
                    if (cameraTransform != null)
                    {
                        fwd = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                        right = Vector3.Cross(Vector3.up, fwd);
                    }
                    dir = fwd * move.y + right * move.x;
                }
                run = input && InputReader.Run;
                jump = input && InputReader.JumpDown && !GameUI.ClosedThisFrame;
            }
            else
            {
                bool ai = !inputLocked && !GameUI.BlocksInput;
                dir = ai ? new Vector3(aiMove.x, 0f, aiMove.y) : Vector3.zero;
                run = ai && aiRun;
                jump = ai && aiJump;
                aiJump = false;
            }
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            IsCrouching = allowCrouch && input && (InputReader.Held(KeyCode.C) || InputReader.Held(KeyCode.LeftControl));
            if (IsCrouching) run = false;
            IsMoving = dir.sqrMagnitude > 0.0001f;
            IsRunning = IsMoving && run;
            float speed = walkSpeed * Mathf.Pow(s, speedScaleExponent) * (IsRunning ? runMultiplier : 1f)
                          * (IsCrouching ? crouchMultiplier : 1f) * speedMultiplier;
            Vector3 horizontal = dir * speed;

            // ---- ジャンプと重力（大きさに比例。どの大きさでも滞空時間は同じ） ----
            float g = gravity * s;
            bool grounded = cc.isGrounded;
            if (grounded && velocity.y < 0f) velocity.y = -2f * s;
            if (grounded && jump)
            {
                velocity.y = Mathf.Sqrt(2f * g * jumpHeight * s);
                if (anim != null) anim.OneShot(SyumuAnimator.JumpUp, 0.25f);
            }
            velocity.y -= g * dt;

            // はじかれた勢いは少しずつ弱まる
            Vector3 push = new Vector3(velocity.x, 0f, velocity.z);
            push = Vector3.MoveTowards(push, Vector3.zero, 8f * s * dt);
            velocity.x = push.x;
            velocity.z = push.z;

            cc.Move((horizontal + velocity) * dt);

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

        void LateUpdate()
        {
            // 背負われているときは、背負っている人の背中にくっつく
            if (carriedBy == null) return;
            var other = carriedBy.GetComponent<PlayerController>();
            float h = other != null ? other.WorldHeight : 1f;
            float r = other != null ? other.WorldRadius : 0.25f;
            transform.position = carriedBy.position + Vector3.up * h * 0.45f - carriedBy.forward * (r + WorldRadius * 0.6f);
            transform.rotation = carriedBy.rotation;
        }

        /// <summary>CharacterControllerを一度止めてワープする</summary>
        public void Teleport(Vector3 position, bool keepVelocity = false)
        {
            bool was = cc.enabled;
            cc.enabled = false;
            transform.position = position;
            if (!keepVelocity) velocity = Vector3.zero;
            cc.enabled = was || carriedBy == null;
        }

        /// <summary>はじかれる（バリアで防いだとき・羽ばたきの風など）</summary>
        public void Knockback(Vector3 worldImpulse)
        {
            velocity += worldImpulse;
        }
    }
}
