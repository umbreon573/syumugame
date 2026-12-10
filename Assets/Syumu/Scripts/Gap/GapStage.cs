using System.Collections.Generic;
using UnityEngine;

namespace Syumu
{
    /// <summary>涙のかけらなど、ステージをまたいで持っていくもの（保存は SaveSystem が出し入れする）</summary>
    public static class Progress
    {
        public const int TotalTears = 11;
        public static readonly HashSet<string> Tears = new HashSet<string>();
        public static void Reset() => Tears.Clear();
    }

    /// <summary>
    /// セア村の床板のすき間（ミクロ0.1mm → ナノ0.01mm）。配置と数値は試作6・7と同じ。
    ///
    /// ・ミクロの台（micro）は 1単位 = 1/12mm。シュム0.1mm = 1.2単位
    /// ・ナノの台（nano）はミクロの台の子で、1/10の大きさ・90度回してすき間の奥に置く
    /// ・どちらも worldRoot の子。世界を何倍にしても、中の数字は試作と同じまま
    ///
    /// 流れ：入る → シュムが0.1mmになる → 奥の細いわれ目で0.01mmになりナノへ
    ///       → 涙のかけら2つ → 入口の光から外へ。宝石を使って、入る前の身長まで戻る（0個なら消える）
    /// </summary>
    public class GapStage : MonoBehaviour
    {
        public static GapStage Instance { get; private set; }

        /// <summary>画面に出す状態（しずか・足音・見つかった など）</summary>
        public static string Status { get; private set; } = "";

        public Transform micro;
        public Transform nano;
        [Tooltip("村の中の、光るすき間（出てくる場所）")]
        public Transform outsideSpot;

        public bool Inside { get; private set; }

        // 試作の数値（ミクロの単位）
        static readonly Vector3 MicroStart = new Vector3(0f, 0.05f, 1.5f);
        static readonly Vector3 NanoStart = new Vector3(16.35f, 0.05f, 165f);
        const float NanoX = 15.8f;                 // これより奥（+X）はナノ
        static readonly float[] Noise = { 0.9f, 3f, 8f, 13f };   // 止まる・しゃがむ・歩く・走る
        const float NoiseLand = 10f, NoiseFire = 13f;
        const double MicroCm = 0.01, NanoCm = 0.001;

        readonly List<GapEnemy> enemies = new List<GapEnemy>();
        readonly List<Vector3> bunnies = new List<Vector3>();     // ミクロ (x, z, r)：綿ぼこり
        readonly List<Vector3> nanoCover = new List<Vector3>();   // ナノ (x, z, r)：花粉・カビ
        readonly List<TearShard> tears = new List<TearShard>();

        Transform ring;
        Material ringMat;
        double heightBefore;
        Vector3 piaLocal;
        GameObject groundCollider;
        float pulse;
        bool wasGrounded = true;
        int confirmFrame = -100;
        Color oldBg, oldAmbient;
        int caught;

        PlayerController Shumu => PartyManager.Instance != null ? PartyManager.Instance.shumu : null;

        public bool InNano
        {
            get
            {
                var s = Shumu;
                return s != null && micro.InverseTransformPoint(s.transform.position).x > NanoX;
            }
        }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; MagicCaster.FireCast -= OnFire; }
        void Start() => MagicCaster.FireCast += OnFire;

        /// <summary>シュムの位置を、parent（ミクロかナノの台）の座標で</summary>
        public Vector3 ShumuLocal(Transform parent) => parent.InverseTransformPoint(Shumu.transform.position);

        // ============================================================
        // 入る・出る
        // ============================================================

        /// <summary>光るすき間で G を押したとき</summary>
        public void RequestEnter()
        {
            var size = SizeSystem.Instance;
            var party = PartyManager.Instance;
            if (size == null || party == null || Inside) return;

            if (size.Gems <= 0 && Time.frameCount - confirmFrame > 600)
            {
                // 宝石なしで入ると、出てきたときに大きく戻れず消えてしまう。一度だけ止める
                confirmFrame = Time.frameCount;
                var warn = new List<Line>
                {
                    new Line("", "床板のすき間から、かすかな光がもれている。"),
                    new Line("", "<b>宝石を持っていない！</b> 中でも呪いで縮みつづけ、外に出ても小さいまま。宝石がないと、出たとたんに消えてしまう。"),
                };
                if (party.piaJoined) warn.Add(new Line("ピア", "宝石、ちゃんと持ってる？ 持ってないなら、先に探そうよ。"));
                warn.Add(new Line("", "（それでも入るなら、もう一度 G）"));
                GameUI.Say(warn);
                return;
            }

            var lines = new List<Line>
            {
                new Line("", "床板のすき間に入る。中は0.1mmの世界。いちばん奥の細いわれ目の先は、0.01mmのナノの世界だ。"),
                new Line("", "ダニには目がない。足音のゆれ（足もとの輪）で気づく。しゃがむ（C）と輪が小さくなり、綿ぼこりの中なら見つからない。"),
                new Line("", "クマムシには目がある。花粉やカビのかげに入れば見えない。走ると見つかりやすい。"),
                new Line("", $"中でも呪いで縮みつづける。0.001mmを切ると消える。いまの宝石は{size.Gems}個。"),
            };
            if (party.piaJoined) lines.Add(new Line("ピア", "わたしは入れないから、ここで待ってるね。"));
            GameUI.Say(lines, Enter);
        }

