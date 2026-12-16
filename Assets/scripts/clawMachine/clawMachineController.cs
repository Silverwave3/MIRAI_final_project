using System.Collections;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class ClawMachineController : MonoBehaviour
{
    public enum ClawState
    {
        Locked,     // 等待投幣
        Moving,     // 玩家操控前後左右
        Dropping,   // 下爪中
        Closing,    // 爪子收合抓取
        Rising,     // 升起中
        Returning,  // 自動返回出貨口上方
        Releasing   // 張開爪子放開娃娃
    }

    [Header("回合結束事件")]
    public UnityEvent onRoundFinished;

    [Header("機台核心物件")]
    public Transform clawCarriage;     // 控制 X / Z 平面移動
    public Transform clawHead;         // 控制 Y 軸升降（需為 clawCarriage 子物件）
    public Transform catchZone;        // 爪心抓取判定點
    public Transform[] clawFingers;    // 3 支爪指樞紐

    [Header("移動範圍（相對於 ClawMachine 的 Local 座標）")]
    public Vector2 minXZ = new Vector2(-0.4f, -0.4f); // 建議設為出貨口上方（歸位原點）
    public Vector2 maxXZ = new Vector2(0.4f, 0.4f);
    public float minDropLocalY = -0.55f;              // 最低下爪高度

    [Header("速度與爪指角度參數")]
    public Vector3 fingerHingeAxis = Vector3.forward; // 紅環填(1,0,0)、綠環填(0,1,0)、藍環填(0,0,1)
    public bool invertX = true; // 反轉左右方向
    public bool invertZ = true; // 反轉前後方向
    public float moveSpeed = 0.5f;
    public float dropSpeed = 0.6f;
    public float riseSpeed = 0.6f;
    public float openFingerAngle = 35f;   // 張開時的 Local X 角度
    public float closedFingerAngle = -5f; // 合起時的 Local X 角度
    public float fingerAnimDuration = 0.4f;

    [Header("抓取判定")]
    public float catchRadius = 0.14f;
    public string prizeTag = "Prize";
    public LayerMask obstacleLayers = ~0; // 下爪時碰到娃娃或地板就提前停住

    [Header("投幣鎖定與測試設定")]
    public bool requireCoinToPlay = true;  // 勾選後，開局強制鎖定必須投幣才能操控
    public bool enableKeyboardTest = true; // 開發階段可用 WASD/方向鍵移動、空白鍵下爪、C 鍵投幣
    public ClawState currentState = ClawState.Locked;
    public int credits = 0;

    [Header("事件回饋（可接音效、指示燈）")]
    public UnityEvent onCoinInserted;
    public UnityEvent onDropStarted;

    private Vector3 homeCarriageLocalPos;
    private float homeHeadLocalY;
    private Vector2 externalJoystickInput;
    private Rigidbody grabbedPrizeRb;
    private Transform grabbedPrizeOriginalParent;
    private Quaternion[] initialFingerRotations;

    void Awake()
    {
        // 強制重設開局狀態，防止 Unity Inspector 殘留舊的 Moving 狀態或代幣數
        externalJoystickInput = Vector2.zero;
        if (requireCoinToPlay)
        {
            credits = 0;
            currentState = ClawState.Locked;
        }
        else
        {
            currentState = ClawState.Moving;
        }
    }

    void Start()
    {
        if (clawCarriage != null)
            homeCarriageLocalPos = clawCarriage.localPosition;

        if (clawHead != null)
            homeHeadLocalY = clawHead.localPosition.y;

        if (clawFingers != null)
        {
            initialFingerRotations = new Quaternion[clawFingers.Length];
            for (int i = 0; i < clawFingers.Length; i++)
            {
                if (clawFingers[i] != null)
                    initialFingerRotations[i] = clawFingers[i].localRotation;
            }
        }

        SetFingersAngle(openFingerAngle);
    }

    void Update()
    {
        HandleKeyboardTest();

        if (currentState == ClawState.Moving)
        {
            MoveCarriage();
        }
    }

    void HandleKeyboardTest()
    {
        if (!enableKeyboardTest) return;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (Keyboard.current.cKey.wasPressedThisFrame) InsertCoin();
            if (Keyboard.current.spaceKey.wasPressedThisFrame) PressDropButton();
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.C)) InsertCoin();
        if (Input.GetKeyDown(KeyCode.Space)) PressDropButton();
