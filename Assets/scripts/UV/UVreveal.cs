using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class UVRevealTarget : MonoBehaviour
{
    public static readonly List<UVRevealTarget> AllTargets = new List<UVRevealTarget>();

    [Header("淡入淡出設定")]
    public float fadeSpeed = 5f;
    [Range(0f, 1f)] public float maxAlpha = 1f;

    private TMP_Text tmpText;
    private float targetAlpha = 0f;
    private float currentAlpha = 0f;

    void OnEnable()
    {
        if (!AllTargets.Contains(this))
            AllTargets.Add(this);
    }

    void OnDisable()
    {
        AllTargets.Remove(this);
    }

    void Awake()
    {
        tmpText = GetComponent<TMP_Text>();
        if (tmpText == null)
            tmpText = GetComponentInChildren<TMP_Text>();

        ApplyAlpha(0f);
    }

    // 由 UVFlashlight 每幀呼叫，傳入 0~1 的照射強度
    public void Illuminate(float intensity)
    {
        float desired = Mathf.Clamp01(intensity) * maxAlpha;
        if (desired > targetAlpha)
            targetAlpha = desired;
    }

    void LateUpdate()
    {
        currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, fadeSpeed * Time.deltaTime);
        ApplyAlpha(currentAlpha);

        // 清除本幀目標透明度，若光束移開就會自動淡出
        targetAlpha = 0f;
    }

    void ApplyAlpha(float a)
    {
        if (tmpText != null)
            tmpText.alpha = a;
    }
}