        void Enter()
        {
            var size = SizeSystem.Instance;
            var party = PartyManager.Instance;
            var shumu = party.shumu;
            var world = WorldScaler.Instance.worldRoot;

            heightBefore = size.HeightCm;
            if (party.pia != null)
            {
                piaLocal = world.InverseTransformPoint(party.pia.transform.position);
                party.pia.gameObject.SetActive(false);
            }
            var gf = FindFirstObjectByType<GroundFollower>();
            groundCollider = gf != null ? gf.gameObject : null;
            if (groundCollider != null) groundCollider.SetActive(false);

            Inside = true;
            size.inGap = true;
            // 先に移ってから縮む（世界を戻す中心がすき間の中になる）
            shumu.Teleport(micro.TransformPoint(MicroStart));
            size.SetHeight(System.Math.Min(size.HeightCm, MicroCm));
            WorldScaler.Instance.Recompute();

            shumu.allowCrouch = true;
            shumu.speedMultiplier = 1.4f;   // 試作の歩き3.6単位/秒に合わせる
            var caster = shumu.GetComponent<MagicCaster>();
            if (caster != null) { caster.onlyFire = true; caster.fireLife = 3f; }

            var cam = Camera.main;
            if (cam != null) { oldBg = cam.backgroundColor; cam.backgroundColor = new Color(0.17f, 0.12f, 0.1f); }
            oldAmbient = RenderSettings.ambientLight;
            RenderSettings.ambientLight = new Color(0.45f, 0.38f, 0.33f);

            caught = 0;
            ResetEnemies();
            ring.gameObject.SetActive(true);
            GameUI.Toast("0.1mmまで縮んだ。床のすき間の世界だ");
        }

        void Exit()
        {
            var size = SizeSystem.Instance;
            var party = PartyManager.Instance;
            var shumu = party.shumu;
            var world = WorldScaler.Instance.worldRoot;

            double tiny = size.HeightCm, h = tiny;
            int used = 0;
            while (h < heightBefore - 1e-9 && used < size.Gems) { h = System.Math.Min(heightBefore, h + SizeSystem.GemGainCm); used++; }
            size.SpendGems(used);

            Inside = false;
            size.inGap = false;
            ring.gameObject.SetActive(false);
            Status = "";

            // 先に大きく戻してから外へ移る（遠い場所へ移ってから戻すと、数字が粗くなる）
            if (used > 0) size.SetHeight(h);
            WorldScaler.Instance.Recompute();
            shumu.Teleport(outsideSpot.position + Vector3.up * shumu.WorldHeight * 0.05f);

            shumu.allowCrouch = false;
            shumu.speedMultiplier = 1f;
            var caster = shumu.GetComponent<MagicCaster>();
            if (caster != null) { caster.onlyFire = false; caster.fireLife = 4.5f; }

            if (groundCollider != null) groundCollider.SetActive(true);
            if (party.pia != null)
            {
                party.pia.gameObject.SetActive(true);
                party.pia.Teleport(world.TransformPoint(piaLocal));
            }
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = oldBg;
            RenderSettings.ambientLight = oldAmbient;

            if (used == 0 && tiny < heightBefore)
            {
                GameUI.Say(new[]
                {
                    new Line("", $"すき間から出てきた。体は{SizeSystem.FormatHeight(tiny)}のまま。"),
                    new Line("", "宝石がない……。小さな体は、そのまま消えてしまった。"),
                }, size.Vanish);
                return;
            }
            GameUI.Say(new Line("", $"すき間から出てきた。宝石を{used}個使って、{SizeSystem.FormatHeight(size.HeightCm)}まで大きくなった。"));
        }

        // ============================================================
        // 中での毎フレーム
        // ============================================================

