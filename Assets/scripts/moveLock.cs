using UnityEngine;

public class VrPositionLock : MonoBehaviour
{
    [Header("追蹤對象")]
    public Transform playerCamera; // 拖入 XR Origin 底下的 Main Camera（留空會自動抓取）

    [Header("鎖定範圍設定")]
    [Tooltip("勾選後連真人蹲下、站起的上下高度變化也一併鎖死；不勾選則只鎖前後左右走動")]
    public bool lockVerticalY = false;

    private Vector3 anchorPosition;
    private Vector3 lastAppliedOriginPos;
    private bool initialized = false;

    void Start()
    {
        if (playerCamera == null && Camera.main != null)
            playerCamera = Camera.main.transform;

        CaptureCurrentAnchor();
    }

    void LateUpdate()
    {
        if (playerCamera == null) return;

        if (!initialized)
        {
            CaptureCurrentAnchor();
            return;
        }

        // 若外部腳本（例如 MiniClawPortal）剛執行過傳送，自動以傳送後的新位置作為新的鎖定錨點
        if ((transform.position - lastAppliedOriginPos).sqrMagnitude > 0.0001f)
        {
            CaptureCurrentAnchor();
            return;
        }

        // 反向抵消真人在現實房間走動產生的位移，讓 VR 裡的位置完全不動
        Vector3 headOffset = playerCamera.position - transform.position;
        if (!lockVerticalY)
            headOffset.y = 0f;

        transform.position = anchorPosition - headOffset;
        lastAppliedOriginPos = transform.position;
    }

    public void CaptureCurrentAnchor()
    {
        if (playerCamera == null) return;

        anchorPosition = playerCamera.position;
        if (!lockVerticalY)
            anchorPosition.y = transform.position.y;

        lastAppliedOriginPos = transform.position;
        initialized = true;
    }
}