// ============================================================================
//  TextureSlotDoctor.cs
//  3D RPG 核心教程 · 材质/贴图/预制体 体检与修复（紫变彩 + 贴图归位）
//
//  适用：Unity 2022.3.x，内置管线 / URP / HDRP 都能用
//  菜单：Tools ▸ RPG核心教程
//          ⑥ 一键修复：紫变彩 + 贴图归位
//          ⑦ 只诊断：看看会改什么（不改动）
//          ⑥· 修复当前选中的物体（场景里发紫的物件）
//
//  它解决三件事：
//    1) 发紫（洋红）：材质的着色器不属于当前渲染管线，或着色器丢了。
//       典型情况——素材包里是 Standard / HDRP 材质，工程切了 URP，
//       Unity 找不到对应着色器，就用错误着色器渲染成紫红色。
//       这里把材质换成当前管线的 Lit，并把贴图按通道搬过去。
//    2) 贴图没归位：材质里的贴图槽是空的，或者只有 _MainTex 有图而
//       URP 要读 _BaseMap。这里按文件名识别贴图类别（Albedo / Normal /
//       金属光滑 / AO / 自发光），填进对应槽，不覆盖已经填好的。
//    3) 预制体材质丢失：prefab 上模型的材质引用是 None（渲染成紫）。
//       这里按名字从同目录/上级目录的材质里找回来。
//
//  安全约定：
//    · 只补空槽，不覆盖已有贴图；特殊着色器（Skybox / Unlit / Sprite / UI）不碰
//    · 全部改动走 Undo，可 Ctrl+Z
//    · 「⑦ 只诊断」不改任何东西，只列清单
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RPGCoreToolkit
{
    public static class TextureSlotDoctor
    {
        // ----------------------------- 配置 -----------------------------
        const string MenuRoot = "Tools/RPG核心教程/";
        const string LogTag = "[RPG修复] ";

        /// <summary>优先体检目录；不存在就退化为整个 Assets</summary>
        const string PreferRoot = "Assets/ThirdParty/RPGCoreTutorial";

        // 逻辑槽位：读取时按数组顺序找第一个有贴图的（覆盖 Standard/URP/HDRP 的不同命名）
        static readonly string[] AlbedoProps = { "_BaseMap", "_MainTex", "_BaseColorMap", "_AlbedoMap", "_Diffuse" };
        static readonly string[] NormalProps = { "_BumpMap", "_NormalMap", "_NormalMapOS", "_NormalMapTex" };
        static readonly string[] MetallicProps = { "_MetallicGlossMap", "_MaskMap", "_SpecGlossMap", "_MetallicMap" };
        static readonly string[] OcclusionProps = { "_OcclusionMap", "_AOMap" };
        static readonly string[] EmissionProps = { "_EmissionMap", "_EmissiveColorMap", "_EmissiveMap" };

        public enum FixKind
        {
            Shader,      // 着色器不属于当前管线 / 丢了
            Texture,     // 贴图槽补位
            Keyword,     // 关键字修正（法线/金属/自发光）
            TextureImport, // 法线贴图导入类型
            PrefabSlot   // 预制体材质引用
        }

        public class FixItem
        {
            public FixKind Kind;
            public string AssetPath;
            public string Message;
            public bool Applied;

            public override string ToString()
            {
                return (Applied ? "[已改] " : "[待定] ") + Message;
            }
        }

        enum Pipeline { Builtin, URP, HDRP, Other }

        enum TexClass { Unknown, Albedo, Normal, MetallicGloss, Occlusion, Emission }

        class TexEntry
        {
            public string Path;
            public string Dir;
            public string FileName;
            public TexClass Class;
        }

        // ----------------------------- 菜单入口 -----------------------------

        [MenuItem(MenuRoot + "⑥ 一键修复：紫变彩 + 贴图归位", false, 5)]
        public static void FixMenu()
        {
            string root = ResolveRoot();
            List<FixItem> preview = Scan(root, false);
            int n = preview.Count(i => !i.Applied);

            if (n == 0)
            {
                EditorUtility.DisplayDialog("没发现问题",
                    "扫描范围：" + root + "\n\n材质着色器与当前管线一致，贴图槽也没缺，" +
                    "预制体材质引用正常。\n\n如果场景里仍有紫色物件，多半是它用了工程外的材质——" +
                    "选中它，用「⑥· 修复当前选中的物体」试一下。", "好");
                return;
            }

            if (!EditorUtility.DisplayDialog("发现 " + n + " 处需要修复",
                    "扫描范围：" + root + "\n\n" +
                    "· 着色器与当前管线不符：" + preview.Count(i => i.Kind == FixKind.Shader) + " 个材质\n" +
                    "· 贴图槽为空可补回：" + preview.Count(i => i.Kind == FixKind.Texture) + " 处\n" +
                    "· 法线贴图导入类型不对：" + preview.Count(i => i.Kind == FixKind.TextureImport) + " 张\n" +
                    "· 预制体材质引用丢失：" + preview.Count(i => i.Kind == FixKind.PrefabSlot) + " 个\n\n" +
                    "只补空槽，不会覆盖你已经填好的贴图；全部可 Ctrl+Z 撤销。\n现在执行吗？",
                    "开始修复", "先看看清单"))
            {
                DoctorWindow.ShowWindow(Scan(root, false), root);
                return;
            }

            var result = Scan(root, true);
            int done = result.Count(i => i.Applied);
            Debug.Log(LogTag + "修复完成，共改动 " + done + " 处（范围 " + root + "）。");
            DoctorWindow.ShowWindow(result, root);
        }

        [MenuItem(MenuRoot + "⑦ 只诊断：看看会改什么（不改动）", false, 6)]
        public static void DiagnoseMenu()
        {
            string root = ResolveRoot();
            List<FixItem> items = Scan(root, false);
            Debug.Log(LogTag + "诊断完成：" + items.Count + " 条记录（范围 " + root + "，未做任何改动）。");
            DoctorWindow.ShowWindow(items, root);
        }

        [MenuItem(MenuRoot + "⑥· 修复当前选中的物体", false, 7)]
        public static void FixSelectionMenu()
        {
            GameObject[] sel = Selection.gameObjects;
            if (sel == null || sel.Length == 0)
            {
                EditorUtility.DisplayDialog("先选中物体",
                    "请在 Hierarchy 里选中发紫的物体（可多选），再执行本菜单。", "好");
                return;
            }

            string root = ResolveRoot();
            var items = new List<FixItem>();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("修复选中物体的材质");

            try
            {
                var index = BuildTextureIndex(root);
                var matIndex = BuildMaterialIndex(root);

                foreach (GameObject go in sel)
                {
                    if (go == null) continue;
                    foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        Material[] mats = r.sharedMaterials;
                        bool changed = false;

                        for (int i = 0; i < mats.Length; i++)
                        {
                            string why;
                            if (mats[i] == null)
                            {
                                string nearDir = string.IsNullOrEmpty(AssetDatabase.GetAssetPath(go)) ? root : Path.GetDirectoryName(AssetDatabase.GetAssetPath(go));
                                Material found = PickMaterial(matIndex, nearDir, go.name, r.name);
                                if (found != null)
                                {
                                    Undo.RecordObject(r, "修复选中物体的材质");
                                    mats[i] = found;
                                    changed = true;
                                    items.Add(NewItem(FixKind.PrefabSlot, AssetDatabase.GetAssetPath(r), r.name + " 的材质 → " + found.name, true));
                                }
                                else
                                {
                                    items.Add(NewItem(FixKind.PrefabSlot, AssetDatabase.GetAssetPath(r),
                                        r.name + " 材质为空，且没找到可对应的材质（请手动指定）", false));
                                }
                            }
                            else if (NeedsShaderSwap(mats[i].shader, ActivePipeline(), out why))
                            {
                                // 场景里直接改材质资产，prefab 实例会一起变
                                if (RepairMaterial(mats[i], ActivePipeline(), index, true, items, out _))
                                    changed = true;
                            }
                        }
                        if (changed) EditorUtility.SetDirty(r);
                    }
                }
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                AssetDatabase.SaveAssets();
            }

            DoctorWindow.ShowWindow(items, root);
        }

        // ----------------------------- 核心：扫描 / 修复 -----------------------------

        /// <summary>
        /// 扫描并（可选）修复。apply=false 时只产出清单，不动任何资产。
        /// 菜单和自动化测试都走这个入口。
        /// </summary>
        public static List<FixItem> Scan(string root, bool apply)
        {
            var items = new List<FixItem>();
            if (!AssetDatabase.IsValidFolder(root))
            {
                items.Add(NewItem(FixKind.Texture, root, "扫描目录不存在：" + root, false));
                return items;
            }

            Pipeline pipeline = ActivePipeline();
            var texIndex = BuildTextureIndex(root);
            var matIndex = BuildMaterialIndex(root);

            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(apply ? "修复材质与贴图" : "诊断材质与贴图");

            try
            {
                // 1) 材质：着色器 → 贴图槽 → 关键字
                string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { root });
                for (int i = 0; i < matGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) continue;

                    if (apply)
                    {
                        EditorUtility.DisplayProgressBar("体检材质", m.name + "（" + (i + 1) + "/" + matGuids.Length + "）",
                            (float)i / Mathf.Max(1, matGuids.Length));
                    }

                    RepairMaterial(m, pipeline, texIndex, apply, items, out _);
                }

                // 2) 预制体：材质引用为空
                RepairPrefabs(matteIndex: matIndex, root: root, apply: apply, items: items);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                items.Add(NewItem(FixKind.PrefabSlot, root, "扫描中断：" + e.Message, false));
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (apply)
                {
                    Undo.CollapseUndoOperations(group);
                    AssetDatabase.SaveAssets();
                }
            }

            return items;
        }

        /// <summary>单个材质的体检与修复</summary>
        static bool RepairMaterial(Material m, Pipeline pipeline, Dictionary<string, List<TexEntry>> texIndex,
                                   bool apply, List<FixItem> items, out string skipReason)
        {
            skipReason = null;
            string path = AssetDatabase.GetAssetPath(m);
            bool changed = false;

            // 先抓快照：换完着色器后，旧着色器的属性就访问不到了
            MatSnap snap = Capture(m);

            string why;
            bool swapPlanned = NeedsShaderSwap(m.shader, pipeline, out why);
            if (swapPlanned)
            {
                Shader target = TargetLitShader(pipeline);
                if (target == null)
                {
                    items.Add(NewItem(FixKind.Shader, path,
                        m.name + " 需要换着色器（" + why + "），但当前管线对应的 Lit 着色器不存在，请先装好管线包", false));
                    return false;
                }

                items.Add(NewItem(FixKind.Shader, path, m.name + "：" + why + " → " + target.name, apply));
                if (apply)
                {
                    Undo.RecordObject(m, "修复材质着色器");
                    m.shader = target;
                    changed = true;
                }
            }

            // 贴图归位：先按逻辑槽位把旧名字下的图搬到新名字下，再补空槽。
            // wouldFill 记录"将要被填"的槽位，避免只诊断时同一个槽被报告两次。
            var wouldFill = new HashSet<string>();
            changed |= ApplySnap(m, snap, apply, items, path, wouldFill, pipeline, swapPlanned);
            changed |= FillEmptySlots(m, texIndex, apply, items, path, wouldFill);
            changed |= FixKeywords(m, apply, items, path);
            changed |= FixNormalImports(m, apply, items, path);

            if (apply && changed)
            {
                EditorUtility.SetDirty(m);
            }
            return changed;
        }

        /// <summary>
        /// 换着色器之前，先把所有"逻辑槽位"上现有的贴图/颜色/数值抓下来。
        /// 必须提前抓：一旦把 Standard 换成 URP/Lit，_MainTex、_Glossiness 这些
        /// 属性在新着色器里不存在，material.GetTexture 就拿不到值了。
        /// </summary>
        class MatSnap
        {
            public List<TexSnap> Textures = new List<TexSnap>();
            public bool HasColor; public Color Color;
            public bool HasSmooth; public float Smoothness;
            public bool HasMetallic; public float Metallic;
            public bool HasBumpScale; public float BumpScale;
            public bool HasOcclusion; public float Occlusion;
        }

        class TexSnap
        {
            public string[] Set;
            public string Prop;
            public Texture Tex;
            public bool HasST;
            public Vector4 ST;
        }

        static MatSnap Capture(Material m)
        {
            var snap = new MatSnap();
            var sets = new[] { AlbedoProps, NormalProps, MetallicProps, OcclusionProps, EmissionProps };

            foreach (string[] set in sets)
            {
                foreach (string prop in set)
                {
                    if (!m.HasProperty(prop)) continue;
                    Texture t = m.GetTexture(prop);
                    if (t == null) continue;

                    snap.Textures.Add(new TexSnap
                    {
                        Set = set,
                        Prop = prop,
                        Tex = t,
                        HasST = m.HasProperty(prop + "_ST"),
                        ST = m.HasProperty(prop + "_ST") ? m.GetVector(prop + "_ST") : new Vector4(1, 1, 0, 0)
                    });
                    break;   // 同一逻辑槽取第一个有图的即可
                }
            }

            if (m.HasProperty("_BaseColor")) { snap.HasColor = true; snap.Color = m.GetColor("_BaseColor"); }
            else if (m.HasProperty("_Color")) { snap.HasColor = true; snap.Color = m.GetColor("_Color"); }

            if (m.HasProperty("_Smoothness")) { snap.HasSmooth = true; snap.Smoothness = m.GetFloat("_Smoothness"); }
            else if (m.HasProperty("_Glossiness")) { snap.HasSmooth = true; snap.Smoothness = m.GetFloat("_Glossiness"); }

            if (m.HasProperty("_Metallic")) { snap.HasMetallic = true; snap.Metallic = m.GetFloat("_Metallic"); }
            if (m.HasProperty("_BumpScale")) { snap.HasBumpScale = true; snap.BumpScale = m.GetFloat("_BumpScale"); }
            if (m.HasProperty("_OcclusionStrength")) { snap.HasOcclusion = true; snap.Occlusion = m.GetFloat("_OcclusionStrength"); }
            return snap;
        }

        /// <summary>把抓下来的值写进当前着色器真正使用的槽位（只填空的，不覆盖）</summary>
        static bool ApplySnap(Material m, MatSnap snap, bool apply, List<FixItem> items, string matPath, HashSet<string> wouldFill,
                              Pipeline planned, bool swapPlanned)
        {
            bool changed = false;
            changed |= ApplySnapSlot(m, AlbedoProps, snap, apply, items, matPath, "主色贴图", wouldFill, planned, swapPlanned);
            changed |= ApplySnapSlot(m, NormalProps, snap, apply, items, matPath, "法线贴图", wouldFill, planned, swapPlanned);
            changed |= ApplySnapSlot(m, MetallicProps, snap, apply, items, matPath, "金属光滑贴图", wouldFill, planned, swapPlanned);
            changed |= ApplySnapSlot(m, OcclusionProps, snap, apply, items, matPath, "AO 贴图", wouldFill, planned, swapPlanned);
            changed |= ApplySnapSlot(m, EmissionProps, snap, apply, items, matPath, "自发光贴图", wouldFill, planned, swapPlanned);

            // 颜色：目标还是默认白、源不是白，才搬
            if (snap.HasColor)
            {
                foreach (string target in new[] { "_BaseColor", "_Color" })
                {
                    if (!m.HasProperty(target)) continue;
                    if (m.GetColor(target) != Color.white) break;
                    if (snap.Color == Color.white) break;

                    items.Add(NewItem(FixKind.Keyword, matPath, m.name + "：基础颜色归位到 " + target, apply));
                    if (apply) { Undo.RecordObject(m, "同步颜色"); m.SetColor(target, snap.Color); }
                    changed = true;
                    break;
                }
            }

            // 数值：目标仍是默认值、源不是默认值，才搬
            if (snap.HasSmooth) changed |= MoveScalar(m, "_Smoothness", "_Glossiness", snap.Smoothness, 0.5f, apply);
            if (snap.HasMetallic) changed |= MoveScalar(m, "_Metallic", null, snap.Metallic, 0f, apply);
            if (snap.HasBumpScale) changed |= MoveScalar(m, "_BumpScale", null, snap.BumpScale, 1f, apply);
            if (snap.HasOcclusion) changed |= MoveScalar(m, "_OcclusionStrength", null, snap.Occlusion, 1f, apply);

            return changed;
        }

        static bool ApplySnapSlot(Material m, string[] set, MatSnap snap, bool apply,
                                  List<FixItem> items, string matPath, string label, HashSet<string> wouldFill,
                                  Pipeline planned, bool swapPlanned)
        {
            // 只诊断时着色器还没换，m.HasProperty 找不到新着色器的槽，
            // 所以这里按"计划切到的管线"预判目标槽，报告才不会漏项。
            string target = swapPlanned ? PlannedSlot(planned, set) : null;
            if (target == null)
            {
                foreach (string p in set) { if (m.HasProperty(p)) { target = p; break; } }
            }
            if (target == null) return false;
            if (m.GetTexture(target) != null) return false;
            if (wouldFill != null && wouldFill.Contains(target)) return false;

            TexSnap hit = snap.Textures.FirstOrDefault(t => ReferenceEquals(t.Set, set) && t.Tex != null);
            if (hit == null) return false;

            items.Add(NewItem(FixKind.Texture, matPath,
                m.name + "：" + label + "从 " + hit.Prop + " 归位到 " + target + "（" + hit.Tex.name + "）", apply));
            if (apply)
            {
                Undo.RecordObject(m, "贴图归位");
                m.SetTexture(target, hit.Tex);
                if (hit.HasST && m.HasProperty(target + "_ST"))
                    m.SetVector(target + "_ST", hit.ST);
            }
            wouldFill?.Add(target);
            return true;
        }

        /// <summary>某条管线里，这个逻辑槽对应的属性名</summary>
        static string PlannedSlot(Pipeline p, string[] set)
        {
            bool albedo = ReferenceEquals(set, AlbedoProps);
            bool normal = ReferenceEquals(set, NormalProps);
            bool metal = ReferenceEquals(set, MetallicProps);
            bool occl = ReferenceEquals(set, OcclusionProps);
            bool emis = ReferenceEquals(set, EmissionProps);

            switch (p)
            {
                case Pipeline.URP:
                    if (albedo) return "_BaseMap";
                    if (normal) return "_BumpMap";
                    if (metal) return "_MetallicGlossMap";
                    if (occl) return "_OcclusionMap";
                    if (emis) return "_EmissionMap";
                    break;
                case Pipeline.HDRP:
                    if (albedo) return "_BaseColorMap";
                    if (normal) return "_NormalMap";
                    if (metal) return "_MaskMap";
                    if (occl) return "_OcclusionMap";
                    if (emis) return "_EmissiveColorMap";
                    break;
                default:
                    if (albedo) return "_MainTex";
                    if (normal) return "_BumpMap";
                    if (metal) return "_MetallicGlossMap";
                    if (occl) return "_OcclusionMap";
                    if (emis) return "_EmissionMap";
                    break;
            }
            return null;
        }

        static bool MoveScalar(Material m, string target, string fallbackTarget, float sourceValue, float defaultValue, bool apply)
        {
            string slot = null;
            if (m.HasProperty(target)) slot = target;
            else if (fallbackTarget != null && m.HasProperty(fallbackTarget)) slot = fallbackTarget;
            if (slot == null) return false;

            if (Mathf.Abs(m.GetFloat(slot) - defaultValue) > 0.001f) return false;   // 目标已有自定义值
            if (Mathf.Abs(sourceValue - defaultValue) <= 0.001f) return false;       // 源也是默认值，没必要搬
            if (apply) { Undo.RecordObject(m, "同步数值"); m.SetFloat(slot, sourceValue); }
            return true;
        }

        /// <summary>空槽：按文件名从邻近目录里认领贴图</summary>
        static bool FillEmptySlots(Material m, Dictionary<string, List<TexEntry>> texIndex,
                                   bool apply, List<FixItem> items, string matPath, HashSet<string> wouldFill)
        {
            // 保守策略：只有"这个材质原本引用了贴图、但那张贴图现在找不到"时才自动认领。
            // 否则像 Stage.mat 这种本来就纯色的材质，会被硬塞一张别人家的贴图，反而改坏。
            HashSet<string> broken = BrokenRefProps(matPath);
            if (broken.Count == 0) return false;

            List<TexEntry> pool = NeighborhoodTextures(matPath, texIndex);
            if (pool.Count == 0) return false;

            bool changed = false;
            changed |= AssignIfBroken(m, "_BaseMap", AlbedoProps, TexClass.Albedo, broken, pool, apply, items, matPath, wouldFill);
            changed |= AssignIfBroken(m, "_MainTex", AlbedoProps, TexClass.Albedo, broken, pool, apply, items, matPath, wouldFill);
            changed |= AssignIfBroken(m, "_BumpMap", NormalProps, TexClass.Normal, broken, pool, apply, items, matPath, wouldFill);
            changed |= AssignIfBroken(m, "_MetallicGlossMap", MetallicProps, TexClass.MetallicGloss, broken, pool, apply, items, matPath, wouldFill);
            changed |= AssignIfBroken(m, "_OcclusionMap", OcclusionProps, TexClass.Occlusion, broken, pool, apply, items, matPath, wouldFill);
            changed |= AssignIfBroken(m, "_EmissionMap", EmissionProps, TexClass.Emission, broken, pool, apply, items, matPath, wouldFill);
            return changed;
        }

        /// <summary>
        /// 槽位原本有贴图引用、但那张图现在解析不出来（GUID 失效 / 图没跟着导进来）→ 补同目录同类贴图。
        /// 这是"贴图归位"最可靠的触发条件：改之前有、现在没了。
        /// </summary>
        static bool AssignIfBroken(Material m, string prop, string[] aliases, TexClass cls,
                                   HashSet<string> broken, List<TexEntry> pool,
                                   bool apply, List<FixItem> items, string matPath, HashSet<string> wouldFill)
        {
            if (!m.HasProperty(prop) || m.GetTexture(prop) != null) return false;
            if (wouldFill != null && wouldFill.Contains(prop)) return false;
            if (!broken.Contains(prop) && !aliases.Any(a => broken.Contains(a))) return false;

            TexEntry e = Pick(pool, cls, m.name);
            if (e == null) return false;

            items.Add(NewItem(FixKind.Texture, matPath,
                m.name + "：" + prop + " 原本的贴图丢了，补回 " + e.FileName, apply));
            if (apply)
            {
                Undo.RecordObject(m, "补贴图");
                m.SetTexture(prop, LoadTex(e.Path));
            }
            wouldFill?.Add(prop);
            return true;
        }

        /// <summary>
        /// 从 .mat 文本里找出"写了贴图 GUID、但那 GUID 在工程里找不到"的属性。
        /// 材质是二进制序列化时读不出来，返回空集合——那就退回最保守的"什么都不动"。
        /// </summary>
        static HashSet<string> BrokenRefProps(string matPath)
        {
            var broken = new HashSet<string>();
            if (string.IsNullOrEmpty(matPath)) return broken;

            string text;
            try
            {
                if (!File.Exists(matPath)) return broken;
                text = File.ReadAllText(matPath);
            }
            catch { return broken; }

            MatchCollection ms = Regex.Matches(text,
                @"-\s+(\w+):\s*\r?\n\s+m_Texture://s*//{fileID://s*(//d+)(?:,//s*guid://s*([0-9a-f]{32}))?");

            foreach (Match mm in ms)
            {
                string prop = mm.Groups[1].Value;
                string fid = mm.Groups[2].Value;
                string guid = mm.Groups[3].Success ? mm.Groups[3].Value : null;

                if (fid == "0" || string.IsNullOrEmpty(guid)) continue;   // 本来就是空的，不算丢
                if (string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid))) broken.Add(prop);
            }
            return broken;
        }

        /// <summary>关键字与渲染状态：URP/Lit 少一个 _METALLICSPECGLOSSMAP 金属就全没了</summary>
        static bool FixKeywords(Material m, bool apply, List<FixItem> items, string matPath)
        {
            bool changed = false;
            changed |= SetKeyword(m, "_NORMALMAP", m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null, apply, items, matPath);
            changed |= SetKeyword(m, "_METALLICSPECGLOSSMAP", m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null, apply, items, matPath);
            changed |= SetKeyword(m, "_OCCLUSIONMAP", m.HasProperty("_OcclusionMap") && m.GetTexture("_OcclusionMap") != null, apply, items, matPath);
            // 只"补"不"删"：有关键字才需要开，绝不主动关掉别人已经设好的发光
            bool hasEmissionMap = m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap") != null;
            bool hasEmissionColor = m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.01f;
            if (hasEmissionMap || hasEmissionColor)
                changed |= SetKeyword(m, "_EMISSION", true, apply, items, matPath);

            if (m.HasProperty("_WorkflowMode"))
            {
                bool specular = m.IsKeywordEnabled("_SPECULAR_SETUP");
                float want = specular ? 0f : 1f;
                if (Mathf.Abs(m.GetFloat("_WorkflowMode") - want) > 0.001f)
                {
                    items.Add(NewItem(FixKind.Keyword, matPath,
                        m.name + "：工作流设为 " + (specular ? "Specular" : "Metallic"), apply));
                    if (apply) { Undo.RecordObject(m, "修正工作流"); m.SetFloat("_WorkflowMode", want); }
                    changed = true;
                }
            }
            return changed;
        }

        static bool SetKeyword(Material m, string kw, bool on, bool apply, List<FixItem> items, string matPath)
        {
            if (m.IsKeywordEnabled(kw) == on) return false;
            items.Add(NewItem(FixKind.Keyword, matPath, m.name + "：" + (on ? "启用 " : "关闭 ") + kw, apply));
            if (apply) { Undo.RecordObject(m, "修正关键字"); if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw); }
            return true;
        }

        /// <summary>名字像法线贴图、导入类型却不是 Normal Map 的，顺手改正</summary>
        static bool FixNormalImports(Material m, bool apply, List<FixItem> items, string matPath)
        {
            bool changed = false;
            foreach (string prop in NormalProps)
            {
                if (!m.HasProperty(prop)) continue;
                var t = m.GetTexture(prop) as Texture2D;
                if (t == null) continue;

                string texPath = AssetDatabase.GetAssetPath(t);
                var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (ti == null || ti.textureType == TextureImporterType.NormalMap) continue;

                items.Add(NewItem(FixKind.TextureImport, texPath,
                    t.name + " 被当作 " + prop + " 使用，导入类型应为 Normal Map", apply));
                if (apply)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
                changed = true;
            }
            return changed;
        }

        // ----------------------------- 预制体 -----------------------------

        static void RepairPrefabs(Dictionary<string, List<string>> matteIndex, string root,
                                  bool apply, List<FixItem> items)
        {
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { root });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                GameObject contents = null;

                try
                {
                    contents = PrefabUtility.LoadPrefabContents(path);
                }
                catch (Exception e)
                {
                    items.Add(NewItem(FixKind.PrefabSlot, path, "读取失败：" + e.Message, false));
                    continue;
                }

                if (contents == null) continue;
                bool changed = false;

                try
                {
                    if (apply)
                    {
                        EditorUtility.DisplayProgressBar("体检预制体", Path.GetFileName(path) + "（" + (i + 1) + "/" + prefabGuids.Length + "）",
                            (float)i / Mathf.Max(1, prefabGuids.Length));
                    }

                    foreach (Renderer r in contents.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        Material[] mats = r.sharedMaterials;
                        bool localChanged = false;

                        for (int k = 0; k < mats.Length; k++)
                        {
                            if (mats[k] != null) continue;

                            Material found = PickMaterial(matteIndex, Path.GetDirectoryName(path), contents.name, r.gameObject.name);
                            if (found != null)
                            {
                                items.Add(NewItem(FixKind.PrefabSlot, path,
                                    Path.GetFileName(path) + " ▸ " + r.gameObject.name + " 的材质 → " + found.name, apply));
                                if (apply) { mats[k] = found; localChanged = true; }
                            }
                            else
                            {
                                items.Add(NewItem(FixKind.PrefabSlot, path,
                                    Path.GetFileName(path) + " ▸ " + r.gameObject.name + " 材质为 None，没找到可对应的材质", false));
                            }
                        }

                        if (localChanged) { r.sharedMaterials = mats; changed = true; }
                    }

                    if (apply && changed)
                        PrefabUtility.SaveAsPrefabAsset(contents, path);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    items.Add(NewItem(FixKind.PrefabSlot, path, "处理失败：" + e.Message, false));
                }
                finally
                {
                    if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
                }
            }
        }

        // ----------------------------- 索引与判断 -----------------------------

        static Dictionary<string, List<TexEntry>> BuildTextureIndex(string root)
        {
            var byDir = new Dictionary<string, List<TexEntry>>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                string dir = NormDir(Path.GetDirectoryName(path));
                string file = Path.GetFileName(path);

                if (!byDir.TryGetValue(dir, out var list))
                {
                    list = new List<TexEntry>();
                    byDir[dir] = list;
                }
                list.Add(new TexEntry { Path = path, Dir = dir, FileName = file, Class = Classify(file) });
            }

            foreach (var kv in byDir) kv.Value.Sort((a, b) => string.CompareOrdinal(a.FileName, b.FileName));
            return byDir;
        }

        static Dictionary<string, List<string>> BuildMaterialIndex(string root)
        {
            var byDir = new Dictionary<string, List<string>>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string dir = NormDir(Path.GetDirectoryName(path));
                if (!byDir.TryGetValue(dir, out var list))
                {
                    list = new List<string>();
                    byDir[dir] = list;
                }
                list.Add(path);
            }
            return byDir;
        }

        static readonly string[] PromoHints = { "promotion", "promo", "preview", "screenshot", "banner",
                                                "logo", "icon", "thumb", "cover", "hero", "readme", "instruction" };

        static List<TexEntry> NeighborhoodTextures(string assetPath, Dictionary<string, List<TexEntry>> index)
        {
            string matDir = NormDir(Path.GetDirectoryName(assetPath));
            var result = new List<TexEntry>();

            foreach (string dir in NeighborhoodDirs(assetPath))
            {
                if (!index.TryGetValue(dir, out var list)) continue;
                foreach (TexEntry e in list)
                    if (IsUsableTexture(e, matDir)) result.Add(e);
            }
            return result;
        }

        /// <summary>排除宣传图/预览图，并且只认同目录或 Texture(s) 目录下的图</summary>
        static bool IsUsableTexture(TexEntry e, string matDir)
        {
            string n = Path.GetFileNameWithoutExtension(e.FileName).ToLowerInvariant();
            foreach (string bad in PromoHints)
                if (n.IndexOf(bad, StringComparison.Ordinal) >= 0) return false;

            if (e.Dir == matDir) return true;

            string d = e.Dir.ToLowerInvariant();
            return d.EndsWith("/texture") || d.EndsWith("/textures") || d.EndsWith("/tex") ||
                   d.EndsWith("/map") || d.EndsWith("/maps");
        }

        static IEnumerable<string> NeighborhoodDirs(string assetPath)
        {
            string dir = NormDir(Path.GetDirectoryName(assetPath));
            var list = new List<string> { dir };

            string parent = NormDir(Path.GetDirectoryName(dir));
            if (parent.StartsWith("Assets"))
            {
                list.Add(parent);
                foreach (string sub in new[] { "Texture", "Textures", "Tex", "Materials", "Material" })
                    list.Add(parent + "/" + sub);

                string grand = NormDir(Path.GetDirectoryName(parent));
                if (grand.StartsWith("Assets") && grand != "Assets")
                {
                    list.Add(grand);
                    foreach (string sub in new[] { "Texture", "Textures", "Materials" })
                        list.Add(grand + "/" + sub);
                }
            }

            return list.Distinct();
        }

        static TexEntry Pick(List<TexEntry> pool, TexClass cls, string matName)
        {
            var candidates = pool.Where(e => e.Class == cls).ToList();
            if (candidates.Count == 0) return null;

            // 优先名字和材质相关的（PBR.mat → Albedo 这种就靠顺序兜底）
            var named = candidates.FirstOrDefault(e =>
                matName.IndexOf(Path.GetFileNameWithoutExtension(e.FileName), StringComparison.OrdinalIgnoreCase) >= 0 ||
                Path.GetFileNameWithoutExtension(e.FileName).IndexOf(matName, StringComparison.OrdinalIgnoreCase) >= 0);

            return named ?? candidates[0];
        }

        static Material PickMaterial(Dictionary<string, List<string>> index, string nearDir, string prefabName, string goName)
        {
            var pool = new List<string>();

            // 材质通常在：材质所在目录、它的上级目录、以及上级下的 Material/Materials
            foreach (string d in NeighborhoodDirs((string.IsNullOrEmpty(nearDir) ? "Assets" : nearDir) + "/placeholder.mat"))
            {
                if (index.TryGetValue(d, out var l)) pool.AddRange(l);
            }

            pool = pool.Distinct().ToList();
            if (pool.Count == 0)
            {
                foreach (var kv in index) pool.AddRange(kv.Value);
            }
            if (pool.Count == 0) return null;

            // 1) 名字和 prefab / 渲染器同名
            foreach (string p in pool)
            {
                string n = Path.GetFileNameWithoutExtension(p);
                if (n.Equals(prefabName, StringComparison.OrdinalIgnoreCase) ||
                    n.Equals(goName, StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<Material>(p);
            }

            // 2) 名字互相包含（DogPBR 与 PBR）
            foreach (string p in pool)
            {
                string n = Path.GetFileNameWithoutExtension(p);
                if (prefabName.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf(prefabName, StringComparison.OrdinalIgnoreCase) >= 0)
                    return AssetDatabase.LoadAssetAtPath<Material>(p);
            }

            // 3) 只有一个材质就直接用
            if (pool.Count == 1) return AssetDatabase.LoadAssetAtPath<Material>(pool[0]);

            // 4) 排除明显是背景/天空盒的
            var usable = pool.Where(p =>
            {
                string n = Path.GetFileNameWithoutExtension(p);
                return n.IndexOf("skybox", StringComparison.OrdinalIgnoreCase) < 0 &&
                       n.IndexOf("bg", StringComparison.OrdinalIgnoreCase) < 0;
            }).ToList();

            return usable.Count == 1 ? AssetDatabase.LoadAssetAtPath<Material>(usable[0]) : null;
        }

        static Texture2D LoadTex(string path)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ----------------------------- 管线与着色器 -----------------------------

        static Pipeline ActivePipeline()
        {
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) rp = GraphicsSettings.defaultRenderPipeline;
            if (rp == null) return Pipeline.Builtin;

            string n = rp.GetType().Name;
            if (n.IndexOf("Universal", StringComparison.OrdinalIgnoreCase) >= 0) return Pipeline.URP;
            if (n.IndexOf("HDRenderPipeline", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("HDRP", StringComparison.OrdinalIgnoreCase) >= 0) return Pipeline.HDRP;
            return Pipeline.Other;
        }

        static Shader TargetLitShader(Pipeline p)
        {
            string name;
            switch (p)
            {
                case Pipeline.URP: name = "Universal Render Pipeline/Lit"; break;
                case Pipeline.HDRP: name = "HDRP/Lit"; break;
                default: name = "Standard"; break;
            }
            return Shader.Find(name);
        }

        /// <summary>
        /// 判断材质是否需要换着色器。
        /// 只处理"通用 Lit 三兄弟"（Standard / URP Lit / HDRP Lit）和丢失的着色器，
        /// Skybox、Unlit、Sprite、UI、粒子这些一律不碰。
        /// </summary>
        static bool NeedsShaderSwap(Shader s, Pipeline p, out string reason)
        {
            reason = null;

            if (s == null)
            {
                reason = "着色器丢失";
                return true;
            }

            string n = s.name;
            if (n.IndexOf("InternalErrorShader", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                reason = "当前是错误着色器（就是紫红色的来源）";
                return true;
            }

            bool isStandard = n == "Standard";
            bool isUrpLit = n.StartsWith("Universal Render Pipeline/Lit", StringComparison.OrdinalIgnoreCase);
            bool isHdrpLit = n.StartsWith("HDRP/Lit", StringComparison.OrdinalIgnoreCase);

            if (!isStandard && !isUrpLit && !isHdrpLit) return false;  // 特殊着色器不碰

            switch (p)
            {
                case Pipeline.URP:
                    if (!isUrpLit) { reason = "属于 " + n + "，URP 下会发紫"; return true; }
                    return false;
                case Pipeline.HDRP:
                    if (!isHdrpLit) { reason = "属于 " + n + "，HDRP 下会发紫"; return true; }
                    return false;
                case Pipeline.Builtin:
                    if (!isStandard) { reason = "属于 " + n + "，内置管线下会发紫"; return true; }
                    return false;
                default:
                    reason = "工程使用了自定义渲染管线，无法判断该用哪个 Lit";
                    return false;
            }
        }

        // ----------------------------- 命名分类 -----------------------------

        static TexClass Classify(string fileName)
        {
            string name = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
            string[] tokens = Tokens(name);

            if (Has(name, tokens, "normal") || Has(name, tokens, "nrm") || tokens.Contains("n") || Has(name, tokens, "norm"))
                return TexClass.Normal;

            if (tokens.Contains("ao") || Has(name, tokens, "occlusion") || Has(name, tokens, "ambientocclusion"))
                return TexClass.Occlusion;

            if (Has(name, tokens, "emission") || Has(name, tokens, "emissive") || Has(name, tokens, "glow"))
                return TexClass.Emission;

            if (tokens.Contains("ms") || Has(name, tokens, "metallic") || Has(name, tokens, "metalness") ||
                Has(name, tokens, "gloss") || Has(name, tokens, "roughness") || Has(name, tokens, "specular") ||
                Has(name, tokens, "mask"))
                return TexClass.MetallicGloss;

            if (Has(name, tokens, "albedo") || Has(name, tokens, "basecolor") || Has(name, tokens, "diffuse") ||
                Has(name, tokens, "color") || Has(name, tokens, "colour"))
                return TexClass.Albedo;

            return TexClass.Unknown;
        }

        static bool Has(string name, string[] tokens, string word)
        {
            if (name.IndexOf(word, StringComparison.Ordinal) >= 0) return true;
            return tokens.Contains(word);
        }

        static string[] Tokens(string name)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (sb.Length > 0) { list.Add(sb.ToString()); sb.Length = 0; }
            }
            if (sb.Length > 0) list.Add(sb.ToString());
            return list.ToArray();
        }

        // ----------------------------- 小工具 -----------------------------

        static string ResolveRoot()
        {
            if (AssetDatabase.IsValidFolder(PreferRoot)) return PreferRoot;
            return "Assets";
        }

        static string NormDir(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return "Assets";
            return dir.Replace('\\', '/').TrimEnd('/');
        }

        static FixItem NewItem(FixKind kind, string path, string message, bool applied)
        {
            return new FixItem { Kind = kind, AssetPath = path, Message = message, Applied = applied };
        }

        // ----------------------------- 结果窗口 -----------------------------

        public class DoctorWindow : EditorWindow
        {
            List<FixItem> items = new List<FixItem>();
            string root = "";
            Vector2 scroll;
            bool onlyPending;

            public static void ShowWindow(List<FixItem> items, string root)
            {
                var w = GetWindow<DoctorWindow>(false, "材质体检报告", true);
                w.items = items ?? new List<FixItem>();
                w.root = root;
                w.minSize = new Vector2(560, 420);
                w.Show();
            }

            void OnGUI()
            {
                int applied = items.Count(i => i.Applied);
                int pending = items.Count(i => !i.Applied);

                EditorGUILayout.Space(8);
                var bold = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
                EditorGUILayout.LabelField(applied > 0 ? "已修复 " + applied + " 处" : "诊断结果", bold);
                EditorGUILayout.LabelField("范围：" + root + "　·　待人工确认：" + pending, EditorStyles.miniLabel);

                EditorGUILayout.Space(4);
                onlyPending = EditorGUILayout.ToggleLeft("只看待人工确认的", onlyPending);

                EditorGUILayout.Space(4);
                scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
                int shown = 0;
                foreach (FixItem it in items)
                {
                    if (onlyPending && it.Applied) continue;
                    shown++;

                    Color old = GUI.color;
                    if (!it.Applied) GUI.color = new Color(1f, 0.78f, 0.35f);
                    EditorGUILayout.LabelField((it.Applied ? "✔ " : "• ") + KindName(it.Kind), EditorStyles.miniBoldLabel);
                    GUI.color = old;

                    EditorGUILayout.LabelField("   " + it.Message, EditorStyles.wordWrappedLabel);
                    if (!string.IsNullOrEmpty(it.AssetPath))
                    {
                        if (GUILayout.Button("   " + it.AssetPath, EditorStyles.linkLabel))
                            Selection.activeObject = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(it.AssetPath);
                    }
                    EditorGUILayout.Space(2);
                }
                if (shown == 0)
                    EditorGUILayout.LabelField("（没有记录）", EditorStyles.miniLabel);
                EditorGUILayout.EndScrollView();

                EditorGUILayout.Space(4);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("复制清单到剪贴板"))
                    EditorGUIUtility.systemCopyBuffer = BuildText(items);
                if (GUILayout.Button("关闭")) Close();
                EditorGUILayout.EndHorizontal();
            }

            static string KindName(FixKind k)
            {
                switch (k)
                {
                    case FixKind.Shader: return "着色器（紫变彩）";
                    case FixKind.Texture: return "贴图归位";
                    case FixKind.Keyword: return "关键字/参数";
                    case FixKind.TextureImport: return "贴图导入类型";
                    default: return "预制体材质";
                }
            }

            static string BuildText(List<FixItem> list)
            {
                var sb = new StringBuilder();
                foreach (var i in list)
                    sb.AppendLine((i.Applied ? "[已改] " : "[待定] ") + KindName(i.Kind) + " | " + i.Message + " | " + i.AssetPath);
                return sb.ToString();
            }
        }
    }
}