        void Update()
        {
            if (!Inside) return;
            var size = SizeSystem.Instance;
            var shumu = Shumu;
            if (size == null || shumu == null || size.IsVanished) { Status = ""; return; }

            Vector3 ml = micro.InverseTransformPoint(shumu.transform.position);
            bool nanoNow = ml.x > NanoX;

            // 落ちた（床のわれ目など）
            if (ml.y < -8f) { SendBack("下へ落ちてしまった。入口にもどる"); return; }

            // 奥の細いわれ目で、0.01mmまで縮む
            if (!nanoNow && ml.x > 12.3f && ml.z > 164.2f && ml.z < 165.6f && size.HeightCm > NanoCm)
            {
                size.SetHeight(NanoCm);
                WorldScaler.Instance.Recompute();
                GameUI.Toast("細いわれ目で魔法がかかり、0.01mmまで縮んだ。この先はナノの世界");
            }

            // 足音の輪（ミクロだけ）
            if (pulse > 0f) pulse -= Time.deltaTime;
            bool grounded = shumu.IsGrounded;
            if (grounded && !wasGrounded) Pulse(NoiseLand);
            wasGrounded = grounded;

            float r = NoiseRadius;
            ring.gameObject.SetActive(!nanoNow);
            ring.localPosition = new Vector3(ml.x, Mathf.Max(0.02f, ml.y + 0.02f), ml.z);
            ring.localScale = new Vector3(r * 2f, 0.01f, r * 2f);

            bool chased = enemies.Exists(e => e.Alive && e.Chasing);
            bool hidden = !nanoNow && InBunny(new Vector2(ml.x, ml.z));
            var c = chased ? new Color(1f, 0.35f, 0.25f, 0.35f) : hidden ? new Color(0.4f, 0.9f, 0.5f, 0.25f) : new Color(1f, 0.85f, 0.4f, 0.25f);
            ringMat.color = c;
            Status = chased ? "見つかった！" : hidden ? "かくれている" : CurrentNoise() >= 8f ? "足音が大きい" : "しずか";

            // 出口の光
            Vector3 exitM = nanoNow ? NanoStart : MicroStart + new Vector3(0f, 0f, -4f);
            if (shumu.AcceptsInput && Vector2.Distance(new Vector2(ml.x, ml.z), new Vector2(exitM.x, exitM.z)) < (nanoNow ? 0.6f : 3f))
            {
                GameUI.Prompt("G  外にもどる");
                if (InputReader.Down(KeyCode.G)) AskExit();
            }
        }

        void AskExit()
        {
            var size = SizeSystem.Instance;
            int need = 0;
            for (double h = size.HeightCm; h < heightBefore - 1e-9; h += SizeSystem.GemGainCm) need++;
            int use = Mathf.Min(need, size.Gems);
            string msg = size.Gems == 0
                ? "<b>宝石がない。</b>外に出ると、小さいまま消えてしまう。"
                : $"外に出ると、宝石を{use}個使って大きくなる（入る前は{SizeSystem.FormatHeight(heightBefore)}）。";
            GameUI.Say(new[] { new Line("", msg), new Line("", "外へもどった。") }, Exit);
        }

        float CurrentNoise()
        {
            var s = Shumu;
            int i = !s.IsMoving ? 0 : s.IsCrouching ? 1 : s.IsRunning ? 3 : 2;
            float n = Noise[i];
            if (pulse > 0f) n = Mathf.Max(n, pulseLevel);
            return n;
        }

        float pulseLevel;
        void Pulse(float level) { pulse = 0.3f; pulseLevel = level; }
        void OnFire(MagicCaster c) { if (Inside) Pulse(NoiseFire); }

        /// <summary>足音の輪の半径（ミクロの単位）。体の大きさの平方根に比例</summary>
        public float NoiseRadius => CurrentNoise() * Mathf.Sqrt((float)(SizeSystem.Instance.HeightCm / MicroCm));

        bool InBunny(Vector2 p)
        {
            foreach (var b in bunnies) if (Vector2.Distance(p, new Vector2(b.x, b.y)) < b.z) return true;
            return false;
        }

        public bool MiteHears(GapEnemy e, float d)
        {
            if (InNano) return false;
            Vector3 ml = micro.InverseTransformPoint(Shumu.transform.position);
            if (InBunny(new Vector2(ml.x, ml.z))) return false;
            return d < NoiseRadius;
        }

        public bool TardigradeSees(GapEnemy e, Vector2 me, Vector2 target, float d)
        {
            if (!InNano) return false;
            float range = Shumu.IsCrouching ? e.sightRangeCrouch : e.sightRange;
            if (Shumu.IsRunning) range *= 1.35f;
            if (d > range) return false;
            Vector2 to = (target - me).normalized;
            if (Vector2.Angle(e.Forward, to) > e.sightHalfAngle) return false;
            // 花粉やカビのかげ
            foreach (var c in nanoCover)
            {
                Vector2 cc = new Vector2(c.x, c.y);
                if (Vector2.Distance(target, cc) < c.z) return false;
                if (SegmentHitsCircle(me, target, cc, c.z)) return false;
            }
            return true;
        }

