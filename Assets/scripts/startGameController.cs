using UnityEngine;
using Unity.XR.CoreUtils;

public class StartGameController : MonoBehaviour
{
    [Header("必要參考")]
    public XROrigin xrOrigin;          // 拖入 XR Origin (XR Rig)
    public Transform startPoint;       // 拖入 StartPoint 空物件
    public GameObject startMenuCanvas; // 拖入開始遊戲的 Canvas

    [Header("選填：點開始前先鎖定移動")]
    public GameObject locomotionSystem; // 可拖入 XR Origin 底下的 Locomotion

    void Start()
    {
        if (startMenuCanvas != null)
            startMenuCanvas.SetActive(true);

        // 進入開始介面時先暫停移動，避免玩家還沒按開始就亂走
        if (locomotionSystem != null)
            locomotionSystem.SetActive(false);
    }

    public void StartGame()
    {
        if (xrOrigin != null && startPoint != null)
        {
            // 若有掛載 CharacterController，移動前先暫時關閉以免阻擋傳送
            CharacterController cc = xrOrigin.GetComponent<CharacterController>();
            bool wasEnabled = cc != null && cc.enabled;
            if (wasEnabled) cc.enabled = false;

            // 先對齊面向方向，再保留玩家身高把雙腳移到起始點
            xrOrigin.MatchOriginUpCameraForward(startPoint.up, startPoint.forward);
            Vector3 targetCameraPos = startPoint.position + Vector3.up * xrOrigin.CameraInOriginSpaceHeight;
            xrOrigin.MoveCameraToWorldLocation(targetCameraPos);

            if (wasEnabled) cc.enabled = true;
        }

        // 隱藏開始介面並開放移動
        if (startMenuCanvas != null)
            startMenuCanvas.SetActive(false);

        if (locomotionSystem != null)
            locomotionSystem.SetActive(true);
    }
}