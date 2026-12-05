using System.Collections;
using UnityEngine;

namespace Syumu
{
    /// <summary>このオブジェクトの前（-Z側）へ、操作中のキャラが出たか</summary>
    public abstract class LineTrigger : MonoBehaviour
    {
        protected bool done;

        protected static PlayerController Active => PartyManager.Instance != null ? PartyManager.Instance.Active : null;

        protected bool Crossed()
        {
            var p = Active;
            return p != null && transform.InverseTransformPoint(p.transform.position).z < 0f;
        }
    }

    /// <summary>
    /// ピアが仲間になる。近づくと話しかけてきて、ついてくるようになる。
    /// ピア本人（PlayerController）に付ける。
    /// </summary>
    public class PiaJoinEvent : MonoBehaviour
    {
        public float rangeBody = 1.8f;
        bool done;

        void Update()
        {
            var party = PartyManager.Instance;
            if (done || party == null || party.piaJoined || GameUI.BlocksInput) return;
            var shumu = party.shumu;
            var self = GetComponent<PlayerController>();
            if ((shumu.transform.position - transform.position).magnitude > self.WorldHeight * rangeBody) return;

            done = true;
            transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(shumu.transform.position - transform.position, Vector3.up));
            GameUI.Say(new[]
            {
                new Line("ピア", "シュム、わたしも行くよ！ 重い岩や高い段差は、わたしに交代してね。"),
                new Line("ピア", "村の人たちにあいさつしてから行こう。出口は奥だよ。"),
                new Line("", "ピアが仲間になった！  Q で交代できる。"),
            }, () => party.JoinPia());
        }

        /// <summary>ピアに会わずに先へ進んだとき、追いかけてきて仲間になる</summary>
        public void ForceJoin()
        {
            var party = PartyManager.Instance;
            if (party == null || party.piaJoined) return;
            done = true;
            var shumu = party.shumu;
            var self = GetComponent<PlayerController>();
            self.Teleport(shumu.transform.position + shumu.transform.forward * -self.WorldHeight * 1.2f);
            party.JoinPia();
        }
    }

    /// <summary>
    /// 村の出口の手前で、カラドスに操られたリオンが現れ、縮む呪いをかける。
    /// ここから SizeSystem.cursed が true になり、時間で縮みはじめる。
    /// </summary>
    public class RionCurseEvent : LineTrigger
    {
        [Tooltip("リオンの見た目（呪いのあと縮んで消える）")]
        public Transform rion;
        public PiaJoinEvent piaJoin;

        void Update()
        {
            if (done || GameUI.BlocksInput || !Crossed()) return;
            if (SizeSystem.Instance != null && SizeSystem.Instance.cursed) { done = true; return; }
            done = true;
            if (piaJoin != null) piaJoin.ForceJoin();

            GameUI.Say(new[]
            {
                new Line("", "村を出ようとしたとき、ライオンの子がふらりと現れた。"),
                new Line("リオン", "……シュムを、小さく、する。"),
                new Line("ピア", "リオン!? いつもの「でしゅ」がない……目もおかしいよ！"),
            }, Cast);
        }

        void Cast()
        {
            var party = PartyManager.Instance;
            var shumu = party != null ? party.shumu : null;

            if (SizeSystem.Instance != null) SizeSystem.Instance.cursed = true;
            if (shumu != null)
            {
                var anim = shumu.GetComponent<SyumuAnimator>();
                if (anim != null) anim.OneShot(SyumuAnimator.Damage, 0.5f);
                StartCoroutine(Sparks(shumu.transform));
            }
            if (rion != null) StartCoroutine(Vanish(rion, 1.2f));

            GameUI.Toast("縮む呪いをかけられた！", true);
            GameUI.Say(new[]
            {
                new Line("", "カラドスに操られたリオンが、シュムに縮む呪いをかけた。リオンはそのまま消えてしまった。"),
                new Line("ピア", "シュム、体が……！ 早く呪いを解く方法を探そう！"),
                new Line("", "これから、呪いで少しずつ縮んでいく。村の中では、縮むのがゆっくりになる。"),
            });
        }

        IEnumerator Sparks(Transform target)
        {
            var mat = Mats.Transparent(new Color(0.55f, 0.3f, 0.9f, 0.5f));
            var pc = target.GetComponent<PlayerController>();
            for (int i = 0; i < 3; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.transform.SetParent(WorldScaler.Instance.worldRoot, true);
                go.transform.position = target.position + Vector3.up * (pc != null ? pc.WorldHeight * 0.5f : 0.6f);
                go.AddComponent<ExpandFx>().Init((pc != null ? pc.WorldHeight : 1.2f) * 1.8f, 0.5f);
                yield return new WaitForSeconds(0.18f);
            }
        }

        static IEnumerator Vanish(Transform t, float seconds)
        {
            Vector3 s0 = t.localScale;
            for (float u = 0f; u < 1f; u += Time.deltaTime / seconds)
            {
                float k = 1f - u * u * (3f - 2f * u);
                t.localScale = s0 * k;
                yield return null;
            }
            t.gameObject.SetActive(false);
        }
    }

    /// <summary>村の出口の門。呪いのあとにくぐるとステージクリア</summary>
    public class ExitGate : LineTrigger
    {
        public string stageName = "セア村";
        public string nextName = "ヘクタールの森";

        void Update()
        {
            if (done || GameUI.BlocksInput || !Crossed()) return;
            if (SizeSystem.Instance != null && !SizeSystem.Instance.cursed) return;
            done = true;
            var size = SizeSystem.Instance;
            string h = size != null ? SizeSystem.FormatHeight(size.HeightCm) : "";
            GameUI.Panel($"{stageName} クリア",
                $"いまの身長：{h}　宝石：{(size != null ? size.Gems : 0)}個\n次は {nextName}。（まだ作っていない：作る順番の5）");
        }
    }

    /// <summary>
    /// 家の前の床板の、光るすき間（ミクロ・ナノのステージの入口）。
    /// 中身は「作る順番の4」で作る。今は入口の会話だけ。
    /// </summary>
    public class GapSpot : MonoBehaviour
    {
        public Renderer glow;
        [Tooltip("のぞける距離（世界ユニット、worldRootの大きさで変わる）")]
        public float range = 0.9f;

        Material mat;
        bool talked;

        void Start()
        {
            if (glow != null) mat = glow.material;
        }

        void Update()
        {
            if (mat != null)
            {
                float k = 0.6f + 0.4f * Mathf.Sin(Time.time * 3f);
                var c = new Color(1f, 0.9f, 0.5f) * k;
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            }

            var party = PartyManager.Instance;
            if (party == null || party.Active != party.shumu || !party.shumu.AcceptsInput) return;
            float r = range * transform.lossyScale.x;
            if ((party.shumu.transform.position - transform.position).magnitude > r + party.shumu.WorldHeight) return;

            GameUI.Prompt("G  光るすき間をのぞく");
            if (!InputReader.Down(KeyCode.G)) return;

            var lines = new System.Collections.Generic.List<Line>
            {
                new Line("", "床板のすき間から、かすかな光がもれている。"),
            };
            if (party.piaJoined && !talked)
                lines.Add(new Line("ピア", "わたしは入れないから、ここで待ってるね。宝石、ちゃんと持ってる？"));
            lines.Add(new Line("", "（すき間の中＝ミクロ・ナノの世界は、作る順番の4で作る）"));
            talked = true;
            GameUI.Say(lines);
        }
    }
}
