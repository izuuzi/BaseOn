using System.Collections;
using UnityEngine;

/// <summary>
/// Mục tiêu luyện tập đơn giản để test combat.
/// Implements IDamageable — nhận damage, log ra Console, flash đỏ.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class TrainingDummy : MonoBehaviour, IDamageable
{
    // ── Inspector ────────────────────────────────────────────────
    [Header("HP")]
    [SerializeField] private float maxHp = 100f;

    [Header("Hit Flash")]
    [SerializeField] private Color flashColor = Color.red;
    [SerializeField] private float flashDuration = 0.12f;

    [Header("Reset")]
    [Tooltip("Thời gian (giây) sau khi chết thì hồi HP về max. 0 = không tự hồi.")]
    [SerializeField] private float autoResetDelay = 3f;

    // ── State ─────────────────────────────────────────────────────
    private float _currentHp;
    private SpriteRenderer _sr;
    private Color _originalColor;
    private bool _isDead;
    private Coroutine _flashRoutine;

    // ── Unity Lifecycle ──────────────────────────────────────────
    private void Awake()
    {
        _sr = GetComponent<SpriteRenderer>();
        _originalColor = _sr.color;
        _currentHp = maxHp;
    }

    private void Update()
    {
       
    }

    // ── IDamageable ───────────────────────────────────────────────
    public void TakeDamage(float amount, Vector2 hitDirection)
    {
        if (_isDead) return;

        _currentHp -= amount;
        _currentHp = Mathf.Max(_currentHp, 0f);

        Debug.Log($"[TrainingDummy] Nhận {amount} damage từ hướng {hitDirection}. " +
                  $"HP còn lại: {_currentHp}/{maxHp}");

        // Flash đỏ
        if (_flashRoutine != null) StopCoroutine(_flashRoutine);
        _flashRoutine = StartCoroutine(FlashRoutine());

        if (_currentHp <= 0f)
            OnDie();
    }

    // ── Private ──────────────────────────────────────────────────
    private void OnDie()
    {
        _isDead = true;
        _sr.color = new Color(0.3f, 0.3f, 0.3f, 1f); // xám khi chết
        Debug.Log("[TrainingDummy] Đã bị tiêu diệt!");

        if (autoResetDelay > 0f)
            StartCoroutine(AutoResetRoutine());
    }

    private void ResetHp()
    {
        _isDead = false;
        _currentHp = maxHp;
        _sr.color = _originalColor;
        Debug.Log("[TrainingDummy] HP đã được reset.");
    }

    private IEnumerator FlashRoutine()
    {
        _sr.color = flashColor;
        yield return new WaitForSeconds(flashDuration);
        if (!_isDead)
            _sr.color = _originalColor;
    }

    private IEnumerator AutoResetRoutine()
    {
        yield return new WaitForSeconds(autoResetDelay);
        ResetHp();
    }

    // ── Gizmo: hiển thị HP bar trong Scene view ──────────────────
    private void OnDrawGizmos()
    {
        float ratio = Application.isPlaying ? _currentHp / maxHp : 1f;
        float barWidth = 1f;
        float barHeight = 0.1f;
        Vector3 center = transform.position + Vector3.up * 1f;

        // Background
        Gizmos.color = Color.black;
        Gizmos.DrawCube(center, new Vector3(barWidth, barHeight, 0));

        // HP fill
        Gizmos.color = Color.Lerp(Color.red, Color.green, ratio);
        Gizmos.DrawCube(center + Vector3.left * (barWidth * (1f - ratio) / 2f),
                        new Vector3(barWidth * ratio, barHeight, 0));
    }
}
