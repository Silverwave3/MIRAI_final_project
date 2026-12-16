using UnityEngine;

public class HideAtStartOnly : MonoBehaviour
{
    void Awake()
    {
        if (Time.frameCount <= 10)
            gameObject.SetActive(false);
    }

    void OnEnable()
    {
        // 只在剛開局的前 10 幀內阻擋自動現形，之後玩家按開始按鈕時可正常開啟
        if (Time.frameCount <= 10)
            gameObject.SetActive(false);
    }
}