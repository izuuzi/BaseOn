using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public struct CameraFocusStep
{
    [Tooltip("Điểm neo (Empty GameObject) đặt trên bản đồ cần chiếu tới")]
    public Transform targetPoint;

    [Tooltip("Thời gian dừng lại chiếu điểm này (giây)")]
    public float holdDuration;

    [Tooltip("Độ mượt khi lia máy tới điểm này (giây, nhỏ = nhanh, lớn = chậm êm)")]
    public float panSmoothTime;

    [Tooltip("Độ phóng Orthographic Size tại điểm này (để <= 0 nếu muốn giữ nguyên góc nhìn mặc định)")]
    public float customOrthoSize;
}

/// <summary>
/// Quản lý Main Camera 2D độc lập ngoài Scene:
/// - Mặc định bám mượt theo nhân vật đang Active (tự động nhận khi đổi K9 / Wand hoặc spawn Local Player).
/// - Hỗ trợ lia máy tới 1 điểm hoặc chuỗi điểm hướng dẫn / Cutscene trên Map rồi quay về nhân vật.
/// - Tích hợp sẵn công tắc bật/tắt Nhích theo chuột (Mouse Look-Ahead) và Rung chấn nhẹ (Camera Shake)
///   để gắn trực tiếp vào Menu Cài Đặt (Settings) trong game.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraController2D : MonoBehaviour
{
    private const string PrefKeyLookAhead = "Setting_CameraLookAhead";
    private const string PrefKeyShake = "Setting_CameraShake";

    public static CameraController2D Instance { get; private set; }

    [Header("Follow Target (Tự tìm nhân vật đang Active nếu để trống)")]
    [SerializeField] private Transform followTarget = null;
    [SerializeField] private float followSmoothTime = 0.12f;
    [SerializeField] private Vector2 followOffset = Vector2.zero;

    [Header("Pixel Art Stabilization (Chống nhiễu Tilemap)")]
    [Tooltip("Làm tròn tọa độ hiển thị của Camera theo lưới Pixel (1/PPU) để chống nhấp nháy hạt pixel & hở khe Tilemap")]
    [SerializeField] private bool snapToPixelGrid = true;
    [SerializeField] private float assetsPixelsPerUnit = 32f;

    [Header("Settings Toggles (Dùng cho Menu Cài Đặt)")]
    [SerializeField] private bool saveSettingsToPlayerPrefs = true;
    [SerializeField] private bool enableMouseLookAhead = true;
    [SerializeField] private bool enableCameraShake = true;

    [Header("Mouse Look-Ahead (Nhích nhẹ theo trỏ chuột)")]
    [Tooltip("Khoảng cách nhích tối đa về phía con trỏ chuột (đơn vị thế giới)")]
    [SerializeField] private float lookAheadMaxDistance = 0.75f;
    [SerializeField] private float lookAheadSmoothTime = 0.15f;

    [Header("Camera Shake (Rung chấn nhẹ)")]
    [SerializeField] private float shakeMultiplier = 1f;

    [Header("Map Bounds / Giới hạn biên bản đồ (Tùy chọn)")]
    [Tooltip("Gắn BoxCollider2D hoặc CompositeCollider2D (Is Trigger) bao quanh map nếu muốn chặn camera lòi ra ngoài")]
    [SerializeField] private Collider2D mapBoundsCollider = null;
    [SerializeField] private bool useManualBounds = false;
    [SerializeField] private Vector2 manualMinBounds = new Vector2(-20f, -15f);
    [SerializeField] private Vector2 manualMaxBounds = new Vector2(20f, 15f);

    [Header("Cutscene / Focus Defaults")]
    [SerializeField] private float returnSmoothTime = 0.25f;
    [SerializeField] private float returnArrivalThreshold = 0.15f;
    [SerializeField] private float zoomSmoothTime = 0.25f;

    private Camera _cam;
    private PlayerController _boundPlayer;
    private float _defaultOrthoSize;
    private float _fixedZ = -10f;

    private Vector3 _basePosition;
    private Vector3 _followVelocity;
    private Vector2 _currentLookAhead;
    private Vector2 _lookAheadVelocity;
    private float _orthoVelocity;

    // Cutscene state
    private Coroutine _focusRoutine;
    private bool _isFocusingCutscene;
    private Transform _activeFocusPoint;
    private float _activePanSmoothTime = 0.35f;
    private float _targetOrthoSize;
    private PlayerController _lockedPlayerDuringCutscene;

    // Shake state
    private float _shakeRemainingTime;
    private float _shakeDuration;
    private float _shakeIntensity;

    /// <summary>True khi Camera đang rời nhân vật để chiếu Cutscene / điểm hướng dẫn.</summary>
    public bool IsPlayingCutscene => _isFocusingCutscene;

    /// <summary>Bật/tắt nhích camera theo trỏ chuột (dùng cho Menu Cài Đặt).</summary>
    public bool EnableMouseLookAhead
    {
        get => enableMouseLookAhead;
        set => SetMouseLookAheadEnabled(value);
    }

    /// <summary>Bật/tắt rung chấn camera (dùng cho Menu Cài Đặt).</summary>
    public bool EnableCameraShake
    {
        get => enableCameraShake;
        set => SetCameraShakeEnabled(value);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        _cam = GetComponent<Camera>();
        _defaultOrthoSize = _cam.orthographicSize;
        _targetOrthoSize = _defaultOrthoSize;
        _fixedZ = transform.position.z;
        _basePosition = transform.position;

        if (saveSettingsToPlayerPrefs)
        {
            enableMouseLookAhead = PlayerPrefs.GetInt(PrefKeyLookAhead, enableMouseLookAhead ? 1 : 0) == 1;
            enableCameraShake = PlayerPrefs.GetInt(PrefKeyShake, enableCameraShake ? 1 : 0) == 1;
        }
    }

    private void Start()
    {
        EnsureActivePlayerTarget(snapIfFirstBind: true);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        UnlockCutscenePlayerIfNeeded();
    }

    private void LateUpdate()
    {
        if (!_isFocusingCutscene)
        {
            EnsureActivePlayerTarget(snapIfFirstBind: false);
        }

        // 1. Tính vị trí đích và độ mượt theo chế độ hiện tại (Cutscene vs Bám nhân vật)
        Vector3 desiredPos = _basePosition;
        float currentSmooth = followSmoothTime;

        if (_isFocusingCutscene && _activeFocusPoint != null)
        {
            desiredPos = new Vector3(_activeFocusPoint.position.x, _activeFocusPoint.position.y, _fixedZ);
            currentSmooth = Mathf.Max(0.01f, _activePanSmoothTime);
            _currentLookAhead = Vector2.SmoothDamp(_currentLookAhead, Vector2.zero, ref _lookAheadVelocity, lookAheadSmoothTime);
        }
        else if (followTarget != null)
        {
            Vector2 targetLookAhead = ComputeMouseLookAheadOffset();
            _currentLookAhead = Vector2.SmoothDamp(_currentLookAhead, targetLookAhead, ref _lookAheadVelocity, Mathf.Max(0.01f, lookAheadSmoothTime));

            Vector2 targetXY = (Vector2)followTarget.position + followOffset + _currentLookAhead;
            desiredPos = new Vector3(targetXY.x, targetXY.y, _fixedZ);
            currentSmooth = Mathf.Max(0.01f, followSmoothTime);
        }

        // 2. Nội suy mượt vị trí gốc và độ phóng Orthographic Size
        _basePosition = Vector3.SmoothDamp(_basePosition, desiredPos, ref _followVelocity, currentSmooth);
        _basePosition.z = _fixedZ;

        if (_cam.orthographic)
        {
            _cam.orthographicSize = Mathf.SmoothDamp(_cam.orthographicSize, _targetOrthoSize, ref _orthoVelocity, Mathf.Max(0.01f, zoomSmoothTime));
        }

        // 3. Giới hạn trong biên bản đồ (nếu có bật Map Bounds)
        Vector3 clampedPos = ApplyMapBounds(_basePosition);

        // 4. Cộng hiệu ứng rung chấn nhẹ (nếu bật trong Cài đặt) và làm tròn theo lưới Pixel chống nhiễu map
        Vector2 shakeOffset = ComputeShakeOffset();
        float finalX = clampedPos.x + shakeOffset.x;
        float finalY = clampedPos.y + shakeOffset.y;

        if (snapToPixelGrid && assetsPixelsPerUnit > 0.01f && shakeOffset.sqrMagnitude < 0.00001f)
        {
            finalX = Mathf.Round(finalX * assetsPixelsPerUnit) / assetsPixelsPerUnit;
            finalY = Mathf.Round(finalY * assetsPixelsPerUnit) / assetsPixelsPerUnit;
        }

        transform.position = new Vector3(finalX, finalY, _fixedZ);
    }

    // ── Public API: Settings Menu ─────────────────────────────────

    public void SetMouseLookAheadEnabled(bool enabled)
    {
        enableMouseLookAhead = enabled;
        if (!enabled)
        {
            _lookAheadVelocity = Vector2.zero;
        }
        if (saveSettingsToPlayerPrefs)
        {
            PlayerPrefs.SetInt(PrefKeyLookAhead, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public void SetCameraShakeEnabled(bool enabled)
    {
        enableCameraShake = enabled;
        if (!enabled)
        {
            _shakeRemainingTime = 0f;
        }
        if (saveSettingsToPlayerPrefs)
        {
            PlayerPrefs.SetInt(PrefKeyShake, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // ── Public API: Follow & Shake ────────────────────────────────

    public void SetFollowTarget(Transform newTarget, bool snapImmediately = false)
    {
        followTarget = newTarget;
        _boundPlayer = newTarget != null ? newTarget.GetComponent<PlayerController>() : null;

        if (snapImmediately && followTarget != null && !_isFocusingCutscene)
        {
            Vector2 pos = (Vector2)followTarget.position + followOffset;
            _basePosition = ApplyMapBounds(new Vector3(pos.x, pos.y, _fixedZ));
            _followVelocity = Vector3.zero;
            transform.position = _basePosition;
        }
    }

    /// <summary>
    /// Rung nhẹ camera khi đánh trúng hoặc nổ kỹ năng. Tự động bỏ qua nếu tắt trong Cài đặt.
    /// </summary>
    public void TriggerShake(float intensity = 0.08f, float duration = 0.1f)
    {
        if (!enableCameraShake || intensity <= 0f || duration <= 0f)
            return;

        float scaledIntensity = intensity * Mathf.Max(0f, shakeMultiplier);
        if (scaledIntensity >= _shakeIntensity || _shakeRemainingTime <= 0f)
        {
            _shakeIntensity = scaledIntensity;
            _shakeDuration = duration;
            _shakeRemainingTime = duration;
        }
    }

    // ── Public API: Cutscene & Map Guidance ───────────────────────

    /// <summary>
    /// Lia camera tới 1 điểm đăng ký trên Map, giữ trong holdDuration giây, sau đó quay về nhân vật.
    /// </summary>
    public void FocusOn(Transform targetPoint, float holdDuration = 2f, float customOrthoSize = -1f, bool lockPlayerInput = true, float panSmoothTime = 0.35f)
    {
        if (targetPoint == null) return;

        var singleStep = new[]
        {
            new CameraFocusStep
            {
                targetPoint = targetPoint,
                holdDuration = Mathf.Max(0f, holdDuration),
                panSmoothTime = panSmoothTime > 0f ? panSmoothTime : 0.35f,
                customOrthoSize = customOrthoSize
            }
        };

        FocusSequence(singleStep, lockPlayerInput);
    }

    /// <summary>
    /// Lia camera lần lượt qua một chuỗi nhiều điểm trên Map rồi tự quay về nhân vật.
    /// </summary>
    public void FocusSequence(CameraFocusStep[] steps, bool lockPlayerInput = true)
    {
        if (steps == null || steps.Length == 0) return;

        if (_focusRoutine != null)
        {
            StopCoroutine(_focusRoutine);
            UnlockCutscenePlayerIfNeeded();
        }

        _focusRoutine = StartCoroutine(FocusSequenceRoutine(steps, lockPlayerInput));
    }

    /// <summary>
    /// Hủy đoạn lia máy hiện tại (ví dụ bấm Skip) và trả camera ngay về nhân vật.
    /// </summary>
    public void ReturnToPlayer()
    {
        if (_focusRoutine != null)
        {
            StopCoroutine(_focusRoutine);
            _focusRoutine = null;
        }

        _isFocusingCutscene = false;
        _activeFocusPoint = null;
        _targetOrthoSize = _defaultOrthoSize;
        UnlockCutscenePlayerIfNeeded();
    }

    // ── Internal Helpers ──────────────────────────────────────────

    private IEnumerator FocusSequenceRoutine(CameraFocusStep[] steps, bool lockPlayerInput)
    {
        _isFocusingCutscene = true;

        if (lockPlayerInput)
        {
            EnsureActivePlayerTarget(snapIfFirstBind: false);
            if (_boundPlayer != null)
            {
                _lockedPlayerDuringCutscene = _boundPlayer;
                _lockedPlayerDuringCutscene.SetExternalInputLock(true);
            }
        }

        for (int i = 0; i < steps.Length; i++)
        {
            CameraFocusStep step = steps[i];
            if (step.targetPoint == null) continue;

            _activeFocusPoint = step.targetPoint;
            _activePanSmoothTime = step.panSmoothTime > 0.01f ? step.panSmoothTime : 0.35f;
            _targetOrthoSize = step.customOrthoSize > 0.1f ? step.customOrthoSize : _defaultOrthoSize;

            // Chờ camera lướt gần tới điểm đích
            float maxTravelWait = Mathf.Max(1.5f, _activePanSmoothTime * 6f);
            float travelTimer = 0f;
            while (_activeFocusPoint != null && travelTimer < maxTravelWait)
            {
                Vector3 clampedTarget = ApplyMapBounds(new Vector3(_activeFocusPoint.position.x, _activeFocusPoint.position.y, _fixedZ));
                if (Vector2.Distance(_basePosition, clampedTarget) <= returnArrivalThreshold)
                    break;

                travelTimer += Time.deltaTime;
                yield return null;
            }

            // Giữ máy chiếu tại điểm đăng ký
            if (step.holdDuration > 0f)
            {
                yield return new WaitForSeconds(step.holdDuration);
            }
        }

        // Trả góc thu phóng và lia mượt về lại nhân vật trước khi mở khóa điều khiển
        _targetOrthoSize = _defaultOrthoSize;
        EnsureActivePlayerTarget(snapIfFirstBind: false);

        if (followTarget != null)
        {
            _activeFocusPoint = followTarget;
            _activePanSmoothTime = Mathf.Max(0.05f, returnSmoothTime);

            float maxReturnWait = Mathf.Max(1.2f, _activePanSmoothTime * 5f);
            float returnTimer = 0f;
            while (followTarget != null && returnTimer < maxReturnWait)
            {
                Vector3 clampedPlayer = ApplyMapBounds(new Vector3(followTarget.position.x + followOffset.x, followTarget.position.y + followOffset.y, _fixedZ));
                if (Vector2.Distance(_basePosition, clampedPlayer) <= returnArrivalThreshold)
                    break;

                returnTimer += Time.deltaTime;
                yield return null;
            }
        }

        _isFocusingCutscene = false;
        _activeFocusPoint = null;
        _focusRoutine = null;
        UnlockCutscenePlayerIfNeeded();
    }

    private void UnlockCutscenePlayerIfNeeded()
    {
        if (_lockedPlayerDuringCutscene != null)
        {
            _lockedPlayerDuringCutscene.SetExternalInputLock(false);
            _lockedPlayerDuringCutscene = null;
        }
    }

    private void EnsureActivePlayerTarget(bool snapIfFirstBind)
    {
        if (followTarget != null && followTarget.gameObject.activeInHierarchy)
            return;

        PlayerController activePc = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (activePc != null)
        {
            SetFollowTarget(activePc.transform, snapImmediately: snapIfFirstBind);
        }
    }

    private Vector2 ComputeMouseLookAheadOffset()
    {
        if (!enableMouseLookAhead || lookAheadMaxDistance <= 0.001f || Mouse.current == null)
            return Vector2.zero;

        float screenW = Screen.width;
        float screenH = Screen.height;
        if (screenW <= 1f || screenH <= 1f)
            return Vector2.zero;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        // Chuẩn hóa vị trí chuột từ tâm màn hình về đoạn [-1, 1] và kẹp biên an toàn khi chuột ra ngoài cửa sổ
        Vector2 centered = new Vector2(
            (mousePos.x / screenW - 0.5f) * 2f,
            (mousePos.y / screenH - 0.5f) * 2f);

        if (centered.sqrMagnitude > 1f)
        {
            centered.Normalize();
        }

        return centered * lookAheadMaxDistance;
    }

    private Vector2 ComputeShakeOffset()
    {
        if (!enableCameraShake || _shakeRemainingTime <= 0f)
            return Vector2.zero;

        _shakeRemainingTime -= Time.deltaTime;
        if (_shakeRemainingTime <= 0f)
        {
            _shakeRemainingTime = 0f;
            return Vector2.zero;
        }

        float damper = Mathf.Clamp01(_shakeRemainingTime / Mathf.Max(0.001f, _shakeDuration));
        return UnityEngine.Random.insideUnitCircle * (_shakeIntensity * damper);
    }

    private Vector3 ApplyMapBounds(Vector3 pos)
    {
        Bounds bounds;
        if (mapBoundsCollider != null)
        {
            bounds = mapBoundsCollider.bounds;
        }
        else if (useManualBounds)
        {
            Vector2 center = (manualMinBounds + manualMaxBounds) * 0.5f;
            Vector2 size = new Vector2(Mathf.Abs(manualMaxBounds.x - manualMinBounds.x), Mathf.Abs(manualMaxBounds.y - manualMinBounds.y));
            bounds = new Bounds(center, size);
        }
        else
        {
            return pos;
        }

        float halfHeight = _cam.orthographic ? _cam.orthographicSize : 0f;
        float halfWidth = halfHeight * _cam.aspect;

        float minX = bounds.min.x + halfWidth;
        float maxX = bounds.max.x - halfWidth;
        float minY = bounds.min.y + halfHeight;
        float maxY = bounds.max.y - halfHeight;

        float clampedX = minX <= maxX ? Mathf.Clamp(pos.x, minX, maxX) : bounds.center.x;
        float clampedY = minY <= maxY ? Mathf.Clamp(pos.y, minY, maxY) : bounds.center.y;

        return new Vector3(clampedX, clampedY, pos.z);
    }

    private void OnDrawGizmosSelected()
    {
        if (!useManualBounds || mapBoundsCollider != null) return;

        Gizmos.color = new Color(0.2f, 0.9f, 0.8f, 0.7f);
        Vector2 center = (manualMinBounds + manualMaxBounds) * 0.5f;
        Vector2 size = new Vector2(Mathf.Abs(manualMaxBounds.x - manualMinBounds.x), Mathf.Abs(manualMaxBounds.y - manualMinBounds.y));
        Gizmos.DrawWireCube(center, size);
    }
}
