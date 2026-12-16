using UnityEngine;

public class LaserTargetMaterial : MonoBehaviour
{
    [Header("材質設定")]
    [Tooltip("可留空，程式會自動抓取此物件（或子物件）的 Renderer")]
    public Renderer targetRenderer;
    [Tooltip("可留空，程式會自動記住原本的材質")]
    public Material normalMaterial;
    public Material hitMaterial;

    void Awake()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponentInChildren<Renderer>();

        if (normalMaterial == null && targetRenderer != null)
            normalMaterial = targetRenderer.sharedMaterial;
    }

    // 切換成被射中／解鎖後的材質
    public void SetHitMaterial()
    {
        if (targetRenderer != null && hitMaterial != null)
            targetRenderer.sharedMaterial = hitMaterial;
    }

    // 恢復原本的未啟動材質
    public void SetNormalMaterial()
    {
        if (targetRenderer != null && normalMaterial != null)
            targetRenderer.sharedMaterial = normalMaterial;
    }
}