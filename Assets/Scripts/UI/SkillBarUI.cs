using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Quản lý khay 4 ô kỹ năng dùng chung cho mọi nhân vật + 1 ô Dash cố định bên phải:
/// - Tự động nhận diện nhân vật đang hoạt động (K9, Wand...) và nạp đúng bộ icon của nhân vật đó.
/// - Mặc định chọn ô số 1 (index = 0), 3 ô còn lại ở trạng thái none.
/// - Ô Dash luôn ở trạng thái none, không thể chọn nhưng vẫn hiển thị hồi chiêu khi bấm Space.
/// </summary>
public class SkillBarUI : MonoBehaviour
{
    [Header("Player Links (Tự tìm nhân vật đang Active)")]
    [SerializeField] private PlayerController playerController = null;
    [SerializeField] private PlayerCombat playerCombat = null;

    [Header("Slots")]
    [Tooltip("4 ô kỹ năng chính có thể chọn (phím 1, 2, 3, 4)")]
    [SerializeField] private SkillSlotUI[] skillSlots = new SkillSlotUI[4];

    [Tooltip("Ô Dash nằm ngay bên phải khay skill (không chọn được, luôn ở trạng thái none)")]
    [SerializeField] private SkillSlotUI dashSlot = null;

    [Header("Shared Icons")]
    [Tooltip("Icon Dash dùng chung mặc định nếu nhân vật không cấu hình icon Dash riêng")]
    [SerializeField] private Sprite defaultDashIcon = null;

    [Header("Default State")]
    [SerializeField] private int defaultSelectedIndex = 0;

    private int _selectedIndex = 0;

    /// <summary>Chỉ số ô kỹ năng đang được chọn (0..3).</summary>
    public int SelectedSlotIndex => _selectedIndex;

    private void Awake()
    {
        for (int i = 0; i < skillSlots.Length; i++)
        {
            if (skillSlots[i] != null)
            {
                skillSlots[i].Initialize(i, SelectSlot);
            }
        }

        if (dashSlot != null)
        {
            dashSlot.Initialize(-1, null);
            dashSlot.SetSelected(false);
            if (defaultDashIcon != null && !dashSlot.HasSkill)
            {
                dashSlot.SetSkillArt(defaultDashIcon);
            }
        }

        SelectSlot(defaultSelectedIndex);
    }

    private void Start()
    {
        if (playerController != null && playerController.gameObject.activeInHierarchy
            && playerCombat != null && playerCombat.gameObject.activeInHierarchy)
        {
            BindToCharacter(playerController, playerCombat);
        }
        else
        {
            EnsureActiveCharacterBound();
        }
    }

    private void Update()
    {
        EnsureActiveCharacterBound();
        HandleNumberKeySelection();
        UpdateCooldownVisuals();
    }

    /// <summary>
    /// Kết nối thanh Skill Bar dùng chung này với một nhân vật cụ thể và nạp toàn bộ icon kỹ năng của nhân vật đó.
    /// </summary>
    public void BindToCharacter(PlayerController pc, PlayerCombat combat)
    {
        playerController = pc;
        playerCombat = combat;

        if (playerCombat != null)
        {
            playerCombat.SetSkillBar(this);

            for (int i = 0; i < skillSlots.Length; i++)
            {
                if (skillSlots[i] != null)
                {
                    skillSlots[i].SetSkillArt(playerCombat.GetSkillIcon(i));
                }
            }

            if (dashSlot != null)
            {
                Sprite dashSprite = playerCombat.DashIcon != null ? playerCombat.DashIcon : defaultDashIcon;
                if (dashSprite != null)
                {
                    dashSlot.SetSkillArt(dashSprite);
                }
            }
        }
    }

    /// <summary>
    /// Chọn 1 ô trong 4 ô kỹ năng (tại 1 thời điểm chỉ có duy nhất 1 ô ở trạng thái selected).
    /// </summary>
    public void SelectSlot(int index)
    {
        if (skillSlots == null || skillSlots.Length == 0) return;
        if (index < 0 || index >= skillSlots.Length) return;

        _selectedIndex = index;
        for (int i = 0; i < skillSlots.Length; i++)
        {
            if (skillSlots[i] != null)
            {
                skillSlots[i].SetSelected(i == _selectedIndex);
            }
        }

        if (dashSlot != null)
        {
            dashSlot.SetSelected(false);
        }
    }

    /// <summary>
    /// Kiểm tra ô đang chọn có kỹ năng để kích hoạt khi click chuột hay không.
    /// Trả về false nếu đang chọn ô trống.
    /// </summary>
    public bool CanActivateSelectedSkill()
    {
        if (skillSlots == null || _selectedIndex < 0 || _selectedIndex >= skillSlots.Length)
            return false;

        SkillSlotUI activeSlot = skillSlots[_selectedIndex];
        return activeSlot != null && activeSlot.HasSkill;
    }

    private void HandleNumberKeySelection()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame) SelectSlot(0);
        else if (kb.digit2Key.wasPressedThisFrame) SelectSlot(1);
        else if (kb.digit3Key.wasPressedThisFrame) SelectSlot(2);
        else if (kb.digit4Key.wasPressedThisFrame) SelectSlot(3);
    }

    private void UpdateCooldownVisuals()
    {
        for (int i = 0; i < skillSlots.Length; i++)
        {
            SkillSlotUI slot = skillSlots[i];
            if (slot == null || !slot.HasSkill) continue;

            float progress = playerCombat != null ? playerCombat.GetSlotCooldownNormalized(i) : 1f;
            slot.SetCooldownProgress(progress);
        }

        if (dashSlot != null && dashSlot.HasSkill)
        {
            float dashProgress = playerController != null ? playerController.DashCooldownNormalized : 1f;
            dashSlot.SetCooldownProgress(dashProgress);
        }
    }

    private void EnsureActiveCharacterBound()
    {
        bool currentValid = playerController != null
            && playerController.gameObject.activeInHierarchy
            && playerCombat != null
            && playerCombat.gameObject.activeInHierarchy;

        if (currentValid) return;

        PlayerController activePc = Object.FindAnyObjectByType<PlayerController>();
        if (activePc != null)
        {
            PlayerCombat activeCombat = activePc.GetComponent<PlayerCombat>();
            BindToCharacter(activePc, activeCombat);
        }
    }
}
