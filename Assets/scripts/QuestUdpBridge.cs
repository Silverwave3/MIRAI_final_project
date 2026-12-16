using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Events;
using Debug = UnityEngine.Debug; // 明確指定使用 Unity 的 Debug

public class QuestUdpBridge : MonoBehaviour
{
    // ==================================================
    // 1. Game Object References
    // ==================================================

    [Header("密碼門連動")]
    public UnityEvent onDoorOpened;

    [Header("大娃娃機搖桿連動")]
    public ClawMachineController clawMachine;

    [Header("可變電阻鏡子清單（Element 0 ~ 3 對應按鈕 1 ~ 4）")]
    public PotentiometerMirror[] mirrors;

    [Header("功能解鎖事件")]
    public UnityEvent onSystemLocked;
    public UnityEvent onSystemUnlocked;

    // ==================================================
    // 2. UDP Configuration
    // ==================================================

    [Header("UDP 網路設定（與 pc_bridge.py 對應）")]

    public string pcIpAddress = "127.0.0.1"; // ★ 桌機測試使用 127.0.0.1，Quest 實機改為 PC 區網 IP
    public int pcPort = 5005;               // Python 接收指令的 Port
    public int localListenPort = 5006;      // Unity 接收資料的 Port

    [Header("連線保活與開局鎖定")]

    public float heartbeatInterval = 2f;   // 每 2 秒傳送一次 PING
    public bool lockOnGameStart = true;     // ★ 開局時是否重新鎖定硬體

    // ==================================================
    // 3. Communication Reliability
    // [2026/12/15 ADD]
    // ==================================================

    [Header("通訊穩定性設定")]

    public float syncInterval = 2f;         // 定期查詢硬體狀態
    public float commandRetryInterval = 0.5f; // 解鎖指令未確認時的重送間隔
    public float joystickTimeout = 0.3f;    // ★ 超過 0.3 秒沒有搖桿資料，自動停止移動
    public float connectionTimeout = 5f;   // 超過 5 秒未收到資料，視為連線逾時

    // ==================================================
    // 4. Debug Configuration
    // ==================================================

    [Header("其他感測器訊息與除錯")]

    public bool logIncomingMessages = false;
    public UnityEvent<string> onMessageReceived;

    // ==================================================
    // 6. Internal Communication State
    // ==================================================

    private UdpClient udpClient;

    // ==================================================
    // 5. Runtime Status
    // [2026/12/15 ADD]
    // ==================================================

    [Header("Runtime Status")]

    [SerializeField] private bool isConnected;
    private Thread receiveThread;

    [SerializeField] private bool isControlUnlocked;
    [SerializeField] private bool hardwareSynced;
    private volatile bool isRunning = false;
    // [2026/12/15 ADD]
    public bool IsMirrorControlUnlocked => isControlUnlocked; // 提供雷射謎題查詢解鎖狀態
    [SerializeField] private bool isJoystickUnlocked;
    [SerializeField] private bool isDoorOpened;
    [SerializeField] private bool isKeypadUnlocked;

    [SerializeField] private int unlockProgress;
    [SerializeField] private int selectedMirror = -1;
    [SerializeField] private int potentiometerValue;

    [SerializeField] private Vector2 joystickValue;

    [SerializeField] private int keypadInputLength;
    [SerializeField] private string lastKey;

    [SerializeField] private string ledMask = "0000000";

    [SerializeField] private int receivedPackets;
    [SerializeField] private string lastReceivedMessage;
    [SerializeField] private string lastSentMessage;
    private readonly ConcurrentQueue<string> incomingQueue = new ConcurrentQueue<string>();

    // ==================================================
    // 7. Unity Lifecycle
    // ==================================================

    void Start()
    {
        hasStarted = true;

        StartSession();
    }

    // ==================================================
    // 9. UDP Initialization
    // ==================================================

