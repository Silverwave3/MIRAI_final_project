using UnityEngine;
using UnityEngine.Events;

public class CreditsScroller : MonoBehaviour
{
    [Header("捲動位置與速度設定")]
    public float startY = -350f;
    public float endY = 500f;
    public float scrollSpeed = 60f;

    [Header("名單捲完後觸發事件（選填）")]
    public UnityEvent onCreditsFinished;

    private RectTransform rectTransform;
    private bool hasFinished = false;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    void OnEnable()
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        hasFinished = false;
        Vector2 pos = rectTransform.anchoredPosition;
        pos.y = startY;
        rectTransform.anchoredPosition = pos;
    }

    void Update()
    {
        if (hasFinished || rectTransform == null) return;

        Vector2 pos = rectTransform.anchoredPosition;
        pos.y += scrollSpeed * Time.deltaTime;
        rectTransform.anchoredPosition = pos;

        if (pos.y >= endY)
        {
            hasFinished = true;
            onCreditsFinished?.Invoke();
        }
    }
}