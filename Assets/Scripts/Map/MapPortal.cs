using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Cổng dịch chuyển vô hình đặt đè lên đường đi / cửa sẵn có trên Tilemap:
/// - Hỗ trợ 2 chế độ: AutoEnter (bước vào vùng Trigger là đi) và PressInteract (nhấn phím E).
/// - Cho phép gắn exitPoint lệch ra ngoài Collider để chính cổng đóng vai trò điểm xuất hiện khi đi ngược về.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class MapPortal : MonoBehaviour
{
    public enum TriggerMode
    {
        AutoEnter = 0,
        PressInteract = 1
    }

    [Header("Định danh cổng (Dùng làm đích đến cho chiều ngược lại)")]
    [SerializeField] private string portalId = "";

    [Header("Cơ chế kích hoạt")]
    [SerializeField] private TriggerMode triggerMode = TriggerMode.AutoEnter;
    [Tooltip("Gán Player/Interact từ InputSystem_Actions. Nếu để trống sẽ nhận phím E mặc định.")]
    [SerializeField] private InputActionReference interactAction = null;

    [Header("Đích đến")]
    [Tooltip("Tên Scene đích trong Build Settings (vd: Map 1, TrainingRoom)")]
    [SerializeField] private string targetSceneName = "";

    [Tooltip("ID của MapSpawnPoint hoặc MapPortal ở Scene đích (để trống = spawn mặc định)")]
    [SerializeField] private string targetSpawnId = "";

    [Header("Điểm đáp khi có cổng khác trỏ tới cổng này")]
    [Tooltip("Transform đặt lệch ra ngoài Trigger để tránh vừa spawn đã kích hoạt ngược lại")]
    [SerializeField] private Transform exitPoint = null;
    [SerializeField] private Vector2 arrivalFacingDirection = Vector2.down;

    [Header("WorldUI Prompt (Chỉ dùng cho PressInteract)")]
    [SerializeField] private PortalPromptUI promptUi = null;
    [SerializeField] private Vector3 promptOffset = new Vector3(0f, 0.85f, 0f);

    private Collider2D _triggerCollider;
    private PlayerController _playerInside;
    private int _playerColliderCount;

    public string PortalId => portalId;
    public TriggerMode Mode => triggerMode;
    public string TargetSceneName => targetSceneName;
    public string TargetSpawnId => targetSpawnId;
    public Vector2 ArrivalFacingDirection => arrivalFacingDirection.sqrMagnitude > 0.01f
        ? arrivalFacingDirection.normalized
        : Vector2.down;

    public Vector3 GetArrivalPosition()
    {
        return exitPoint != null ? exitPoint.position : transform.position;
    }

    public void Configure(
        string id,
        TriggerMode mode,
        string destScene,
        string destSpawnId,
        Transform customExitPoint,
        Vector2 arrivalFacing,
        InputActionReference interactRef = null)
    {
        portalId = id;
        triggerMode = mode;
        targetSceneName = destScene;
        targetSpawnId = destSpawnId;
        exitPoint = customExitPoint;
        arrivalFacingDirection = arrivalFacing.sqrMagnitude > 0.01f ? arrivalFacing.normalized : Vector2.down;
        if (interactRef != null) interactAction = interactRef;
    }

    private void Reset()
    {
        EnsureTriggerCollider();
    }

    private void OnValidate()
    {
        EnsureTriggerCollider();
    }

    private void Awake()
    {
        EnsureTriggerCollider();
        if (promptUi == null)
        {
            promptUi = GetComponentInChildren<PortalPromptUI>(true);
        }
        if (promptUi != null)
        {
            promptUi.HideImmediate();
        }
    }

    private void OnEnable()
    {
        if (interactAction != null)
        {
            interactAction.action.Enable();
        }
    }

    private void OnDisable()
    {
        if (interactAction != null)
        {
            interactAction.action.Disable();
        }

        _playerInside = null;
        _playerColliderCount = 0;
        if (promptUi != null)
        {
            promptUi.HideImmediate();
        }
    }

    private void Update()
    {
        if (triggerMode != TriggerMode.PressInteract || _playerInside == null)
            return;

        if (_playerInside.IsInputLocked)
            return;

        if (GameSession.Instance != null && GameSession.Instance.IsPortalOnCooldown)
            return;

        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning)
            return;

        if (WasInteractPressedThisFrame())
        {
            ActivatePortal();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController pc = other.GetComponentInParent<PlayerController>();
        if (pc == null) return;

        // Player có cả collider thân và collider con Hurtbox: đếm số collider đang nằm trong cổng
        if (_playerInside == null || _playerInside == pc)
        {
            _playerInside = pc;
            _playerColliderCount++;
        }

        if (triggerMode == TriggerMode.AutoEnter)
        {
            TryAutoTrigger();
        }
        else if (_playerColliderCount == 1)
        {
            ShowInteractPrompt();
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (triggerMode != TriggerMode.AutoEnter || _playerInside == null)
            return;

        // Hỗ trợ trường hợp Player bước vào trong thời gian cooldown 0.5s và vẫn đứng chờ trong vùng cổng
        TryAutoTrigger();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (_playerInside == null) return;

        PlayerController pc = other.GetComponentInParent<PlayerController>();
        if (pc != _playerInside) return;

        _playerColliderCount = Mathf.Max(0, _playerColliderCount - 1);
        if (_playerColliderCount == 0)
        {
            _playerInside = null;
            if (promptUi != null)
            {
                promptUi.Hide();
            }
        }
    }

    private void TryAutoTrigger()
    {
        if (_playerInside == null || _playerInside.IsInputLocked)
            return;

        if (GameSession.Instance != null && GameSession.Instance.IsPortalOnCooldown)
            return;

        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning)
            return;

        ActivatePortal();
    }

    private void ActivatePortal()
    {
        if (promptUi != null)
        {
            promptUi.HideImmediate();
        }

        GameSession.EnsureInitialized();
        if (SceneTransitionManager.Instance != null)
        {
            SceneTransitionManager.Instance.TryTeleport(targetSceneName, targetSpawnId);
        }
    }

    private void ShowInteractPrompt()
    {
        if (promptUi == null)
        {
            promptUi = PortalPromptUI.CreateRuntimeChild(transform, promptOffset);
        }

        string areaName = targetSceneName;
        if (GameSession.Instance != null && GameSession.Instance.Catalog != null)
        {
            areaName = GameSession.Instance.Catalog.GetDisplayName(targetSceneName);
        }

        promptUi.Show($"[E] {areaName}");
    }

    private bool WasInteractPressedThisFrame()
    {
        if (interactAction != null)
        {
            return interactAction.action.WasPressedThisFrame();
        }

        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
    }

    private void EnsureTriggerCollider()
    {
        if (_triggerCollider == null)
        {
            _triggerCollider = GetComponent<Collider2D>();
        }
        if (_triggerCollider != null && !_triggerCollider.isTrigger)
        {
            _triggerCollider.isTrigger = true;
        }
    }

    private void OnDrawGizmos()
    {
        Collider2D col = GetComponent<Collider2D>();
        Color zoneColor = triggerMode == TriggerMode.AutoEnter
            ? new Color(1f, 0.72f, 0.2f, 0.8f)
            : new Color(0.45f, 0.75f, 1f, 0.85f);

        Gizmos.color = zoneColor;

        if (col is BoxCollider2D box)
        {
            Vector3 center = transform.TransformPoint(box.offset);
            Vector3 size = Vector3.Scale(box.size, transform.lossyScale);
            Gizmos.DrawWireCube(center, size);
        }
        else if (col is CircleCollider2D circle)
        {
            Vector3 center = transform.TransformPoint(circle.offset);
            float radius = circle.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            Gizmos.DrawWireSphere(center, radius);
        }
        else
        {
            Gizmos.DrawWireCube(transform.position, Vector3.one);
        }

        if (exitPoint != null)
        {
            Gizmos.color = new Color(0.25f, 0.95f, 0.55f, 0.9f);
            Gizmos.DrawLine(transform.position, exitPoint.position);
            Gizmos.DrawWireSphere(exitPoint.position, 0.25f);
            Vector3 dir = (Vector3)ArrivalFacingDirection * 0.45f;
            Gizmos.DrawLine(exitPoint.position, exitPoint.position + dir);
        }
    }
}