    void StartUdp()
    {
        try
        {
            udpClient = new UdpClient(localListenPort);

            udpClient.Client.ReceiveTimeout = 500;

            isRunning = true;

            UdpClient socket = udpClient;

            receiveThread = new Thread(
                () => ReceiveLoop(socket)
            )
            {
                IsBackground = true
            };

            receiveThread.Start();

            Debug.Log(
                $"[QuestUdpBridge] 開始監聽 UDP Port {localListenPort}"
            );
        }
        catch (Exception e)
        {
            udpClient?.Close();
            udpClient = null;

            isRunning = false;

            Debug.LogError(
                $"[QuestUdpBridge] 啟動 UDP 失敗: {e.Message}"
            );
        }
    }

    private readonly bool[] ledStates = new bool[7];

    private int ledReportMask;
    private bool receivedLockState;

    private bool startupResetPending;
    // ====================================================================
    // ★★★ [2026/12/15 18:48 ADD] 記錄是否已進入全燈熄滅階段 ★★★
    // ====================================================================
    private bool allLedsOffRequested;
    // ====================================================================
    // ★★★ [2026/12/15 18:48 END] ★★★
    // ====================================================================
    private bool joystickUnlockRequested;
    private bool keypadUnlockRequested;

    private bool hasStarted;
    private bool joystickInputActive;

    private float lastReceiveTime;
    private float lastJoystickTime;

    private float nextHeartbeatTime;
    private float nextSyncTime;
    private float nextRetryTime;

    void OnEnable()
    {
        if (hasStarted)
            StartSession();
    }

    void Update()
    {
        // 限制單一 Frame 處理的封包數量，避免大量資料阻塞遊戲
        int processed = 0;

        while (
            processed < 128 &&
            incomingQueue.TryDequeue(out string msg)
        )
        {
            processed++;

            receivedPackets++;
            lastReceivedMessage = msg;
            lastReceiveTime = Time.unscaledTime;
            isConnected = true;

            HandleArduinoMessage(msg);
        }

        UpdateCommunication();

        CheckJoystickTimeout();
    }

    // ==================================================
    // 8. Start Communication Session
    // [2026/12/15 MODIFIED]
    // ==================================================

    void StartSession()
    {
        if (udpClient != null) return;

        isConnected = false;
        hardwareSynced = false;

        isControlUnlocked = false;
        isJoystickUnlocked = false;
        isKeypadUnlocked = false;
        isDoorOpened = false;

        // ====================================================================
        // ★★★ [2026/12/15 18:48 MODIFIED] 初始化階段旗標 ★★★
        // ====================================================================
        allLedsOffRequested = false;
        joystickUnlockRequested = false;
        keypadUnlockRequested = false;
        // ====================================================================
        // ★★★ [2026/12/15 18:48 END] ★★★
        // ====================================================================

        unlockProgress = 0;
        selectedMirror = -1;
        potentiometerValue = 0;

        keypadInputLength = 0;
        lastKey = "";

        receivedPackets = 0;
        lastReceivedMessage = "";
        lastSentMessage = "";

        Array.Clear(ledStates, 0, ledStates.Length);

        ledMask = "0000000";
        ledReportMask = 0;
        receivedLockState = false;

        ClearAllMirrorHighlights();

        StopJoystick();

        StartUdp();

        if (udpClient == null) return;

        startupResetPending = lockOnGameStart;

        float now = Time.unscaledTime;

        nextHeartbeatTime = now;
        nextSyncTime = now;
        nextRetryTime = now;

        if (lockOnGameStart)
        {
            onSystemLocked?.Invoke();
        }
    }

    // ==================================================
    // 10. UDP Receive Thread
    // ==================================================

    void ReceiveLoop(UdpClient socket)
    {
        IPEndPoint remoteEP =
            new IPEndPoint(IPAddress.Any, 0);

        while (isRunning)
        {
            try
            {
                byte[] data = socket.Receive(ref remoteEP);

                string msg = Encoding.UTF8
                    .GetString(data)
                    .Trim();

                if (!string.IsNullOrEmpty(msg))
                {
                    incomingQueue.Enqueue(msg);
                }
            }
            catch (SocketException)
            {
                // 接收逾時後繼續監聽
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception e)
            {
                if (isRunning)
                {
                    Debug.LogWarning(
                        $"[QuestUdpBridge] 接收例外: {e.Message}"
                    );
                }
            }
        }
    }

    // ==================================================
    // 12. Arduino Message Handler
    // [2026/12/15 MODIFIED]
    // ==================================================

