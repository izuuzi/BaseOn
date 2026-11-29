/// <summary>
/// Interface cho bất kỳ đối tượng nào có thể nhận damage.
/// Dùng cho TrainingDummy, Enemy, và Player khi cần.
/// </summary>
public interface IDamageable
{
    /// <summary>Nhận damage từ nguồn tấn công.</summary>
    /// <param name="amount">Lượng damage (dương = trừ HP).</param>
    /// <param name="hitDirection">Hướng đòn đánh (normalized) — dùng cho knockback sau này.</param>
    void TakeDamage(float amount, UnityEngine.Vector2 hitDirection);
}
