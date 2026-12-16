using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(LineRenderer))]
public class LaserPuzzleEmitter : MonoBehaviour
{
    [Tooltip("鏡子反光面朝向的本地軸（藍箭頭 +Z 填 0,0,1；反方向填 0,0,-1）")]
    public Vector3 mirrorFrontAxis = Vector3.forward;

    [Header("雷射參數")]
    public int maxBounces = 6;
    public float maxDistance = 30f;
    public LayerMask hitLayers = ~0; // 建議取消勾選 UI 與 Ignore Raycast 圖層

    [Header("Tag 名稱")]
    public string mirrorTag = "Mirror";
    public string targetTag = "LaserTarget";

    [Header("解謎判定")]
    [Tooltip("雷射需穩定照在終點幾秒才算過關，避免快速轉過去時誤觸發")]
    public float requiredHoldTime = 0.5f;
    public UnityEvent onPuzzleSolved;
    // [2026/12/15 ADD]
    [Header("前置謎題解鎖條件")]
    public QuestUdpBridge networkBridge;

    private LineRenderer lineRenderer;
    private readonly List<Vector3> points = new List<Vector3>();
    private float holdTimer = 0f;
    private bool isSolved = false;
    // [2026/12/15 18:35 ADD] 透過監聽 QuestUdpBridge 事件同步解鎖狀態
    private bool isMirrorControlUnlocked = false;

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
    }

    // [2026/12/15 18:35 ADD] 訂閱 QuestUdpBridge 既有的鎖定／解鎖事件
    void OnEnable()
    {
        if (networkBridge != null)
        {
            networkBridge.onSystemLocked?.AddListener(HandleSystemLocked);
            networkBridge.onSystemUnlocked?.AddListener(HandleSystemUnlocked);
        }
    }

    void OnDisable()
    {
        if (networkBridge != null)
        {
            networkBridge.onSystemLocked?.RemoveListener(HandleSystemLocked);
            networkBridge.onSystemUnlocked?.RemoveListener(HandleSystemUnlocked);
        }
    }

    void HandleSystemLocked()
    {
        isMirrorControlUnlocked = false;
        holdTimer = 0f;
    }

    void HandleSystemUnlocked()
    {
        isMirrorControlUnlocked = true;
    }

    void Update()
    {
        CastLaser();
    }

    bool IsMirrorFrontFace(RaycastHit hit)
    {
        Vector3 frontDir = hit.collider.transform.TransformDirection(mirrorFrontAxis).normalized;
        return Vector3.Dot(hit.normal, frontDir) > 0.5f;
    }

    void CastLaser()
    {
        points.Clear();
        Vector3 currentOrigin = transform.position;
        Vector3 currentDir = transform.forward;
        points.Add(currentOrigin);

        bool hittingTarget = false;

        for (int i = 0; i <= maxBounces; i++)
        {
            if (Physics.Raycast(currentOrigin, currentDir, out RaycastHit hit, maxDistance, hitLayers))
            {
                points.Add(hit.point);

                if (hit.collider.CompareTag(mirrorTag))
                {
                    // 只有照到鏡子正面才反射；照到背面或側邊直接擋住停止
                    if (IsMirrorFrontFace(hit))
                    {
                        currentDir = Vector3.Reflect(currentDir, hit.normal);
                        currentOrigin = hit.point + hit.normal * 0.01f;
                        continue;
                    }
                    else
                    {
                        break;
                    }
                }
                else if (hit.collider.CompareTag(targetTag))
                {
                    hittingTarget = true;
                    break;
                }
                else
                {
                    // 打到牆壁或一般障礙物即停止
                    break;
                }
            }
            else
            {
                points.Add(currentOrigin + currentDir * maxDistance);
                break;
            }
        }

        lineRenderer.positionCount = points.Count;
        lineRenderer.SetPositions(points.ToArray());

        // [2026/12/15 18:35 MODIFIED]
        // 改用事件同步的 isMirrorControlUnlocked，直接相容原本的 QuestUdpBridge.cs
        if (networkBridge == null ||
            !isMirrorControlUnlocked)
        {
            holdTimer = 0f;
            return;
        }

        if (!isSolved)
        {
            if (hittingTarget)
            {
                holdTimer += Time.deltaTime;
                if (holdTimer >= requiredHoldTime)
                {
                    isSolved = true;
                    Debug.Log("[LaserPuzzle] 雷射謎題解鎖成功！");
                    onPuzzleSolved?.Invoke();
                }
            }
            else
            {
                holdTimer = 0f;
            }
        }
    }

    void OnDrawGizmos()
    {
        if (!Application.isPlaying)
            Physics.SyncTransforms(); // 讓你在 Scene 轉動鏡子時，碰撞體與反射線即時更新

        Vector3 origin = transform.position;
        Vector3 dir = transform.forward;

        for (int i = 0; i <= maxBounces; i++)
        {
            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxDistance, hitLayers))
            {
                Gizmos.color = hit.collider.CompareTag(targetTag) ? Color.green : Color.red;
                Gizmos.DrawLine(origin, hit.point);
                Gizmos.DrawSphere(hit.point, 0.04f);

                if (hit.collider.CompareTag(mirrorTag) && IsMirrorFrontFace(hit))
                {
                    dir = Vector3.Reflect(dir, hit.normal);
                    origin = hit.point + hit.normal * 0.01f;
                }
                else
                {
                    break;
                }
            }
            else
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(origin, origin + dir * maxDistance);
                break;
            }
        }
    }
}