    void HandleArduinoMessage(string msg)
    {
        if (logIncomingMessages)
        {
            Debug.Log(
                $"[QuestUdpBridge] 收到: {msg}"
            );
        }

        // Arduino 初始化通知
        if (msg == "READY")
        {
            hardwareSynced = false;

            ledReportMask = 0;
            receivedLockState = false;

            RequestPotSync();

            return;
        }

        // 心跳回覆
        if (msg == "PONG")
            return;

        // 七顆外接 LED 的實際狀態
        if (msg.StartsWith("LED:"))
        {
            HandleLEDReport(msg);

            return;
        }

        // 鏡子與旋鈕鎖定
        if (msg == "LOCKED")
        {
            bool wasUnlocked = isControlUnlocked;

            startupResetPending = false;
            receivedLockState = true;

            isControlUnlocked = false;
            isJoystickUnlocked = false;
            isKeypadUnlocked = false;
            isDoorOpened = false;

            // ====================================================================
            // ★★★ [2026/12/15 18:48 MODIFIED] 收到 LOCKED 時重置階段旗標 ★★★
            // ====================================================================
            allLedsOffRequested = false;
            joystickUnlockRequested = false;
            keypadUnlockRequested = false;
            // ====================================================================
            // ★★★ [2026/12/15 18:48 END] ★★★
            // ====================================================================

            unlockProgress = 0;
            selectedMirror = -1;
            keypadInputLength = 0;

            ClearAllMirrorHighlights();

            StopJoystick();

            if (wasUnlocked)
                onSystemLocked?.Invoke();

            RefreshSyncStatus();

            return;
        }

        // 等待開局 RESET 確認期間，忽略舊的遊戲資料
        if (startupResetPending)
            return;

        // 四顆按鈕順序正確
        if (msg == "UNLOCKED")
        {
            receivedLockState = true;

            if (!isControlUnlocked)
            {
                isControlUnlocked = true;

                Debug.Log(
                    "[QuestUdpBridge] 順序解鎖成功，已開啟鏡子控制功能！"
                );

                onSystemUnlocked?.Invoke();
            }

            RefreshSyncStatus();

            return;
        }

        // 按鈕順序解鎖進度
        if (msg.StartsWith("STEP:"))
        {
            if (
                int.TryParse(
                    msg.Substring(5),
                    out int step
                )
            )
            {
                unlockProgress = step;
            }

            return;
        }

        // 娃娃機搖桿移動
        if (msg.StartsWith("JOY:"))
        {
            HandleJoystickMessage(msg);

            return;
        }

        // 娃娃機搖桿下壓
        if (msg == "CLAW_DROP")
        {
            if (
                isControlUnlocked &&
                joystickUnlockRequested &&
                isJoystickUnlocked &&
                clawMachine != null
            )
            {
                clawMachine.PressDropButton();
            }

            return;
        }

        // 密碼正確，開啟最終大門
        if (msg == "DOOR_OPEN")
        {
            if (
                keypadUnlockRequested &&
                isKeypadUnlocked
            )
            {
                if (!isDoorOpened)
                {
                    isDoorOpened = true;

                    Debug.Log(
                        "[QuestUdpBridge] 實體密碼正確，觸發大門開啟！"
                    );

                    onDoorOpened?.Invoke();
                }

                onMessageReceived?.Invoke(msg);
            }

            return;
        }

        // 密碼板原始按鍵
        if (msg.StartsWith("KEY_RAW:"))
        {
            lastKey = msg.Substring(8);

            onMessageReceived?.Invoke(msg);

            return;
        }

        // 目前已輸入的密碼長度
        if (msg.StartsWith("KEY_LEN:"))
        {
            if (
                int.TryParse(
                    msg.Substring(8),
                    out int length
                )
            )
            {
                keypadInputLength = length;
            }

            onMessageReceived?.Invoke(msg);

            return;
        }

        // 密碼板狀態
        if (
            msg == "KEYPAD_READY" ||
            msg == "KEY_WRONG" ||
            msg == "KEY_CLEAR" ||
            msg == "KEYPAD_LOCKED"
        )
        {
            if (
                msg == "KEY_WRONG" ||
                msg == "KEY_CLEAR" ||
                msg == "KEYPAD_LOCKED"
            )
            {
                keypadInputLength = 0;
            }

            if (
                msg == "KEY_WRONG" ||
                msg == "KEY_CLEAR"
            )
            {
                Debug.Log(
                    $"[QuestUdpBridge] 密碼板狀態: {msg}"
                );
            }

            onMessageReceived?.Invoke(msg);

            return;
        }

        // 尚未解鎖前，忽略鏡子選取與可變電阻資料
        if (!isControlUnlocked)
        {
            onMessageReceived?.Invoke(msg);

            return;
        }

        // 選取鏡子，例如 SEL:0
        if (msg.StartsWith("SEL:"))
        {
            if (
                int.TryParse(
                    msg.Substring(4),
                    out int index
                )
            )
            {
                SelectMirror(index);
            }

            return;
        }

        // 可變電阻資料，例如 M0:512
        if (msg.StartsWith("M"))
        {
            HandleMirrorMessage(msg);

            return;
        }

        onMessageReceived?.Invoke(msg);
    }

