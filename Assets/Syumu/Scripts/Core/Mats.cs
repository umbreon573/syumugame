using UnityEngine;

namespace Syumu
{
    /// <summary>
    /// 仮の図形用のマテリアルを作る。URP・ビルトインのどちらでも色が出るようにする。
    /// FBXモデルに差し替えたら使わなくてよい。
    /// （ビルドに入れるときは、使うシェーダーを Always Included Shaders に入れる）
    /// </summary>
    public static class Mats
    {
        static Shader lit, unlit, transparent;

        static Shader Find(params string[] names)
        {
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        public static Material Lit(Color c)
        {
            if (lit == null) lit = Find("Universal Render Pipeline/Lit", "Standard", "Diffuse");
            var m = new Material(lit);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }

        public static Material Unlit(Color c)
        {
            if (unlit == null) unlit = Find("Universal Render Pipeline/Unlit", "Unlit/Color", "Sprites/Default");
            var m = new Material(unlit);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }

        /// <summary>半透明（バリア・水・村の範囲など）</summary>
        public static Material Transparent(Color c)
        {
            if (transparent == null) transparent = Find("Sprites/Default", "Legacy Shaders/Transparent/Diffuse");
            var m = new Material(transparent);
            m.color = c;
            m.renderQueue = 3000;
            return m;
        }
    }
}
