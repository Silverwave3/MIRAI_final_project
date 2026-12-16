using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[DefaultExecutionOrder(100)]
public class MiniClawPortal : MonoBehaviour
{
    // ====================================================================
    // ★★★ [2026/12/15 17:48 ADD] 綁定 QuestUdpBridge 以控制 Arduino LED ★★★
    // ====================================================================
    [Header("Arduino 硬體連動")]
    public QuestUdpBridge udpBridge;
    // ====================================================================
    // ★★★ [2026/12/15 17:48 END] ★★★
    // ====================================================================
    [Header("傳送設定")]
    public Transform xrOrigin;               // 拖入 Hierarchy 的 XR Origin (XR Rig)
    public Transform playerCamera;           // 拖入 XR Origin 底下的 Main Camera（留空會自動抓取）
    public Transform bigClawStandPoint;      // 大娃娃機正前方的站立點（藍色 Z 軸朝向娃娃機）
    public Transform customReturnPoint;      // 選填：若留空，會自動傳回點擊小娃娃機時的原位
    public float returnDelay = 1.0f;         // 張爪後等待幾秒再傳回去

    [Header("大娃娃機視角與站位固定")]
    [Tooltip("傳送瞬間自動補償頭盔偏轉角，讓視線正中央精準面向大娃娃機")]
    public bool alignHeadViewOnTeleport = true;
    [Tooltip("在大娃娃機前固定身體水平位置（防止現實走動偏離機台）")]
    public bool anchorBodyAtBigClaw = true;
    [Tooltip("勾選後只鎖死左右轉頭，仍允許上下抬頭看爪子")]
    public bool lockHorizontalYawAtBigClaw = false;
    [Tooltip("勾選後完全鎖死上下左右所有視角（連上下看都不行）")]
    public bool lockFullRotationAtBigClaw = true;
    [Tooltip("選填：傳送到大娃娃機期間要額外暫時停用的元件")]
    public Behaviour[] disableComponentsAtBigClaw;

    [Header("大娃娃機與自動投幣動畫")]
    public ClawMachineController bigClawMachine;
    public Transform animatedCoin;
    public Transform coinAnimStartPoint;
    public Transform coinAnimEndPoint;
    public float teleportDelay = 0.35f;
    public float coinAnimDuration = 0.8f;
    public float coinSpinSpeed = 540f;

    [Header("事件回饋")]
    public UnityEvent onNoCoin;
    public UnityEvent onStartTransition;
    public UnityEvent onReturned;

    private bool isTransitioning = false;
    private bool isAtBigClaw = false;
    private Vector3 savedOriginPos;
    private Quaternion savedOriginRot;
    private float savedStandingEyeHeight = 1.6f;
    private readonly List<Behaviour> suspendedBehaviours = new List<Behaviour>();

    void Start()
    {
        if (playerCamera == null && Camera.main != null)
            playerCamera = Camera.main.transform;

        if (animatedCoin != null)
            animatedCoin.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (!isAtBigClaw || bigClawStandPoint == null || xrOrigin == null || playerCamera == null)
            return;

        // 模式 A：完全鎖死上下左右所有視角與站位（連上下看都固定）
        if (lockFullRotationAtBigClaw)
        {
            LockFullCameraViewToTarget(bigClawStandPoint);
            return;
        }

        // 模式 B：僅鎖死左右水平視角
        if (lockHorizontalYawAtBigClaw)
        {
            AlignCameraYawToTarget(bigClawStandPoint.rotation);
        }

        // 固定身體水平站位
        if (anchorBodyAtBigClaw)
        {
            Vector3 headHorizontalOffset = playerCamera.position - xrOrigin.position;
            headHorizontalOffset.y = 0f;

            Vector3 anchoredPos = bigClawStandPoint.position - headHorizontalOffset;
            anchoredPos.y = bigClawStandPoint.position.y;
            xrOrigin.position = anchoredPos;
        }
    }

