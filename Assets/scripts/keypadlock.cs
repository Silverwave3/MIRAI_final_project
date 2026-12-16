using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using TMPro;

public class KeypadLock : MonoBehaviour
{
    [Header("密碼設定")]
    public string correctCode = "1234";
    public TMP_Text displayText;
    public Color normalColor = Color.white;
    public Color successColor = Color.green;
    public Color errorColor = Color.red;

    [Header("解鎖與錯誤事件")]
    public UnityEvent onUnlocked;
    public UnityEvent onWrongCode;

    private string currentInput = "";
    private bool isUnlocked = false;
    private bool isShowingFeedback = false;

    void Start()
    {
        ResetDisplay();
    }

    public void PressKey(string digit)
    {
        if (isUnlocked || isShowingFeedback) return;
        if (currentInput.Length >= correctCode.Length) return;

        currentInput += digit;
        UpdateDisplay(currentInput, normalColor);
    }

    public void ClearCode()
    {
        if (isUnlocked || isShowingFeedback) return;
        currentInput = "";
        ResetDisplay();
    }

    public void SubmitCode()
    {
        if (isUnlocked || isShowingFeedback) return;

        if (currentInput == correctCode)
        {
            isUnlocked = true;
            UpdateDisplay("OPEN", successColor);
            onUnlocked?.Invoke();
        }
        else
        {
            onWrongCode?.Invoke();
            StartCoroutine(ShowErrorAndReset());
        }
    }

    private IEnumerator ShowErrorAndReset()
    {
        isShowingFeedback = true;
        UpdateDisplay("ERR", errorColor);
        yield return new WaitForSeconds(1f);
        currentInput = "";
        isShowingFeedback = false;
        ResetDisplay();
    }

    private void ResetDisplay()
    {
        UpdateDisplay(new string('-', correctCode.Length), normalColor);
    }

    private void UpdateDisplay(string text, Color color)
    {
        if (displayText != null)
        {
            displayText.text = text;
            displayText.color = color;
        }
    }
}