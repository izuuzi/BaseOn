using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hiển thị thanh HP, MP, EXP và Level ở góc trên-trái trên SkillHUDCanvas.
/// Tự động tìm nhân vật đang Active (K9, Wand...) và cập nhật mượt theo dữ liệu từ PlayerHealth & PlayerStats.
/// </summary>
public class PlayerStatusHUD : MonoBehaviour
{
    [Header("Player Links (Tự tìm nếu để trống)")]
    [SerializeField] private PlayerHealth playerHealth = null;
    [SerializeField] private PlayerStats playerStats = null;

    [Header("HP Bar")]
    [SerializeField] private Image hpFillImage = null;
    [SerializeField] private TMP_Text hpText = null;

    [Header("MP Bar")]
    [SerializeField] private Image mpFillImage = null;
    [SerializeField] private TMP_Text mpText = null;

    [Header("EXP Bar")]
    [SerializeField] private Image expFillImage = null;
    [SerializeField] private TMP_Text expText = null;
    [SerializeField] private TMP_Text levelText = null;

    [Header("Animation")]
    [SerializeField] private float fillLerpSpeed = 12f;

    private PlayerController _boundController;
    private float _targetHpFill = 1f;
    private float _targetMpFill = 1f;
    private float _targetExpFill = 0f;

    private void OnEnable()
    {
        EnsureActivePlayerBound();
    }

    private void Start()
    {
        // Đồng bộ lại sau khi Awake() của nhân vật (K9/Wand) đã khởi tạo xong HP/MP/EXP
        if (_boundController != null)
        {
            BindToPlayer(
                _boundController.GetComponent<PlayerHealth>(),
                _boundController.GetComponent<PlayerStats>());
        }
    }

    private void OnDisable()
    {
        UnbindEvents();
    }

    private void Update()
    {
        EnsureActivePlayerBound();
        SmoothFill(hpFillImage, _targetHpFill);
        SmoothFill(mpFillImage, _targetMpFill);
        SmoothFill(expFillImage, _targetExpFill);
    }

    public void BindToPlayer(PlayerHealth health, PlayerStats stats)
    {
        UnbindEvents();

        playerHealth = health;
        playerStats = stats;

        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += HandleHealthChanged;
            HandleHealthChanged(playerHealth.CurrentHp, playerHealth.MaxHp);
            if (hpFillImage != null) hpFillImage.fillAmount = _targetHpFill;
        }

        if (playerStats != null)
        {
            playerStats.OnManaChanged += HandleManaChanged;
            playerStats.OnExpChanged += HandleExpChanged;
            HandleManaChanged(playerStats.CurrentMp, playerStats.MaxMp);
            HandleExpChanged(playerStats.Level, playerStats.CurrentExp, playerStats.ExpToNextLevel);
            if (mpFillImage != null) mpFillImage.fillAmount = _targetMpFill;
            if (expFillImage != null) expFillImage.fillAmount = _targetExpFill;
        }
    }

    /// <summary>
    /// Rút gọn số lớn: dưới 1000 giữ nguyên số nguyên, từ 1000 trở lên dùng k / M và bỏ .0 thừa (vd: 5600 -> 5.6k, 8000 -> 8k).
    /// </summary>
    public static string FormatCompact(float value)
    {
        float v = Mathf.Max(0f, value);
        if (v < 1000f)
        {
            return Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture);
        }

        if (v < 1000000f)
        {
            return FormatScaled(v / 1000f, "k");
        }

        return FormatScaled(v / 1000000f, "M");
    }

    private static string FormatScaled(float scaled, string suffix)
    {
        float rounded = Mathf.Round(scaled * 10f) / 10f;
        if (Mathf.Approximately(rounded, Mathf.Floor(rounded)))
        {
            return Mathf.RoundToInt(rounded).ToString(CultureInfo.InvariantCulture) + suffix;
        }
        return rounded.ToString("0.#", CultureInfo.InvariantCulture) + suffix;
    }

    private void EnsureActivePlayerBound()
    {
        if (_boundController != null && _boundController.gameObject.activeInHierarchy)
            return;

        PlayerController[] players = FindObjectsByType<PlayerController>();
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && players[i].gameObject.activeInHierarchy)
            {
                _boundController = players[i];
                BindToPlayer(
                    _boundController.GetComponent<PlayerHealth>(),
                    _boundController.GetComponent<PlayerStats>());
                return;
            }
        }
    }

    private void UnbindEvents()
    {
        if (playerHealth != null) playerHealth.OnHealthChanged -= HandleHealthChanged;
        if (playerStats != null)
        {
            playerStats.OnManaChanged -= HandleManaChanged;
            playerStats.OnExpChanged -= HandleExpChanged;
        }
    }

    private void HandleHealthChanged(float current, float max)
    {
        _targetHpFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (hpText != null)
        {
            hpText.text = $"{FormatCompact(current)}/{FormatCompact(max)}";
        }
    }

    private void HandleManaChanged(float current, float max)
    {
        _targetMpFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (mpText != null)
        {
            mpText.text = $"{FormatCompact(current)}/{FormatCompact(max)}";
        }
    }

    private void HandleExpChanged(int lv, float currentExp, float expToNext)
    {
        bool isMaxLevel = playerStats != null ? playerStats.IsMaxLevel : expToNext <= 0f;
        _targetExpFill = isMaxLevel
            ? 1f
            : (expToNext > 0f ? Mathf.Clamp01(currentExp / expToNext) : 0f);

        if (levelText != null)
        {
            levelText.text = $"Lv. {lv}";
        }
        if (expText != null)
        {
            if (isMaxLevel)
            {
                expText.text = "MAX";
            }
            else
            {
                int pct = Mathf.FloorToInt(_targetExpFill * 100f);
                expText.text = $"{pct}%";
            }
        }
    }

    private void SmoothFill(Image img, float target)
    {
        if (img == null) return;
        if (Mathf.Approximately(img.fillAmount, target)) return;
        img.fillAmount = Mathf.Lerp(img.fillAmount, target, Time.deltaTime * fillLerpSpeed);
        if (Mathf.Abs(img.fillAmount - target) < 0.002f)
        {
            img.fillAmount = target;
        }
    }
}
