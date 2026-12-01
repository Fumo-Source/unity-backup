// ============================================================================
//  UrpOneClickSetup.cs
//  3D RPG 核心教程 · 一键安装 URP + 自动生成并指派渲染管线资产
//
//  适用：Unity 2022.3.x（URP 14.x）
//  安装：和 OneClickImportRPGAssets.cs 放在同一个 Editor 文件夹里即可
//  菜单：Tools ▸ RPG核心教程 ▸ ⑤ 一键安装 URP 并配置管线
//
//  它做四件事（全程不需要你去 Package Manager 手动点）：
//    1) 往 Packages/manifest.json 里加 com.unity.render-pipelines.universal
//       —— 2022.3 的 URP 包本身就随编辑器离线附带，不联网也能装；
//    2) 新建 Assets/Settings/RPG_URP_Renderer.asset（克隆官方模板，
//       PostProcessData、内置 Shader 引用都是现成的，不用手工填）；
//    3) 新建 Assets/Settings/RPG_URP_Asset.asset 并挂上上面的 Renderer；
//    4) 把它指派给 GraphicsSettings 的默认管线 + 每一个 Quality Level，
//       再补齐 URP Global Settings，最后自动跑一遍素材材质升级（PBR 通道保留）。
//
//  为什么用反射：包还没装的时候，工程里根本没有 URP 的程序集，
//  直接写 using UnityEngine.Rendering.Universal 会编译不过，
//  结果就是「装包的脚本自己被编译错误卡死」，鸡生蛋问题。
//  所以这里所有对 URP 类型的访问都走名字查找，装完包立刻就能用。
// ============================================================================

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RPGCoreToolkit
{
    public static class UrpOneClickSetup
    {
        // ----------------------------- 可改配置 -----------------------------
        const string MenuRoot = "Tools/RPG核心教程/";
        const string LogTag = "[RPG工具] ";

        const string UrpPackageId = "com.unity.render-pipelines.universal";
        const string UrpVersion = "14.0.12";          // 与本机 2022.3.62f1c1 内置版本一致
        const string UrpPackagePath = "Packages/" + UrpPackageId;

        const string SettingsFolder = "Assets/Settings";
        const string RendererAssetPath = "Assets/Settings/RPG_URP_Renderer.asset";
        const string PipelineAssetPath = "Assets/Settings/RPG_URP_Asset.asset";
        const string ManifestPath = "Packages/manifest.json";

        const string UrpAssetTypeName = "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset";
        const string UrpRendererDataTypeName = "UnityEngine.Rendering.Universal.UniversalRendererData";
        const string UrpGlobalSettingsTypeName = "UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings";

        const string StageKeyPrefix = "RPGCoreToolkit.UrpStage.";

        // 0 = 空闲；1 = 已写 manifest，等包导入完成
        const int StageIdle = 0;
        const int StageWaitPackage = 1;

        // 等待包导入的上限（秒）。第一次装 URP 要导入上百兆 Shader，给足时间
        const double WaitTimeout = 900.0;

        // ----------------------------- 菜单入口 -----------------------------

        [MenuItem(MenuRoot + "⑤ 一键安装 URP 并配置管线", false, 4)]
        public static void InstallMenu()
        {
            // 1) 已经是 URP 了，别重复折腾
            RenderPipelineAsset current = CurrentPipeline();
            if (current != null && IsUniversal(current))
            {
                EditorUtility.DisplayDialog("已经是 URP 了",
                    "当前管线：" + current.GetType().Name + "\n路径：" + AssetDatabase.GetAssetPath(current) +
                    "\n\n不需要再安装。如果要重新生成管线资产，删除 " + SettingsFolder + " 下的两个 RPG_URP 文件后再点本菜单。",
                    "好");
                return;
            }

            // 2) 装的是 HDRP 或其他 SRP，别混装
            if (current != null && !IsUniversal(current))
            {
                EditorUtility.DisplayDialog("当前是别的渲染管线",
                    "检测到：" + current.GetType().Name + "\n\n" +
                    "一个工程只能有一个 SRP。要装 URP，请先把 Graphics 设置里的管线清空，" +
                    "或者干脆新建一个 3D (URP) 工程。", "明白了");
                return;
            }

            // 3) 包已经在了（比如上次装到一半），直接补管线资产
            bool packageReady = FindType(UrpAssetTypeName) != null;
            if (packageReady)
            {
                if (!EditorUtility.DisplayDialog("URP 包已就绪",
                        "URP 包已经装好了，但没有被指派为当前管线。\n\n现在生成管线资产并指派吗？" +
                        "\n（会顺带把素材材质升级到 URP/Lit）", "生成并指派", "取消"))
                    return;
                CompleteSetup();
                return;
            }

            // 4) 正常安装流程，先把风险说清楚
            if (!EditorUtility.DisplayDialog("安装 URP 到当前工程",
                    "将做以下改动：\n\n" +
                    "· 修改 Packages/manifest.json（自动备份为 manifest.json.rpgbak）\n" +
                    "· 新建 Assets/Settings 下的管线资产\n" +
                    "· 修改 Project Settings ▸ Graphics 的默认渲染管线\n" +
                    "· 首次导入 URP 需要 1~5 分钟，期间编辑器会卡住并自动重载\n\n" +
                    "切换后，工程里原有的 Standard 材质会变成粉红色，" +
                    "直到执行材质升级（脚本会自动帮你跑）。\n\n" +
                    "建议：现在工程还没做东西就直接装；已有进度就先备份工程。",
                    "开始安装", "取消"))
                return;

            string msg;
            if (!AddPackageToManifest(out msg))
            {
                EditorUtility.DisplayDialog("写 manifest 失败", msg ?? "未知原因", "好");
                return;
            }

            SetStage(StageWaitPackage);
            Debug.Log(LogTag + "已把 URP 写入 manifest.json，等待包导入…" + msg);
            EditorUtility.DisplayDialog("已开始安装",
                "URP 已写入 manifest.json。\n\n" +
                "Unity 现在会自动下载/导入包（本机已附带，通常不需要真的下载），" +
                "导入完成后会自动生成管线资产、指派管线、并升级素材材质。\n\n" +
                "期间请不要关闭编辑器。装完会弹出结果窗口。", "好");

            // 触发 Unity 重新解析包：先主动请求一次，再刷新资源库。
            // 两条路都留着——Unity 自己也会监听 manifest.json 的变化。
            RequestPackageResolve();
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// 调 UnityEditor.PackageManager.Client.Resolve()，让包管理器立刻重新解析 manifest。
        /// 走反射是因为这个方法在个别版本上签名会变，找不到就安静跳过，不拖累编译。
        /// </summary>
        static void RequestPackageResolve()
        {
            Type clientType = FindType("UnityEditor.PackageManager.Client");
            if (clientType == null) return;

            MethodInfo resolve = clientType.GetMethod(
                "Resolve", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            if (resolve == null) return;

            try
            {
                resolve.Invoke(null, null);
                Debug.Log(LogTag + "已请求 Unity 重新解析包。");
            }
            catch (Exception e)
            {
                Debug.Log(LogTag + "主动解析请求没成功，交给 Unity 自己检测 manifest 变化：" + e.Message);
            }
        }

        [MenuItem(MenuRoot + "⑤· 取消进行中的 URP 安装", false, 24)]
        public static void CancelPending()
        {
            if (Stage == StageIdle)
            {
                EditorUtility.DisplayDialog("没有进行中的安装", "当前没有等待中的 URP 安装流程。", "好");
                return;
            }
            SetStage(StageIdle);
            EditorApplication.update -= Poll;
            Debug.Log(LogTag + "已取消 URP 安装流程（manifest 中的包声明保留，可从 Package Manager 移除）。");
            EditorUtility.DisplayDialog("已取消",
                "流程已停止。\n\n注意：manifest.json 里的 URP 声明没有回滚，" +
                "如果想撤销，把 Packages/manifest.json.rpgbak 覆盖回去即可。", "好");
        }

        // ----------------------------- 写 manifest -----------------------------

        static bool AddPackageToManifest(out string message)
        {
            message = null;

            if (!File.Exists(ManifestPath))
            {
                message = "找不到 " + ManifestPath + "，请确认脚本是在 Unity 工程里运行的。";
                return false;
            }

            string json;
            try { json = File.ReadAllText(ManifestPath, Encoding.UTF8); }
            catch (Exception e)
            {
                message = "读取 manifest 失败：" + e.Message;
                return false;
            }

            if (json.IndexOf("\"" + UrpPackageId + "\"", StringComparison.Ordinal) >= 0)
            {
                message = "（manifest 里已经有 URP，跳过写入）";
                return true;
            }

            // 备份一次，后续可手工回滚
            string bak = ManifestPath + ".rpgbak";
            try
            {
                if (!File.Exists(bak)) File.Copy(ManifestPath, bak, false);
            }
            catch (Exception e)
            {
                message = "备份 manifest 失败：" + e.Message;
                return false;
            }

            int depIdx = json.IndexOf("\"dependencies\"", StringComparison.Ordinal);
            if (depIdx < 0)
            {
                message = "manifest 结构异常：找不到 dependencies 节点。";
                return false;
            }

            int brace = json.IndexOf('{', depIdx);
            if (brace < 0)
            {
                message = "manifest 结构异常：dependencies 后面没有 {。";
                return false;
            }

            // 花括号后直插一行，保持缩进与结尾逗号合法
            string line = "\n    \"" + UrpPackageId + "\": \"" + UrpVersion + "\",";
            json = json.Insert(brace + 1, line);

            try
            {
                // 不写 BOM，Unity 读 manifest 时对 BOM 敏感
                File.WriteAllText(ManifestPath, json, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                message = "写入 manifest 失败：" + e.Message;
                return false;
            }

            message = "（已写入 " + UrpPackageId + "@" + UrpVersion + "）";
            return true;
        }

        // ----------------------------- 等待包导入 -----------------------------

        /// <summary>
        /// 脚本编译完成（含每次域重载）都会进来。有未完成的流程就接着跑，
        /// 所以即使装包过程中 Unity 反复重载，也不会半途而废。
        /// </summary>
        [InitializeOnLoad]
        static class ResumeAfterReload
        {
            static ResumeAfterReload()
            {
                if (Stage == StageIdle) return;
                EditorApplication.delayCall += () =>
                {
                    if (Stage == StageIdle) return;
                    BeginPoll();
                };
            }
        }

        static double _deadline;

        static void BeginPoll()
        {
            _deadline = EditorApplication.timeSinceStartup + WaitTimeout;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            Debug.Log(LogTag + "等待 URP 包导入完成…（导入结束后会自动继续）");
        }

        static void Poll()
        {
            if (Stage == StageIdle) { EditorApplication.update -= Poll; return; }

            // 正在导入/编译，先让路，并把超时往后推
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                _deadline = EditorApplication.timeSinceStartup + WaitTimeout;
                return;
            }

            if (FindType(UrpAssetTypeName) == null)
            {
                if (EditorApplication.timeSinceStartup > _deadline)
                {
                    EditorApplication.update -= Poll;
                    SetStage(StageIdle);
                    EditorUtility.DisplayDialog("URP 包没有装上",
                        "等了 " + (int)(WaitTimeout / 60) + " 分钟，仍然找不到 URP 的程序集。\n\n" +
                        "请打开 Window ▸ Package Manager，确认 Universal RP 的状态：\n" +
                        "· 如果显示正在下载或报错 → 多半是网络问题，挂个能连 Unity 服务的网络再试；\n" +
                        "· 如果列表里根本没有 → 点左上角 + ▸ Add package by name，输入 " +
                        UrpPackageId + " 手动装一次。\n\n" +
                        "装好后再点一次「⑤ 一键安装 URP 并配置管线」，会直接进入生成资产这一步。",
                        "好");
                }
                return;
            }

            EditorApplication.update -= Poll;
            CompleteSetup();
        }

        // ----------------------------- 生成并指派管线资产 -----------------------------

        static void CompleteSetup()
        {
            try
            {
                EditorUtility.DisplayProgressBar("配置 URP", "创建渲染管线资产…", 0.2f);

                Type dataType = FindType(UrpRendererDataTypeName);
                Type assetType = FindType(UrpAssetTypeName);
                if (dataType == null || assetType == null)
                {
                    EditorUtility.ClearProgressBar();
                    EditorUtility.DisplayDialog("URP 类型找不到",
                        "包已经在了，但读不到 " + UrpAssetTypeName + "。\n" +
                        "这通常意味着 URP 包版本与当前编辑器不匹配，请在 Package Manager 里检查 Universal RP 的版本。", "好");
                    return;
                }

                EnsureFolder(SettingsFolder);

                // 1) Renderer：直接克隆包内官方模板，PostProcessData 和内置 Shader 引用都是现成的
                ScriptableObject template = AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                    UrpPackagePath + "/Runtime/Data/UniversalRendererData.asset");

                ScriptableObject freshRenderer = template != null
                    ? UnityEngine.Object.Instantiate(template)
                    : ScriptableObject.CreateInstance(dataType);
                freshRenderer.name = "RPG_URP_Renderer";

                ScriptableObject rendererAsset = SaveOrReplace(freshRenderer, RendererAssetPath);

                EditorUtility.DisplayProgressBar("配置 URP", "创建管线资产…", 0.5f);

                // 2) Pipeline Asset：调官方 Create(rendererData)，它内部会补齐编辑器资源与默认参数
                MethodInfo create = assetType
                    .GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "Create" && m.GetParameters().Length == 1);

                if (create == null)
                {
                    EditorUtility.ClearProgressBar();
                    EditorUtility.DisplayDialog("URP API 不匹配",
                        "找不到 UniversalRenderPipelineAsset.Create(ScriptableRendererData)。\n" +
                        "当前 URP 版本（可能不是 14.x）与脚本预期不一致，请把 URP 版本号发我。", "好");
                    return;
                }

                object pipelineObj = create.Invoke(null, new object[] { rendererAsset });
                ScriptableObject freshPipeline = pipelineObj as ScriptableObject;
                if (freshPipeline == null)
                {
                    EditorUtility.ClearProgressBar();
                    EditorUtility.DisplayDialog("创建管线资产失败",
                        "UniversalRenderPipelineAsset.Create 返回了空值。\n请在 Package Manager 里重装 Universal RP 后重试。", "好");
                    return;
                }
                freshPipeline.name = "RPG_URP_Asset";
                ScriptableObject pipelineAsset = SaveOrReplace(freshPipeline, PipelineAssetPath);
                AssetDatabase.SaveAssets();

                EditorUtility.DisplayProgressBar("配置 URP", "补齐全局设置…", 0.7f);

                // 3) Global Settings：URP 14 需要它，否则 Console 会一直提示缺失
                EnsureGlobalSettings();

                // 4) 指派管线：只设 Graphics 的默认管线
                //    官方 URP 模板就是这么做的：各 Quality 档的 customRenderPipeline 留空，
                //    自动继承默认管线。逐档强行指派反而会让以后换管线时漏掉某一档。
                var rp = pipelineAsset as RenderPipelineAsset;
                GraphicsSettings.defaultRenderPipeline = rp;

                EditorUtility.ClearProgressBar();
                SetStage(StageIdle);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log(LogTag + "URP 已安装并指派：" + PipelineAssetPath);

                // 5) 管线切换后，等几帧让渲染管线真正生效，再升级材质
                _upgradeRetry = 0;
                EditorApplication.delayCall += TryUpgradeMaterials;
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                SetStage(StageIdle);
                Debug.LogException(e);
                EditorUtility.DisplayDialog("配置 URP 时出错",
                    e.GetType().Name + "：" + e.Message + "\n\n详情见 Console。", "好");
            }
        }

        static int _upgradeRetry;

        /// <summary>
        /// 刚指派完管线时，GraphicsSettings.currentRenderPipeline 可能要等一两帧才刷新。
        /// 这里等它真的变成 URP 再升级材质，避免误弹「当前是内置管线」。
        /// </summary>
        static void TryUpgradeMaterials()
        {
            if (IsUniversal(CurrentPipeline()))
            {
                _upgradeRetry = 0;
                OneClickImportRPGAssets.UpgradeQuietly();
                DoneWindow.ShowWindow();
                return;
            }

            if (_upgradeRetry++ < 30)
            {
                EditorApplication.delayCall += TryUpgradeMaterials;
                return;
            }

            _upgradeRetry = 0;
            Debug.LogWarning(LogTag + "管线尚未生效，已跳过自动升级材质。" +
                             "待场景正常显示后，执行「② 一键升级材质到 URP（PBR 保留贴图）」。");
            DoneWindow.ShowWindow();
        }

        static void EnsureGlobalSettings()
        {
            Type gsType = FindType(UrpGlobalSettingsTypeName);
            if (gsType == null) return;

            // UniversalRenderPipelineGlobalSettings.Ensure(string folderPath, bool canCreateNewAsset)
            MethodInfo ensure = gsType
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "Ensure" && m.GetParameters().Length == 2);

            if (ensure == null) return;

            try { ensure.Invoke(null, new object[] { "Settings", true }); }
            catch (Exception e) { Debug.LogWarning(LogTag + "创建 URP 全局设置时跳过：" + e.Message); }
        }

        /// <summary>
        /// 资产已存在时用 CopySerialized 覆盖内容而不是删了重建，
        /// 这样 GUID 不变，已经引用它的场景 / prefab 不会断掉。
        /// </summary>
        static ScriptableObject SaveOrReplace(ScriptableObject fresh, string path)
        {
            ScriptableObject existing = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }

            EditorUtility.CopySerialized(fresh, existing);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();

            // fresh 没有被任何地方引用，清掉避免内存里留垃圾对象
            if (!ReferenceEquals(fresh, existing)) UnityEngine.Object.DestroyImmediate(fresh);
            return existing;
        }

        // ----------------------------- 小工具 -----------------------------

        static int Stage
        {
            get { return EditorPrefs.GetInt(StageKeyPrefix + ProjectHash, StageIdle); }
        }

        static void SetStage(int stage)
        {
            EditorPrefs.SetInt(StageKeyPrefix + ProjectHash, stage);
        }

        static string ProjectHash
        {
            get
            {
                unchecked
                {
                    uint h = 2166136261;
                    foreach (char c in Application.dataPath) { h ^= c; h *= 16777619; }
                    return h.ToString("X8");
                }
            }
        }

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

        static Type FindType(string fullName)
        {
            Type t = Type.GetType(fullName);
            if (t != null) return t;

            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm == null) continue;
                try
                {
                    t = asm.GetType(fullName, false);
                }
                catch { t = null; }
                if (t != null) return t;
            }
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path) ?? "Assets";
            parent = parent.Replace('\\', '/');
            string leaf = Path.GetFileName(path);

            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        // ----------------------------- 结果窗口 -----------------------------

        public class DoneWindow : EditorWindow
        {
            public static void ShowWindow()
            {
                var w = GetWindow<DoneWindow>(false, "URP 已就绪", true);
                w.minSize = new Vector2(460, 300);
                w.maxSize = new Vector2(460, 300);
                w.Show();
            }

            void OnGUI()
            {
                EditorGUILayout.Space(8);
                var bold = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
                EditorGUILayout.LabelField("渲染管线已切换为 URP", bold);
                EditorGUILayout.Space(4);

                EditorGUILayout.LabelField("管线资产", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField(PipelineAssetPath, EditorStyles.label);
                EditorGUILayout.LabelField("渲染器", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField(RendererAssetPath, EditorStyles.label);

                EditorGUILayout.Space(8);
                RenderPipelineAsset rp = CurrentPipeline();
                EditorGUILayout.LabelField("当前生效管线", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField(rp != null ? rp.GetType().Name : "（未指派，请检查 Graphics 设置）",
                    EditorStyles.label);

                EditorGUILayout.Space(8);
                EditorGUILayout.HelpBox(
                    "接下来：\n" +
                    "1. 场景视图如果还是灰的，随便点一下 Hierarchy 里的物体刷新一下；\n" +
                    "2. 顶部菜单 Window ▸ Rendering ▸ Render Pipeline Converter，" +
                    "可以把模板示例场景里的 Standard 材质也一并转成 URP；\n" +
                    "3. 后处理（Bloom / Vignette）走 Volume：新建 Global Volume，" +
                    "Add Override ▸ Post-processing ▸ Bloom。",
                    MessageType.Info);

                EditorGUILayout.Space(6);
                if (GUILayout.Button("打开 Settings 文件夹"))
                    Selection.activeObject = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(PipelineAssetPath);
                if (GUILayout.Button("关闭")) Close();
            }
        }
    }
}
