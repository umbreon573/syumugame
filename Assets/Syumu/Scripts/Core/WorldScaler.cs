using System;
using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 「世界を戻す方式」。
    /// シュムの体の大きさ（BodyScale）をいつも 0.1〜1.2 くらいに保つため、
    /// 0.1を切ったらシュムを中心に世界を10倍、1.2を超えたら10分の1にする。
    /// 画面の見た目は変わらないので、切れ目なく縮み続けて見える。
    ///
    /// ・世界のものは全部 worldRoot の子にする（シュムとカメラは子にしない）
    /// ・動いているもの（弾など）は Rescaled イベントで速さを f 倍する
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class WorldScaler : MonoBehaviour
    {
        public static WorldScaler Instance { get; private set; }

        public Transform worldRoot;
        public Transform player;

        [Tooltip("段階の最大。0.0001cm（すき間の中で消える大きさ）まで扱えるよう6")]
        public int maxStage = 6;
        public float upThreshold = 0.1f;
        public float downThreshold = 1.2f;

        /// <summary>今の段階。世界は 10^Stage 倍になっている</summary>
        public int Stage { get; private set; }

        /// <summary>シュムの体の大きさ（120cm・段階0で1）</summary>
        public float BodyScale { get; private set; } = 1f;

        /// <summary>世界を f 倍した直後に呼ばれる（f は 10 か 0.1）</summary>
        public event Action<float> Rescaled;

        /// <summary>1ユニット（Unityの1m）が、今の世界で何cmに当たるか</summary>
        public double CmPerUnit => 100.0 / Math.Pow(10, Stage);

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            Recompute();
        }

        public void Recompute()
        {
            var size = SizeSystem.Instance;
            if (size == null) return;

            double s = size.HeightCm / SizeSystem.StartHeightCm * Math.Pow(10, Stage);

            for (int guard = 0; guard < 12; guard++)
            {
                if (s < upThreshold && Stage < maxStage)
                {
                    Stage++;
                    s *= 10.0;
                    BodyScale = (float)s;
                    Rescale(10f);
                }
                else if (s > downThreshold && Stage > 0)
                {
                    Stage--;
                    s *= 0.1;
                    BodyScale = (float)s;
                    Rescale(0.1f);
                }
                else break;
            }

            BodyScale = (float)s;
        }

        void Rescale(float f)
        {
            if (worldRoot == null || player == null) return;

            Vector3 pivot = player.position;
            worldRoot.position = pivot + (worldRoot.position - pivot) * f;
            worldRoot.localScale *= f;
            Physics.SyncTransforms();

            Rescaled?.Invoke(f);
        }

        /// <summary>世界の外のもの（カメラなど）の位置を、シュムを中心に f 倍した位置へ動かす</summary>
        public Vector3 ScaleAroundPlayer(Vector3 p, float f)
        {
            if (player == null) return p;
            return player.position + (p - player.position) * f;
        }
    }
}
