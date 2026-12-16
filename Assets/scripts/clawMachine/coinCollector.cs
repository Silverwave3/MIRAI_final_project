using UnityEngine;
using UnityEngine.Events;

public class CoinCollector : MonoBehaviour
{
    public static int coinCount = 0;



    [Header("重複領取設定")]
    public bool hideOnCollect = false;      // 取消勾選，金幣就不會消失、可反覆拿
    public int maxCarryCoins = 1;           // 身上最多同時持有幾枚（用掉後才能再拿，避免連點洗數量）
    public float collectCooldown = 0.5f;    // 防手把連點冷卻秒數

    [Header("撿取回饋（可接音效）")]
    public UnityEvent onCollected;

    private float lastCollectTime = -10f;

    // 每次進入 Play 模式自動歸零，避免殘留上一輪的金幣數
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ResetCoinCount()
    {
        coinCount = 0;
    }

    public static bool HasCoin() => coinCount > 0;

    public static void UseCoin()
    {
        if (coinCount > 0) coinCount--;
    }

    // 綁定到 XR Simple Interactable 的 Select Entered
    [ContextMenu("測試：撿起金幣")]
    public void CollectCoin()
    {
        if (Time.time - lastCollectTime < collectCooldown) return;

        if (maxCarryCoins > 0 && coinCount >= maxCarryCoins)
        {
            Debug.Log($"[Inventory] 身上已經有 {coinCount} 枚金幣了，請先去小娃娃機使用！");
            return;
        }

        lastCollectTime = Time.time;
        coinCount++;
        Debug.Log($"[Inventory] 已取得金幣！目前身上共有 {coinCount} 枚");
        onCollected?.Invoke();

        if (hideOnCollect)
            gameObject.SetActive(false);
    }
}