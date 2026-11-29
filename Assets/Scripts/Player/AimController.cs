using UnityEngine;

/// <summary>
/// Đọc vị trí chuột (world space) và tính hướng nhắm từ Player ra chuột.
/// Các script khác (PlayerCombat, v.v.) tham chiếu component này.
/// </summary>
public class AimController : MonoBehaviour
{
    // ── Public API ──────────────────────────────────────────────
    /// <summary>Hướng từ Player đến chuột, normalized (0,0 nếu chưa có camera).</summary>
    public Vector2 AimDirection { get; private set; } = Vector2.right;

    /// <summary>Vị trí chuột trong world space (Z=0).</summary>
    public Vector2 AimWorldPosition { get; private set; }

    // ── Private ─────────────────────────────────────────────────
    private Camera _cam;

    private void Awake()
    {
        _cam = Camera.main;
    }

    private void Update()
    {
        if (_cam == null)
        {
            _cam = Camera.main;
            return;
        }

        Vector3 mouseScreen = Input.mousePosition;
        mouseScreen.z = Mathf.Abs(_cam.transform.position.z);
        Vector2 mouseWorld = _cam.ScreenToWorldPoint(mouseScreen);

        AimWorldPosition = mouseWorld;

        Vector2 toMouse = mouseWorld - (Vector2)transform.position;
        AimDirection = toMouse.sqrMagnitude > 0.001f ? toMouse.normalized : AimDirection;
    }
}
