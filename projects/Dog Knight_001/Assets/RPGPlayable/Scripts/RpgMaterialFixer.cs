using UnityEngine;
using UnityEngine.Rendering;

namespace RpgCore
{
    /// <summary>
    /// 运行时材质兜底：材质引用了当前管线不存在的着色器时（Unity 会整片渲染成洋红），
    /// 自动换成本管线对应的 Lit，并把贴图按通道搬过去。
    /// 只处理"坏掉"的材质，正常材质一律不动。
    /// </summary>
    public static class RpgMaterialFixer
    {
        public static int FixedCount;

        /// <summary>修复一个物体下所有渲染器里坏掉的材质。</summary>
        public static void FixHierarchy(GameObject root)
        {
            if (root == null) return;

            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                Material[] shared = rs[i].sharedMaterials;
                bool anyBroken = false;
                for (int m = 0; m < shared.Length; m++)
                    if (IsBroken(shared[m])) { anyBroken = true; break; }

                if (!anyBroken) continue;

                Material[] inst = rs[i].materials;
                for (int m = 0; m < inst.Length; m++)
                    if (IsBroken(inst[m])) inst[m] = Convert(inst[m]);
                rs[i].materials = inst;
            }
        }

        public static bool IsBroken(Material m)
        {
            if (m == null) return false;
            Shader s = m.shader;
            if (s == null) return true;
            if (!s.isSupported) return true;

            string n = s.name;
            if (n.IndexOf("InternalErrorShader", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n == "Hidden/InternalErrorShader") return true;

            bool urp = GraphicsSettings.currentRenderPipeline != null;
            bool hdrp = GraphicsSettings.currentRenderPipeline != null &&
                        GraphicsSettings.currentRenderPipeline.GetType().Name.IndexOf("HDRenderPipeline",
                            System.StringComparison.OrdinalIgnoreCase) >= 0;

            if (!urp && n.StartsWith("Universal Render Pipeline/", System.StringComparison.Ordinal)) return true;
            if (!urp && n.StartsWith("HDRP/", System.StringComparison.Ordinal)) return true;
            if (urp && !hdrp && n.StartsWith("HDRP/", System.StringComparison.Ordinal)) return true;
            if (urp && !hdrp && n.StartsWith("Standard", System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>把材质换成当前管线的 Lit，贴图按通道迁移。</summary>
        public static Material Convert(Material old)
        {
            if (old == null) return null;

            bool urp = GraphicsSettings.currentRenderPipeline != null;
            Shader target = urp ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            if (target == null) target = Shader.Find("Sprites/Default");
            if (target == null) return old;

            Color color = ReadColor(old);
            Texture albedo = ReadTexture(old, "_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo");
            Texture normal = ReadTexture(old, "_BumpMap", "_NormalMap");
            Texture mask = ReadTexture(old, "_MetallicGlossMap", "_MaskMap");
            Texture occl = ReadTexture(old, "_OcclusionMap");
            Texture emis = ReadTexture(old, "_EmissionMap", "_EmissiveColorMap");
            float smooth = ReadFloat(old, 0.5f, "_Smoothness", "_Glossiness");
            float metal = ReadFloat(old, 0f, "_Metallic");

            old.shader = target;
            WriteColor(old, color);
            WriteTexture(old, albedo, "_BaseMap", "_MainTex");
            WriteTexture(old, normal, "_BumpMap");
            WriteTexture(old, mask, "_MetallicGlossMap");
            WriteTexture(old, occl, "_OcclusionMap");
            WriteTexture(old, emis, "_EmissionMap");
            WriteFloat(old, smooth, "_Smoothness", "_Glossiness");
            WriteFloat(old, metal, "_Metallic");

            Toggle(old, "_NORMALMAP", normal != null);
            Toggle(old, "_METALLICSPECGLOSSMAP", mask != null);
            Toggle(old, "_METALLICGLOSSMAP", mask != null);
            Toggle(old, "_OCCLUSIONMAP", occl != null);
            Toggle(old, "_EMISSION", emis != null || ReadColor(old).maxColorComponent > 1.01f);

            FixedCount++;
            Debug.Log("[RpgCore] 材质已修复：" + old.name + " → " + target.name);
            return old;
        }

        static void Toggle(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword);
            else m.DisableKeyword(keyword);
        }

        static Color ReadColor(Material m)
        {
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.white;
        }

        static void WriteColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static Texture ReadTexture(Material m, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (!m.HasProperty(names[i])) continue;
                Texture t = m.GetTexture(names[i]);
                if (t != null) return t;
            }
            return null;
        }

        static void WriteTexture(Material m, Texture t, params string[] names)
        {
            if (t == null) return;
            for (int i = 0; i < names.Length; i++)
                if (m.HasProperty(names[i])) m.SetTexture(names[i], t);
        }

        static float ReadFloat(Material m, float fallback, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
                if (m.HasProperty(names[i])) return m.GetFloat(names[i]);
            return fallback;
        }

        static void WriteFloat(Material m, float v, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
                if (m.HasProperty(names[i])) m.SetFloat(names[i], v);
        }
    }
}
