using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Đại diện cho 1 ô kỹ năng trên thanh Skill Bar (bao gồm cả ô thường 1-4 và ô Dash).
/// - Khung ngoài (Frame): chuyển giữa trạng thái None và Selected (riêng ô không chọn được luôn giữ None).
/// - Art bên trong: hiển thị dần từ trên xuống dưới (Vertical Top -> Bottom) theo tiến độ hồi chiêu.
/// </summary>
public class SkillSlotUI : MonoBehaviour, IPointerClickHandler
{
    [Header("UI References")]
    [SerializeField] private Image frameImage = null;
    [SerializeField] private Image backgroundDimArtImage = null;
    [SerializeField] private Image fillArtImage = null;

    [Header("Frame Sprites")]
    [SerializeField] private Sprite frameNoneSprite = null;
    [SerializeField] private Sprite frameSelectedSprite = null;

    [Header("Slot Config")]
    [SerializeField] private int slotIndex = 0;
    [SerializeField] private bool selectable = true;
    [SerializeField] private Sprite skillArtSprite = null;
    [Range(0f, 0.6f)]
    [SerializeField] private float cooldownDimAlpha = 0.2f;

    private Action<int> _onSlotClicked;
    private bool _isSelected;

    /// <summary>True nếu ô này có gắn kỹ năng (không trống).</summary>
    public bool HasSkill => skillArtSprite != null;

    /// <summary>True nếu ô này cho phép người chơi chọn (ô 1-4 = true, ô Dash = false).</summary>
    public bool IsSelectable => selectable;

    private void Awake()
    {
        RefreshVisuals();
    }

    public void Initialize(int index, Action<int> onSlotClicked)
    {
        slotIndex = index;
        _onSlotClicked = onSlotClicked;
        RefreshVisuals();
    }

    public void SetSkillArt(Sprite artSprite)
    {
        skillArtSprite = artSprite;
        RefreshVisuals();
    }

    public void SetSelected(bool selected)
    {
        _isSelected = selectable && selected;
        if (frameImage != null)
        {
            frameImage.sprite = _isSelected && frameSelectedSprite != null
                ? frameSelectedSprite
                : frameNoneSprite;
        }
    }

    /// <summary>
    /// Cập nhật hiển thị cooldown từ trên xuống:
    /// progress = 0 (vừa tung chiêu) -> 1 (đã hồi xong 100%).
    /// </summary>
    public void SetCooldownProgress(float normalizedProgress)
    {
        if (!HasSkill)
        {
            if (fillArtImage != null) fillArtImage.enabled = false;
            if (backgroundDimArtImage != null) backgroundDimArtImage.enabled = false;
            return;
        }

        float clamped = Mathf.Clamp01(normalizedProgress);
        bool isCoolingDown = clamped < 0.999f;

        if (fillArtImage != null)
        {
            fillArtImage.enabled = true;
            fillArtImage.type = Image.Type.Filled;
            fillArtImage.fillMethod = Image.FillMethod.Vertical;
            fillArtImage.fillOrigin = (int)Image.OriginVertical.Top;
            fillArtImage.fillAmount = clamped;
        }

        if (backgroundDimArtImage != null)
        {
            backgroundDimArtImage.enabled = isCoolingDown && cooldownDimAlpha > 0.001f;
            if (backgroundDimArtImage.enabled)
            {
                backgroundDimArtImage.color = new Color(0.25f, 0.25f, 0.25f, cooldownDimAlpha);
            }
        }
    }

    public void RefreshVisuals()
    {
        SetSelected(_isSelected);

        bool hasArt = skillArtSprite != null;
        if (fillArtImage != null)
        {
            fillArtImage.sprite = skillArtSprite;
            fillArtImage.enabled = hasArt;
            if (hasArt)
            {
                fillArtImage.type = Image.Type.Filled;
                fillArtImage.fillMethod = Image.FillMethod.Vertical;
                fillArtImage.fillOrigin = (int)Image.OriginVertical.Top;
                fillArtImage.fillAmount = 1f;
                fillArtImage.color = Color.white;
            }
        }

        if (backgroundDimArtImage != null)
        {
            backgroundDimArtImage.sprite = skillArtSprite;
            backgroundDimArtImage.enabled = false;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!selectable) return;
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;

        if (_onSlotClicked != null)
        {
            _onSlotClicked.Invoke(slotIndex);
        }
    }
}
