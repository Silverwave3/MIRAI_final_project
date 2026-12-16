using UnityEngine;
using UnityEngine.Events;

public class ClawPrizeExit : MonoBehaviour
{
    public string prizeTag = "Prize";
    public UnityEvent onPrizeWon;

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(prizeTag))
        {
            Debug.Log("[ClawMachine] 獎品成功掉出出貨口！");
            onPrizeWon?.Invoke();
        }
    }
}