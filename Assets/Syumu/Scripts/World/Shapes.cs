using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 仮の図形（箱・球・カプセル）で、地形やキャラを組み立てる道具。
    /// FBXモデルやProBuilderのステージに置きかえたら使わなくてよい。
    /// </summary>
    public static class Shapes
    {
        public static Transform Part(Transform parent, PrimitiveType type, Material m, Vector3 localPos, Vector3 localScale,
            bool collider = false, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = m;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localScale = localScale;
            if (euler.HasValue) t.localRotation = Quaternion.Euler(euler.Value);
            return t;
        }

        /// <summary>x0〜x1, y0〜y1, z0〜z1 の箱（試作の solid と同じ書き方）</summary>
        public static Transform Box(Transform parent, Material m, float x0, float x1, float y0, float y1, float z0, float z1, bool collider = true)
        {
            return Part(parent, PrimitiveType.Cube, m,
                new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), collider);
        }

        /// <summary>
        /// ケモノの仮の体。高さ heightCm、足元が原点、前が +Z。
        /// ears：耳の形（0 なし、1 立ち耳、2 丸耳、3 垂れ耳）
        /// </summary>
        public static Transform Kemono(Transform parent, float heightCm, Color fur, Color cloth, int ears = 1, bool tail = true)
        {
            var root = new GameObject("Body").transform;
            root.SetParent(parent, false);
            float k = heightCm / 120f;      // 120cmのシュムと同じ形を、身長に合わせて大きくする
            root.localScale = Vector3.one * k;

            var furM = Mats.Lit(fur);
            var clothM = Mats.Lit(cloth);
            var dark = Mats.Lit(new Color(0.2f, 0.15f, 0.15f));

            Part(root, PrimitiveType.Capsule, clothM, new Vector3(0f, 0.42f, 0f), new Vector3(0.48f, 0.42f, 0.42f));
            Part(root, PrimitiveType.Sphere, furM, new Vector3(0f, 0.95f, 0f), new Vector3(0.46f, 0.42f, 0.44f));
            Part(root, PrimitiveType.Sphere, furM, new Vector3(0f, 0.9f, 0.2f), new Vector3(0.2f, 0.15f, 0.16f));
            Part(root, PrimitiveType.Sphere, dark, new Vector3(0f, 0.93f, 0.28f), new Vector3(0.06f, 0.05f, 0.05f));
            Part(root, PrimitiveType.Sphere, dark, new Vector3(-0.1f, 1.0f, 0.2f), new Vector3(0.05f, 0.07f, 0.04f));
            Part(root, PrimitiveType.Sphere, dark, new Vector3(0.1f, 1.0f, 0.2f), new Vector3(0.05f, 0.07f, 0.04f));

            if (ears == 1)
            {
                Part(root, PrimitiveType.Capsule, furM, new Vector3(-0.15f, 1.2f, -0.02f), new Vector3(0.1f, 0.12f, 0.06f), euler: new Vector3(0, 0, 20));
                Part(root, PrimitiveType.Capsule, furM, new Vector3(0.15f, 1.2f, -0.02f), new Vector3(0.1f, 0.12f, 0.06f), euler: new Vector3(0, 0, -20));
            }
            else if (ears == 2)
            {
                Part(root, PrimitiveType.Sphere, furM, new Vector3(-0.17f, 1.12f, -0.02f), new Vector3(0.13f, 0.13f, 0.06f));
                Part(root, PrimitiveType.Sphere, furM, new Vector3(0.17f, 1.12f, -0.02f), new Vector3(0.13f, 0.13f, 0.06f));
            }
            else if (ears == 3)
            {
                Part(root, PrimitiveType.Capsule, furM, new Vector3(-0.24f, 0.95f, 0f), new Vector3(0.08f, 0.14f, 0.06f), euler: new Vector3(0, 0, -15));
                Part(root, PrimitiveType.Capsule, furM, new Vector3(0.24f, 0.95f, 0f), new Vector3(0.08f, 0.14f, 0.06f), euler: new Vector3(0, 0, 15));
            }

            if (tail)
                Part(root, PrimitiveType.Capsule, furM, new Vector3(0f, 0.35f, -0.3f), new Vector3(0.12f, 0.2f, 0.12f), euler: new Vector3(-50, 0, 0));
            return root;
        }
    }
}
