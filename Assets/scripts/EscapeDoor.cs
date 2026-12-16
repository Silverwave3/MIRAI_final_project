using UnityEngine;
using UnityEngine.Events;

public class EscapeDoorController : MonoBehaviour
{
    [Header("要消失的門物件（留空則隱藏掛載此腳本的物件本身）")]
    public GameObject doorObjectToHide;

    [Header("門消失後要出現的兩個物件")]
    public GameObject[] objectsToAppear = new GameObject[2];
    [Tooltip("勾選後，進入 Play 模式時會自動先把上方物件隱藏")]
    public bool hideAppearObjectsOnStart = true;

    [Header("開門音效與額外事件")]
    public UnityEvent onDoorOpened;

    private bool isOpened = false;

    void Awake()
    {
        if (doorObjectToHide == null)
            doorObjectToHide = gameObject;

        if (hideAppearObjectsOnStart && objectsToAppear != null)
        {
            for (int i = 0; i < objectsToAppear.Length; i++)
            {
                if (objectsToAppear[i] != null)
                    objectsToAppear[i].SetActive(false);
            }
        }
    }

    [ContextMenu("測試：門消失並顯示物件")]
    public void OpenDoor()
    {
        if (isOpened) return;
        isOpened = true;
        Debug.Log("[EscapeDoor] 密碼正確，大門已消失並顯示指定物件！");

        // 1. 先讓兩個目標物件出現
        if (objectsToAppear != null)
        {
            for (int i = 0; i < objectsToAppear.Length; i++)
            {
                if (objectsToAppear[i] != null)
                    objectsToAppear[i].SetActive(true);
            }
        }

        // 2. 觸發外部事件（例如解鎖 VictoryTrigger 通關點擊）
        onDoorOpened?.Invoke();

        // 3. 最後隱藏大門（避免腳本掛在門上時提早停用自己）
        if (doorObjectToHide != null)
            doorObjectToHide.SetActive(false);
    }
}