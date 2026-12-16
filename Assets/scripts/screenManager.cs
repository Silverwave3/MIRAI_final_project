using System.Collections;
using UnityEngine;
using TMPro;

public class ScreenHintManager : MonoBehaviour
{
    public static ScreenHintManager Instance { get; private set; }

    [Header("UI 元件綁定")]
    public CanvasGroup canvasGroup;
    public TextMeshProUGUI hintText;

    [Header("顯示時間設定（秒）")]
    public float fadeDuration = 0.25f;
    public float displayDuration = 2.5f;

    private Coroutine currentRoutine;

    void Awake()
    {
        if (Instance == null)
            Instance = this;

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;
    }

    /// <summary>
    /// 顯示上方提示文字（可直接從 Inspector 事件呼叫並輸入文字）
    /// </summary>
    public void ShowHint(string message)
    {
        if (hintText == null || canvasGroup == null) return;

        hintText.text = message;

        if (currentRoutine != null)
            StopCoroutine(currentRoutine);

        currentRoutine = StartCoroutine(FadeAndDisplayRoutine());
    }

    private IEnumerator FadeAndDisplayRoutine()
    {
        // 淡入
        float startAlpha = canvasGroup.alpha;
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, t / fadeDuration);
            yield return null;
        }
        canvasGroup.alpha = 1f;

        // 停留顯示
        yield return new WaitForSeconds(displayDuration);

        // 淡出
        t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, t / fadeDuration);
            yield return null;
        }
        canvasGroup.alpha = 0f;
        currentRoutine = null;
    }
}