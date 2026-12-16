using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class VictoryTrigger : MonoBehaviour
{
    [Header("前置條件（必須先輸入密碼並開門）")]
    public bool requireDoorOpened = true;
    public bool isDoorOpened = false;

    [Header("通關畫面設定（二選一：顯示 UI 面板 或 切換場景）")]
    [Tooltip("拖入通關畫面的 World Space Canvas（若填寫下方場景名稱則會直接切換場景）")]
    public GameObject victoryCanvas;
    [Tooltip("選填：若你有另外做獨立的通關場景，填入場景名稱；留空則顯示上方 Canvas")]
    public string victorySceneName = "";

    [Header("VR 通關畫面自動對齊玩家眼前")]
    public Transform playerHead;              // 拖入 XR Origin 底下的 Main Camera（留空會自動抓取）
    public float canvasDistance = 1.8f;       // 通關畫面出現在眼前幾公尺處
    public float canvasHeightOffset = -0.1f;  // 高度微調

    [Header("通關音效與額外事件")]
    public UnityEvent onVictoryTriggered;

    private bool hasWon = false;

    void Start()
    {
        if (playerHead == null && Camera.main != null)
            playerHead = Camera.main.transform;

        if (victoryCanvas != null)
            victoryCanvas.SetActive(false);
    }

    // 1. 綁定到 EscapeDoorController 的 On Door Opened ()
    [ContextMenu("測試：解鎖通關點擊目標")]
    public void UnlockVictoryTarget()
    {
        isDoorOpened = true;
        Debug.Log("[VictoryTrigger] 大門已開啟，現在可以點擊目標畫面通關！");
    }

    // 2. 綁定到目標物件 XR Simple Interactable 的 Select Entered
    [ContextMenu("測試：點擊進入通關畫面")]
    public void OnTargetClicked()
    {
        if (hasWon) return;

        if (requireDoorOpened && !isDoorOpened)
        {
            Debug.Log("[VictoryTrigger] 大門尚未開啟，還不能點擊通關！");
            return;
        }

        hasWon = true;
        Debug.Log("[VictoryTrigger] 恭喜通關！");
        onVictoryTriggered?.Invoke();

        // 若有指定獨立場景，直接切換過去
        if (!string.IsNullOrEmpty(victorySceneName))
        {
            SceneManager.LoadScene(victorySceneName);
            return;
        }

        // 否則在玩家眼前顯示 World Space 通關畫面
        if (victoryCanvas != null)
        {
            PositionCanvasInFrontOfPlayer();
            victoryCanvas.SetActive(true);
        }
    }

    void PositionCanvasInFrontOfPlayer()
    {
        if (playerHead == null) return;

        Vector3 forward = playerHead.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;
        forward.Normalize();

        victoryCanvas.transform.position =
            playerHead.position + forward * canvasDistance + Vector3.up * canvasHeightOffset;
        victoryCanvas.transform.rotation = Quaternion.LookRotation(forward);
    }
}