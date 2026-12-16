using UnityEngine;
using UnityEngine.InputSystem;

public class passThrough : MonoBehaviour
{
    public enum PassthroughState
    {
        Off,                 // 純 VR 密室模式
        FullPassthrough,     // 按鍵 1：全畫面通透模式
        BottomRightCorner    // 按鍵 2：只有右下角通透模式
    }

    [Header("AR / VR 通透核心元件")]
    [Tooltip("場景中的 Main Camera（留空會自動抓 Camera.main）")]
    public Camera targetCamera;
    [Tooltip("請拖入場景中原本的通透元件（若無則保持 None 即可）")]
    public Behaviour passthroughComponent;
    [Tooltip("Main Camera 底下的右下角挖洞 Quad（passthrough）")]
    public GameObject cornerPassthroughWindow;

    [Header("全通透時要隱藏的虛擬房間物件（必填才會看到黑背景）")]
    [Tooltip("請將 main room、structure 等房間物件拖入此清單")]
    public GameObject[] virtualRoomsToHideInFullMode;

    [Header("雙按鍵設定（VR 手把）")]
    public InputActionProperty fullPassthroughAction = new InputActionProperty(
        new InputAction("ToggleFullPassthrough", InputActionType.Button, "<XRController>{LeftHand}/thumbstickClicked")
    );

    public InputActionProperty cornerPassthroughAction = new InputActionProperty(
        new InputAction("ToggleCornerPassthrough", InputActionType.Button, "<XRController>{RightHand}/thumbstickClicked")
    );

    [Header("Unity 編輯器鍵盤測試快捷鍵")]
    public bool enableEditorKeyboardTest = true;

    [Header("目前狀態（唯讀檢視）")]
    [SerializeField] private PassthroughState currentState = PassthroughState.Off;

    private CameraClearFlags originalClearFlags;
    private Color originalBackgroundColor;
    private bool hasSavedCameraDefaults = false;

    void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera != null)
        {
            originalClearFlags = targetCamera.clearFlags;
            originalBackgroundColor = targetCamera.backgroundColor;
            hasSavedCameraDefaults = true;
        }
    }

    void OnEnable()
    {
        if (fullPassthroughAction.action != null)
        {
            fullPassthroughAction.action.performed += OnFullPassthroughPressed;
            fullPassthroughAction.action.Enable();
        }

        if (cornerPassthroughAction.action != null)
        {
            cornerPassthroughAction.action.performed += OnCornerPassthroughPressed;
            cornerPassthroughAction.action.Enable();
        }

        ApplyState(currentState);
    }

    void OnDisable()
    {
        if (fullPassthroughAction.action != null)
        {
            fullPassthroughAction.action.performed -= OnFullPassthroughPressed;
            fullPassthroughAction.action.Disable();
        }

        if (cornerPassthroughAction.action != null)
        {
            cornerPassthroughAction.action.performed -= OnCornerPassthroughPressed;
            cornerPassthroughAction.action.Disable();
        }
    }

    void Update()
    {
        if (!enableEditorKeyboardTest || Keyboard.current == null)
            return;

        if (Keyboard.current.f1Key.wasPressedThisFrame)
            ToggleFullPassthrough();

        if (Keyboard.current.f2Key.wasPressedThisFrame)
            ToggleCornerPassthrough();
    }

    void OnFullPassthroughPressed(InputAction.CallbackContext ctx) => ToggleFullPassthrough();
    void OnCornerPassthroughPressed(InputAction.CallbackContext ctx) => ToggleCornerPassthrough();

    [ContextMenu("測試：切換全畫面通透 (F1)")]
    public void ToggleFullPassthrough()
    {
        SetPassthroughState(
            currentState == PassthroughState.FullPassthrough
                ? PassthroughState.Off
                : PassthroughState.FullPassthrough
        );
    }

    [ContextMenu("測試：切換只有右下角通透 (F2)")]
    public void ToggleCornerPassthrough()
    {
        SetPassthroughState(
            currentState == PassthroughState.BottomRightCorner
                ? PassthroughState.Off
                : PassthroughState.BottomRightCorner
        );
    }

    public void SetPassthroughState(PassthroughState newState)
    {
        currentState = newState;
        ApplyState(currentState);
        Debug.Log($"[passThrough] 目前通透模式切換為: {currentState}");
    }

    void ApplyState(PassthroughState state)
    {
        bool enablePassthrough = (state != PassthroughState.Off);
        bool showCornerWindow = (state == PassthroughState.BottomRightCorner);
        bool hideVirtualRooms = (state == PassthroughState.FullPassthrough);

        if (passthroughComponent != null)
            passthroughComponent.enabled = enablePassthrough;

        if (cornerPassthroughWindow != null)
            cornerPassthroughWindow.SetActive(showCornerWindow);

        if (virtualRoomsToHideInFullMode != null)
        {
            for (int i = 0; i < virtualRoomsToHideInFullMode.Length; i++)
            {
                if (virtualRoomsToHideInFullMode[i] != null)
                    virtualRoomsToHideInFullMode[i].SetActive(!hideVirtualRooms);
            }
        }

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera != null)
        {
            if (enablePassthrough)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }
            else if (hasSavedCameraDefaults)
            {
                targetCamera.clearFlags = originalClearFlags;
                targetCamera.backgroundColor = originalBackgroundColor;
            }
        }
    }
}