        static bool SegmentHitsCircle(Vector2 a, Vector2 b, Vector2 c, float r)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(c - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(a + ab * t, c) < r;
        }

        public void OnSpotted(GapEnemy e)
        {
            GameUI.Toast(e.kind == GapEnemy.Kind.Mite ? "ダニに気づかれた！" : "クマムシに見つかった！", true, 1.6f);
        }

        public void OnTouched(GapEnemy e, Vector2 away)
        {
            var stats = Shumu.GetComponent<PlayerStats>();
            if (stats != null && stats.BarrierActive) { e.Bounce(away); return; }
            caught++;
            SendBack(e.kind == GapEnemy.Kind.Mite ? "ダニにつかまった！ 入口にもどされた" : "クマムシにつかまった！ 入口にもどされた");
        }

        void SendBack(string message)
        {
            var shumu = Shumu;
            Vector3 start = InNano ? NanoStart : MicroStart;
            shumu.Teleport(micro.TransformPoint(start));
            ResetEnemies();
            GameUI.Toast(message, true);
        }

        void ResetEnemies()
        {
            foreach (var e in enemies) e.ResetState();
        }

        /// <summary>涙のかけらを拾った</summary>
        public void OnTear(TearShard t)
        {
            Progress.Tears.Add(t.id);
            GameUI.Toast($"リオンの涙のかけらを手に入れた（{Progress.Tears.Count}/{Progress.TotalTears}）");
            if (tears.TrueForAll(x => Progress.Tears.Contains(x.id)))
            {
                GameUI.Panel("2つの涙のかけらを手に入れた",
                    "ミクロとナノ、いちばん小さな世界から、涙のかけらを持ち帰ろう。", AskExit);
            }
        }

        // ============================================================
        // 組み立て（試作6の配置）
        // ============================================================

        /// <summary>worldRoot の localPos に、すき間の世界を作る。村から離れた場所に置く</summary>
        public static GapStage Create(Transform worldRoot, Vector3 localPos, Transform outsideSpot)
        {
            var go = new GameObject("GapStage");
            go.transform.SetParent(worldRoot, false);
            go.transform.localPosition = localPos;
            var stage = go.AddComponent<GapStage>();
            stage.outsideSpot = outsideSpot;
            stage.Build();
            return stage;
        }

        Material M(float r, float g, float b) => Mats.Lit(new Color(r, g, b));

