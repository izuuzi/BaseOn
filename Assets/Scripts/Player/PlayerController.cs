using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    public enum BodyDiagonalMode
    {
        UpOnDiagonalUp_SidewaysOnDiagonalDown = 0,
        PreferVertical = 1,
        PreferHorizontal = 2,
        KeepRawInput = 3
    }

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private InputActionReference moveAction = null;
    [SerializeField] private bool lockMovementWhileAttacking = true;

    [Header("Dual Animators (Body + Head)")]
    [SerializeField] private Animator bodyAnimator = null;
    [SerializeField] private Animator headAnimator = null;

    [Header("Diagonal Direction Rules")]
    [SerializeField] private float diagonalThreshold = 0.1f;
    [SerializeField] private BodyDiagonalMode bodyDiagonalMode = BodyDiagonalMode.UpOnDiagonalUp_SidewaysOnDiagonalDown;
    [SerializeField] private bool headLookSidewaysOnDiagonalUp = true;
    [SerializeField] private bool headLookDownOnDiagonalDown = true;

    [Header("Dash & Afterimage")]
    [Tooltip("Input Action cho phím lướt (vd: Player/Jump hoặc Player/Dash). Nếu để trống sẽ mặc định nhận phím Space.")]
    [SerializeField] private InputActionReference dashAction = null;
    [SerializeField] private float dashDistance = 2f;
    [SerializeField] private float dashDuration = 0.15f;
    [SerializeField] private float dashCooldown = 1f;
    [SerializeField] private float ghostSpawnInterval = 0.035f;
    [SerializeField] private float ghostFadeDuration = 0.25f;
    [SerializeField] private Color ghostTintColor = new Color(0.65f, 0.88f, 1f, 0.6f);

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

    private Rigidbody2D _rb;
    private PlayerCombat _combat;
    private AimController _aim;
    private SpriteRenderer _bodySr;
    private SpriteRenderer _headSr;

    private Vector2 _moveInput;
    private Vector2 _lastBodyDir = Vector2.down;
    private Vector2 _lastHeadDir = Vector2.down;
    private bool _wasMoving;

    // Dash state
    private bool _isDashing;
    private bool _externalInputLocked;
    private Vector2 _dashDirection;
    private float _dashRemainingTime;
    private float _dashCooldownTimer;
    private float _dashTotalCooldown = 1f;
    private float _ghostSpawnTimer;

    /// <summary>True khi nhân vật đang trong trạng thái lướt (Dash).</summary>
    private float _externalSpeedMultiplier = 1f;
    private readonly Dictionary<object, float> _slowMultipliers = new Dictionary<object, float>();

    public float BaseMoveSpeed => moveSpeed;

    public void SetBaseMoveSpeed(float speed)
    {
        moveSpeed = Mathf.Max(0.1f, speed);
    }

    public void SetSpeedMultiplier(float multiplier)
    {
        _externalSpeedMultiplier = Mathf.Clamp(multiplier, 0.1f, 3f);
    }

    /// <summary>Áp dụng hệ số làm chậm theo nguồn (vd: Puddle) để cộng dồn sạch với WaterWader.</summary>
    public void SetSlowMultiplier(object source, float multiplier)
    {
        if (source == null) return;
        _slowMultipliers[source] = Mathf.Clamp(multiplier, 0.1f, 1f);
    }

    public void ClearSlowMultiplier(object source)
    {
        if (source == null) return;
        _slowMultipliers.Remove(source);
    }

    private float GetEffectiveSpeedMultiplier()
    {
        float mult = _externalSpeedMultiplier;
        if (_slowMultipliers.Count > 0)
        {
            float lowestSlow = 1f;
            foreach (float v in _slowMultipliers.Values)
            {
                if (v < lowestSlow) lowestSlow = v;
            }
            mult *= lowestSlow;
        }
        return Mathf.Clamp(mult, 0.1f, 3f);
    }

    public bool IsDashing => _isDashing;

    /// <summary>True khi điều khiển bị khóa tạm thời (ví dụ đang chiếu Cutscene / hướng dẫn trên Map).</summary>
    public bool IsInputLocked => _externalInputLocked;

    /// <summary>Khóa hoặc mở khóa điều khiển nhân vật từ hệ thống bên ngoài (Camera Cutscene, hội thoại...).</summary>
    public void SetExternalInputLock(bool locked)
    {
        _externalInputLocked = locked;
        if (locked)
        {
            _moveInput = Vector2.zero;
            if (_rb != null) _rb.linearVelocity = Vector2.zero;
            UpdateAnimator(bodyAnimator, false, _lastBodyDir);
            UpdateAnimator(headAnimator, false, _lastHeadDir);
        }
    }

    /// <summary>Tiến độ hồi chiêu Dash từ 0 (vừa lướt) đến 1 (đã hồi xong).</summary>
    public float DashCooldownNormalized => _dashCooldownTimer <= 0f
        ? 1f
        : 1f - Mathf.Clamp01(_dashCooldownTimer / Mathf.Max(0.001f, _dashTotalCooldown));

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        // Bật nội suy vật lý để chuyển động nhân vật mượt ở mọi tần số quét màn hình và chống giật Camera
        if (_rb != null && _rb.interpolation == RigidbodyInterpolation2D.None)
        {
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        _combat = GetComponent<PlayerCombat>();
        _aim = GetComponent<AimController>();

        if (bodyAnimator == null)
        {
            bodyAnimator = GetComponent<Animator>();
        }

        if (bodyAnimator != null) _bodySr = bodyAnimator.GetComponent<SpriteRenderer>();
        if (headAnimator != null) _headSr = headAnimator.GetComponent<SpriteRenderer>();
    }

    /// <summary>Cập nhật hướng nhìn hiện tại của cả thân và đầu (dùng khi tấn công hoặc spawn qua cổng).</summary>
    public void SetFacingDirection(Vector2 cardinalDir)
    {
        if (cardinalDir.sqrMagnitude < 0.01f) return;
        Vector2 snapped = SnapCardinal(cardinalDir);
        _lastBodyDir = snapped;
        _lastHeadDir = snapped;
        UpdateAnimator(bodyAnimator, false, _lastBodyDir);
        UpdateAnimator(headAnimator, false, _lastHeadDir);
    }

    /// <summary>Hủy ngay trạng thái lướt đang chạy (dùng khi bước vào cổng chuyển map).</summary>
    public void CancelDash()
    {
        _isDashing = false;
        _dashRemainingTime = 0f;
        if (_rb != null)
        {
            _rb.linearVelocity = Vector2.zero;
        }
    }

    private void OnEnable()
    {
        if (moveAction != null) moveAction.action.Enable();
        if (dashAction != null) dashAction.action.Enable();

        if (CameraController2D.Instance != null && !CameraController2D.Instance.IsPlayingCutscene)
        {
            CameraController2D.Instance.SetFollowTarget(transform);
        }
    }

    private void OnDisable()
    {
        if (moveAction != null) moveAction.action.Disable();
        if (dashAction != null) dashAction.action.Disable();
    }

    private void Update()
    {
        if (_dashCooldownTimer > 0f)
        {
            _dashCooldownTimer -= Time.deltaTime;
        }

        bool isAttacking = _combat != null && _combat.IsAttacking;

        if (_externalInputLocked)
        {
            _moveInput = Vector2.zero;
            UpdateAnimator(bodyAnimator, false, _lastBodyDir);
            UpdateAnimator(headAnimator, false, _lastHeadDir);
            _wasMoving = false;
            return;
        }

        // Đọc input di chuyển trước để biết đang đứng yên hay đang bấm WASD khi bấm Space
        Vector2 rawMove = moveAction != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
        if (rawMove.sqrMagnitude > 1f)
        {
            rawMove.Normalize();
        }

        // Xử lý bấm lướt (Space)
        if (WasDashPressedThisFrame())
        {
            TryDash(rawMove);
        }

        // Sinh bóng mờ liên tục trong lúc đang lướt
        if (_isDashing)
        {
            _ghostSpawnTimer -= Time.deltaTime;
            if (_ghostSpawnTimer <= 0f)
            {
                SpawnAfterimage();
                _ghostSpawnTimer = Mathf.Max(0.01f, ghostSpawnInterval);
            }
        }

        if (_isDashing || (isAttacking && lockMovementWhileAttacking))
        {
            _moveInput = Vector2.zero;
        }
        else
        {
            _moveInput = rawMove;
        }

        bool isMoving = _moveInput.sqrMagnitude > 0.01f;

        if (!isAttacking && !_isDashing)
        {
            if (isMoving)
            {
                _lastBodyDir = ResolveBodyDirection(_moveInput);
                _lastHeadDir = ResolveHeadDirection(_moveInput);
            }

            UpdateAnimator(bodyAnimator, isMoving, _lastBodyDir);
            UpdateAnimator(headAnimator, isMoving, _lastHeadDir);

            // Giữ nhịp bước chân của thân và độ nhún của đầu đồng bộ khi đổi trạng thái Idle <-> Walk.
            if (isMoving != _wasMoving && bodyAnimator != null && headAnimator != null)
            {
                SyncHeadPhaseToBody();
            }
        }
        else if (isAttacking)
        {
            // Khi đang chém, chỉ cập nhật IsMoving để tránh ghi đè MoveX/MoveY của hướng chém.
            if (bodyAnimator != null) bodyAnimator.SetBool(IsMovingHash, isMoving);
            if (headAnimator != null) headAnimator.SetBool(IsMovingHash, isMoving);
        }

        _wasMoving = isMoving;
    }

    private void FixedUpdate()
    {
        if (_externalInputLocked && !_isDashing)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        if (_isDashing)
        {
            float safeDuration = Mathf.Max(0.02f, dashDuration);
            float dashSpeed = dashDistance / safeDuration;

            if (_dashRemainingTime <= 0f)
            {
                _isDashing = false;
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            if (_dashRemainingTime < Time.fixedDeltaTime)
            {
                // Bước vật lý cuối cùng: tỉ lệ hóa vận tốc để tổng quãng đường chính xác bằng dashDistance (2 đơn vị)
                float ratio = _dashRemainingTime / Time.fixedDeltaTime;
                _rb.linearVelocity = _dashDirection * (dashSpeed * ratio);
                _dashRemainingTime = 0f;
            }
            else
            {
                _rb.linearVelocity = _dashDirection * dashSpeed;
                _dashRemainingTime -= Time.fixedDeltaTime;
            }
            return;
        }

        if (lockMovementWhileAttacking && _combat != null && _combat.IsAttacking)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        _rb.linearVelocity = _moveInput * (moveSpeed * GetEffectiveSpeedMultiplier());
    }

    /// <summary>
    /// Thử thực hiện lướt (Dash). Tách riêng hàm để dễ đồng bộ Online sau này.
    /// - Chờ đòn đánh hoàn tất mới được lướt.
    /// - Đang di chuyển: lướt theo hướng WASD. Đứng yên: lướt theo hướng trỏ chuột.
    /// </summary>
    public bool TryDash(Vector2 currentMoveInput)
    {
        if (_externalInputLocked || _isDashing || _dashCooldownTimer > 0f)
            return false;

        if (_combat != null && _combat.IsAttacking)
            return false;

        Vector2 dir;
        if (currentMoveInput.sqrMagnitude > 0.01f)
        {
            dir = currentMoveInput.normalized;
        }
        else if (_aim != null && _aim.AimDirection.sqrMagnitude > 0.001f)
        {
            dir = _aim.AimDirection.normalized;
        }
        else
        {
            dir = _lastBodyDir.sqrMagnitude > 0.001f ? _lastBodyDir.normalized : Vector2.down;
        }

        _dashDirection = dir;
        _isDashing = true;
        _dashRemainingTime = Mathf.Max(0.02f, dashDuration);
        _dashTotalCooldown = Mathf.Max(_dashRemainingTime, dashCooldown);
        _dashCooldownTimer = _dashTotalCooldown;

        // Xoay hướng nhân vật khớp với hướng lướt để bóng mờ và tư thế lướt đúng hướng ngay frame đầu
        _lastBodyDir = ResolveBodyDirection(dir);
        _lastHeadDir = ResolveHeadDirection(dir);
        UpdateAnimator(bodyAnimator, true, _lastBodyDir);
        UpdateAnimator(headAnimator, true, _lastHeadDir);
        if (bodyAnimator != null) bodyAnimator.Update(0f);
        if (headAnimator != null) headAnimator.Update(0f);

        // Tạo ngay bóng mờ đầu tiên tại điểm xuất phát
        SpawnAfterimage();
        _ghostSpawnTimer = Mathf.Max(0.01f, ghostSpawnInterval);
        return true;
    }

    private bool WasDashPressedThisFrame()
    {
        if (dashAction != null)
        {
            return dashAction.action.WasPressedThisFrame();
        }

        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
    }

    private void SpawnAfterimage()
    {
        string layerName = _bodySr != null ? _bodySr.sortingLayerName : "Entities";
        AfterimageGhost.Spawn(_bodySr, _headSr, transform.position, ghostTintColor, ghostFadeDuration, layerName, -1);
    }

    private Vector2 ResolveBodyDirection(Vector2 input)
    {
        bool hasX = Mathf.Abs(input.x) > diagonalThreshold;
        bool hasY = Mathf.Abs(input.y) > diagonalThreshold;

        if (hasX && hasY)
        {
            switch (bodyDiagonalMode)
            {
                case BodyDiagonalMode.UpOnDiagonalUp_SidewaysOnDiagonalDown:
                    return input.y > 0f
                        ? Vector2.up
                        : new Vector2(Mathf.Sign(input.x), 0f);
                case BodyDiagonalMode.PreferVertical:
                    return new Vector2(0f, Mathf.Sign(input.y));
                case BodyDiagonalMode.PreferHorizontal:
                    return new Vector2(Mathf.Sign(input.x), 0f);
                case BodyDiagonalMode.KeepRawInput:
                default:
                    return input;
            }
        }

        return SnapCardinal(input);
    }

    private Vector2 ResolveHeadDirection(Vector2 input)
    {
        bool hasX = Mathf.Abs(input.x) > diagonalThreshold;
        bool hasY = Mathf.Abs(input.y) > diagonalThreshold;

        if (hasX && hasY)
        {
            if (input.y > 0f && headLookSidewaysOnDiagonalUp)
            {
                return new Vector2(Mathf.Sign(input.x), 0f);
            }
            if (input.y < 0f && headLookDownOnDiagonalDown)
            {
                return Vector2.down;
            }
        }

        return SnapCardinal(input);
    }

    private static Vector2 SnapCardinal(Vector2 input)
    {
        if (Mathf.Abs(input.x) >= Mathf.Abs(input.y))
        {
            return new Vector2(Mathf.Sign(input.x), 0f);
        }
        return new Vector2(0f, Mathf.Sign(input.y));
    }

    private static void UpdateAnimator(Animator anim, bool isMoving, Vector2 dir)
    {
        if (anim == null) return;

        anim.SetBool(IsMovingHash, isMoving);
        anim.SetFloat(MoveXHash, dir.x);
        anim.SetFloat(MoveYHash, dir.y);
    }

    private void SyncHeadPhaseToBody()
    {
        AnimatorStateInfo bodyState = bodyAnimator.GetCurrentAnimatorStateInfo(0);
        headAnimator.Play(bodyState.shortNameHash, 0, bodyState.normalizedTime % 1f);
    }
}
