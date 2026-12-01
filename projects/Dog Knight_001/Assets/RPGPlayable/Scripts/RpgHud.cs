using UnityEngine;

namespace RpgCore
{
    /// <summary>
    /// 最小 HUD：用 IMGUI 绘制，不依赖 Canvas / TextMeshPro，放进任意空物体即可。
    /// 显示玩家血量、剩余敌人、按键提示；死亡时提示按 R 复活。
    /// </summary>
    [AddComponentMenu("RPG Core/Rpg Hud")]
    [DisallowMultipleComponent]
    public class RpgHud : MonoBehaviour
    {
        public KeyCode toggleHelpKey = KeyCode.F1;
        public bool showHelp = true;

        RpgCharacter player;
        int enemiesAlive;
        float nextScan;
        Texture2D white;

        void Awake()
        {
            white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
            white.hideFlags = HideFlags.HideAndDontSave;
        }

        void OnDestroy()
        {
            if (white != null) Destroy(white);
        }

        void Update()
        {
            if (player == null)
            {
                RpgPlayerInput p = FindObjectOfType<RpgPlayerInput>();
                if (p != null) player = p.GetComponent<RpgCharacter>();
            }

            if (Input.GetKeyDown(toggleHelpKey)) showHelp = !showHelp;

            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 0.3f;
                enemiesAlive = 0;
                RpgEnemyAI[] list = FindObjectsOfType<RpgEnemyAI>();
                for (int i = 0; i < list.Length; i++)
                    if (list[i] != null)
                    {
                        RpgCharacter c = list[i].GetComponent<RpgCharacter>();
                        if (c != null && c.IsAlive) enemiesAlive++;
                    }
            }
        }

        void OnGUI()
        {
            if (white == null) return;

            float w = 260f;
            float x = 20f;
            float y = 20f;

            Bar(new Rect(x, y, w, 22f), player != null ? player.Health / (float)player.MaxHealth : 0f,
                new Color(0.78f, 0.18f, 0.18f), "HP " + (player != null ? player.Health + " / " + player.MaxHealth : "--"));

            y += 28f;
            Label(new Rect(x, y, w, 20f), "剩余敌人：" + enemiesAlive);

            if (player != null && !player.IsAlive)
            {
                Rect box = new Rect(Screen.width * 0.5f - 150f, Screen.height * 0.5f - 45f, 300f, 90f);
                Fill(box, new Color(0f, 0f, 0f, 0.65f));
                Label(new Rect(box.x, box.y + 16f, box.width, 24f), "你已倒下 —— 按 R 复活");
                Label(new Rect(box.x, box.y + 46f, box.width, 24f), "Esc 解锁鼠标");
            }

            if (showHelp)
            {
                float hy = Screen.height - 118f;
                Rect bg = new Rect(20f, hy, 330f, 96f);
                Fill(bg, new Color(0f, 0f, 0f, 0.5f));
                Label(new Rect(30f, hy + 8f, 310f, 20f), "WASD 移动　Shift 奔跑　空格 跳跃");
                Label(new Rect(30f, hy + 30f, 310f, 20f), "左键 / J 攻击　右键 / K 防御");
                Label(new Rect(30f, hy + 52f, 310f, 20f), "鼠标 转视角　滚轮 远近　Esc 解锁");
                Label(new Rect(30f, hy + 74f, 310f, 20f), "R 复活　F1 收起提示");
            }
        }

        void Bar(Rect r, float value, Color color, string text)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.55f));
            Rect inner = new Rect(r.x + 2f, r.y + 2f, (r.width - 4f) * Mathf.Clamp01(value), r.height - 4f);
            Fill(inner, color);
            Label(new Rect(r.x + 8f, r.y + 1f, r.width, r.height), text);
        }

        void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void Label(Rect r, string text)
        {
            GUI.Label(r, text, GuiStyle());
        }

        GUIStyle cachedStyle;

        GUIStyle GuiStyle()
        {
            if (cachedStyle == null)
            {
                cachedStyle = new GUIStyle(GUI.skin.label);
                cachedStyle.fontSize = 15;
                cachedStyle.normal.textColor = Color.white;
                cachedStyle.alignment = TextAnchor.MiddleLeft;
                cachedStyle.clipping = TextClipping.Overflow;
            }
            cachedStyle.normal.textColor = Color.white;
            return cachedStyle;
        }
    }
}