    [ContextMenu("測試：點擊小娃娃機")]
    public void OnMiniClawClicked()
    {
        if (isTransitioning || isAtBigClaw) return;

        if (!CoinCollector.HasCoin())
        {
            Debug.Log("[MiniClaw] 身上沒有金幣，無法啟動！");
            onNoCoin?.Invoke();
            return;
        }

        CoinCollector.UseCoin();
        StartCoroutine(TeleportAndInsertRoutine());
    }

    IEnumerator TeleportAndInsertRoutine()
    {
        isTransitioning = true;
        onStartTransition?.Invoke();

        if (xrOrigin != null)
        {
            savedOriginPos = xrOrigin.position;
            savedOriginRot = xrOrigin.rotation;
            if (playerCamera != null)
                savedStandingEyeHeight = Mathf.Max(0f, playerCamera.position.y - xrOrigin.position.y);
        }

        SuspendConflictingComponents();

        if (bigClawStandPoint != null)
        {
            if (lockFullRotationAtBigClaw)
                LockFullCameraViewToTarget(bigClawStandPoint);
            else
                MoveXrOriginAligned(bigClawStandPoint.position, bigClawStandPoint.rotation, alignHeadViewOnTeleport);

            yield return null;

            if (lockFullRotationAtBigClaw)
                LockFullCameraViewToTarget(bigClawStandPoint);
            else
                MoveXrOriginAligned(bigClawStandPoint.position, bigClawStandPoint.rotation, alignHeadViewOnTeleport);
        }

        isAtBigClaw = true;
        yield return new WaitForSeconds(teleportDelay);

        if (animatedCoin != null && coinAnimStartPoint != null && coinAnimEndPoint != null)
        {
            animatedCoin.gameObject.SetActive(true);
            animatedCoin.position = coinAnimStartPoint.position;
            animatedCoin.rotation = coinAnimStartPoint.rotation;

            float elapsed = 0f;
            while (elapsed < coinAnimDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / coinAnimDuration);
                animatedCoin.position = Vector3.Lerp(coinAnimStartPoint.position, coinAnimEndPoint.position, t);
                animatedCoin.Rotate(Vector3.up, coinSpinSpeed * Time.deltaTime, Space.Self);
                yield return null;
            }

            animatedCoin.gameObject.SetActive(false);
        }

        if (bigClawMachine != null)
            bigClawMachine.InsertCoin();

        // ====================================================================
        // ★★★ [2026/12/15 17:48 ADD] 投幣成功後通知 Arduino 只亮搖桿 LED 6 ★★★
        // ====================================================================
        if (udpBridge != null)
        {
            udpBridge.ActivateJoystickOnlyMode();
        }
        // ====================================================================
        // ★★★ [2026/12/15 17:48 END] ★★★
        // ====================================================================

