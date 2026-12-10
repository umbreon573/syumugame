using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// どのシーンでも同じ「しくみ一式」を組み立てる：
    /// SizeSystem・WorldScaler・WorldRoot・光・シュム・ピア・カメラ・仲間の切りかえ・UI。
    /// ステージ（セア村など）は、これを作ってから worldRoot の下に地形を置く。
    /// </summary>
    public class GameRig
    {
        public SizeSystem size;
        public WorldScaler scaler;
        public Transform world;
        public Transform checkpoint;
        public PlayerController shumu;
        public PlayerController pia;
        public PartyManager party;
        public CameraRig cameraRig;
        /// <summary>今のステージの作業用データ（SaveSystem.Run）</summary>
        public SaveData run;

        public struct Options
        {
            public GameObject shumuPrefab;
            public GameObject piaPrefab;
            public bool withPia;
            public bool piaJoined;
            public ShrinkSpeed speed;
            public bool cursed;
            public Vector3 shumuStart;
            public float shumuYaw;
            public Vector3 piaStart;
            public float piaYaw;
        }

        public static GameRig Create(Options o)
        {
            var rig = new GameRig();

            var systems = new GameObject("Systems");
            rig.size = systems.AddComponent<SizeSystem>();
            rig.size.speed = o.speed;
            rig.size.cursed = o.cursed;
            rig.scaler = systems.AddComponent<WorldScaler>();

            rig.world = new GameObject("WorldRoot").transform;
            rig.scaler.worldRoot = rig.world;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.65f);

            new GameObject("GroundCollider", typeof(BoxCollider), typeof(GroundFollower));

            rig.checkpoint = new GameObject("Checkpoint").transform;
            rig.checkpoint.SetParent(rig.world, false);
            rig.checkpoint.localPosition = o.shumuStart + Vector3.up * 0.05f;

            // ---- シュム ----
            rig.shumu = BuildCharacter("Syumu", 0f, o.shumuPrefab, true);
            rig.shumu.transform.SetPositionAndRotation(rig.checkpoint.position, Quaternion.Euler(0f, o.shumuYaw, 0f));
            rig.shumu.GetComponent<PlayerStats>().checkpoint = rig.checkpoint;
            rig.shumu.gameObject.AddComponent<MagicCaster>();
            rig.shumu.gameObject.AddComponent<Barrier>();
            rig.scaler.player = rig.shumu.transform;

            // ---- ピア（120cmのまま） ----
            if (o.withPia)
            {
                rig.pia = BuildCharacter("Pia", 120f, o.piaPrefab, false);
                rig.pia.displayName = "ピア";
                rig.pia.transform.SetPositionAndRotation(o.piaStart + Vector3.up * 0.05f, Quaternion.Euler(0f, o.piaYaw, 0f));
                rig.pia.controlled = false;
                rig.pia.gameObject.AddComponent<CloverAttack>();
                rig.pia.gameObject.AddComponent<FollowerAI>();
                var ps = rig.pia.GetComponent<PlayerStats>();
                ps.isShumu = false;
                ps.maxHp = 120f;
            }

            // ---- カメラ ----
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.8f, 0.95f);
            camGo.AddComponent<AudioListener>();
            rig.cameraRig = camGo.AddComponent<CameraRig>();
            rig.cameraRig.target = rig.shumu;
            rig.shumu.cameraTransform = camGo.transform;
            if (rig.pia != null) rig.pia.cameraTransform = camGo.transform;

            // ---- 仲間・UI ----
            rig.party = systems.AddComponent<PartyManager>();
            rig.party.shumu = rig.shumu;
            rig.party.pia = rig.pia;
            rig.party.cameraRig = rig.cameraRig;
            rig.party.piaJoined = o.withPia && o.piaJoined;

            systems.AddComponent<GameUI>();
            systems.AddComponent<PauseMenu>();
            systems.AddComponent<DebugHud>().player = rig.shumu;

            ApplySave(rig, o);
            return rig;
        }

        /// <summary>
        /// 保存した身長・宝石・呪い・仲間を当てはめる。
        /// タイトルを通らずにシーンを直接再生したとき（SaveSystem.Data が空）は、シーンの設定のまま。
        /// </summary>
        static void ApplySave(GameRig rig, Options o)
        {
            rig.run = SaveSystem.BeginStage();
            if (SaveSystem.Data == null) return;
            var d = rig.run;
            rig.size.SetHeight(d.heightCm);
            rig.size.SetGems(d.gems);
            if (d.shrinkSpeed >= 0 && d.shrinkSpeed <= (int)ShrinkSpeed.Stop) rig.size.speed = (ShrinkSpeed)d.shrinkSpeed;
            rig.size.cursed |= d.cursed;
            rig.party.piaJoined = o.withPia && (o.piaJoined || d.piaJoined);
        }

        /// <summary>操作できるキャラを作る。順番が大事（PlayerController より前に Stats と Animator）</summary>
        static PlayerController BuildCharacter(string name, float fixedHeightCm, GameObject prefab, bool isShumu)
        {
            var go = new GameObject(name);
            go.AddComponent<CharacterController>();
            go.AddComponent<SyumuAnimator>();
            go.AddComponent<PlayerStats>();
            var pc = go.AddComponent<PlayerController>();
            pc.fixedHeightCm = fixedHeightCm;

            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            pc.model = model;

            if (prefab != null)
            {
                var m = Object.Instantiate(prefab, model);
                m.transform.localPosition = Vector3.zero;
                m.transform.localRotation = Quaternion.identity;
                foreach (var c in m.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            }
            else if (isShumu)
            {
                // 仮のシュム：魔法使いのローブ、立ち耳
                Shapes.Kemono(model, 120f, new Color(0.95f, 0.85f, 0.65f), new Color(0.35f, 0.45f, 0.85f), ears: 1);
            }
            else
            {
                // 仮のピア：クローバーの妖精。緑の服、頭に四つ葉
                var body = Shapes.Kemono(model, 120f, new Color(1f, 0.93f, 0.85f), new Color(0.35f, 0.7f, 0.4f), ears: 2);
                var leaf = Mats.Lit(new Color(0.3f, 0.75f, 0.3f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f + 45f;
                    Vector3 off = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.07f);
                    Shapes.Part(body, PrimitiveType.Sphere, leaf, new Vector3(0f, 1.22f, 0f) + off, new Vector3(0.1f, 0.03f, 0.1f));
                }
            }
            return pc;
        }
    }
}
