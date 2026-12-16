using System.Collections;
using UnityEngine;

public class TeleportManager : MonoBehaviour
{
    [Header("VR 玩家參考")]
    [Tooltip("拖入 XR Origin 或 OVRCameraRig")]
    public Transform xrOrigin;
    [Tooltip("拖入玩家眼睛的 Main Camera")]
    public Transform mainCamera;

    [Header("畫面效果 (掛在 Main Camera 下的 World Space UI)")]
    [Tooltip("指標移到傳送點時顯示的畫面效果（如邊框光暈、暗角、提示文字）")]
    public CanvasGroup hoverScreenEffect;
    [Tooltip("傳送瞬間用的全黑遮罩")]
    public CanvasGroup teleportFadeOverlay;

    [Header("動畫速度設定")]
    public float hoverFadeSpeed = 6f;
    public float teleportFadeDuration = 0.2f;

    private TeleportPoint currentHoveredPoint;
    private bool isTeleporting = false;

    private void Start()
    {
        if (hoverScreenEffect != null) hoverScreenEffect.alpha = 0f;
        if (teleportFadeOverlay != null) teleportFadeOverlay.alpha = 0f;
    }

    private void Update()
    {
        if (hoverScreenEffect == null) return;

        // 只有在「指到傳送點」且「非傳送中」時顯示畫面效果
        float targetAlpha = (currentHoveredPoint != null && !isTeleporting) ? 1f : 0f;
        hoverScreenEffect.alpha = Mathf.MoveTowards(
            hoverScreenEffect.alpha,
            targetAlpha,
            hoverFadeSpeed * Time.deltaTime
        );
    }

    public void SetHoverState(TeleportPoint point, bool isHovering)
    {
        if (isHovering)
        {
            currentHoveredPoint = point;
        }
        else if (currentHoveredPoint == point)
        {
            currentHoveredPoint = null;
        }
    }

    public void RequestTeleport(Transform targetPoint, bool matchRotation)
    {
        if (isTeleporting || xrOrigin == null || mainCamera == null || targetPoint == null)
            return;

        StartCoroutine(TeleportRoutine(targetPoint, matchRotation));
    }

    private IEnumerator TeleportRoutine(Transform targetPoint, bool matchRotation)
    {
        isTeleporting = true;
        currentHoveredPoint = null;

        // 1. 畫面淡黑
        yield return FadeCanvas(teleportFadeOverlay, 0f, 1f, teleportFadeDuration);

        // 2. 計算頭部在 XR Origin 內的水平偏移，確保玩家「頭」準確落在傳送點正上方
        Vector3 headOffset = mainCamera.position - xrOrigin.position;
        headOffset.y = 0f;
        xrOrigin.position = targetPoint.position - headOffset;

        // （選用）讓玩家面向傳送點的藍色箭頭 (Forward) 方向
        if (matchRotation)
        {
            float angleDiff = targetPoint.eulerAngles.y - mainCamera.eulerAngles.y;
            xrOrigin.RotateAround(mainCamera.position, Vector3.up, angleDiff);
        }

        yield return new WaitForSeconds(0.05f);

        // 3. 畫面淡回
        yield return FadeCanvas(teleportFadeOverlay, 1f, 0f, teleportFadeDuration);

        isTeleporting = false;
    }

    private IEnumerator FadeCanvas(CanvasGroup group, float from, float to, float duration)
    {
        if (group == null) yield break;

        float elapsed = 0f;
        group.alpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }
        group.alpha = to;
    }
}