using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// FBXのアニメ名（idle、run など）をそのままAnimatorの状態名として再生する。
    /// Animatorがない・状態がないときは何もしないので、仮の図形でも動く。
    /// </summary>
    public class SyumuAnimator : MonoBehaviour
    {
        public const string Idle = "idle";
        public const string Run = "run";
        public const string JumpUp = "jump_up";
        public const string Fall = "fall";
        public const string FallLand = "fall_land";
        public const string Fire = "Attack01";
        public const string Magic = "Magic_LR";
        public const string Barrier = "barrier01";
        public const string Damage = "Damage01";

        Animator animator;
        int current;
        float lockUntil;

        /// <summary>モデルを差し替えたあとなど、Animatorを探し直す</summary>
        public void Refresh()
        {
            animator = GetComponentInChildren<Animator>();
            current = 0;
        }

        /// <summary>ループする状態（idle・run・fall など）。一回きりの動きの最中は待つ</summary>
        public void Loop(string state, float playbackSpeed = 1f)
        {
            if (Time.time < lockUntil) return;
            Play(state, 0.12f);
            if (animator != null) animator.speed = playbackSpeed;
        }

        /// <summary>一回きりの動き（攻撃・ダメージなど）。duration秒はLoopに上書きされない</summary>
        public void OneShot(string state, float duration)
        {
            if (Play(state, 0.05f, force: true)) lockUntil = Time.time + duration;
            if (animator != null) animator.speed = 1f;
        }

        bool Play(string state, float fade, bool force = false)
        {
            if (animator == null) Refresh();
            if (animator == null || animator.runtimeAnimatorController == null) return false;
            int hash = Animator.StringToHash(state);
            if (!force && hash == current) return true;
            if (!animator.HasState(0, hash)) return false;
            animator.CrossFadeInFixedTime(hash, fade, 0);
            current = hash;
            return true;
        }
    }
}