        void Build()
        {
            micro = new GameObject("Micro (1 = 1/12mm)").transform;
            micro.SetParent(transform, false);
            micro.localScale = Vector3.one / 12000f;

            var rnd = new System.Random(20261122);
            float R() => (float)rnd.NextDouble();
            const float W = 12f;
            var wood = M(0.78f, 0.57f, 0.36f);
            var joist = M(0.55f, 0.39f, 0.27f);
            var floor = M(0.52f, 0.41f, 0.33f);
            var crack = M(0.07f, 0.05f, 0.06f);
            Material[] grain = { M(0.88f, 0.85f, 0.78f), M(0.72f, 0.6f, 0.46f), M(0.8f, 0.64f, 0.58f) };
            var crumb = M(0.95f, 0.86f, 0.66f);
            var crust = M(0.78f, 0.52f, 0.26f);
            var fluff = Mats.Transparent(new Color(0.86f, 0.84f, 0.88f, 0.34f));
            Material[] fib = { M(0.94f, 0.94f, 0.95f), M(0.74f, 0.75f, 0.82f), M(0.5f, 0.6f, 0.88f), M(0.92f, 0.6f, 0.68f) };
            var hair = M(0.97f, 0.96f, 0.92f);
            var drop = Mats.Transparent(new Color(0.74f, 0.88f, 0.97f, 0.4f));
            var shaft = Mats.Transparent(new Color(1f, 0.95f, 0.8f, 0.1f));

            // ---- ミクロ：かべ・床・われ目 ----
            Shapes.Box(micro, wood, -W - 4, -W, -40, 30, -16, 182);
            Shapes.Box(micro, wood, W, W + 4, -40, 30, -16, 164.2f);
            Shapes.Box(micro, wood, W, W + 4, -40, 30, 165.6f, 182);
            Shapes.Box(micro, wood, W, W + 4, 5.5f, 30, 164.2f, 165.6f);        // 奥のすき間の上
            Shapes.Box(micro, joist, -W, W, -40, 30, -16, -12);
            Shapes.Box(micro, joist, -W, W, -40, 30, 178, 182);
            Shapes.Box(micro, floor, -W, W, -40, 0, -12, 50);
            Shapes.Box(micro, floor, -W, W, -40, 0, 57, 178);
            Shapes.Box(micro, crack, -W, W, -42, -40, 50, 57, collider: false);   // われ目の底（落ちたら入口へ）
            Shapes.Box(micro, floor, W, 16, -40, 0, 164.2f, 165.6f);            // すき間の床
            // ねこの毛の橋（われ目をわたる）
            Shapes.Part(micro, PrimitiveType.Cylinder, hair, new Vector3(3f, -0.42f, 53.5f), new Vector3(0.84f, (57 - 50 + 8) * 0.5f, 0.84f),
                collider: true, euler: new Vector3(90, 0, 0));

            // 砂つぶ（家くらいの岩）
            float[,] grains =
            {
                {-7,18,3.2f,2.6f,0},{6,22,2.6f,2.2f,1},{-3,26,1.6f,1.4f,2},{9.3f,29,2,1.8f,0},{10,39,1.6f,1.4f,2},{-10,47,1.4f,1.2f,1},
                {10,64,1.8f,1.6f,2},{-2.5f,100,1.4f,1.2f,2},{-6,112,6.5f,5,1},{6,126,6.5f,5.2f,0},{-10,143,2,1.6f,2},{7,147,1.6f,1.3f,0},{10,173,1.8f,1.5f,1},
            };
            for (int i = 0; i < grains.GetLength(0); i++)
            {
                float x = grains[i, 0], z = grains[i, 1], r = grains[i, 2], h = grains[i, 3];
                Blob(micro, grain[(int)grains[i, 4]], new Vector3(x, h * 0.72f, z), new Vector3(r * 2, h * 2, r * 1.9f), R() * 180f);
            }

            // 綿ぼこり（中にかくれられる）
            float[,] bun = { { 9, 12, 2 }, { -9.5f, 38, 2.4f }, { -9.8f, 67, 2.2f }, { -9.8f, 93, 2.2f }, { -9.6f, 103, 2.2f }, { 9.6f, 117, 2.2f }, { -9.6f, 131, 2.2f } };
            for (int i = 0; i < bun.GetLength(0); i++)
            {
                float x = bun[i, 0], z = bun[i, 1], r = bun[i, 2], cy = r * 0.62f;
                Shapes.Part(micro, PrimitiveType.Sphere, fluff, new Vector3(x, cy, z), new Vector3(r * 2, r * 1.3f, r * 1.9f));
                bunnies.Add(new Vector3(x, z, r));
                for (int k = 0; k < 14; k++)
                {
                    var p = new Vector3(x + (R() - 0.5f) * r * 1.4f, Mathf.Max(0.1f, cy + (R() - 0.5f) * r * 0.6f), z + (R() - 0.5f) * r * 1.4f);
                    Shapes.Part(micro, PrimitiveType.Cylinder, fib[k % 4], p, new Vector3(0.12f, r * (0.5f + R() * 0.5f), 0.12f),
                        euler: new Vector3(R() * 180f, R() * 180f, R() * 180f));
                }
            }

            // 床に落ちた糸くず
            for (int k = 0; k < 18; k++)
            {
                float z = -8 + R() * 180; if (z > 43 && z < 64) z += 24;
                float x = -10 + R() * 20, a = R() * 360f, L = 6 + R() * 12, rad = 0.12f + R() * 0.12f;
                Vector3 c = new Vector3(x + Mathf.Cos(a * Mathf.Deg2Rad) * L * 0.5f, rad, z + Mathf.Sin(a * Mathf.Deg2Rad) * L * 0.5f);
                if (c.z > 44 && c.z < 63) continue;
                Shapes.Part(micro, PrimitiveType.Cylinder, fib[k % 4], c, new Vector3(rad * 2, L * 0.5f, rad * 2), euler: new Vector3(90, -a + 90, 0));
            }

            // パンくず（1.3mm）
            Vector3 cr = new Vector3(1, 0, 80);
            Shapes.Box(micro, crumb, cr.x - 5.1f, cr.x + 5.1f, 0, 6, cr.z - 8.1f, cr.z + 8.1f).GetComponent<Renderer>().enabled = false;
            float[,] cb = { { 0, 5, 0, 10, 10, 15.4f }, { -1.8f, 6.5f, -3.5f, 7.5f, 9, 8 }, { 2.2f, 6, 3.8f, 7.2f, 9.5f, 8 }, { -2.6f, 3, 5, 5.4f, 6, 5.6f }, { 2.8f, 3, -5, 5.2f, 6, 5.8f } };
            for (int i = 0; i < cb.GetLength(0); i++)
                Shapes.Part(micro, PrimitiveType.Sphere, crumb, cr + new Vector3(cb[i, 0], cb[i, 1], cb[i, 2]), new Vector3(cb[i, 3], cb[i, 4], cb[i, 5]));
            for (int k = 0; k < 9; k++)
                Shapes.Part(micro, PrimitiveType.Sphere, crust, cr + new Vector3((R() - 0.5f) * 7, 9.4f + R() * 0.6f, (R() - 0.5f) * 12), new Vector3(3 + R() * 2.5f, 1.3f + R() * 0.8f, 3 + R() * 3));

            // 水てき・光の柱
            Blob(micro, drop, new Vector3(-6, 2.2f, 160), new Vector3(11.5f, 6.4f, 10.5f), 0f);
            Shapes.Part(micro, PrimitiveType.Cube, shaft, new Vector3(0, 16, 3), new Vector3(6, 34, 6), euler: new Vector3(9, 0, 0));
            Shapes.Part(micro, PrimitiveType.Cube, shaft, new Vector3(3, 16, 156), new Vector3(6, 34, 6), euler: new Vector3(-7, 0, 0));

            // 奥の細いわれ目（0.01mmなら通れる）
            Shapes.Box(micro, wood, 15.6f, 16, 4.4f, 5.5f, 164.2f, 165.6f, collider: false);
            Shapes.Box(micro, wood, 15.6f, 16, 0, 5.5f, 162.4f, 164.88f);
            Shapes.Box(micro, wood, 15.6f, 16, 0, 5.5f, 165.12f, 167.6f);

            // 出口の光（入口のところ）
            var exitGlow = Shapes.Part(micro, PrimitiveType.Cylinder, Mats.Transparent(new Color(1f, 0.95f, 0.7f, 0.35f)),
                new Vector3(0, 0.05f, -2.5f), new Vector3(4, 0.05f, 4));
            exitGlow.name = "ExitLight";

            // 足音の輪
            ringMat = Mats.Transparent(new Color(1f, 0.85f, 0.4f, 0.25f));
            ring = Shapes.Part(micro, PrimitiveType.Cylinder, ringMat, Vector3.zero, Vector3.one);
            ring.name = "NoiseRing";
            ring.gameObject.SetActive(false);

            // ダニ（試作の見回りの道すじ）
            AddMite(new[] { V(-6, 33), V(6, 33), V(6, 43), V(-6, 43) }, true, 1.5f, 0);
            AddMite(new[] { V(-6.5f, 69.5f), V(8.5f, 69.5f), V(8.5f, 90.5f), V(-6.5f, 90.5f) }, true, 1.6f, 0);
            AddMite(new[] { V(-6.5f, 69.5f), V(8.5f, 69.5f), V(8.5f, 90.5f), V(-6.5f, 90.5f) }, true, 1.6f, 2);
            AddMite(new[] { V(6, 100), V(6, 116), V(-6, 121), V(-6, 138) }, false, 1.8f, 0);

            AddTear(micro, "sea_micro", new Vector3(3, 0, 158), 1f);

            BuildNano();
        }

