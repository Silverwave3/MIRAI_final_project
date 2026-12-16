using UnityEngine;

public class VictoryTeleport : MonoBehaviour
{
    [Header("VR 玩家與目標位置")]
    [Tooltip("場景中的 XR Origin (XR Rig)")]
    public Transform xrOrigin;
    [Tooltip("XR Origin 底下的 Main Camera（留空會自動抓 Camera.main）")]
    public Transform mainCamera;
    [Tooltip("通關後要傳送過去的目標點（藍箭頭 +Z 為玩家面朝方向）")]
    public Transform destination;

    [Header("通關畫面物件（選填）")]
    [Tooltip("若透過事件呼叫 TeleportAndShowVictory()，會一併顯示此通關畫面")]
    public GameObject victoryScreen;

    // ====================================================================
    // ★★★ [2026/12/15 19:12 ADD] 通關傳送時要一併隱形的物件（手電筒、板子等） ★★★
    // ====================================================================
    [Header("通關時隱藏的道具")]
    [Tooltip("將手電筒、板子等物件拖入此清單，傳送至通關點時會自動設為隱藏")]
    public GameObject[] objectsToHide;
    // ====================================================================
    // ★★★ [2026/12/15 19:12 END] ★★★
    // ====================================================================

    [Header("觸發設定")]
    [Tooltip("勾選後，只要掛載此腳本的物件被 SetActive(true) 顯示，就會立刻自動傳送")]
    public bool teleportOnEnable = true;
    [Tooltip("傳送後讓玩家面朝目標點的藍箭頭 (+Z) 方向")]
    public bool matchDestinationYaw = true;

    void OnEnable()
    {
        if (teleportOnEnable && Application.isPlaying)
        {
            TeleportNow();
        }
    }

    // 可直接綁定到 QuestUdpBridge 的 On Door Opened () 或傳送門事件
    public void TeleportAndShowVictory()
    {
        if (victoryScreen != null && !victoryScreen.activeSelf)
        {
            // 若通關畫面本身有勾 teleportOnEnable，SetActive(true) 時會自動執行 TeleportNow()
            victoryScreen.SetActive(true);
            if (victoryScreen == gameObject && teleportOnEnable)
                return;
        }

        TeleportNow();
    }

    [ContextMenu("測試：立即傳送至通關點")]
    public void TeleportNow()
    {
        if (xrOrigin == null || destination == null)
        {
            Debug.LogWarning("[VictoryTeleport] 尚未指定 XR Origin 或 Destination！");
            return;
        }

        // ====================================================================
        // ★★★ [2026/12/15 19:12 ADD] 隱藏手電筒與板子（連同光源與抓取碰撞箱一起關閉） ★★★
        // ====================================================================
        if (objectsToHide != null)
        {
            for (int i = 0; i < objectsToHide.Length; i++)
            {
                if (objectsToHide[i] != null)
                {
                    objectsToHide[i].SetActive(false);
                }
            }
        }
        // ====================================================================
        // ★★★ [2026/12/15 19:12 END] ★★★
        // ====================================================================

        if (mainCamera == null && Camera.main != null)
            mainCamera = Camera.main.transform;

        // 暫時關閉 CharacterController，避免傳送座標被物理碰撞擋住或拉回
        CharacterController cc = xrOrigin.GetComponent<CharacterController>();
        bool hadCC = cc != null && cc.enabled;
        if (hadCC) cc.enabled = false;

        if (mainCamera != null)
        {
            // 1. 對齊水平面朝方向（Yaw）
            if (matchDestinationYaw)
            {
                float yawDiff = destination.eulerAngles.y - mainCamera.eulerAngles.y;
                xrOrigin.RotateAround(mainCamera.position, Vector3.up, yawDiff);
            }

            // 2. 扣除頭盔相對於 XR Origin 的水平偏移，確保玩家頭部精準落在目標點上方
            Vector3 headHorizontalOffset = new Vector3(
                mainCamera.position.x - xrOrigin.position.x,
                0f,
                mainCamera.position.z - xrOrigin.position.z
            );

            xrOrigin.position = destination.position - headHorizontalOffset;
        }
        else
        {
            xrOrigin.position = destination.position;
            if (matchDestinationYaw)
                xrOrigin.rotation = Quaternion.Euler(0f, destination.eulerAngles.y, 0f);
        }

        if (hadCC) cc.enabled = true;

        Debug.Log($"[VictoryTeleport] 已將玩家傳送至通關點: {destination.name}");
    }
}