    // ==================================================
    // 11. Heartbeat, Synchronization and Retry
    // [2026/12/15 ADD]
    // ==================================================

    void UpdateCommunication()
    {
        if (udpClient == null) return;

        float now = Time.unscaledTime;

        // 檢查是否持續收到硬體資料
        if (
            isConnected &&
            now - lastReceiveTime > connectionTimeout
        )
        {
            isConnected = false;
            hardwareSynced = false;

            ledReportMask = 0;
            receivedLockState = false;

            StopJoystick();

            Debug.LogWarning(
                "[QuestUdpBridge] 硬體通訊逾時"
            );
        }

        // 定期傳送 PING，讓 Python 確認 Quest 的 IP
        if (
            heartbeatInterval > 0f &&
            now >= nextHeartbeatTime
        )
        {
            SendHeartbeat();

            nextHeartbeatTime =
                now + heartbeatInterval;
        }

        // 開局重送 RESET，直到 Arduino 回傳 LOCKED
        if (startupResetPending)
        {
            if (now >= nextRetryTime)
            {
                SendResetLock();

                nextRetryTime =
                    now + commandRetryInterval;
            }

            return;
        }

        // 定期確認 LED、鏡子及密碼板的狀態
        if (
            syncInterval > 0f &&
            now >= nextSyncTime
        )
        {
            RequestPotSync();

            nextSyncTime =
                now + syncInterval;
        }

        // ====================================================================
        // ★★★ [2026/12/15 18:48 MODIFIED] 依序重送全暗、搖桿單燈、按鈕板單燈指令 ★★★
        // ====================================================================
        if (now >= nextRetryTime)
        {
            nextRetryTime =
                now + commandRetryInterval;


            // 階段 4（大娃娃機投幣後）：未確認只亮 LED 6 前，持續重送 SETMASK:0000010
            if (
                isControlUnlocked &&
                joystickUnlockRequested &&
                !keypadUnlockRequested &&
                (!isJoystickUnlocked || ledMask != "0000010")
            )
            {
                SendToArduino("SETMASK:1111110");
            }

            // 階段 5（夾完玩偶後）：未確認只亮 LED 7 前，持續重送 SETMASK:0000001
            if (
                isControlUnlocked &&
                keypadUnlockRequested &&
                (!isKeypadUnlocked || ledMask != "1111111")
            )
            {
                SendToArduino("SETMASK:1111111");
            }
        }
        // ====================================================================
        // ★★★ [2026/12/15 18:48 END] ★★★
        // ====================================================================
    }

    void ClearAllMirrorHighlights()
    {
        if (mirrors == null) return;

        for (int i = 0; i < mirrors.Length; i++)
        {
            if (mirrors[i] != null)
            {
                mirrors[i].SetSelected(false);
            }
        }
    }

    // ==================================================
    // 13. LED State Synchronization
    // [2026/12/15 ADD]
    // ==================================================