#endif
    }

    Vector2 GetActiveMoveInput()
    {
        Vector2 input = externalJoystickInput;

        if (enableKeyboardTest)
        {
            Vector2 kb = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) kb.x -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) kb.x += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) kb.y -= 1f;
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) kb.y += 1f;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) kb.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) kb.x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) kb.y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) kb.y += 1f;
#endif
            if (kb.sqrMagnitude > 0.01f)
                input = kb;
        }

        return Vector2.ClampMagnitude(input, 1f);
    }

    void MoveCarriage()
    {
        if (clawCarriage == null || currentState != ClawState.Moving) return;

        Vector2 dir = GetActiveMoveInput();
        if (invertX) dir.x = -dir.x;
        if (invertZ) dir.y = -dir.y;

        Vector3 pos = clawCarriage.localPosition;
        pos.x = Mathf.Clamp(pos.x + dir.x * moveSpeed * Time.deltaTime, minXZ.x, maxXZ.x);
        pos.z = Mathf.Clamp(pos.z + dir.y * moveSpeed * Time.deltaTime, minXZ.y, maxXZ.y);
        clawCarriage.localPosition = pos;
    }

    // ================= 公開控制介面（VR 與未來 Arduino 搖桿共用） =================

    [ContextMenu("測試：投入金幣")]
    public void InsertCoin()
    {
        credits++;
        onCoinInserted?.Invoke();
        Debug.Log($"[ClawMachine] 投幣成功！目前代幣數: {credits}");

        if (currentState == ClawState.Locked)
        {
            credits--;
            externalJoystickInput = Vector2.zero;
            currentState = ClawState.Moving;
        }
    }

    // 未來接 Arduino 實體搖桿或 VR 搖桿時呼叫此函式，傳入 -1 ~ 1 的 X, Y 方向
    public void SetJoystickInput(Vector2 direction)
    {
        if (currentState != ClawState.Moving)
        {
            externalJoystickInput = Vector2.zero;
            return;
        }

        externalJoystickInput = Vector2.ClampMagnitude(direction, 1f);
    }

    // 玩家按下下爪按鈕（實體按鈕或 VR 按鈕）時呼叫
    public void PressDropButton()
    {
        if (currentState != ClawState.Moving)
        {
            Debug.Log("[ClawMachine] 尚未投幣或爪子正在運作中，無法下爪！");
            return;
        }

        StartCoroutine(ClawSequenceRoutine());
    }

    // ================= 自動抓夾流程協程 =================

    IEnumerator ClawSequenceRoutine()
    {
        // 1. 下爪
        currentState = ClawState.Dropping;
        externalJoystickInput = Vector2.zero;
        onDropStarted?.Invoke();

        while (clawHead.localPosition.y > minDropLocalY)
        {
            // 往下偵測是否已碰到娃娃或機台底板，避免直接穿模
            if (catchZone != null && Physics.CheckSphere(catchZone.position, catchRadius * 0.7f, obstacleLayers, QueryTriggerInteraction.Ignore))
                break;

            Vector3 p = clawHead.localPosition;
            p.y = Mathf.MoveTowards(p.y, minDropLocalY, dropSpeed * Time.deltaTime);
            clawHead.localPosition = p;
            yield return null;
        }

        // 2. 合爪抓取
        currentState = ClawState.Closing;
        yield return StartCoroutine(AnimateFingers(openFingerAngle, closedFingerAngle));
        TryGrabNearestPrize();
        yield return new WaitForSeconds(0.2f);

        // 3. 升起
        currentState = ClawState.Rising;
        while (!Mathf.Approximately(clawHead.localPosition.y, homeHeadLocalY))
        {
            Vector3 p = clawHead.localPosition;
            p.y = Mathf.MoveTowards(p.y, homeHeadLocalY, riseSpeed * Time.deltaTime);
            clawHead.localPosition = p;
            yield return null;
        }

        // 4. 返回出貨口原點
        currentState = ClawState.Returning;
        while (Vector2.Distance(new Vector2(clawCarriage.localPosition.x, clawCarriage.localPosition.z),
                                new Vector2(homeCarriageLocalPos.x, homeCarriageLocalPos.z)) > 0.005f)
        {
            Vector3 p = clawCarriage.localPosition;
            p.x = Mathf.MoveTowards(p.x, homeCarriageLocalPos.x, moveSpeed * Time.deltaTime);
            p.z = Mathf.MoveTowards(p.z, homeCarriageLocalPos.z, moveSpeed * Time.deltaTime);
            clawCarriage.localPosition = p;
            yield return null;
        }

        // 5. 張開爪子釋放娃娃
        currentState = ClawState.Releasing;
        ReleasePrize();
        yield return StartCoroutine(AnimateFingers(closedFingerAngle, openFingerAngle));
        yield return new WaitForSeconds(0.3f);

        // 6. 結束本局，通知外部事件（如小娃娃機自動傳送回去）並依剩餘代幣決定繼續或上鎖
        Debug.Log("[ClawMachine] 回合結束，觸發 onRoundFinished");
        onRoundFinished?.Invoke();

        if (!requireCoinToPlay)
        {
            currentState = ClawState.Moving;
        }
        else if (credits > 0)
        {
            credits--;
            currentState = ClawState.Moving;
        }
        else
        {
            externalJoystickInput = Vector2.zero;
            currentState = ClawState.Locked;
        }
    }

    void TryGrabNearestPrize()
    {
        if (catchZone == null) return;

        Collider[] hits = Physics.OverlapSphere(catchZone.position, catchRadius);
        float closestDist = float.MaxValue;
        Rigidbody bestCandidate = null;

        foreach (var col in hits)
        {
            if (!col.CompareTag(prizeTag)) continue;
            Rigidbody rb = col.attachedRigidbody;
            if (rb == null) continue;

            float d = Vector3.Distance(catchZone.position, col.ClosestPoint(catchZone.position));
            if (d < closestDist)
            {
                closestDist = d;
                bestCandidate = rb;
            }
        }

        if (bestCandidate != null)
        {
            grabbedPrizeRb = bestCandidate;
            grabbedPrizeOriginalParent = grabbedPrizeRb.transform.parent;
            grabbedPrizeRb.isKinematic = true;
            grabbedPrizeRb.transform.SetParent(clawHead, true);
            Debug.Log($"[ClawMachine] 抓到獎品: {grabbedPrizeRb.name}");
        }
    }

    void ReleasePrize()
    {
        if (grabbedPrizeRb != null)
        {
            grabbedPrizeRb.transform.SetParent(grabbedPrizeOriginalParent, true);
            grabbedPrizeRb.isKinematic = false;
            grabbedPrizeRb.WakeUp();
            grabbedPrizeRb = null;
        }
    }

    IEnumerator AnimateFingers(float fromAngle, float toAngle)
    {
        float elapsed = 0f;
        while (elapsed < fingerAnimDuration)
        {
            elapsed += Time.deltaTime;
            float angle = Mathf.Lerp(fromAngle, toAngle, elapsed / fingerAnimDuration);
            SetFingersAngle(angle);
            yield return null;
        }
        SetFingersAngle(toAngle);
    }

    void SetFingersAngle(float angle)
    {
        if (clawFingers == null || initialFingerRotations == null) return;
        Vector3 axis = fingerHingeAxis.sqrMagnitude > 0.001f ? fingerHingeAxis.normalized : Vector3.right;

        for (int i = 0; i < clawFingers.Length; i++)
        {
            if (clawFingers[i] != null && i < initialFingerRotations.Length)
            {
                clawFingers[i].localRotation = initialFingerRotations[i] * Quaternion.AngleAxis(angle, axis);
            }
        }
    }

    // 在 Scene 視窗畫出移動邊界、最低下爪點與抓取半徑，方便直接調整參數
    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 center = new Vector3((minXZ.x + maxXZ.x) * 0.5f, minDropLocalY * 0.5f, (minXZ.y + maxXZ.y) * 0.5f);
        Vector3 size = new Vector3(Mathf.Abs(maxXZ.x - minXZ.x), Mathf.Abs(minDropLocalY), Mathf.Abs(maxXZ.y - minXZ.y));
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(center, size);

        if (catchZone != null)
        {
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(catchZone.position, catchRadius);
        }
    }
}