using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ButtonFollowPlayer : MonoBehaviour
{
    [Header("把小鸟 Player 拖进来")]
    public Transform player;

    [Tooltip("按钮顶部与小鸟底部的间距（UI 单位/像素）")]
    public float gap = 60f;

    private RectTransform _rt;
    private RectTransform _parentRect;
    private Canvas _canvas;

    void Awake()
    {
        _rt = (RectTransform)transform;
        _canvas = GetComponentInParent<Canvas>();
        // 按钮的直接父物体（这里就是 Canvas）
        _parentRect = (RectTransform)_rt.parent;
    }

    void LateUpdate()
    {
        if (player == null) return;

        // 1. 取小鸟位置（想按精灵底边对齐，可用下面注释里的写法）
        Vector3 worldPos = player.position;
        // var sr = player.GetComponent<SpriteRenderer>();
        // worldPos = new Vector3(player.position.x, sr.bounds.min.y, player.position.z);

        // 2. 世界坐标 → 屏幕像素坐标
        Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos);

        // 3. 屏幕像素 → 父容器本地坐标
        Camera cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay
                     ? null : _canvas.worldCamera;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _parentRect, screenPos, cam, out Vector2 localPos))
        {
            // 4. X 严格对齐小鸟，Y 往下挪 gap（再扣按钮自身半高）
            float halfH = _rt.rect.height * _rt.pivot.y;
            _rt.anchoredPosition = new Vector2(localPos.x, localPos.y - gap - halfH);
        }
    }
}


