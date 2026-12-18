using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Quản lý máu và nhận sát thương (IDamageable) cho nhân vật người chơi (K9, Wand...).
/// Nháy đỏ cả 2 lớp Body & Head khi trúng đòn của quái.
/// </summary>
public class PlayerHealth : MonoBehaviour, IDamageable
{
    [Header("HP")]
    [SerializeField] private float maxHp = 100f;
    [Tooltip("Tự động hồi đầy máu khi cạn HP (tiện cho giai đoạn test trong TrainingRoom)")]
    [SerializeField] private bool autoRefillOnZeroInPrototype = true;

    [Header("Hit Feedback")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [SerializeField] private float hitFlashDuration = 0.12f;

    private float _currentHp;
    private bool _hpInitialized;
    private bool _isInvulnerable;
    private PlayerStats _stats;
    private SpriteRenderer[] _renderers;
    private Color[] _originalColors;
    private Coroutine _flashRoutine;

    public event Action<float, float> OnHealthChanged;
    public event Action OnDied;
    public static event Action<PlayerHealth> OnAnyPlayerDied;

    public float CurrentHp => _currentHp;
    public float MaxHp => maxHp;
    private Collider2D _hurtbox;

    /// <summary>Hộp nhận sát thương (collider trigger con tên "Hurtbox"). Trả về null nếu prefab chưa có.</summary>
    public Collider2D Hurtbox
    {
        get
        {
            if (_hurtbox == null)
            {
                Transform t = transform.Find("Hurtbox");
                if (t != null) _hurtbox = t.GetComponent<Collider2D>();
            }
            return _hurtbox;
        }
    }

    public float NormalizedHp => maxHp > 0f ? Mathf.Clamp01(_currentHp / maxHp) : 0f;

    private void Awake()
    {
        _stats = GetComponent<PlayerStats>();
        if (!_hpInitialized)
        {
            _currentHp = maxHp;
            _hpInitialized = true;
        }
        _renderers = GetComponentsInChildren<SpriteRenderer>(true);
        _originalColors = new Color[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++)
        {
            _originalColors[i] = _renderers[i] != null ? _renderers[i].color : Color.white;
        }
    }

    public void TakeDamage(float amount, Vector2 hitDirection)
    {
        if (_isInvulnerable || amount <= 0f) return;

        if (_stats == null) _stats = GetComponent<PlayerStats>();
        float armor = _stats != null ? _stats.Armor : 0f;
        float mitigatedAmount = CharacterStatsProfile.ApplyArmorMitigation(amount, armor);

        _currentHp = Mathf.Max(0f, _currentHp - mitigatedAmount);
        Debug.Log($"[PlayerHealth] {name} nhận {mitigatedAmount:0.##} sát thương (gốc {amount:0.##}, Giáp {armor:0.##})! HP: {_currentHp:0.##}/{maxHp:0.##}");

        if (_flashRoutine != null)
        {
            StopCoroutine(_flashRoutine);
        }
        _flashRoutine = StartCoroutine(HitFlashRoutine());

        if (CameraController2D.Instance != null)
        {
            CameraController2D.Instance.TriggerShake(0.07f, 0.08f);
        }

        if (_currentHp <= 0f)
        {
            OnDied?.Invoke();
            OnAnyPlayerDied?.Invoke(this);

            if (autoRefillOnZeroInPrototype)
            {
                _currentHp = maxHp;
                Debug.Log($"[PlayerHealth] {name} hết HP (Prototype mode) -> tự hồi đầy {maxHp} HP.");
            }
        }

        OnHealthChanged?.Invoke(_currentHp, maxHp);
    }

    public void HealFull()
    {
        _currentHp = maxHp;
        _hpInitialized = true;
        OnHealthChanged?.Invoke(_currentHp, maxHp);
    }

    public void Heal(float amount)
    {
        if (amount <= 0f || _currentHp <= 0f || _currentHp >= maxHp) return;
        _currentHp = Mathf.Min(maxHp, _currentHp + amount);
        OnHealthChanged?.Invoke(_currentHp, maxHp);
    }

    public void SetMaxHp(float newMaxHp, bool healFull = false)
    {
        if (newMaxHp <= 0f) return;
        maxHp = newMaxHp;
        _currentHp = healFull ? maxHp : Mathf.Clamp(_currentHp, 0f, maxHp);
        _hpInitialized = true;
        OnHealthChanged?.Invoke(_currentHp, maxHp);
    }

    public void SetInvulnerable(bool invulnerable)
    {
        _isInvulnerable = invulnerable;
    }

    /// <summary>
    /// Nạp lại HP từ GameSession khi chuyển map.
    /// </summary>
    public void RestoreState(float savedCurrentHp, float savedMaxHp)
    {
        if (savedMaxHp > 0f)
        {
            maxHp = savedMaxHp;
        }
        _currentHp = Mathf.Clamp(savedCurrentHp, 1f, maxHp);
        _hpInitialized = true;
        OnHealthChanged?.Invoke(_currentHp, maxHp);
    }

    private void OnDisable()
    {
        RestoreColors();
    }

    private IEnumerator HitFlashRoutine()
    {
        if (_renderers != null)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].color = hitFlashColor;
                }
            }
        }

        yield return new WaitForSeconds(hitFlashDuration);
        RestoreColors();
        _flashRoutine = null;
    }

    private void RestoreColors()
    {
        if (_renderers == null || _originalColors == null) return;
        int count = Mathf.Min(_renderers.Length, _originalColors.Length);
        for (int i = 0; i < count; i++)
        {
            if (_renderers[i] != null)
            {
                _renderers[i].color = _originalColors[i];
            }
        }
    }
}
