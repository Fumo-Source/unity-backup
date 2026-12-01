// ============================================================================
//  OneClickImportRPGAssets.cs
//  3D RPG 核心教程 · 素材一键导入 + PBR 材质一键升级到 URP
//
//  适用：Unity 2022.3.x（URP 14.x），中国版 2022.3.62f1c1 同样适用
//  安装：把本文件（或整个 Editor 文件夹）放进 <项目>/Assets/ 下
//  菜单：Tools ▸ RPG核心教程 ▸ ③ 一键完成（导入 + 升级）
//
//  作用：
//    1) 把桌面上 "Unity素材包_NaturePack_DogKnight" 里的两个素材包
//       整套（含 .meta，保证 prefab / 材质 / 动画引用不断）复制进工程；
//    2) 把这两个包里的 Standard 材质逐个转成 URP/Lit，
//       按 PBR 通道完整搬运贴图（Albedo / Normal / Metallic-Smoothness /
//       Occlusion / Emission），并补齐 URP 需要的关键字与渲染状态，
//       效果等同于 Unity 官方菜单
//       Edit ▸ Rendering ▸ Materials ▸ Convert All Built-in Materials to URP。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RPGCoreToolkit
{
    public static class OneClickImportRPGAssets
    {
        // ----------------------------- 可改配置 -----------------------------
        const string MenuRoot = "Tools/RPG核心教程/";

        /// <summary>导入到工程里的目标目录（相对 Assets）</summary>
        const string DestRoot = "Assets/ThirdParty/RPGCoreTutorial";

        /// <summary>桌面上的素材包文件夹名（上一轮打包的那个）</summary>
        const string DesktopFolderName = "Unity素材包_NaturePack_DogKnight";

        /// <summary>素材包内部的子目录名</summary>
        static readonly string[] PackNames = { "Low-Poly Simple Nature Pack", "Dog Knight PBR Polyart" };

        const string PrefsSourceKey = "RPGCoreToolkit.SourceRoot";
        const string LogTag = "[RPG工具] ";

        // ----------------------------- 菜单入口 -----------------------------

        [MenuItem(MenuRoot + "③ 一键完成（导入 + 升级）", false, 0)]
        public static void ImportAndUpgrade()
        {
            if (!ImportAssets()) return;
            UpgradeMaterialsToURP();
        }

        [MenuItem(MenuRoot + "① 一键导入素材包", false, 1)]
        public static void ImportOnly() { ImportAssets(); }

        [MenuItem(MenuRoot + "② 一键升级材质到 URP（PBR 保留贴图）", false, 2)]
        public static void UpgradeOnly() { UpgradeMaterialsToURP(); }

        [MenuItem(MenuRoot + "④ 把散落的素材整理到规范目录", false, 3)]
        public static void MovePacksMenu()
        {
            int n = MovePacksIntoDestRoot();
            if (n == 0)
                EditorUtility.DisplayDialog("没什么可整理的",
                    "Assets 根目录下没有找到散落的素材包文件夹。", "好");
        }

        [MenuItem(MenuRoot + "打开素材源文件夹", false, 20)]
        public static void OpenSourceFolder()
        {
            string src = ResolveSource(interactive: false);
            if (string.IsNullOrEmpty(src))
            {
                EditorUtility.DisplayDialog("找不到素材源",
                    "没有在桌面找到「" + DesktopFolderName + "」。\n请用下面的菜单项手动指定一次。", "好");
                return;
            }
            EditorUtility.RevealInFinder(src);
        }

        [MenuItem(MenuRoot + "重新指定素材源路径…", false, 21)]
        public static void PickSourceFolder()
        {
            string start = ResolveSource(interactive: false);
            if (string.IsNullOrEmpty(start))
                start = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            string picked = EditorUtility.OpenFolderPanel("选择素材源文件夹（里面要有两个素材包目录）", start, "");
            if (string.IsNullOrEmpty(picked)) return;

            if (!IsValidSource(picked))
            {
                EditorUtility.DisplayDialog("路径不对",
                    "这个文件夹里没有找到：\n  · " + string.Join("\n  · ", PackNames) +
                    "\n\n请选择包含这两者的上一级文件夹。", "好");
                return;
            }
            EditorPrefs.SetString(PrefsSourceKey, picked);
            Debug.Log(LogTag + "素材源已设为：" + picked);
        }

        // 在 Project 窗口右键，对选中的材质单独执行升级
        [MenuItem("Assets/一键升级为 URP Lit", true)]
        static bool ValidateUpgradeSelected() => Selection.GetFiltered<Material>(SelectionMode.Assets).Length > 0;

        [MenuItem("Assets/一键升级为 URP Lit", false, 30)]
        static void UpgradeSelected()
        {
            var mats = Selection.GetFiltered<Material>(SelectionMode.Assets);
            if (mats.Length == 0) return;
            if (!CheckURPReady()) return;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            int ok = 0, skip = 0;
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("升级材质到 URP");

            try
            {
                for (int i = 0; i < mats.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("升级材质", mats[i].name, (float)i / mats.Length);
                    if (ConvertMaterial(mats[i], urpLit, out string why)) ok++;
                    else { skip++; Debug.Log(LogTag + "跳过 " + mats[i].name + "：" + why); }
                }
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }
            ReportUpgrade(ok, skip);
        }

        // ----------------------------- 一、导入 -----------------------------

        static bool ImportAssets()
        {
            string src = ResolveSource(interactive: true);
            if (string.IsNullOrEmpty(src)) return false;

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string dstAbs = Path.Combine(projectRoot, DestRoot.Replace('/', Path.DirectorySeparatorChar));

            bool overwrite = true;
            if (Directory.Exists(dstAbs))
            {
                int choice = EditorUtility.DisplayDialogComplex("目标目录已存在",
                    DestRoot + " 已经存在了。\n\n· 覆盖：重新复制一遍（同名文件被替换）\n· 跳过：保留现有文件，只补缺失的",
                    "覆盖", "跳过", "取消");
                if (choice == 2) return false;
                overwrite = choice == 0;
            }

            // 先统计一遍，进度条才有意义
            var jobs = new List<(string from, string to)>();
            foreach (string pack in PackNames)
            {
                string srcPack = Path.Combine(src, pack);
                string dstPack = Path.Combine(dstAbs, pack);
                foreach (string f in Directory.GetFiles(srcPack, "*", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(f);
                    if (name == ".DS_Store" || name == "Thumbs.db") continue;
                    string rel = f.Substring(srcPack.Length).TrimStart('\\', '/');
                    jobs.Add((f, Path.Combine(dstPack, rel)));
                }
            }

            int copied = 0, skipped = 0;
            try
            {
                for (int i = 0; i < jobs.Count; i++)
                {
                    var job = jobs[i];
                    if (i % 8 == 0 || i == jobs.Count - 1)
                        EditorUtility.DisplayProgressBar("导入素材包", Path.GetFileName(job.to), (float)i / jobs.Count);

                    if (File.Exists(job.to) && !overwrite) { skipped++; continue; }

                    Directory.CreateDirectory(Path.GetDirectoryName(job.to));
                    File.Copy(job.from, job.to, true);
                    copied++;
                }

                EditorUtility.DisplayProgressBar("导入素材包", "刷新资源库…", 0.98f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("导入失败", e.Message, "好");
                Debug.LogException(e);
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EnsureNormalMaps();

            Debug.Log(LogTag + $"导入完成：复制 {copied} 个文件，跳过 {skipped} 个 → {DestRoot}");

            // 统计一下进来了什么，给用户一点确定感
            int mats = CountAssets("t:Material");
            int prefabs = CountAssets("t:Prefab");
            int textures = CountAssets("t:Texture2D");
            Debug.Log(LogTag + $"当前 {DestRoot} 下：材质 {mats}、预制体 {prefabs}、贴图 {textures}");

            return true;
        }

        static int CountAssets(string filter)
        {
            if (!AssetDatabase.IsValidFolder(DestRoot)) return 0;
            return AssetDatabase.FindAssets(filter, new[] { DestRoot }).Length;
        }

        /// <summary>
        /// 法线贴图若文件名带 Normal 但导入类型不是 NormalMap，会自动改正。
        /// （PBR 下法线类型错了会直接导致高光/凹凸全歪）
        /// </summary>
        static void EnsureNormalMaps()
        {
            if (!AssetDatabase.IsValidFolder(DestRoot)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { DestRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(path);
                bool looksNormal = file.IndexOf("normal", StringComparison.OrdinalIgnoreCase) >= 0
                                   && file.IndexOf("albedo", StringComparison.OrdinalIgnoreCase) < 0;
                if (!looksNormal) continue;

                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null || imp.textureType == TextureImporterType.NormalMap) continue;

                imp.textureType = TextureImporterType.NormalMap;
                imp.sRGBTexture = false;
                imp.SaveAndReimport();
                Debug.Log(LogTag + "已把贴图设为法线类型：" + path);
            }
        }

        // ----------------------------- 二、升级材质 -----------------------------

        static RenderPipelineAsset CurrentPipeline()
        {
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) rp = GraphicsSettings.defaultRenderPipeline;
            return rp;
        }

        static bool IsUniversal(RenderPipelineAsset rp)
        {
            return rp != null && rp.GetType().Name.IndexOf("Universal", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static bool CheckURPReady()
        {
            RenderPipelineAsset rp = CurrentPipeline();
            if (rp == null)
            {
                EditorUtility.DisplayDialog("当前是内置渲染管线",
                    "工程用的是 Built-in 管线，Standard 材质本身就是 PBR 材质，直接就能用，不需要升级。\n\n" +
                    "如果教程要求 URP，请先用 Unity Hub 创建/切换到 URP 项目（3D (URP) 模板），再回来执行本菜单。",
                    "明白了");
                return false;
            }

            string rpName = rp.GetType().Name;
            if (!IsUniversal(rp))
            {
                EditorUtility.DisplayDialog("不是 URP 项目",
                    "检测到当前管线：" + rpName + "\n本工具只处理 URP（Universal Render Pipeline）。", "好");
                return false;
            }

            if (Shader.Find("Universal Render Pipeline/Lit") == null)
            {
                EditorUtility.DisplayDialog("缺少 URP 包",
                    "工程里找不到 Universal Render Pipeline/Lit 着色器。\n请在 Package Manager 里安装 Universal RP 包。", "好");
                return false;
            }
            return true;
        }

        /// <summary>
        /// 供「⑤ 一键安装 URP」流程调用：升级完只写 Console，不弹结果小窗，
        /// 免得和安装完成的提示窗叠在一起。
        /// </summary>
        public static void UpgradeQuietly() { UpgradeMaterialsToURP(report: false); }

        static void UpgradeMaterialsToURP(bool report = true)
        {
            if (!CheckURPReady()) return;

            // 优先只看规范目录；没有的话（比如素材被直接拖到了 Assets 根），
            // 询问后再退化为全工程扫描，免得白跑一趟。
            string[] roots;
            if (AssetDatabase.IsValidFolder(DestRoot))
            {
                roots = new[] { DestRoot };
            }
            else
            {
                int total = AssetDatabase.FindAssets("t:Material", new[] { "Assets" }).Length;
                if (!EditorUtility.DisplayDialog("没找到规范目录",
                        "工程里没有 " + DestRoot + "。\n素材可能被直接拖进了 Assets 根目录。\n\n" +
                        "是否扫描整个 Assets 下的 " + total + " 个材质，把其中的 Standard 材质转成 URP？",
                        "扫描并转换", "取消"))
                    return;
                roots = new[] { "Assets" };
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            string[] guids = AssetDatabase.FindAssets("t:Material", roots);
            var list = guids.Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                            .Where(m => m != null).ToArray();

            int ok = 0, skip = 0;
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("升级材质到 URP");

            try
            {
                for (int i = 0; i < list.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("升级材质到 URP", list[i].name + "（" + (i + 1) + "/" + list.Length + "）",
                        (float)i / Mathf.Max(1, list.Length));
                    if (ConvertMaterial(list[i], urpLit, out string why)) ok++;
                    else { skip++; Debug.Log(LogTag + "跳过 " + list[i].name + "：" + why); }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }

            ReportUpgrade(ok, skip, report);
        }

        static void ReportUpgrade(int ok, int skip, bool showWindow = true)
        {
            if (showWindow) ReportWindow.Show(ok, skip);
            if (ok > 0)
                Debug.Log(LogTag + $"材质升级完成：{ok} 个已转为 URP/Lit，{skip} 个跳过（已是 URP 或非 Standard）。");
            else
                Debug.Log(LogTag + $"没有需要转换的材质（跳过 {skip} 个）。");
        }

        /// <summary>
        /// 把单个 Standard 材质搬到 URP/Lit，按 PBR 通道搬运全部贴图与参数。
        /// 返回 true 表示确实做了转换。
        /// </summary>
        static bool ConvertMaterial(Material m, Shader urpLit, out string reason)
        {
            reason = null;

            if (m == null) { reason = "材质为空"; return false; }
            if (m.shader == urpLit) { reason = "已经是 URP Lit"; return false; }

            string shaderName = m.shader != null ? m.shader.name : "(缺失)";
            // 只处理 Standard（含 Specular setup 变体），其余一律不动
            if (shaderName.StartsWith("Standard") == false) { reason = "不是 Standard 材质（" + shaderName + "）"; return false; }

            // ---------- 1. 先把内置管线的数据读出来（切 shader 后就读不到了） ----------
            Texture baseMap = null;
            Vector2 baseScale = Vector2.one, baseOffset = Vector2.zero;
            string baseProp = null;
            if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) baseProp = "_MainTex";
            else if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) baseProp = "_BaseMap";
            if (baseProp != null)
            {
                baseMap = m.GetTexture(baseProp);
                baseScale = m.GetTextureScale(baseProp);
                baseOffset = m.GetTextureOffset(baseProp);
            }

            Color baseColor = m.HasProperty("_Color") ? m.GetColor("_Color")
                            : (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);

            Texture bumpMap = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
            float bumpScale = m.HasProperty("_BumpScale") ? m.GetFloat("_BumpScale") : 1f;

            Texture metalGloss = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;
            float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            float smoothness = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness")
                             : (m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.5f);

            Texture occlusion = m.HasProperty("_OcclusionMap") ? m.GetTexture("_OcclusionMap") : null;
            float occStrength = m.HasProperty("_OcclusionStrength") ? m.GetFloat("_OcclusionStrength") : 1f;

            Texture emissionMap = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
            Color emissionColor = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;

            float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
            int mode = m.HasProperty("_Mode") ? Mathf.RoundToInt(m.GetFloat("_Mode")) : 0; // 0 不透明 1 镂空 2 淡入淡出 3 透明
            bool specularWorkflow = m.IsKeywordEnabled("_SPECULAR_SETUP");

            // ---------- 2. 换 shader ----------
            Undo.RegisterCompleteObjectUndo(m, "Convert to URP Lit");
            m.shader = urpLit;

            // ---------- 3. 回填 URP 属性 ----------
            if (baseMap != null)
            {
                m.SetTexture("_BaseMap", baseMap);
                m.SetTextureScale("_BaseMap", baseScale);
                m.SetTextureOffset("_BaseMap", baseOffset);
            }
            m.SetColor("_BaseColor", baseColor);

            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);

            if (bumpMap != null)
            {
                m.SetTexture("_BumpMap", bumpMap);
                m.SetFloat("_BumpScale", bumpScale);
            }
            if (metalGloss != null) m.SetTexture("_MetallicGlossMap", metalGloss);
            if (occlusion != null)
            {
                m.SetTexture("_OcclusionMap", occlusion);
                m.SetFloat("_OcclusionStrength", occStrength);
            }
            if (emissionMap != null) m.SetTexture("_EmissionMap", emissionMap);
            m.SetColor("_EmissionColor", emissionColor);

            // ---------- 4. 渲染状态（表面类型 / 混合 / 深度写入 / 剔除） ----------
            bool transparent = mode >= 2;
            m.SetFloat("_Surface", transparent ? 1f : 0f);
            m.SetFloat("_Blend", 0f);                       // 0 = Alpha
            m.SetFloat("_AlphaClip", mode == 1 ? 1f : 0f);
            m.SetFloat("_SrcBlend", transparent ? 5f : 1f); // SrcAlpha / One
            m.SetFloat("_DstBlend", transparent ? 10f : 0f); // OneMinusSrcAlpha / Zero
            m.SetFloat("_ZWrite", transparent ? 0f : 1f);
            m.SetFloat("_Cull", 2f);                        // Back
            m.SetFloat("_WorkflowMode", specularWorkflow ? 0f : 1f); // 0 Specular, 1 Metallic
            m.SetFloat("_ReceiveShadows", 1f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_Cutoff", cutoff);

            if (transparent) m.renderQueue = 3000;
            else if (mode == 1) { m.renderQueue = 2450; }
            else m.renderQueue = -1;

            // ---------- 5. 关键字（URP 靠这些开关决定用哪张贴图） ----------
            SetKeyword(m, "_NORMALMAP", bumpMap != null);
            SetKeyword(m, "_METALLICSPECGLOSSMAP", metalGloss != null);
            SetKeyword(m, "_SPECULAR_SETUP", specularWorkflow);
            SetKeyword(m, "_OCCLUSIONMAP", occlusion != null);
            SetKeyword(m, "_EMISSION", emissionMap != null || emissionColor.maxColorComponent > 0.001f);
            SetKeyword(m, "_ALPHATEST_ON", mode == 1);
            SetKeyword(m, "_SURFACE_TYPE_TRANSPARENT", transparent);
            SetKeyword(m, "_ALPHAPREMULTIPLY_ON", false);

            if (emissionMap != null || emissionColor.maxColorComponent > 0.001f)
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            EditorUtility.SetDirty(m);
            return true;
        }

        static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword);
            else m.DisableKeyword(keyword);
        }

        // ----------------------------- 路径解析 -----------------------------

        static bool IsValidSource(string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return false;
            return PackNames.All(p => Directory.Exists(Path.Combine(root, p)));
        }

        static string ResolveSource(bool interactive)
        {
            // 1) 上次记住的路径
            string remembered = EditorPrefs.GetString(PrefsSourceKey, "");
            if (IsValidSource(remembered)) return remembered;

            // 2) 桌面上的归档文件夹
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string guess = Path.Combine(desktop, DesktopFolderName);
            if (IsValidSource(guess)) { EditorPrefs.SetString(PrefsSourceKey, guess); return guess; }

            // 3) 用户直接把两个素材目录丢在桌面
            if (IsValidSource(desktop)) { EditorPrefs.SetString(PrefsSourceKey, desktop); return desktop; }

            if (!interactive)
            {
                Debug.LogWarning(LogTag + "没找到素材源，请在菜单里手动指定一次。");
                return null;
            }

            string picked = EditorUtility.OpenFolderPanel("选择素材源文件夹（包含两个素材包目录）", desktop, "");
            if (string.IsNullOrEmpty(picked)) return null;
            if (!IsValidSource(picked))
            {
                EditorUtility.DisplayDialog("路径不对",
                    "这个文件夹里没有找到：\n  · " + string.Join("\n  · ", PackNames) +
                    "\n\n请选择包含这两者的上一级文件夹。", "好");
                return null;
            }
            EditorPrefs.SetString(PrefsSourceKey, picked);
            return picked;
        }

        // ----------------------------- 目录整理 -----------------------------

        static void EnsureAssetFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string[] parts = folder.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        /// <summary>把误拖到 Assets 根目录的素材包文件夹整体挪到规范目录。</summary>
        static int MovePacksIntoDestRoot()
        {
            EnsureAssetFolder(DestRoot);
            int moved = 0;

            foreach (string pack in PackNames)
            {
                string from = "Assets/" + pack;
                if (!AssetDatabase.IsValidFolder(from)) continue;

                string to = DestRoot + "/" + pack;
                if (AssetDatabase.IsValidFolder(to))
                {
                    Debug.LogWarning(LogTag + "规范目录里已存在同名文件夹，跳过：" + to);
                    continue;
                }

                string err = AssetDatabase.MoveAsset(from, to);
                if (string.IsNullOrEmpty(err))
                {
                    moved++;
                    Debug.Log(LogTag + "已移动：" + from + " → " + to);
                }
                else
                {
                    Debug.LogError(LogTag + "移动失败（" + from + "）：" + err);
                }
            }

            AssetDatabase.Refresh();
            return moved;
        }

        static string StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) { h ^= c; h *= 16777619; }
                return h.ToString("X8");
            }
        }

        // ----------------------------- 首次加载引导 -----------------------------

        /// <summary>
        /// 脚本装进工程后，编译完成时自动问一句要不要干活。
        /// 每个工程只弹一次，避免每次打开工程都被打扰。
        /// </summary>
        [InitializeOnLoad]
        static class AutoBootstrapper
        {
            static AutoBootstrapper()
            {
                EditorApplication.delayCall += Tick;
            }

            static void Tick()
            {
                if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;

                string key = "RPGCoreToolkit.AutoRun." + StableHash(Application.dataPath);
                if (EditorPrefs.GetBool(key, false)) return;
                EditorPrefs.SetBool(key, true);

                // 已经放在规范目录里 → 什么都不用做
                if (AssetDatabase.IsValidFolder(DestRoot)) return;

                bool loose = PackNames.Any(p => AssetDatabase.IsValidFolder("Assets/" + p));
                string src = ResolveSource(false);
                bool urp = IsUniversal(CurrentPipeline());

                if (loose)
                {
                    string found = string.Join("、", PackNames.Where(p => AssetDatabase.IsValidFolder("Assets/" + p)));

                    if (urp)
                    {
                        int c = EditorUtility.DisplayDialogComplex("检测到 RPG 素材已在工程里",
                            "素材现在散落在 Assets 根目录：\n" + found +
                            "\n\n要不要自动整理到 " + DestRoot + " 并升级材质？",
                            "整理并升级", "只升级材质", "以后再说");

                        if (c == 0) { MovePacksIntoDestRoot(); UpgradeMaterialsToURP(); }
                        else if (c == 1) { UpgradeMaterialsToURP(); }
                    }
                    else
                    {
                        bool go = EditorUtility.DisplayDialog("检测到 RPG 素材已在工程里",
                            "素材现在散落在 Assets 根目录：\n" + found +
                            "\n\n注意：当前工程是内置渲染管线（Built-in），Standard 材质本身就是 PBR，" +
                            "不需要升级，模型直接显示就是正常颜色。\n\n" +
                            "要不要把素材整理到规范目录 " + DestRoot + "？",
                            "整理", "以后再说");

                        if (go) MovePacksIntoDestRoot();
                    }
                }
                else if (!string.IsNullOrEmpty(src))
                {
                    if (EditorUtility.DisplayDialog("RPG 素材工具已就绪",
                            "检测到桌面上的两个素材包。\n\n现在一键导入" + (urp ? "并升级材质" : "") + "吗？",
                            "立即执行", "以后再说"))
                    {
                        if (urp) ImportAndUpgrade();
                        else
                        {
                            ImportAssets();
                            Debug.Log(LogTag + "当前是内置管线，已跳过材质升级（Standard 本身就是 PBR）。");
                        }
                    }
                }
            }
        }

        // ----------------------------- 结果面板 -----------------------------

        /// <summary>升级完成后弹的小窗口，把结果和建议一次说清楚</summary>
        class ReportWindow : EditorWindow
        {
            int ok, skip;

            public static void Show(int ok, int skip)
            {
                var w = GetWindow<ReportWindow>(true, "材质升级结果", true);
                w.ok = ok; w.skip = skip;
                w.minSize = new Vector2(420, 230);
                w.maxSize = new Vector2(420, 230);
                w.Show();
            }

            void OnGUI()
            {
                EditorGUILayout.Space(8);
                var style = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
                EditorGUILayout.LabelField("材质已按 PBR 通道升级到 URP/Lit", style);
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField($"转换成功：{ok} 个", EditorStyles.label);
                EditorGUILayout.LabelField($"跳过：{skip} 个（已是 URP 或非 Standard）", EditorStyles.label);
                EditorGUILayout.Space(8);
                EditorGUILayout.HelpBox(
                    "Albedo → _BaseMap，Normal → _BumpMap（_NORMALMAP），" +
                    "Metallic/Smoothness → _MetallicGlossMap（_METALLICSPECGLOSSMAP），" +
                    "AO / Emission 也一并搬运。\n\n" +
                    "若个别模型仍发粉，多半是该模型引用了工程外的材质，重新指定一下即可。",
                    MessageType.Info);
                EditorGUILayout.Space(6);
                if (GUILayout.Button("打开素材目录"))
                    Selection.activeObject = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(DestRoot);
                if (GUILayout.Button("关闭")) Close();
            }
        }
    }
}
