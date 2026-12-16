using UnityEngine;

public class PotentiometerMirror : MonoBehaviour
{
    public enum ControlMode
    {
        RelativeFromCurrent, // 推薦：以開始轉動時的旋鈕位置為基準平滑加減角度（完全不閃跳）
        AbsoluteRange        // 傳統：直接將 0~1023 對應到 minAngle ~ maxAngle
    }

    [Header("控制模式（解決一轉動就閃跳）")]
    public ControlMode controlMode = ControlMode.RelativeFromCurrent;
    [Tooltip("相對模式下，旋鈕轉滿一圈（1024格）對應鏡子旋轉幾度")]
    public float degreesPerFullSweep = 180f;

    [Header("旋轉軸與角度限制（相對於場景初始擺放角度）")]
    public Vector3 rotationAxis = Vector3.up; // 左右轉填 (0,1,0)、上下仰角填 (1,0,0)
    public float minAngleOffset = -90f;
    public float maxAngleOffset = 90f;
    public float smoothSpeed = 15f;

    [Header("選取提示（選填）")]
    public GameObject selectedIndicator;      // 選中該面鏡子時亮起的外框或指示燈

    private Quaternion baseLocalRotation;
    private float currentAngleOffset = 0f;
    private float targetAngleOffset = 0f;

    private bool isSelected = false;
    private bool hasAnchor = false;
    private int anchorRawValue = 0;
    private float anchorAngleOffset = 0f;

    void Awake()
    {
        // 記住編輯器裡擺好的初始角度，確保起始偏移量永遠是 0 度
        baseLocalRotation = transform.localRotation;
        currentAngleOffset = 0f;
        targetAngleOffset = 0f;

        if (selectedIndicator != null)
            selectedIndicator.SetActive(false);
    }

    void Update()
    {
        if (smoothSpeed > 0f)
            currentAngleOffset = Mathf.Lerp(currentAngleOffset, targetAngleOffset, Time.deltaTime * smoothSpeed);
        else
            currentAngleOffset = targetAngleOffset;

        Vector3 axis = rotationAxis.sqrMagnitude > 0.001f ? rotationAxis.normalized : Vector3.up;
        transform.localRotation = baseLocalRotation * Quaternion.AngleAxis(currentAngleOffset, axis);
    }

    // 由 QuestUdpBridge 收到 SEL:index 時呼叫
    public void SetSelected(bool selected)
    {
        // [2026/12/15 MODIFIED]
        // 只有真正切換到這面鏡子時，才重置旋鈕基準點
        if (selected && !isSelected)
        {
            hasAnchor = false;
        }

        isSelected = selected;

        if (selectedIndicator != null)
            selectedIndicator.SetActive(selected);
    }

    // 由 QuestUdpBridge 收到 M{index}:{rawVal} 時呼叫
    public void SetPotentiometerValue(int rawValue)
    {
        rawValue = Mathf.Clamp(rawValue, 0, 1023);

        if (controlMode == ControlMode.RelativeFromCurrent)
        {
            // 第一下轉動時，把旋鈕當下的讀數設為基準零點
            if (!hasAnchor)
            {
                anchorRawValue = rawValue;
                anchorAngleOffset = targetAngleOffset;
                hasAnchor = true;
                return;
            }

            float deltaNormalized = (rawValue - anchorRawValue) / 1023f;
            float nextOffset = anchorAngleOffset + deltaNormalized * degreesPerFullSweep;
            targetAngleOffset = Mathf.Clamp(nextOffset, minAngleOffset, maxAngleOffset);
        }
        else
        {
            float t = rawValue / 1023f;
            targetAngleOffset = Mathf.Lerp(minAngleOffset, maxAngleOffset, t);
        }
    }
}