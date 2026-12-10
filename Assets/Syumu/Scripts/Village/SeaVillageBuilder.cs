using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// エリア1「セア村」を、仮の図形で組み立てる（配置は試作7と同じ）。
    /// 空のシーンにこのコンポーネントを1つ置いて再生するだけでよい。
    /// （メニュー Syumu → セア村シーンを作る でも作れる）
    ///
    /// 流れ：
    ///  1. 村の入口から始まる。まだ呪いにはかかっていない（縮まない）
    ///  2. ピアに近づくと仲間になる（Qで交代）
    ///  3. 住人と話せる（シュムの大きさでせりふが変わる）
    ///  4. 右の2けんめの家の前の床板に、光るすき間（中身は手順4）
    ///  5. 出口の手前でリオンが現れ、縮む呪いをかける
    ///  6. 出口の門をくぐるとクリア
    ///
    /// 座標：道は X -5〜5、入口 Z=+6 から出口 Z=-46 へ -Z 方向に進む（1ユニット＝1m）
    /// </summary>
    public class SeaVillageBuilder : MonoBehaviour
    {
        public GameObject syumuModelPrefab;
        public GameObject piaModelPrefab;
        public ShrinkSpeed shrinkSpeed = ShrinkSpeed.Normal;
        public int seed = 1;

        Transform world;
        Material grass, path, wood, woodDark, plank, glass, stone, fence, leaf, trunk;

        void Awake()
        {
            Random.InitState(seed);

            var rig = GameRig.Create(new GameRig.Options
            {
                shumuPrefab = syumuModelPrefab,
                piaPrefab = piaModelPrefab,
                withPia = true,
                piaJoined = false,
                speed = shrinkSpeed,
                cursed = false,                     // リオンに呪いをかけられるまで縮まない
                shumuStart = new Vector3(0f, 0f, 5f),
                shumuYaw = 180f,
                piaStart = new Vector3(0.9f, 0f, -4.6f),
                piaYaw = 160f,
            });
            world = rig.world;

            // クリアしたあとに戻ってきたときは、呪いと仲間になる場面をくり返さない
            bool revisit = rig.run != null && rig.run.IsCleared(Stages.SeaVillage);
            if (rig.party.piaJoined)
                rig.pia.Teleport(rig.shumu.transform.position - rig.shumu.transform.forward * rig.pia.WorldHeight
                                 + Vector3.right * 0.6f);
            else
                rig.pia.gameObject.AddComponent<PiaJoinEvent>();

            MakeMaterials();
            BuildGround();
            BuildHouses();
            BuildFloorGap();
            BuildNpcs();
            var rion = BuildRion();

            if (!revisit && !rig.size.cursed)
            {
                var curse = new GameObject("RionCurse").AddComponent<RionCurseEvent>();
                curse.transform.SetParent(world, false);
                curse.transform.localPosition = new Vector3(0f, 0f, -36f);
                curse.rion = rion;
                curse.piaJoin = rig.pia.GetComponent<PiaJoinEvent>();
            }
            else rion.gameObject.SetActive(false);
            StartCoroutine(MoveCheckpointAfterCurse(rig.checkpoint));

            BuildExitGate(-46f);

            var gem = Shapes.Part(world, PrimitiveType.Cube, Mats.Lit(new Color(0.3f, 0.95f, 0.85f)),
                new Vector3(-3.6f, 0.25f, -40f), Vector3.one * 0.2f, euler: new Vector3(45, 0, 45));
            gem.name = "Gem";
            gem.gameObject.AddComponent<Gem>().id = "sea_gem_exit";

            var zone = Shapes.Part(world, PrimitiveType.Cube, Mats.Transparent(new Color(0, 0, 0, 0)),
                new Vector3(0f, 2f, -21f), new Vector3(12f, 6f, 60f));
            zone.name = "VillageZone";
            zone.GetComponent<Renderer>().enabled = false;
            zone.gameObject.AddComponent<VillageZone>().villageName = "セア村";

            if (revisit)
                GameUI.Say(new[]
                {
                    new Line("", "セア村にもどってきた。呪いはまだ解けていない。"),
                    new Line("", "村の中では、縮むのがゆっくりになる。出口の門から先へ進める。"),
                });
            else
                GameUI.Say(new[]
                {
                    new Line("", "セア村。ヘクタールの森に、すにゃいむきんぐが出たらしい。"),
                    new Line("", "森へ行く前に、ピアに声をかけよう。"),
                });
        }

        System.Collections.IEnumerator MoveCheckpointAfterCurse(Transform cp)
        {
            while (SizeSystem.Instance != null && !SizeSystem.Instance.cursed) yield return null;
            cp.localPosition = new Vector3(0f, 0.05f, -24f);
        }

        void MakeMaterials()
        {
            grass = Mats.Lit(new Color(0.47f, 0.7f, 0.38f));
            path = Mats.Lit(new Color(0.78f, 0.68f, 0.5f));
            wood = Mats.Lit(new Color(0.62f, 0.44f, 0.28f));
            woodDark = Mats.Lit(new Color(0.42f, 0.28f, 0.18f));
            plank = Mats.Lit(new Color(0.66f, 0.48f, 0.3f));
            glass = Mats.Lit(new Color(0.75f, 0.88f, 0.98f));
            stone = Mats.Lit(new Color(0.55f, 0.45f, 0.4f));
            fence = Mats.Lit(new Color(0.55f, 0.4f, 0.26f));
            leaf = Mats.Lit(new Color(0.3f, 0.55f, 0.3f));
            trunk = Mats.Lit(new Color(0.45f, 0.32f, 0.2f));
        }

        // ------------------------------------------------------------

        void BuildGround()
        {
            // 見た目の地面（当たり判定は GroundFollower）
            Shapes.Part(world, PrimitiveType.Cube, grass, new Vector3(0f, -0.5f, -20f), new Vector3(120f, 1f, 120f));
            Shapes.Part(world, PrimitiveType.Cube, path, new Vector3(0f, -0.49f, -21f), new Vector3(3f, 1f, 58f));

            // 村を囲む木のさく（高さ2.5m）
            Shapes.Box(world, fence, 5f, 5.6f, 0f, 2.5f, -50f, 8f);
            Shapes.Box(world, fence, -5.6f, -5f, 0f, 2.5f, -50f, 8f);
            Shapes.Box(world, fence, -5.6f, 5.6f, 0f, 2.5f, 8f, 8.6f);
            Shapes.Box(world, fence, -5.6f, 5.6f, 0f, 2.5f, -50.6f, -50f);

            // 道のわきの低いさく
            foreach (float z in new[] { -2f, -17f, -33f })
                Shapes.Box(world, fence, -1.9f, -1.7f, 0f, 0.45f, z - 1.2f, z + 1.2f);

            // まわりの木
            for (int i = 0; i < 70; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                float x = side * Random.Range(8f, 22f);
                float z = Random.Range(-70f, 25f);
                float h = Random.Range(3.5f, 6f);
                Shapes.Part(world, PrimitiveType.Cylinder, trunk, new Vector3(x, h * 0.3f, z), new Vector3(0.4f, h * 0.3f, 0.4f));
                Shapes.Part(world, PrimitiveType.Sphere, leaf, new Vector3(x, h * 0.75f, z), new Vector3(h * 0.6f, h * 0.55f, h * 0.6f));
            }

            // 小さくなったときの足もとの小石と草
            for (int i = 0; i < 300; i++)
            {
                var p = new Vector3(Random.Range(-4.8f, 4.8f), 0f, Random.Range(-48f, 7f));
                if (Random.value < 0.5f)
                {
                    float d = Mathf.Pow(10f, Random.Range(-2.3f, -1.3f));  // 5mm〜5cm
                    Shapes.Part(world, PrimitiveType.Sphere, stone, p + Vector3.up * d * 0.3f, new Vector3(d, d * 0.7f, d), collider: true);
                }
                else
                {
                    float h = Random.Range(0.05f, 0.2f);
                    Shapes.Part(world, PrimitiveType.Cube, leaf, p + Vector3.up * h * 0.5f, new Vector3(0.008f, h, 0.008f), collider: true,
                        euler: new Vector3(Random.Range(-10f, 10f), Random.Range(0f, 180f), 0f));
                }
            }
        }

        void BuildHouses()
        {
            // 右がわ（ドアは -X 向き）
            House(2.3f, -7f, 2.5f, 3.2f, 2.3f, -1, new Color(0.78f, 0.36f, 0.28f));
            House(2.3f, -21f, 2.6f, 3.6f, 2.6f, -1, new Color(0.4f, 0.48f, 0.7f));
            House(2.4f, -37f, 2.4f, 3.2f, 2.2f, -1, new Color(0.78f, 0.36f, 0.28f));
            // 左がわ（ドアは +X 向き）。緑の屋根がピアの家
            House(-4.8f, -14f, 2.5f, 3.4f, 2.4f, 1, new Color(0.36f, 0.62f, 0.4f));
            House(-4.8f, -29f, 2.5f, 3.2f, 2.2f, 1, new Color(0.4f, 0.48f, 0.7f));
            House(-4.7f, -43.5f, 2.3f, 3f, 2.0f, 1, new Color(0.78f, 0.36f, 0.28f));
        }

        /// <summary>切妻屋根の家。face +1 ならドアが +X 側</summary>
        void House(float x0, float z0, float w, float d, float h, int face, Color roofColor)
        {
            var wall = Mats.Lit(new Color(0.93f, 0.87f, 0.75f));
            Shapes.Box(world, wall, x0, x0 + w, 0f, h, z0, z0 + d);
            Shapes.Box(world, stone, x0 - 0.05f, x0 + w + 0.05f, 0f, 0.25f, z0 - 0.05f, z0 + d + 0.05f, collider: false);

            float fx = face > 0 ? x0 + w + 0.02f : x0 - 0.02f, zc = z0 + d * 0.5f;
            Shapes.Box(world, woodDark, fx - 0.02f, fx + 0.02f, 0f, 1.45f, zc - 0.45f, zc + 0.45f, collider: false);
            Shapes.Box(world, glass, fx - 0.02f, fx + 0.02f, 1.0f, 1.5f, zc - 1.25f, zc - 0.75f, collider: false);
            Shapes.Box(world, glass, fx - 0.02f, fx + 0.02f, 1.0f, 1.5f, zc + 0.75f, zc + 1.25f, collider: false);

            float rr = w / Mathf.Sqrt(2f) + 0.18f;
            Shapes.Part(world, PrimitiveType.Cube, Mats.Lit(roofColor), new Vector3(x0 + w * 0.5f, h, zc),
                new Vector3(rr, rr, d + 0.35f), collider: true, euler: new Vector3(0f, 0f, 45f));
        }

        void BuildFloorGap()
        {
            // 右の2けんめの家の前の床板。光るすき間がミクロ・ナノへの入口
            Shapes.Box(world, plank, 1.45f, 2.3f, 0f, 0.03f, -20.6f, -17.8f);
            foreach (float z in new[] { -20.0f, -19.3f, -18.6f })
                Shapes.Box(world, woodDark, 1.45f, 2.3f, 0.03f, 0.033f, z - 0.01f, z + 0.01f, collider: false);

            var glow = Shapes.Part(world, PrimitiveType.Cube, Mats.Unlit(new Color(1f, 0.9f, 0.5f)),
                new Vector3(1.85f, 0.031f, -19.65f), new Vector3(0.5f, 0.004f, 0.012f));
            var spot = new GameObject("FloorGap").AddComponent<GapSpot>();
            spot.transform.SetParent(world, false);
            spot.transform.localPosition = new Vector3(1.85f, 0.03f, -19.65f);
            spot.glow = glow.GetComponent<Renderer>();

            // すき間の中の世界。村から300m離れた場所に、本当の大きさで置く
            GapStage.Create(world, new Vector3(300f, 0f, 0f), spot.transform);
        }

        void BuildNpcs()
        {
            AddNpc("リクス", 60f, new Vector3(-1.2f, 0f, -20.5f), 63f, new Color(0.95f, 0.7f, 0.4f), new Color(0.9f, 0.4f, 0.3f), 1,
                "よう、シュム！ ピアと森に行くのか？ オレもいつか、でっかい冒険に行くんだぜ！",
                "あれ？ シュム、なんか縮んでねーか!? オレとあんまり変わんねーじゃん！",
                "うおっ、シュムちっちぇー！ オレのほうがでっかいぜ！ ふまねーように気をつけるからな！");
            var fairon = AddNpc("ファイロン", 134f, new Vector3(-1.0f, 0f, -13.5f), 52f, new Color(0.9f, 0.88f, 0.95f), new Color(0.3f, 0.35f, 0.6f), 3,
                "シュム、こんにちは。ぴょんぴょん、おさんぽ中なの。",
                "あれ…？ シュム、ちょっと小さくなった？",
                "…ちっちゃいね。ふまないように、そっとぴょんぴょんするね。");
            fairon.habit = Npc.Habit.Hop;
            var kurou = AddNpc("クロー", 161f, new Vector3(1.05f, 0f, -30.5f), -57f, new Color(0.18f, 0.16f, 0.2f), new Color(0.3f, 0.25f, 0.35f), 1,
                "……魔法使いか。村の外は、気をつけろ。",
                "……おまえ、背が縮んでないか？",
                "小さいな。羽ばたくと、とばしてしまいそうだ。少し離れてろ。");
            kurou.habit = Npc.Habit.WingWind;
            var wingM = Mats.Lit(new Color(0.12f, 0.1f, 0.14f));
            foreach (int s in new[] { -1, 1 })
                Shapes.Part(kurou.body, PrimitiveType.Cube, wingM, new Vector3(0.32f * s, 0.75f, -0.22f), new Vector3(0.5f, 0.5f, 0.04f),
                    euler: new Vector3(0f, -30f * s, 20f * s));
            AddNpc("シオン", 150f, new Vector3(1.6f, 0f, -9.5f), -74f, new Color(0.97f, 0.96f, 0.93f), new Color(0.8f, 0.6f, 0.4f), 3,
                "シュム、ピアちゃんと森へ行くのかい？ 気をつけるんだよ。",
                "おや、シュム……背が縮んでないかい？",
                "ん？ 小さいのがいるな。踏まれないように気をつけな。");
            AddNpc("ルカ", 150f, new Vector3(-1.4f, 0f, -25f), 74f, new Color(0.32f, 0.3f, 0.36f), new Color(0.6f, 0.5f, 0.4f), 3,
                "そういえば、村の出口にライオンの子がいたよ。いつもの元気がなくて、目がうつろでね……。",
                "ライオンの子？ さっきまで出口にいたけど……。",
                "ずいぶん小さいのがいるな。");
        }

        Npc AddNpc(string name, float heightCm, Vector3 pos, float yaw, Color fur, Color cloth, int ears, string large, string medium, string small)
        {
            var go = new GameObject(name);
            go.transform.SetParent(world, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            var body = Shapes.Kemono(go.transform, heightCm, fur, cloth, ears);
            // 当たり判定（ぶつかって通れない）
            var col = go.AddComponent<CapsuleCollider>();
            col.height = heightCm / 100f;
            col.radius = heightCm / 100f * 0.2f;
            col.center = new Vector3(0f, col.height * 0.5f, 0f);

            var npc = go.AddComponent<Npc>();
            npc.npcName = name;
            npc.heightCm = heightCm;
            npc.lineLarge = large;
            npc.lineMedium = medium;
            npc.lineSmall = small;
            npc.body = body;
            return npc;
        }

        Transform BuildRion()
        {
            // カラドスに操られたリオン（80cm・ライオンの子）。出口の手前に、うつろな目で立っている
            var go = new GameObject("Rion");
            go.transform.SetParent(world, false);
            go.transform.localPosition = new Vector3(0f, 0f, -38.2f);
            var body = Shapes.Kemono(go.transform, 80f, new Color(0.95f, 0.75f, 0.35f), new Color(0.55f, 0.3f, 0.6f), ears: 2);
            Shapes.Part(body, PrimitiveType.Sphere, Mats.Lit(new Color(0.8f, 0.45f, 0.2f)),
                new Vector3(0f, 0.95f, -0.04f), new Vector3(0.62f, 0.58f, 0.5f));   // たてがみ
            Shapes.Part(body, PrimitiveType.Sphere, Mats.Unlit(new Color(0.6f, 0.3f, 0.9f)),
                new Vector3(0f, 1.0f, 0.3f), new Vector3(0.26f, 0.05f, 0.02f));     // うつろな紫の目
            return go.transform;
        }

        void BuildExitGate(float z)
        {
            Shapes.Box(world, wood, -3.2f, -2.8f, 0f, 2.7f, z - 0.2f, z + 0.2f);
            Shapes.Box(world, wood, 2.8f, 3.2f, 0f, 2.7f, z - 0.2f, z + 0.2f);
            Shapes.Box(world, wood, -3.3f, 3.3f, 2.45f, 2.85f, z - 0.26f, z + 0.26f);
            Shapes.Box(world, Mats.Lit(new Color(0.96f, 0.88f, 0.62f)), -1.3f, 1.3f, 1.95f, 2.42f, z - 0.06f, z + 0.06f, collider: false);

            var gate = new GameObject("ExitGate").AddComponent<ExitGate>();
            gate.transform.SetParent(world, false);
            gate.transform.localPosition = new Vector3(0f, 0f, z);
        }
    }
}
