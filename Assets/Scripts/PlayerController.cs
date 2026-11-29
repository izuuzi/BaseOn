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

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

    private Rigidbody2D _rb;
    private PlayerCombat _combat;
    private Vector2 _moveInput;
    private Vector2 _lastBodyDir = Vector2.down;
    private Vector2 _lastHeadDir = Vector2.down;
    private bool _wasMoving;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _combat = GetComponent<PlayerCombat>();

        if (bodyAnimator == null)
        {
            bodyAnimator = GetComponent<Animator>();
        }
    }

    /// <summary>Cập nhật hướng nhìn hiện tại của cả thân và đầu (dùng khi tấn công theo hướng chuột).</summary>
    public void SetFacingDirection(Vector2 cardinalDir)
    {
        if (cardinalDir.sqrMagnitude < 0.01f) return;
        _lastBodyDir = cardinalDir;
        _lastHeadDir = cardinalDir;
    }

    private void OnEnable()
    {
        if (moveAction != null)
        {
            moveAction.action.Enable();
        }
    }

    private void OnDisable()
    {
        if (moveAction != null)
        {
            moveAction.action.Disable();
        }
    }

    private void Update()
    {
        bool isAttacking = _combat != null && _combat.IsAttacking;
        if (isAttacking && lockMovementWhileAttacking)
        {
            _moveInput = Vector2.zero;
        }
        else
        {
            _moveInput = moveAction != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
            if (_moveInput.sqrMagnitude > 1f)
            {
                _moveInput.Normalize();
            }
        }

        bool isMoving = _moveInput.sqrMagnitude > 0.01f;

        if (!isAttacking)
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
        else
        {
            // Khi đang chém, chỉ cập nhật IsMoving để tránh ghi đè MoveX/MoveY của hướng chém.
            if (bodyAnimator != null) bodyAnimator.SetBool(IsMovingHash, isMoving);
            if (headAnimator != null) headAnimator.SetBool(IsMovingHash, isMoving);
        }

        _wasMoving = isMoving;
    }

    private void FixedUpdate()
    {
        if (lockMovementWhileAttacking && _combat != null && _combat.IsAttacking)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        _rb.linearVelocity = _moveInput * moveSpeed;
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
