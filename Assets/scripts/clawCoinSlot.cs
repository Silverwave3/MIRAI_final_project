using UnityEngine;

public class ClawCoinSlot : MonoBehaviour
{
    public ClawMachineController clawMachine;
    public string coinTag = "Coin";

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(coinTag)) return;

        if (clawMachine != null)
            clawMachine.InsertCoin();

        // 消耗硬幣（若希望硬幣可重複撿起，可改為將硬幣傳送回桌上）
        Destroy(other.gameObject);
    }
}