# Tài liệu mô tả tool Setup Skill Bar UI

**Version:** 1.0  
**Môi trường:** Unity Editor (`6000.6.3f1`, sử dụng `UnityEngine.UI` & `InputSystemUIInputModule`)

---

## 1. Mô tả

Tool **Setup Skill Bar UI** dùng để khởi tạo tự động thanh giao diện kỹ năng dùng chung (**`SkillHUDCanvas`**) chuẩn tỷ lệ pixel art `32 PPU`, gồm **4 ô kỹ năng chính** có thể chọn và **1 ô Dash cố định bên phải**, đồng thời tự động gắn icon kỹ năng riêng lên Prefab của từng nhân vật (`K9`, `Wand`).

Thiết kế hướng tới mô hình **1 HUD dùng chung cho toàn bộ nhân vật**: khi chuyển đổi nhân vật đang điều khiển trong Scene, thanh Skill Bar tự động nạp bộ icon tương ứng mà không cần tạo nhiều Canvas riêng lẻ.

---

## 2. Khởi tạo & Vị trí Script

- **Script Editor:** [`Assets/Editor/SkillBarUISetup.cs`](file:///d:/Game/BaseOn/Assets/Editor/SkillBarUISetup.cs)
- **Script Runtime đi kèm:**
  - [`Assets/Scripts/UI/SkillBarUI.cs`](file:///d:/Game/BaseOn/Assets/Scripts/UI/SkillBarUI.cs): quản lý chọn ô (`1/2/3/4` hoặc click chuột), đồng bộ nhân vật đang Active và cập nhật tiến độ hồi chiêu.
  - [`Assets/Scripts/UI/SkillSlotUI.cs`](file:///d:/Game/BaseOn/Assets/Scripts/UI/SkillSlotUI.cs): quản lý hiển thị từng ô (`Frame`, `ArtDim`, `ArtFill`) và nhận sự kiện click chuột trái.
- **Cách chạy tool:**
  - Trên thanh menu Unity: **`Tools/LPC/Setup Skill Bar UI`**.

---

## 3. Tài nguyên UI & Quy chuẩn Tỷ lệ

### 3.1. Cấu trúc thư mục ảnh (`Assets/Sprites/UI/`)
```text
Assets/Sprites/UI/
├── SkillFrame/
│   ├── frame_none.png                # Khung trạng thái chưa chọn (31x31 px, PPU 32)
│   └── frame_selected.png            # Khung trạng thái đang chọn (31x31 px, PPU 32)
├── Common/
│   └── dash.png                      # Icon kỹ năng Lướt dùng chung (25x25 px, PPU 32)
└── Characters/
    ├── K9/
    │   └── k9_skill1_slash.png       # Art kỹ năng 1 (Slash) của K9 (25x25 px)
    └── Wand/
        └── wand_skill1_fireball.png  # Art kỹ năng 1 (Fireball) của Wand (25x25 px)
```

### 3.2. Quy đổi đơn vị hiển thị (`CanvasScaler`)
- Dựa theo `orthographicSize` của `Main Camera` (mặc định `7` → chiều cao màn hình `14` đơn vị thế giới) và `PPU = 32`:
  - `Reference Resolution Height = orthoSize * 2 * 32` (`448 px`), `Match = 1.0` (theo chiều dọc).
  - Nhờ đó **`32 UI pixels = chính xác 1.0 đơn vị thế giới`**.
  - Khoảng cách giữa các khung (`spacing`) = `0.2 * 32 = 6.4 px` (**đúng `0.2` đơn vị**).
  - Kích thước khung = `31 × 31 px`; kích thước Art bên trong = `25 × 25 px` căn giữa (viền đều `3 px` mỗi cạnh).

---

## 4. Quy trình xử lý & Quy tắc Hoạt động

1. **Thứ tự lớp hiển thị trong mỗi ô (`Sibling Order` trong Hierarchy):**
   - Trong Unity `Canvas`, đối tượng con đứng trước vẽ dưới, đứng sau vẽ đè lên trên. Tool tạo theo thứ tự chuẩn:
     1. **`Frame`** (đầu tiên — nằm lớp dưới cùng làm nền khung và bật `Raycast Target` để bắt click chuột).
     2. **`ArtDim`** (ở giữa — bóng tối mờ `alpha = 0.2` của icon khi đang trong thời gian hồi chiêu).
     3. **`ArtFill`** (cuối cùng — nằm trên cùng, dùng `Image.Type = Filled`, `FillMethod = Vertical`, `Origin = Top` để **hiện dần từ trên xuống dưới** khi hồi chiêu từ `0 → 1`).
2. **Quy tắc chọn & kích hoạt kỹ năng:**
   - Mặc định ô số 1 ở trạng thái `selected`, ô 2–4 ở trạng thái `none`; tại 1 thời điểm chỉ chọn duy nhất 1 ô bằng phím `1/2/3/4` hoặc click chuột.
   - Ô **Dash** nằm sát bên phải khay chính (`selectable = false`), khung luôn giữ trạng thái `none`, kích hoạt bằng phím `Space` với thời gian hồi chiêu **`1` giây**.
   - Khi đang chọn ô trống (ô 2, 3, 4) hoặc khi click chuột trực tiếp vào vùng UI, `PlayerCombat` sẽ tự động chặn không cho nhân vật tung đòn đánh thừa.
3. **Đóng gói Prefab dùng chung:**
   - Tool tự động lưu **`Assets/Prefabs/UI/SkillHUDCanvas.prefab`**, đặt instance vào Scene hiện tại, đảm bảo Scene có `EventSystem` (`InputSystemUIInputModule`), và gán sẵn icon riêng vào mảng `skillIcons` trên `K9.prefab` & `Wand.prefab`.