        void BuildNano()
        {
            // ナノの座標で作り、1/10にして90度回して、われ目の奥に置く
            nano = new GameObject("Nano (1 = 1/120mm)").transform;
            nano.SetParent(micro, false);
            nano.localPosition = new Vector3(16.6f, 0f, 165f);
            nano.localRotation = Quaternion.Euler(0f, 90f, 0f);
            nano.localScale = Vector3.one * 0.1f;

            var rnd = new System.Random(4242);
            float R() => (float)rnd.NextDouble();
            const float NW = 26f;
            var cw = M(0.8f, 0.62f, 0.42f);
            Shapes.Box(nano, cw, -NW - 4, -NW, -10, 44, -10, 128);
            Shapes.Box(nano, cw, NW, NW + 4, -10, 44, -10, 128);
            Shapes.Box(nano, cw, -NW, NW, -10, 44, 124, 128);
            Shapes.Box(nano, M(0.5f, 0.39f, 0.29f), -NW, NW, -10, 0, -6, 124);    // 床
            Shapes.Box(nano, M(0.42f, 0.32f, 0.24f), -NW, NW, 44, 48, -6, 124, collider: false);   // 天井
            Shapes.Box(nano, cw, -NW, -1.2f, -10, 44, -10, -6);                    // 入口がわのかべ（まん中がわれ目）
            Shapes.Box(nano, cw, 1.2f, NW, -10, 44, -10, -6);
            Shapes.Part(nano, PrimitiveType.Cube, Mats.Transparent(new Color(1f, 0.92f, 0.72f, 0.5f)), new Vector3(0, 43.7f, 58), new Vector3(2.4f, 0.3f, 130));

            // 花粉：トゲのある球（かげになる）
            Material[] pc = { M(0.96f, 0.8f, 0.34f), M(0.92f, 0.72f, 0.3f), M(0.98f, 0.86f, 0.46f) };
            float[,] pol =
            {
                {-8,14,2.6f,0},{6,18,3,1},{-2,27,2.2f,2},{10,32,2.4f,0},{-11,37,2.8f,1},{3,41,2,2},{-20,24,2.4f,0},{19,40,2.6f,1},
                {-19.5f,58,2.8f,2},{21.5f,68,2.6f,0},{-17,90,2.6f,1},{16,92,2.4f,2},{-21.5f,72,2.2f,0},{19,56,2.2f,1},{-2,62,2.2f,2},{-10,100,2.6f,0},{12,104,2.8f,1},{-4,108,2,2},
            };
            for (int i = 0; i < pol.GetLength(0); i++)
            {
                float x = pol[i, 0], z = pol[i, 1], r = pol[i, 2];
                var m = pc[(int)pol[i, 3]];
                var ball = Shapes.Part(nano, PrimitiveType.Sphere, m, new Vector3(x, r * 0.85f, z), Vector3.one * r * 2, collider: true);
                for (int k = 0; k < 10; k++)
                {
                    Vector3 d = Random.onUnitSphere; if (d.y < -0.4f) d.y = -d.y;
                    Shapes.Part(ball, PrimitiveType.Capsule, m, d * 0.55f, new Vector3(0.12f, 0.2f, 0.12f), euler: Quaternion.FromToRotation(Vector3.up, d).eulerAngles);
                }
                nanoCover.Add(new Vector3(x, z, r * 1.05f));
            }

            // カビ：細い柄の上に、胞子のついた丸い頭
            Material[] mc = { M(0.42f, 0.66f, 0.42f), M(0.36f, 0.6f, 0.58f), M(0.5f, 0.7f, 0.4f) };
            var stalk = M(0.86f, 0.9f, 0.8f);
            float[,] mold = { {-22,52,22,0},{-21,66,26,1},{-23,82,20,2},{21,50,24,1},{22,64,20,0},{20,86,27,2},{-2,70,30,0},{3,73,24,1},{0,66,20,2},{-14,104,22,1},{15,112,25,0},{-8,47,18,2},{14,45,21,0} };
            for (int i = 0; i < mold.GetLength(0); i++)
            {
                float x = mold[i, 0], z = mold[i, 1], h = mold[i, 2], hr = 2.4f + R() * 1.2f;
                Shapes.Part(nano, PrimitiveType.Cylinder, stalk, new Vector3(x, h * 0.5f, z), new Vector3(0.84f, h * 0.5f, 0.84f), collider: true);
                Shapes.Part(nano, PrimitiveType.Sphere, mc[(int)mold[i, 3]], new Vector3(x, h, z), new Vector3(hr * 2, hr * 1.8f, hr * 2));
                nanoCover.Add(new Vector3(x, z, 0.55f));
            }

            // 倒れた細胞のかべ（かげになる）
            foreach (var b in new[] { new Vector4(-15, -6, 44.4f, 45.6f), new Vector4(5, 13, 96.4f, 97.6f) })
            {
                Shapes.Box(nano, M(0.78f, 0.6f, 0.4f), b.x, b.y, 0, 5, b.z, b.w);
                for (float x = b.x; x <= b.y; x += 1.2f) nanoCover.Add(new Vector3(x, (b.z + b.w) * 0.5f, 0.9f));
            }

            // コケと細菌（かざり）
            for (int k = 0; k < 16; k++)
            {
                float a = R() * Mathf.PI * 2, d = R() * 5;
                Shapes.Part(nano, PrimitiveType.Sphere, M(0.32f, 0.54f, 0.28f), new Vector3(Mathf.Cos(a) * d, 0.15f, 116 + Mathf.Sin(a) * d),
                    new Vector3(2 + R() * 1.4f, 0.7f + R() * 0.6f, 2 + R() * 1.4f));
            }
            for (int k = 0; k < 80; k++)
                Shapes.Part(nano, PrimitiveType.Capsule, M(0.55f + R() * 0.3f, 0.75f, 0.5f), new Vector3(-24 + R() * 48, 0.08f, -4 + R() * 126),
                    new Vector3(0.15f, 0.21f, 0.15f), euler: new Vector3(90, R() * 180, 0));

            // クマムシ（0.25mm。シュムの25倍）
            var bear = MakeCreature(nano, GapEnemy.Kind.Tardigrade, "クマムシ");
            bear.waypoints.AddRange(new[] { V(-9, 56), V(9, 56), V(12, 74), V(0, 86), V(-12, 74) });
            bear.loop = true;
            bear.patrolSpeed = 1.3f;
            bear.radius = 7f;
            bear.chaseSpeed = 2.5f;
            bear.catchRadius = 9f;    // 体の半分＋少し
            bear.loseTime = 3f;
            bear.turnSpeed = 46f;   // 0.8ラジアン/秒

            AddTear(nano, "sea_nano", new Vector3(0, 0, 116), 1f);
        }