        isTransitioning = false;
    }

    [ContextMenu("測試：傳送回原本房間")]
    public void ReturnFromBigClaw()
    {
        if (!isAtBigClaw || isTransitioning) return;
        StartCoroutine(ReturnRoutine());
    }

    IEnumerator ReturnRoutine()
    {
        isTransitioning = true;
        yield return new WaitForSeconds(returnDelay);

        isAtBigClaw = false;

        if (customReturnPoint != null)
            MoveXrOriginAligned(customReturnPoint.position, customReturnPoint.rotation, alignHeadViewOnTeleport);
        else
            MoveXrOriginRaw(savedOriginPos, savedOriginRot);

        RestoreConflictingComponents();

        isTransitioning = false;
        onReturned?.Invoke();
    }

    void LockFullCameraViewToTarget(Transform targetPoint)
    {
        if (xrOrigin == null || playerCamera == null || targetPoint == null) return;

        // 1. 取得頭盔相對於 XR Origin 的完整 3D 旋轉（包含上下俯仰與左右轉頭）
        Quaternion camRelToOrigin = Quaternion.Inverse(xrOrigin.rotation) * playerCamera.rotation;

        // 2. 反向旋轉 XR Origin，完全抵消上下與左右轉動，使視線鎖死在 targetPoint 方向
        xrOrigin.rotation = targetPoint.rotation * Quaternion.Inverse(camRelToOrigin);

        // 3. 固定眼睛世界座標在站立點上方（補償 XR Origin 傾斜後的高度差）
        Vector3 desiredEyePos = targetPoint.position + Vector3.up * savedStandingEyeHeight;
        Vector3 currentEyeOffset = playerCamera.position - xrOrigin.position;
        xrOrigin.position = desiredEyePos - currentEyeOffset;
    }

    void AlignCameraYawToTarget(Quaternion targetRot)
    {
        if (xrOrigin == null || playerCamera == null) return;

        // 先確保 XR Origin 恢復垂直水平狀態
        xrOrigin.rotation = Quaternion.Euler(0f, xrOrigin.eulerAngles.y, 0f);

        Vector3 camFlatForward = Vector3.ProjectOnPlane(playerCamera.forward, Vector3.up);
        if (camFlatForward.sqrMagnitude < 0.001f)
            camFlatForward = Vector3.ProjectOnPlane(playerCamera.up, Vector3.up);

        Vector3 targetFlatForward = Vector3.ProjectOnPlane(targetRot * Vector3.forward, Vector3.up);
        if (targetFlatForward.sqrMagnitude < 0.001f)
            targetFlatForward = Vector3.forward;

        float yawDelta = Vector3.SignedAngle(camFlatForward.normalized, targetFlatForward.normalized, Vector3.up);
        xrOrigin.RotateAround(playerCamera.position, Vector3.up, yawDelta);
    }

    void MoveXrOriginAligned(Vector3 targetPos, Quaternion targetRot, bool compensateHeadYaw)
    {
        if (xrOrigin == null) return;

        CharacterController cc = xrOrigin.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        if (compensateHeadYaw && playerCamera != null)
        {
            AlignCameraYawToTarget(targetRot);

            Vector3 headHorizontalOffset = playerCamera.position - xrOrigin.position;
            headHorizontalOffset.y = 0f;
            Vector3 finalPos = targetPos - headHorizontalOffset;
            finalPos.y = targetPos.y;
            xrOrigin.position = finalPos;
        }
        else
        {
            xrOrigin.position = targetPos;
            xrOrigin.rotation = targetRot;
        }

        if (cc != null) cc.enabled = true;
    }

    void MoveXrOriginRaw(Vector3 pos, Quaternion rot)
    {
        if (xrOrigin == null) return;

        CharacterController cc = xrOrigin.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        xrOrigin.position = pos;
        xrOrigin.rotation = rot;

        if (cc != null) cc.enabled = true;
    }

    void SuspendConflictingComponents()
    {
        suspendedBehaviours.Clear();

        if (disableComponentsAtBigClaw != null)
        {
            for (int i = 0; i < disableComponentsAtBigClaw.Length; i++)
            {
                Behaviour b = disableComponentsAtBigClaw[i];
                if (b != null && b.enabled)
                {
                    b.enabled = false;
                    suspendedBehaviours.Add(b);
                }
            }
        }

        if (xrOrigin != null)
        {
            Behaviour[] allBehaviours = xrOrigin.GetComponentsInChildren<Behaviour>(true);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                Behaviour b = allBehaviours[i];
                if (b == null || !b.enabled) continue;

                string typeName = b.GetType().Name;
                if (typeName.Contains("VrPositionLock") || typeName.Contains("TurnProvider"))
                {
                    b.enabled = false;
                    suspendedBehaviours.Add(b);
                }
            }
        }
    }

    void RestoreConflictingComponents()
    {
        for (int i = 0; i < suspendedBehaviours.Count; i++)
        {
            if (suspendedBehaviours[i] != null)
                suspendedBehaviours[i].enabled = true;
        }
        suspendedBehaviours.Clear();
    }
}