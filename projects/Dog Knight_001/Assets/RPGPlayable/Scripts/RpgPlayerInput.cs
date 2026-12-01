using UnityEngine;

namespace RpgCore
{
    /// <summary>
    /// 玩家输入：WASD 移动、Shift 跑、空格跳、左键/J 攻击、右键/K 防御、Esc 解锁鼠标。
    /// 只挂这一个组件就能玩：它会自动补齐 RpgCharacter 与 CharacterController。
    /// </summary>
    [AddComponentMenu("RPG Core/Rpg Player Input")]
    [RequireComponent(typeof(RpgCharacter))]
    [DisallowMultipleComponent]
    public class RpgPlayerInput : MonoBehaviour
    {
        [Header("视角")]
        public float mouseSensitivity = 2.4f;
        public bool lockCursorOnPlay = true;

        RpgCharacter character;
        Transform cam;
        bool autoLocked;

        public RpgCharacter Character { get { return character; } }

        void Awake()
        {
            character = GetComponent<RpgCharacter>();
            character.team = 0;

            if (lockCursorOnPlay)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                autoLocked = true;
            }
        }

        void OnDisable()
        {
            if (autoLocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                autoLocked = false;
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
                autoLocked = !locked;
            }

            if (!character.IsAlive)
            {
                character.SetMove(Vector3.zero, false);
                return;
            }

            if (cam == null && Camera.main != null) cam = Camera.main.transform;

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");

            Vector3 forward = cam != null ? cam.forward : Vector3.forward;
            Vector3 right = cam != null ? cam.right : Vector3.right;
            forward.y = 0f; right.y = 0f;
            forward.Normalize(); right.Normalize();

            Vector3 dir = forward * v + right * h;
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            character.SetMove(dir, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));

            if (Input.GetButtonDown("Jump")) character.Jump();

            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J)) character.Attack();
            if (Input.GetKeyDown(KeyCode.Alpha1)) character.Attack();

            character.SetDefend(Input.GetMouseButton(1) || Input.GetKey(KeyCode.K));

            if (Input.GetKeyDown(KeyCode.R))
            {
                if (!character.IsAlive) character.Revive();
            }
        }
    }
}
