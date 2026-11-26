using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 「作る順番1・2」の確認用シーンを、素材なしで組み立てる。
    /// 空のシーンにこのコンポーネントを1つ置いて再生するだけでよい。
    /// （メニュー Syumu → 大きさテストシーンを作る でも作れる）
    ///
    /// 確かめること：120cmから0.01mmまで縮んでも、歩く・跳ぶ・カメラ・魔法が壊れないか。
    /// 地面には 30cm・10cm・2cm・5mm・1mm・0.2mm… の段差や草、粒を置いてあるので、
    /// どの大きさでも「ちょうど壁になるもの」が近くにある。
    /// </summary>
    public class SizeTestBootstrap : MonoBehaviour
    {
        [Tooltip("自分のシュムのFBX（プレハブ）。空なら仮の図形で作る")]
        public GameObject syumuModelPrefab;
        public ShrinkSpeed startSpeed = ShrinkSpeed.Normal;
        public int seed = 573;

        Transform world;

        void Awake()
        {
            Random.InitState(seed);

            // ---- 常駐のしくみ ----
            var systems = new GameObject("Systems");
            var size = systems.AddComponent<SizeSystem>();
            size.speed = startSpeed;
            var scaler = systems.AddComponent<WorldScaler>();

            // ---- 世界 ----
            world = new GameObject("WorldRoot").transform;
            scaler.worldRoot = world;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.65f);

            BuildWorld();

            // ---- シュム ----
            var checkpoint = new GameObject("Checkpoint").transform;
            checkpoint.SetParent(world, false);
            checkpoint.localPosition = new Vector3(0f, 0.05f, 0f);

            var player = BuildPlayer();
            player.transform.position = checkpoint.position;
            scaler.player = player.transform;
            player.GetComponent<PlayerStats>().checkpoint = checkpoint;

            // ---- カメラ ----
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.8f, 0.95f);
            camGo.AddComponent<AudioListener>();
            var rig = camGo.AddComponent<CameraRig>();
            rig.target = player;
            player.cameraTransform = camGo.transform;

            systems.AddComponent<DebugHud>().player = player;
        }

        // ------------------------------------------------------------

        PlayerController BuildPlayer()
        {
            var go = new GameObject("Syumu");
            go.AddComponent<CharacterController>();
            go.AddComponent<SyumuAnimator>();
            go.AddComponent<PlayerStats>();
            var pc = go.AddComponent<PlayerController>();
            go.AddComponent<MagicCaster>();
            go.AddComponent<Barrier>();

            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            pc.model = model;

            if (syumuModelPrefab != null)
            {
                var m = Instantiate(syumuModelPrefab, model);
                m.transform.localPosition = Vector3.zero;
                m.transform.localRotation = Quaternion.identity;
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            else
            {
                BuildPlaceholderSyumu(model);
            }

            return pc;
        }

        /// <summary>仮のシュム：120cm（1.2ユニット）。前が分かるように顔と耳と尻尾を付ける</summary>
        static void BuildPlaceholderSyumu(Transform model)
        {
            var fur = Mats.Lit(new Color(0.95f, 0.85f, 0.65f));
            var dark = Mats.Lit(new Color(0.35f, 0.25f, 0.2f));
            var robe = Mats.Lit(new Color(0.35f, 0.45f, 0.85f));

            Part(model, PrimitiveType.Capsule, robe, new Vector3(0f, 0.42f, 0f), new Vector3(0.48f, 0.42f, 0.42f));
            Part(model, PrimitiveType.Sphere, fur, new Vector3(0f, 0.95f, 0f), new Vector3(0.46f, 0.42f, 0.44f));
            Part(model, PrimitiveType.Sphere, fur, new Vector3(0f, 0.9f, 0.2f), new Vector3(0.2f, 0.15f, 0.16f)); // 口元
            Part(model, PrimitiveType.Sphere, dark, new Vector3(0f, 0.93f, 0.28f), new Vector3(0.06f, 0.05f, 0.05f)); // 鼻
            Part(model, PrimitiveType.Sphere, dark, new Vector3(-0.1f, 1.0f, 0.2f), new Vector3(0.05f, 0.07f, 0.04f)); // 目
            Part(model, PrimitiveType.Sphere, dark, new Vector3(0.1f, 1.0f, 0.2f), new Vector3(0.05f, 0.07f, 0.04f));
            var earL = Part(model, PrimitiveType.Capsule, fur, new Vector3(-0.15f, 1.2f, -0.02f), new Vector3(0.1f, 0.12f, 0.06f));
            earL.localRotation = Quaternion.Euler(0f, 0f, 20f);
            var earR = Part(model, PrimitiveType.Capsule, fur, new Vector3(0.15f, 1.2f, -0.02f), new Vector3(0.1f, 0.12f, 0.06f));
            earR.localRotation = Quaternion.Euler(0f, 0f, -20f);
            var tail = Part(model, PrimitiveType.Capsule, fur, new Vector3(0f, 0.35f, -0.3f), new Vector3(0.12f, 0.2f, 0.12f));
            tail.localRotation = Quaternion.Euler(-50f, 0f, 0f);
        }

        // ------------------------------------------------------------

        void BuildWorld()
        {
            var grass = Mats.Lit(new Color(0.45f, 0.68f, 0.35f));
            var dirt = Mats.Lit(new Color(0.6f, 0.5f, 0.38f));
            var stone = Mats.Lit(new Color(0.65f, 0.65f, 0.68f));
            var wood = Mats.Lit(new Color(0.62f, 0.42f, 0.25f));
            var roof = Mats.Lit(new Color(0.75f, 0.3f, 0.25f));
            var blade = Mats.Lit(new Color(0.3f, 0.6f, 0.25f));
            var gemMat = Mats.Lit(new Color(0.3f, 0.95f, 0.85f));
            var dummyMat = Mats.Lit(new Color(0.85f, 0.3f, 0.35f));
            var village = Mats.Transparent(new Color(1f, 0.9f, 0.4f, 0.12f));

            // 地面（200m四方）。見た目だけで、当たり判定は GroundFollower が足元に置く
            Part(world, PrimitiveType.Cube, grass, new Vector3(0f, -0.5f, 0f), new Vector3(200f, 1f, 200f));
            new GameObject("GroundCollider", typeof(BoxCollider), typeof(GroundFollower));

            // セア村の範囲と家
            var zone = Part(world, PrimitiveType.Cube, village, new Vector3(-12f, 2f, 0f), new Vector3(16f, 4f, 16f));
            zone.gameObject.name = "VillageZone";
            zone.gameObject.AddComponent<VillageZone>();
            Part(world, PrimitiveType.Cube, wood, new Vector3(-14f, 1.25f, 3f), new Vector3(4f, 2.5f, 4f), keepCollider: true);
            var r = Part(world, PrimitiveType.Cube, roof, new Vector3(-14f, 3f, 3f), new Vector3(3f, 3f, 4.2f), keepCollider: true);
            r.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Part(world, PrimitiveType.Cube, wood, new Vector3(-9f, 0.4f, -4f), new Vector3(1.2f, 0.8f, 0.6f), keepCollider: true); // 机

            // 段差の列（右）：30cm、10cm、2cm、5mm、1mm、0.2mm
            float[] steps = { 0.3f, 0.1f, 0.02f, 0.005f, 0.001f, 0.0002f };
            float x = 2f;
            foreach (float h in steps)
            {
                Part(world, PrimitiveType.Cube, stone, new Vector3(x, h * 0.5f, 3f), new Vector3(Mathf.Max(h * 6f, 0.003f), h, 2f), keepCollider: true);
                x += Mathf.Max(h * 10f, 0.6f);
            }

            // 坂
            var ramp = Part(world, PrimitiveType.Cube, dirt, new Vector3(4f, 0.4f, -6f), new Vector3(2f, 0.1f, 6f), keepCollider: true);
            ramp.localRotation = Quaternion.Euler(-14f, 0f, 0f);

            // 草むら（前）：小さくなると壁になる
            for (int i = 0; i < 160; i++)
            {
                float h = Random.Range(0.15f, 0.4f);
                var p = new Vector3(Random.Range(-4f, 4f), h * 0.5f, Random.Range(6f, 12f));
                var b = Part(world, PrimitiveType.Cube, blade, p, new Vector3(0.012f, h, 0.012f), keepCollider: true);
                b.localRotation = Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 180f), Random.Range(-8f, 8f));
            }

            // 足元の粒（スタート地点のまわり）：1mm〜0.05mmの「石ころ」
            for (int i = 0; i < 400; i++)
            {
                float d = Mathf.Pow(10f, Random.Range(-4.3f, -3f)); // 0.05mm〜1mm
                var p = new Vector3(Random.Range(-0.4f, 0.4f), d * 0.4f, Random.Range(-0.4f, 0.4f));
                Part(world, PrimitiveType.Sphere, stone, p, Vector3.one * d, keepCollider: true);
            }
            // ほこりのような、とても小さい粒（0.01mm〜0.03mm）
            for (int i = 0; i < 300; i++)
            {
                float d = Mathf.Pow(10f, Random.Range(-5f, -4.5f));
                var p = new Vector3(Random.Range(-0.03f, 0.03f), d * 0.4f, Random.Range(-0.03f, 0.03f));
                Part(world, PrimitiveType.Sphere, dirt, p, Vector3.one * d, keepCollider: true);
            }

            // 宝石
            Vector3[] gems =
            {
                new Vector3(0f, 0.25f, -3f), new Vector3(-10f, 0.25f, -2f), new Vector3(6f, 0.25f, 0f),
                new Vector3(0f, 0.25f, 14f), new Vector3(-3f, 0.25f, 9f), new Vector3(9f, 0.25f, -8f),
            };
            foreach (var g in gems)
            {
                var t = Part(world, PrimitiveType.Cube, gemMat, g, Vector3.one * 0.2f);
                t.localRotation = Quaternion.Euler(45f, 0f, 45f);
                t.gameObject.name = "Gem";
                t.gameObject.AddComponent<Gem>();
            }
            // 小さくなってから拾う宝石（2cmと2mm）
            var small1 = Part(world, PrimitiveType.Cube, gemMat, new Vector3(0.3f, 0.01f, 0.3f), Vector3.one * 0.01f);
            small1.gameObject.AddComponent<Gem>();
            var small2 = Part(world, PrimitiveType.Cube, gemMat, new Vector3(-0.05f, 0.001f, 0.05f), Vector3.one * 0.001f);
            small2.gameObject.AddComponent<Gem>();

            // 練習用の的（大きい・ふつう・小さい）
            Dummy(world, dummyMat, new Vector3(-2f, 0f, -8f), 1.6f);
            Dummy(world, dummyMat, new Vector3(1f, 0f, -8f), 0.8f);
            Dummy(world, dummyMat, new Vector3(0.15f, 0f, -0.15f), 0.02f);
        }

        static void Dummy(Transform parent, Material m, Vector3 groundPos, float height)
        {
            var t = Part(parent, PrimitiveType.Capsule, m, groundPos + Vector3.up * height * 0.5f,
                new Vector3(height * 0.45f, height * 0.5f, height * 0.45f), keepCollider: true);
            t.gameObject.name = "TrainingDummy";
            t.gameObject.AddComponent<TrainingDummy>();
        }

        static Transform Part(Transform parent, PrimitiveType type, Material m, Vector3 localPos, Vector3 localScale, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            if (!keepCollider) Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = m;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localScale = localScale;
            return t;
        }
    }
}
