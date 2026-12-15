using UnityEngine;

/// <summary>
/// Đánh dấu một điểm xuất hiện (Spawn) của Player trên bản đồ.
/// Dùng để đặt điểm khởi đầu mặc định hoặc điểm đến cho các cổng 1 chiều / điểm hồi sinh.
/// </summary>
public class MapSpawnPoint : MonoBehaviour
{
    [SerializeField] private string spawnId = "default";
    [SerializeField] private bool isDefaultSpawn = false;
    [SerializeField] private Vector2 facingDirection = Vector2.down;

    public string SpawnId => spawnId;
    public bool IsDefaultSpawn => isDefaultSpawn;
    public Vector2 FacingDirection => facingDirection.sqrMagnitude > 0.01f ? facingDirection.normalized : Vector2.down;

    public void Configure(string id, bool defaultSpawn, Vector2 facing)
    {
        spawnId = id;
        isDefaultSpawn = defaultSpawn;
        facingDirection = facing.sqrMagnitude > 0.01f ? facing.normalized : Vector2.down;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = isDefaultSpawn ? new Color(0.2f, 0.95f, 0.55f, 0.85f) : new Color(0.25f, 0.8f, 1f, 0.85f);
        Gizmos.DrawWireSphere(transform.position, 0.35f);

        Vector3 dir = (Vector3)FacingDirection * 0.6f;
        Gizmos.DrawLine(transform.position, transform.position + dir);
        Gizmos.DrawSphere(transform.position + dir, 0.07f);
    }
}
