using UnityEngine;

/// <summary>
/// Vùng kích hoạt (hoặc điểm sự kiện) trên Map để lia Camera tới một hoặc nhiều tọa độ đã đăng ký,
/// sau khi chiếu xong Camera tự động quay lại nhân vật.
/// </summary>
public class CameraFocusTrigger2D : MonoBehaviour
{
    [Header("Trigger Settings")]
    [Tooltip("Tự động kích hoạt khi Player bước vào vùng Collider2D (Is Trigger) này")]
    [SerializeField] private bool triggerOnPlayerEnter = true;

    [Tooltip("Chỉ kích hoạt 1 lần duy nhất (phù hợp cho hướng dẫn đầu màn hoặc giới thiệu Boss)")]
    [SerializeField] private bool triggerOnce = true;

    [Tooltip("Tạm khóa di chuyển/đánh của nhân vật trong lúc Camera đang chiếu điểm xa")]
    [SerializeField] private bool lockPlayerInputDuringFocus = true;

    [Header("Registered Camera Points")]
    [SerializeField] private CameraFocusStep[] focusSteps = new CameraFocusStep[]
    {
        new CameraFocusStep
        {
            targetPoint = null,
            holdDuration = 2f,
            panSmoothTime = 0.35f,
            customOrthoSize = -1f
        }
    };

    private bool _hasTriggered;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!triggerOnPlayerEnter) return;
        if (triggerOnce && _hasTriggered) return;

        if (other.CompareTag("Player") || other.GetComponent<PlayerController>() != null)
        {
            PlayFocus();
        }
    }

    /// <summary>
    /// Kích hoạt chuỗi lia Camera đã đăng ký (có thể gọi từ code, UnityEvent hoặc vùng Trigger).
    /// </summary>
    [ContextMenu("Test Focus In Play Mode")]
    public void PlayFocus()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[CameraFocusTrigger2D] Hãy vào chế độ Play trước khi bấm Test Focus.");
            return;
        }

        if (CameraController2D.Instance == null)
        {
            Debug.LogWarning("[CameraFocusTrigger2D] Chưa có CameraController2D trên Main Camera.");
            return;
        }

        _hasTriggered = true;
        CameraController2D.Instance.FocusSequence(focusSteps, lockPlayerInputDuringFocus);
    }

    public void ResetTriggerState()
    {
        _hasTriggered = false;
    }

    private void OnDrawGizmos()
    {
        if (focusSteps == null || focusSteps.Length == 0) return;

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.85f);
        Vector3 prev = transform.position;

        for (int i = 0; i < focusSteps.Length; i++)
        {
            Transform pt = focusSteps[i].targetPoint;
            if (pt == null) continue;

            Gizmos.DrawLine(prev, pt.position);
            Gizmos.DrawWireSphere(pt.position, 0.3f);
            prev = pt.position;
        }
    }
}
