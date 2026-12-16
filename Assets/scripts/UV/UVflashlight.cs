using UnityEngine;

public class UVFlashlight : MonoBehaviour
{
    [Header("紫光燈設定")]
    public Light uvSpotLight;              // 拖入手電筒前端的 Spot Light
    public bool isOn = true;               // 預設開啟（解鎖出現後拿起來就能直接照）

    [Header("照射偵測參數")]
    public float maxRange = 6f;            // 有效顯影距離（公尺）
    [Range(5f, 90f)]
    public float beamAngle = 35f;          // 有效顯影角度（建議與 Spot Light 的 Spot Angle 相近）
    public bool checkWallOcclusion = true; // 防止隔牆照到其他房間
    public LayerMask obstacleLayers = ~0;  // 會擋住光線的圖層

    void Start()
    {
        SyncLightState();
    }

    // 可選：綁定到 XR Grab Interactable 的 Activated 事件讓扳機鍵切換開關
    public void ToggleLight()
    {
        isOn = !isOn;
        SyncLightState();
    }

    void SyncLightState()
    {
        if (uvSpotLight != null)
            uvSpotLight.enabled = isOn;
    }

    void Update()
    {
        if (!isOn || uvSpotLight == null) return;

        Transform origin = uvSpotLight.transform;
        float halfAngle = beamAngle * 0.5f;

        for (int i = 0; i < UVRevealTarget.AllTargets.Count; i++)
        {
            UVRevealTarget target = UVRevealTarget.AllTargets[i];
            if (target == null) continue;

            Vector3 toTarget = target.transform.position - origin.position;
            float dist = toTarget.magnitude;

            if (dist > maxRange || dist < 0.01f) continue;

            float angle = Vector3.Angle(origin.forward, toTarget);
            if (angle > halfAngle) continue;

            // 射線長度刻意縮短 0.1m，避免打到貼在數字背後的牆壁
            if (checkWallOcclusion && dist > 0.15f)
            {
                if (Physics.Raycast(origin.position, toTarget.normalized, dist - 0.1f, obstacleLayers, QueryTriggerInteraction.Ignore))
                    continue;
            }

            // 越靠近光束中心越清晰
            float edgeFactor = Mathf.Clamp01(1f - (angle / halfAngle));
            float intensity = Mathf.SmoothStep(0f, 1f, edgeFactor * 1.5f);
            target.Illuminate(intensity);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (uvSpotLight == null) return;
        Gizmos.color = new Color(0.6f, 0.2f, 1f, 0.8f);
        Gizmos.DrawRay(uvSpotLight.transform.position, uvSpotLight.transform.forward * maxRange);
    }
}