    void HandleLEDReport(string msg)
    {
        string[] parts = msg.Substring(4).Split(',');

        if (parts.Length != 2) return;

        if (!int.TryParse(parts[0], out int index))
            return;

        if (index < 1 || index > 7)
            return;

        if (parts[1] != "0" && parts[1] != "1")
            return;

        bool on = parts[1] == "1";

        ledStates[index - 1] = on;

        // 記錄已收到哪些 LED 的狀態
        ledReportMask |= 1 << (index - 1);

        if (index == 6)
        {
            isJoystickUnlocked =
                on && isControlUnlocked;

            if (!isJoystickUnlocked)
                StopJoystick();

            // 非重置模式下允許恢復既有硬體狀態
            if (
                !lockOnGameStart &&
                isJoystickUnlocked
            )
            {
                joystickUnlockRequested = true;
            }
        }

        if (index == 7)
        {
            isKeypadUnlocked =
                on && isControlUnlocked;

            if (
                !lockOnGameStart &&
                isKeypadUnlocked
            )
            {
                keypadUnlockRequested = true;
            }
        }

        // 將七顆 LED 狀態整理成 Inspector 可讀格式
        StringBuilder mask = new StringBuilder(7);

        for (int i = 0; i < ledStates.Length; i++)
        {
            mask.Append(
                ledStates[i] ? '1' : '0'
            );
        }

        ledMask = mask.ToString();

        RefreshSyncStatus();
    }

    void RefreshSyncStatus()
    {
        // 127 = 二進位 1111111，代表七顆 LED 均已回報
        hardwareSynced =
            isConnected &&
            !startupResetPending &&
            receivedLockState &&
            ledReportMask == 127;
    }

    // ==================================================
    // 14. Mirror Control
    // ==================================================

    void SelectMirror(int index)
    {
        if (mirrors == null) return;

        if (index < 0 || index >= mirrors.Length)
            return;

        selectedMirror = index;

        for (int i = 0; i < mirrors.Length; i++)
        {
            if (mirrors[i] != null)
            {
                mirrors[i].SetSelected(i == index);
            }
        }
    }

    void HandleMirrorMessage(string msg)
    {
        string[] parts = msg.Substring(1).Split(':');

        if (parts.Length != 2) return;

        if (
            int.TryParse(parts[0], out int index) &&
            int.TryParse(parts[1], out int rawValue)
        )
        {
            if (
                mirrors != null &&
                index >= 0 &&
                index < mirrors.Length &&
                mirrors[index] != null
            )
            {
                potentiometerValue =
                    Mathf.Clamp(rawValue, 0, 1023);

                mirrors[index].SetPotentiometerValue(
                    potentiometerValue
                );
            }
        }
    }

    // ==================================================
    // 15. Joystick and Claw Machine Control
    // [2026/12/15 MODIFIED]
    // ==================================================

    void HandleJoystickMessage(string msg)
    {
        string[] parts = msg.Substring(4).Split(',');

        if (parts.Length != 2) return;

        if (
            float.TryParse(
                parts[0],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out float jx
            ) &&
            float.TryParse(
                parts[1],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out float jy
            )
        )
        {
            if (
                !isControlUnlocked ||
                !joystickUnlockRequested ||
                !isJoystickUnlocked
            )
            {
                StopJoystick();

                return;
            }

            // 避免異常浮點數造成物件 Transform 錯誤
            if (
                float.IsNaN(jx) ||
                float.IsInfinity(jx) ||
                float.IsNaN(jy) ||
                float.IsInfinity(jy)
            )
            {
                StopJoystick();

                return;
            }

            joystickValue = new Vector2(
                Mathf.Clamp(jx, -1f, 1f),
                Mathf.Clamp(jy, -1f, 1f)
            );

            lastJoystickTime = Time.unscaledTime;

            joystickInputActive = true;

            if (clawMachine != null)
            {
                clawMachine.SetJoystickInput(
                    joystickValue
                );
            }
        }
    }

    void CheckJoystickTimeout()
    {
        if (
            joystickInputActive &&
            Time.unscaledTime - lastJoystickTime >
            joystickTimeout
        )
        {
            StopJoystick();
        }
    }

    void StopJoystick()
    {
        joystickValue = Vector2.zero;

        joystickInputActive = false;

        if (clawMachine != null)
        {
            clawMachine.SetJoystickInput(
                Vector2.zero
            );
        }
    }