        static Vector2 V(float x, float z) => new Vector2(x, z);

        /// <summary>ゆがんだ球（当たり判定もゆがんだ形）</summary>
        static Transform Blob(Transform parent, Material m, Vector3 pos, Vector3 scale, float yaw)
        {
            var t = Shapes.Part(parent, PrimitiveType.Sphere, m, pos, scale, collider: false, euler: new Vector3(0, yaw, 0));
            var mc = t.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
            return t;
        }

        void AddMite(Vector2[] wp, bool loop, float speed, int start)
        {
            var e = MakeCreature(micro, GapEnemy.Kind.Mite, "ダニ");
            e.waypoints.AddRange(wp);
            e.loop = loop;
            e.patrolSpeed = speed;
            e.startIndex = start;
        }

        GapEnemy MakeCreature(Transform parent, GapEnemy.Kind kind, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);

            if (kind == GapEnemy.Kind.Mite)
            {
                // ダニ：まるい胴体、8本の足。目はない
                var shell = M(0.72f, 0.55f, 0.4f);
                Shapes.Part(body, PrimitiveType.Sphere, shell, new Vector3(0, 1.1f, 0), new Vector3(2.6f, 1.6f, 3.4f));
                Shapes.Part(body, PrimitiveType.Sphere, M(0.6f, 0.42f, 0.3f), new Vector3(0, 1.0f, 1.8f), new Vector3(0.9f, 0.7f, 0.9f));
                for (int i = 0; i < 8; i++)
                {
                    float side = i < 4 ? -1f : 1f, z = -1.2f + (i % 4) * 0.8f;
                    Shapes.Part(body, PrimitiveType.Capsule, shell, new Vector3(side * 1.5f, 0.6f, z), new Vector3(0.18f, 0.7f, 0.18f), euler: new Vector3(0, 0, side * 55f));
                }
            }
            else
            {
                // クマムシ：ぽってりした体、8本のずんぐりした足、小さな黒い目
                var skin = M(0.9f, 0.82f, 0.68f);
                Shapes.Part(body, PrimitiveType.Capsule, skin, new Vector3(0, 6.5f, 0), new Vector3(13f, 15f, 12f), euler: new Vector3(90, 0, 0));
                for (int i = 0; i < 8; i++)
                {
                    float side = i < 4 ? -1f : 1f, z = -10f + (i % 4) * 6.5f;
                    Shapes.Part(body, PrimitiveType.Capsule, skin, new Vector3(side * 5f, 1.8f, z), new Vector3(3.2f, 2.2f, 3.2f));
                }
                var eye = M(0.1f, 0.08f, 0.1f);
                Shapes.Part(body, PrimitiveType.Sphere, eye, new Vector3(-2.2f, 9f, 13.5f), Vector3.one * 1.2f);
                Shapes.Part(body, PrimitiveType.Sphere, eye, new Vector3(2.2f, 9f, 13.5f), Vector3.one * 1.2f);
            }

