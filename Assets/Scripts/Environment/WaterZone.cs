using UnityEngine;

/// <summary>
/// Gắn lên Tilemap hoặc vùng Trigger mặt nước (Layer = Water).
/// Cho phép cấu hình hệ số tốc độ khi lội nước (vd 0.82 = giảm 18% tốc độ).
/// </summary>
public class WaterZone : MonoBehaviour
{
    [SerializeField, Range(0.2f, 1.5f)] private float speedMultiplier = 0.82f;

    public float SpeedMultiplier => speedMultiplier;
}
