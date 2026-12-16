using UnityEngine;

public class FloatingEffect : MonoBehaviour
{
    [Header("漂浮參數")]
    [Tooltip("上下浮動的距離（公尺），建議 0.03 ~ 0.06 避免雷射脫離鏡面")]
    public float amplitude = 0.05f;

    [Tooltip("漂浮速度，數值越大上下越快")]
    public float frequency = 1.5f;

    [Tooltip("勾選後每面鏡子的起伏節奏會自然錯開")]
    public bool randomizePhase = true;

    private Vector3 startLocalPos;
    private float phaseOffset;

    void Start()
    {
        startLocalPos = transform.localPosition;
        phaseOffset = randomizePhase ? Random.Range(0f, Mathf.PI * 2f) : 0f;
    }

    void Update()
    {
        float offsetY = Mathf.Sin(Time.time * frequency + phaseOffset) * amplitude;
        transform.localPosition = new Vector3(
            startLocalPos.x,
            startLocalPos.y + offsetY,
            startLocalPos.z
        );
    }
}