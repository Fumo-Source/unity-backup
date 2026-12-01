using UnityEngine;

namespace RpgCore
{
    /// <summary>
    /// 第三人称环绕相机：鼠标转视角、滚轮调远近、遇墙自动拉近。
    /// 挂到 Main Camera 上即可，目标不填会在运行时自动找玩家。
    /// </summary>
    [AddComponentMenu("RPG Core/Rpg Camera Rig")]
    [DisallowMultipleComponent]
    public class RpgCameraRig : MonoBehaviour
    {
        [Header("目标")]
        public Transform target;
        public float heightOffset = 1.6f;

        [Header("视角")]
        public float yaw = 0f;
        public float pitch = 18f;
        public float minPitch = -15f;
        public float maxPitch = 65f;
        public float mouseSensitivity = 3f;

        [Header("距离")]
        public float distance = 4.5f;
        public float minDistance = 1.8f;
        public float maxDistance = 9f;
        public float zoomSpeed = 2f;
        public float followSmooth = 12f;

        [Header("碰撞")]
        public LayerMask collisionMask = ~0;
        public float collisionRadius = 0.25f;

        RpgPlayerInput player;
        Vector3 smoothPivot;

        void Start()
        {
            if (target == null)
            {
                player = FindObjectOfType<RpgPlayerInput>();
                if (player != null) target = player.transform;
            }

            if (target != null)
            {
                RpgCharacter c = target.GetComponent<RpgCharacter>();
                if (c != null) heightOffset = Mathf.Max(heightOffset, c.Height * 0.8f);
                smoothPivot = target.position + Vector3.up * heightOffset;
            }
        }

        void LateUpdate()
        {
            if (target == null)
            {
                player = FindObjectOfType<RpgPlayerInput>();
                if (player != null) target = player.transform;
                if (target == null) return;
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
                pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
                distance = Mathf.Clamp(distance - scroll * zoomSpeed, minDistance, maxDistance);

            Vector3 pivot = target.position + Vector3.up * heightOffset;
            smoothPivot = Vector3.Lerp(smoothPivot, pivot, 1f - Mathf.Exp(-followSmooth * Time.deltaTime));

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            float useDistance = distance;

            RaycastHit hit;
            if (Physics.SphereCast(smoothPivot, collisionRadius, back, out hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != target && !hit.transform.IsChildOf(target))
                    useDistance = Mathf.Max(minDistance * 0.6f, hit.distance - 0.1f);
            }

            transform.position = smoothPivot + back * useDistance;
            transform.rotation = Quaternion.LookRotation(smoothPivot - transform.position, Vector3.up);
        }
    }
}