    // ====================================================================
    // ★★★ [2026/12/15 18:48 MODIFIED] 鏡子解鎖後全暗 -> 投幣亮搖桿 -> 夾完亮按鈕板 ★★★
    // ====================================================================

    // 綁定到 laser_emitter 的 On Puzzle Solved ()：雷射謎題完成後熄滅全部 7 顆 LED
    [ContextMenu("測試：熄滅全部 LED (SETMASK:0000000)")]
    public void TurnOffAllLEDs()
    {
        allLedsOffRequested = true;
        joystickUnlockRequested = false;
        keypadUnlockRequested = false;
        StopJoystick();

        Debug.Log("[QuestUdpBridge] 鏡子謎題解開，熄滅全部 LED (SETMASK:0000000)");
    }

    // 由 MiniClawPortal 投幣成功後呼叫：只亮搖桿 LED 6
    [ContextMenu("測試：只亮搖桿 LED (SETMASK:0000010)")]
    public void ActivateJoystickOnlyMode()
    {
        if (!isControlUnlocked)
        {
            Debug.LogWarning("[QuestUdpBridge] 尚未完成按鈕謎題，拒絕解鎖搖桿");
            return;
        }

        allLedsOffRequested = false;
        joystickUnlockRequested = true;
        keypadUnlockRequested = false;

        Debug.Log("[QuestUdpBridge] 切換為大娃娃機搖桿模式 (SETMASK:0000010)");
        SendToArduino("SETMASK:0000010");
    }

    // 綁定到 prizeExit 的 On Prize Won ()：夾完玩偶後熄滅搖桿燈，只亮按鈕板 LED 7
    [ContextMenu("測試：啟用 Arduino 密碼板 (只亮 LED 7)")]
    public void EnableArduinoKeypad()
    {
        if (!isControlUnlocked)
        {
            Debug.LogWarning("[QuestUdpBridge] 尚未完成前置謎題，拒絕解鎖密碼板");
            return;
        }

        allLedsOffRequested = false;
        joystickUnlockRequested = false;
        keypadUnlockRequested = true;
        StopJoystick();

        Debug.Log("[QuestUdpBridge] 夾到玩偶，通知 Arduino 亮起按鈕板 (SETMASK:0000001)");
        SendToArduino("SETMASK:0000001");
    }
    // ====================================================================
    // ★★★ [2026/12/15 18:48 END] ★★★
    // ====================================================================

    // ==================================================
    // 17. UDP Transmission
    // ==================================================

    public void SendToArduino(string message)
    {
        if (
            udpClient == null ||
            string.IsNullOrEmpty(pcIpAddress) ||
            string.IsNullOrEmpty(message)
        )
        {
            return;
        }

        try
        {
            byte[] data =
                Encoding.UTF8.GetBytes(message);

            udpClient.Send(
                data,
                data.Length,
                pcIpAddress,
                pcPort
            );

            lastSentMessage = message;

            // PING、SYNC 定期傳送，不必一直印出
            if (message != "PING" && message != "SYNC")
            {
                Debug.Log(
                    $"[QuestUdpBridge TX] {message}"
                );
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                $"[QuestUdpBridge] 傳送失敗 ({message}): {e.Message}"
            );
        }
    }

    void SendHeartbeat()
    {
        SendToArduino("PING");
    }

    void SendResetLock()
    {
        SendToArduino("RESET");
    }

    void RequestPotSync()
    {
        SendToArduino("SYNC");
    }

    // ==================================================
    // 18. Stop Communication
    // ==================================================

    void StopUdp()
    {
        isRunning = false;

        if (udpClient != null)
        {
            udpClient.Close();

            udpClient = null;
        }

        if (receiveThread != null)
        {
            if (receiveThread.IsAlive)
            {
                receiveThread.Join(600);
            }

            receiveThread = null;
        }

        while (incomingQueue.TryDequeue(out _))
        {
        }

        StopJoystick();

        isConnected = false;
        hardwareSynced = false;
    }

    void OnDisable()
    {
        StopUdp();
    }

    void OnApplicationQuit()
    {
        StopUdp();
    }

    void OnDestroy()
    {
        StopUdp();
    }
}