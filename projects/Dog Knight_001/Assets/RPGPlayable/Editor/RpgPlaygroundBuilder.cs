using System.IO;
using RpgCore;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RpgCore.EditorTools
{
    /// <summary>
    /// 类 UE 的一键流程：
    ///   ⑧ 把模型变成"拖进场景就能跑"的角色预制体（玩家 / 敌人）
    ///   ⑨ 直接生成一个可玩场景（地面 + 灯光 + 玩家 + 3 个敌人 + 相机 + HUD）
    ///   ⑩ 把任意选中的模型 / 预制体转成可玩角色
    /// </summary>
    public static class RpgPlaygroundBuilder
    {
        const string Root = "Assets/RPGPlayable";
        const string PrefabDir = Root + "/Prefabs";
        const string MaterialDir = Root + "/Materials";
        const string SceneDir = Root + "/Scenes";
        const string PlayerPath = PrefabDir + "/DogKnight_Player.prefab";
        const string EnemyPath = PrefabDir + "/DogKnight_Enemy.prefab";
        const string ScenePath = SceneDir + "/RPG_Demo.unity";
        const string MenuRoot = "Tools/RPG核心教程/";

        const string DefaultSource =
            "Assets/ThirdParty/RPGCoreTutorial/Dog Knight PBR Polyart/Prefab/DogPBR.prefab";

        public static string SourcePath
        {
            get
            {
                string p = EditorPrefs.GetString("RpgPlayground.Source", DefaultSource);
                return string.IsNullOrEmpty(p) ? DefaultSource : p;
            }
            set { EditorPrefs.SetString("RpgPlayground.Source", value); }
        }

        // ------------------------------------------------------------------ 菜单

        [MenuItem(MenuRoot + "⑧ 生成可玩角色预制体（玩家 + 敌人）", false, 8)]
        public static void BuildCharacterPrefabs()
        {
            string src = SourcePath;
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(src);
            if (source == null)
            {
                EditorUtility.DisplayDialog("找不到源模型",
                    "没有在下面路径找到预制体：\n" + src +
                    "\n\n可以用菜单「⑩ 把选中的模型变成可玩角色」，或在 Project 里选中模型后用 ⑩。", "好");
                return;
            }

            EnsureFolder(PrefabDir);

            GameObject player = CreateCharacter(source, true, PlayerPath);
            GameObject enemy = CreateCharacter(source, false, EnemyPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (player != null) Selection.activeObject = player;
            Info("可玩角色已生成",
                "已生成两个预制体：\n" +
                "· " + PlayerPath + "（玩家，挂 RpgPlayerInput）\n" +
                "· " + EnemyPath + "（敌人，挂 RpgEnemyAI）\n\n" +
                "用法：直接拖进场景，按 Play 就能动。", "好");
        }

        [MenuItem(MenuRoot + "⑨ 一键生成可玩场景", false, 9)]
        public static void BuildDemoScene()
        {
            if (!Application.isBatchMode)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath) == null)
            {
                string src = SourcePath;
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(src);
                if (source == null)
                {
                    EditorUtility.DisplayDialog("先要生成预制体",
                        "没找到 " + PlayerPath + "。\n请先执行「⑧ 生成可玩角色预制体」。", "好");
                    return;
                }
                EnsureFolder(PrefabDir);
                CreateCharacter(source, true, PlayerPath);
                CreateCharacter(source, false, EnemyPath);
                AssetDatabase.SaveAssets();
            }

            EnsureFolder(SceneDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f);

            GameObject lightGO = new GameObject("Directional Light");
            Light light = lightGO.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightGO.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            Renderer gr = ground.GetComponent<Renderer>();
            if (gr != null) gr.sharedMaterial = CreateLitMaterial("Ground_Mat", new Color(0.40f, 0.45f, 0.34f));

            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPath);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(0f, 0.05f, 0f);
            player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            if (enemyPrefab != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    float ang = (i - 1) * 55f;
                    Vector3 pos = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 0f, 6.5f);
                    pos.y = 0.05f;
                    GameObject e = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
                    e.transform.position = pos;
                    e.transform.rotation = Quaternion.Euler(0f, ang + 180f, 0f);
                    e.name = "Enemy_" + (i + 1);
                }
            }

            GameObject camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            Camera cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f);
            camGO.AddComponent<AudioListener>();
            RpgCameraRig rig = camGO.AddComponent<RpgCameraRig>();
            rig.target = player.transform;
            camGO.transform.position = new Vector3(0f, 3f, -5f);

            GameObject hudGO = new GameObject("HUD");
            hudGO.AddComponent<RpgHud>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);

            Info("可玩场景已生成",
                "场景：" + ScenePath + "\n\n" +
                "里面已有：地面、方向光、玩家、3 个敌人、第三人称相机、HUD。\n" +
                "直接按 Play：WASD 移动，左键攻击，Shift 跑，空格跳。", "好");
        }

        [MenuItem(MenuRoot + "⑪ 打开演示场景", false, 11)]
        public static void OpenDemoScene()
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(ScenePath) == null)
            {
                Info("还没有演示场景", "先执行「⑨ 一键生成可玩场景」。", "好");
                return;
            }

            if (!Application.isBatchMode &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem(MenuRoot + "⑩ 把选中的模型变成可玩角色", false, 10)]
        public static void ConvertSelection()
        {
            Object sel = Selection.activeObject;
            string path = sel != null ? AssetDatabase.GetAssetPath(sel) : null;
            if (string.IsNullOrEmpty(path))
            {
                EditorUtility.DisplayDialog("先选中一个模型",
                    "在 Project 面板里选中一个模型（.fbx）或预制体，再执行这条菜单。", "好");
                return;
            }

            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null)
            {
                EditorUtility.DisplayDialog("选中的不是模型",
                    "选中的对象不是 GameObject：\n" + path, "好");
                return;
            }

            SourcePath = path;
            EnsureFolder(PrefabDir);

            string name = Path.GetFileNameWithoutExtension(path);
            string playerPath = PrefabDir + "/" + name + "_Player.prefab";
            string enemyPath = PrefabDir + "/" + name + "_Enemy.prefab";

            CreateCharacter(source, true, playerPath);
            CreateCharacter(source, false, enemyPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(playerPath);
            Info("转换完成",
                "已生成：\n· " + playerPath + "\n· " + enemyPath +
                "\n\n拖进场景按 Play 即可；也可以再用「⑨」生成整套演示场景（会用 Dog 这套预制体）。", "好");
        }

        // ------------------------------------------------------------------ 内部

        static GameObject CreateCharacter(GameObject source, bool isPlayer, string path)
        {
            GameObject temp = (GameObject)Object.Instantiate(source);
            temp.name = Path.GetFileNameWithoutExtension(path);
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;

            // 让预制体根节点的缩放保持 1，避免继承模型的奇怪缩放
            temp.transform.localScale = Vector3.one;

            CharacterController cc = temp.GetComponent<CharacterController>();
            if (cc == null) cc = temp.AddComponent<CharacterController>();
            FitController(cc, temp);

            RpgCharacter ch = temp.GetComponent<RpgCharacter>();
            if (ch == null) ch = temp.AddComponent<RpgCharacter>();
            ch.team = isPlayer ? 0 : 1;
            ch.maxHealth = isPlayer ? 120 : 55;
            ch.attackDamage = isPlayer ? 20 : 11;
            ch.autoFixMaterials = true;

            if (isPlayer)
            {
                try { temp.tag = "Player"; } catch { }
                if (temp.GetComponent<RpgPlayerInput>() == null) temp.AddComponent<RpgPlayerInput>();
                RpgEnemyAI ai = temp.GetComponent<RpgEnemyAI>();
                if (ai != null) Object.DestroyImmediate(ai, true);
            }
            else
            {
                if (temp.GetComponent<RpgEnemyAI>() == null) temp.AddComponent<RpgEnemyAI>();
                RpgPlayerInput pi = temp.GetComponent<RpgPlayerInput>();
                if (pi != null) Object.DestroyImmediate(pi, true);
            }

            bool ok;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path, out ok);
            Object.DestroyImmediate(temp);

            if (!ok)
            {
                Debug.LogError("[RPG工具] 保存预制体失败：" + path);
                return null;
            }

            Debug.Log("[RPG工具] 已生成预制体：" + path);
            return prefab;
        }

        static void FitController(CharacterController c, GameObject root)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
            {
                c.height = 1.8f; c.radius = 0.4f; c.center = new Vector3(0f, 0.9f, 0f);
            }
            else
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

                float h = Mathf.Max(0.5f, b.size.y);
                c.height = h * 0.95f;
                c.radius = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.28f, 0.15f, c.height * 0.45f);
                c.center = new Vector3(0f, b.center.y - root.transform.position.y, 0f);
            }

            c.stepOffset = Mathf.Min(0.35f, c.height * 0.3f);
            c.slopeLimit = 50f;
            c.skinWidth = Mathf.Max(0.01f, c.radius * 0.1f);
        }

        static Material CreateLitMaterial(string name, Color color)
        {
            EnsureFolder(MaterialDir);
            string path = MaterialDir + "/" + name + ".mat";

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = PickLitShader();

            if (existing != null)
            {
                if (sh != null) existing.shader = sh;
                SetColor(existing, color);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            Material m = new Material(sh != null ? sh : Shader.Find("Standard"));
            m.name = name;
            SetColor(m, color);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static Shader PickLitShader()
        {
            bool urp = GraphicsSettings.currentRenderPipeline != null;
            if (urp)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit");
                if (s != null) return s;
            }
            return Shader.Find("Standard");
        }

        static void AddSceneToBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] old = EditorBuildSettings.scenes;
            for (int i = 0; i < old.Length; i++)
                if (old[i].path == scenePath) return;

            EditorBuildSettingsScene[] next = new EditorBuildSettingsScene[old.Length + 1];
            for (int i = 0; i < old.Length; i++) next[i] = old[i];
            next[old.Length] = new EditorBuildSettingsScene(scenePath, true);
            EditorBuildSettings.scenes = next;
        }

        static void Info(string title, string message, string ok)
        {
            if (Application.isBatchMode) { Debug.Log("[RPG工具] " + title + " | " + message.Replace("\n", " ")); return; }
            EditorUtility.DisplayDialog(title, message, ok);
        }

        static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(parent)) return;
            parent = parent.Replace("\\", "/");

            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
