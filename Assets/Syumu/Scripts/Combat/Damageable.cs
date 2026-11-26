using System.Collections.Generic;
using UnityEngine;

namespace Syumu
{
    /// <summary>魔法が当たるもの（魔物・練習用の的など）</summary>
    public interface IDamageable
    {
        Vector3 Position { get; }
        /// <summary>当たり判定の半径（世界ユニット）</summary>
        float Radius { get; }
        bool IsAlive { get; }
        void TakeDamage(float amount, Vector3 from);
    }

    /// <summary>当たるものの一覧。NavMeshや物理を使わずに当たりを調べるため</summary>
    public static class TargetRegistry
    {
        public static readonly List<IDamageable> All = new List<IDamageable>();

        public static void Add(IDamageable d) { if (!All.Contains(d)) All.Add(d); }
        public static void Remove(IDamageable d) { All.Remove(d); }

        /// <summary>origin から maxDistance 以内で、forward から maxAngle 度以内のいちばん近いもの</summary>
        public static IDamageable FindNearest(Vector3 origin, Vector3 forward, float maxDistance, float maxAngle)
        {
            IDamageable best = null;
            float bestDist = float.MaxValue;
            foreach (var d in All)
            {
                if (d == null || !d.IsAlive) continue;
                Vector3 to = d.Position - origin;
                float dist = to.magnitude - d.Radius;
                if (dist > maxDistance || dist >= bestDist) continue;
                Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (flat.sqrMagnitude > 0.0000001f && Vector3.Angle(forward, flat) > maxAngle) continue;
                best = d;
                bestDist = dist;
            }
            return best;
        }
    }
}