            var e = go.AddComponent<GapEnemy>();
            e.kind = kind;
            enemies.Add(e);
            return e;
        }

        void AddTear(Transform parent, string id, Vector3 pos, float size)
        {
            var t = Shapes.Part(parent, PrimitiveType.Sphere, Mats.Unlit(new Color(0.55f, 0.85f, 1f)), pos + Vector3.up * 1.2f * size,
                new Vector3(0.8f, 1.2f, 0.8f) * size);
            t.name = "TearShard";
            var shard = t.gameObject.AddComponent<TearShard>();
            shard.id = id;
            tears.Add(shard);
        }
    }

    /// <summary>リオンの涙のかけら。近づくと拾う</summary>
    public class TearShard : MonoBehaviour
    {
        public string id;
        Vector3 basePos;

        void Start()
        {
            basePos = transform.localPosition;
            if (Progress.Tears.Contains(id)) gameObject.SetActive(false);
        }

        void Update()
        {
            transform.localPosition = basePos + Vector3.up * Mathf.Sin(Time.time * 2f) * transform.localScale.y * 0.15f;
            transform.Rotate(0f, 60f * Time.deltaTime, 0f);
            var stage = GapStage.Instance;
            var party = PartyManager.Instance;
            if (stage == null || !stage.Inside || party == null) return;
            var s = party.shumu;
            float r = transform.lossyScale.y * 0.6f + s.WorldHeight * 0.6f;
            if ((transform.position - (s.transform.position + Vector3.up * s.WorldHeight * 0.5f)).magnitude > r) return;
            gameObject.SetActive(false);
            stage.OnTear(this);
        }
    }
}
