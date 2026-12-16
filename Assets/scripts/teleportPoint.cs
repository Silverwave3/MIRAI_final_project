using UnityEngine;

public class TeleportPoint : MonoBehaviour
{
    public TeleportManager teleportManager;

    [Tooltip("實際傳送落點（留空則預設為此物件本身的位置）")]
    public Transform destinationPoint;

    [Tooltip("傳送後是否強制對齊此傳送點的朝向")]
    public bool matchRotation = false;

    [Tooltip("（選用）指標移入時亮起的地面光圈或箭頭物件")]
    public GameObject hoverVisual;

    private void Awake()
    {
        if (destinationPoint == null)
            destinationPoint = transform;

        if (teleportManager == null)
            teleportManager = FindFirstObjectByType<TeleportManager>();

        if (hoverVisual != null)
            hoverVisual.SetActive(false);
    }

    // 綁定到 Hover Entered
    public void OnHoverEnter()
    {
        if (hoverVisual != null) hoverVisual.SetActive(true);
        if (teleportManager != null) teleportManager.SetHoverState(this, true);
    }

    // 綁定到 Hover Exited
    public void OnHoverExit()
    {
        if (hoverVisual != null) hoverVisual.SetActive(false);
        if (teleportManager != null) teleportManager.SetHoverState(this, false);
    }

    // 綁定到 Select Entered 或 Activated
    public void ExecuteTeleport()
    {
        if (hoverVisual != null) hoverVisual.SetActive(false);
        if (teleportManager != null) teleportManager.RequestTeleport(destinationPoint, matchRotation);
    }
}