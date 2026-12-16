using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class UVFlashlightEquip : MonoBehaviour
{
    [Header("手電筒物件設定")]
    public GameObject handFlashlight;        // 掛在左手或右手控制器底下的手電筒物件
    public UVFlashlight uvFlashlightScript;  // 手電筒上的 UVFlashlight 腳本（留空會自動抓取）

    [Header("狀態設定")]
    public bool hasFlashlight = false;       // 是否已取得手電筒
    public bool autoEquipOnUnlock = false;   // 拿到瞬間是否直接拿出來（預設 false，等玩家按鍵）
    public bool isEquipped = false;          // 目前是否拿在手上並開啟

#if ENABLE_INPUT_SYSTEM
    [Header("切換按鍵（預設：Quest 左手 X 鍵 / 鍵盤 F 鍵）")]
    public InputAction toggleAction = new InputAction("ToggleFlashlight", InputActionType.Button);
#endif

    [Header("事件回饋（可接音效或提示文字）")]
    public UnityEvent onUnlocked;
    public UnityEvent onToggleOn;
    public UnityEvent onToggleOff;

    void Awake()
    {
#if ENABLE_INPUT_SYSTEM
        // 若 Inspector 沒手動指定按鍵，預設綁定左手 X 鍵與鍵盤 F 鍵
        if (toggleAction.bindings.Count == 0)
        {
            toggleAction.AddBinding("<XRController>{LeftHand}/primaryButton");
            toggleAction.AddBinding("<Keyboard>/f");
        }
#endif

        if (handFlashlight != null)
        {
            if (uvFlashlightScript == null)
                uvFlashlightScript = handFlashlight.GetComponent<UVFlashlight>();

            handFlashlight.SetActive(false);
        }
        isEquipped = false;
    }

    void OnEnable()
    {
#if ENABLE_INPUT_SYSTEM
        toggleAction.performed += OnTogglePerformed;
        toggleAction.Enable();
#endif
    }

    void OnDisable()
    {
#if ENABLE_INPUT_SYSTEM
        toggleAction.performed -= OnTogglePerformed;
        toggleAction.Disable();
#endif
    }

#if ENABLE_INPUT_SYSTEM
    private void OnTogglePerformed(InputAction.CallbackContext ctx)
    {
        ToggleFlashlight();
    }
#else
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F))
            ToggleFlashlight();
    }
#endif

    // 取得手電筒時呼叫（接在 prizeExit 或撿取手電筒的事件上）
    [ContextMenu("測試：解鎖手電筒")]
    public void UnlockFlashlight()
    {
        if (hasFlashlight) return;
        hasFlashlight = true;
        Debug.Log("[UVFlashlight] 已獲得紫光手電筒！按下 X 鍵（或鍵盤 F）即可拿出並開啟。");
        onUnlocked?.Invoke();

        if (autoEquipOnUnlock && !isEquipped)
            ToggleFlashlight();
    }

    // 切換拿出並開啟 / 收起並關閉
    [ContextMenu("測試：切換拿出/收起")]
    public void ToggleFlashlight()
    {
        if (!hasFlashlight || handFlashlight == null) return;

        isEquipped = !isEquipped;
        handFlashlight.SetActive(isEquipped);

        if (uvFlashlightScript != null)
        {
            uvFlashlightScript.isOn = isEquipped;
            if (uvFlashlightScript.uvSpotLight != null)
                uvFlashlightScript.uvSpotLight.enabled = isEquipped;
        }

        if (isEquipped) onToggleOn?.Invoke();
        else onToggleOff?.Invoke();
    }
}