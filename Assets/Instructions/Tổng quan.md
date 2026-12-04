# Tổng quan Dự án Game 2D Top-Down Action RPG (Unity)

Tài liệu tổng hợp các quy chuẩn kỹ thuật, thiết kế hệ thống nhân vật, kiến trúc hiện tại và lộ trình triển khai của dự án (lấy cảm hứng từ lối chơi *Thời Đại Hiệp Sĩ*, phát triển prototype Offline hướng tới đồng bộ Online).

---

## 1. Quy trình Đồ họa & Bộ Công cụ Editor Tự động

* **Chuẩn kích thước & Thông số Import:**
  * **Nhân vật & Trang bị:** Lưới `64x64` pixel (riêng các đòn vung vũ khí rộng như `slash_128` dùng lưới `128x128`).
  * **Tileset môi trường:** Lưới `32x32` pixel (`Pipoya RPG Tileset 32x32`).
  * **UI Khung kỹ năng & Icon:** Khung `31x31` pixel, Art kỹ năng bên trong `25x25` pixel (căn giữa, viền `3px`).
  * **Cài đặt Unity Inspector:** `Sprite Mode = Multiple`, `Pixels Per Unit (PPU) = 32`, `Filter Mode = Point (no filter)`, `Compression = None`.
* **Bộ công cụ tự động trong `Assets/Editor/` (Menu `Tools/LPC/...`):**
  * **`Build Sprite` ([`BuildSprite.md`](file:///d:/Game/BaseOn/Assets/Instructions/BuildSprite.md)):** Đọc `character.json` và các layer `.png` gốc từ `Assets/LPC/<TênNhânVật>`, sắp xếp đúng `zPos` (đặt bóng `shadow` dưới cùng), hỗ trợ ghép chung (`Merged`) hoặc tách riêng 2 lớp **`Body/` & `Head/`** (`SplitBodyAndHead`), tự cắt frame và xuất vào `Assets/Sprites/Characters/<TênNhânVật>`.
  * **`Build Animation` ([`BuildAnimation.md`](file:///d:/Game/BaseOn/Assets/Instructions/BuildAnimation.md)):** Quét sprite sheet đã slice (hoặc nhận đoạn sprite lẻ) để sinh tự động các `AnimationClip` 4 hướng (`Up`, `Down`, `Left`, `Right`) vào `Assets/Animations/<TênNhânVật>`.
  * **`Setup Body & Head (Idle & Walk)` ([`BuildSprite.md`](file:///d:/Game/BaseOn/Assets/Instructions/BuildSprite.md)):** Tự động tạo 16 clip `Idle`/`Walk`, 2 `AnimatorController` (`Body` & `Head`) và cấu hình nhân vật 2 lớp.
  * **`Setup Wand & Fireball Prefabs` ([`SetupWand.md`](file:///d:/Game/BaseOn/Assets/Instructions/SetupWand.md)):** Dựng nhanh Prefab nhân vật `Wand`, đạn `Fireball` (kèm hiệu ứng nổ `Wand_Boom`) và các `AnimatorController` tương ứng.
  * **`Setup Skill Bar UI` ([`SetupSkillBarUI.md`](file:///d:/Game/BaseOn/Assets/Instructions/SetupSkillBarUI.md)):** Tạo Prefab giao diện dùng chung `Assets/Prefabs/UI/SkillHUDCanvas.prefab` (4 ô kỹ năng + 1 ô Dash cách nhau `0.2` đơn vị) và gắn bộ icon riêng lên Prefab từng nhân vật.
  * **`Setup Main Camera 2D` & `Create Camera Focus Zone` ([`SetupCamera2D.md`](file:///d:/Game/BaseOn/Assets/Instructions/SetupCamera2D.md)):** Cấu hình nhanh `CameraController2D` lên `Main Camera` và tạo vùng sự kiện lia máy mẫu trên bản đồ.

---

## 2. Thiết kế Hệ thống Nhân vật & Luật chơi (Game Design)

### 2.1. Chủng tộc & Tương khắc Nguyên tố / Địa hình (6 Races)

| Chủng tộc | Giới tính | Nội tại (I) | Nội tại (II) & Điều kiện |
| :--- | :--- | :--- | :--- |
| **Human** | Nam / Nữ | Tăng `15%` EXP từ mọi nguồn | Có thể học tất cả các Class |
| **Elf** | Nam / Nữ | Tăng `15%` tốc độ di chuyển; tăng `15%` sát thương tại địa hình rừng (*Jungle Field*) | Yêu cầu đạt `STR = 250` để sử dụng lớp vũ khí *GreatSword* |
| **IceGuy** | Nam / Nữ | Tăng `15%` sát thương Băng; `+30%` kháng Băng; `-40%` kháng Lửa; `-25%` tốc độ trên *Fire Field* | Cấm dùng kỹ năng hệ Băng bất lợi miễn nhiễm; cấm dùng kỹ năng hệ Lửa |
| **FireGuy** | Nam / Nữ | Tăng `15%` sát thương Lửa; `+30%` kháng Lửa; `-40%` kháng Băng; `-25%` tốc độ trên *Ice Field* | Cấm dùng kỹ năng hệ Băng; miễn nhiễm hiệu ứng bất lợi hệ Lửa |
| **Undead** | Không | Tăng `15%` sát thương Bóng Tối; `+30%` kháng Bóng Tối; `-30%` kháng Ánh Sáng; `-15%` kháng Lửa; `-25%` tốc độ trên *Holy Field* | Giảm `15%` sát thương kỹ năng hệ Ánh Sáng; cấm học *Priest*; tự hồi sinh sau `300s` (PvP) / `600s` (Normal) *(sẽ cân bằng lại sau)* |
| **Angel** | Nam / Nữ | Tăng `15%` sát thương Ánh Sáng; `+30%` kháng Ánh Sáng; `-30%` kháng Bóng Tối; `-15%` tốc độ trên *Dark Field* | Cấm dùng kỹ năng hệ Bóng Tối |

### 2.2. Vũ khí chính (Main Weapon)

| Vũ khí chính | Kỹ năng cơ bản | Quy tắc & Ghi chú | Trạng thái |
| :--- | :--- | :--- | :--- |
| **Sword** | NA (`Slash`) / Strike / Skill 3... | Mặc định không dùng được phép (có thể học *Mage* để phá luật) | Đã có prototype (`K9`) |
| **GreatSword** | NA / Counter / Skill 3... | Mặc định không dùng được phép | Lên kế hoạch |
| **Wand** | NA (`Fireball`) / `[X]` Arrow / Skill 3... | Mang nguyên tố `[X]`; cấm dùng kiếm/dao; cấm học *Mage* | Đã có prototype (`Wand`) |
| **Book** | NA / `[X]` Ball / Skill 3... | Mang nguyên tố `[X]`; cấm dùng kiếm; cấm học *Mage* | Lên kế hoạch |
| **Knife** | NA / Dart / Skill 3... | Có thể sử dụng một số kỹ năng phép | Lên kế hoạch |
| **Bow** | — | — | Tạm hoãn (`Not implement`) |

### 2.3. Nghề phụ (Sub Class — Tối đa 2 ô)

| Nghề phụ | Hiệu ứng & Kỹ năng | Điều kiện & Giới hạn | Trạng thái |
| :--- | :--- | :--- | :--- |
| **Mage** | Cho phép dùng kỹ năng phép như Wand/Book với `80%` hiệu quả | Chiếm toàn bộ ô nghề phụ (trừ khi dùng *Knife*); không thể học nếu đang dùng *Wand* hoặc *Book* | Lên kế hoạch |
| **Chef** | — | — | Tạm hoãn (`Not implement`) |
| **Crafter** | — | — | Tạm hoãn (`Not implement`) |
| **Blacksmith** | — | — | Tạm hoãn (`Not implement`) |
| **Priest** | — | Bị cấm đối với chủng tộc *Undead* | Tạm hoãn (`Not implement`) |

### 2.4. Quy tắc ngoại lệ & Hệ thống Trang bị 2 tay
* **Cơ chế Override (Phá luật):** Nhân vật sử dụng **Sword** có thể học nghề phụ **Mage** để mở khóa khả năng dùng phép (hiệu quả 80%).
* **Tương thích chủng tộc:** **Undead** vẫn có thể trang bị **Wand** hoặc **Book** (bao gồm cả nguyên tố Ánh Sáng với sát thương bị giảm 15%).
* **Quản lý 2 tay (`MainHandSlot` & `OffHandSlot`):** Hỗ trợ phân loại vũ khí theo 3 nhóm (`OneHanded`, `OffHandOnly`, `TwoHanded`) để xử lý cầm kết hợp Kiếm + Khiên, Song kiếm hoặc vũ khí 2 tay (Cung, Đại kiếm, Trượng dài).

---

## 3. Kiến trúc Hệ thống Hiện tại trong Unity

### 3.1. Nhân vật 2 lớp, Di chuyển, Lướt & Chiến đấu (`Assets/Scripts/Player/`, `Combat/`, `Effects/`)
* **Hiển thị 2 lớp (`BodyVisual` + `HeadVisual`):** Đặt dưới `SortingGroup` (`Entities`), cho phép điều khiển hướng nhìn của Đầu và Thân độc lập khi đi chéo (đi chéo lên đầu nhìn ngang, đi chéo xuống đầu nhìn xuống) và đồng bộ pha bước chân (`PlayerController`).
* **Cơ chế Lướt (`Dash` & `AfterimageGhost`):**
  * Kích hoạt bằng phím `Space`, quãng đường chính xác **`2` đơn vị**, hồi chiêu **`1` giây**.
  * Hướng lướt: theo phím di chuyển `WASD` (nếu đang chạy) hoặc theo hướng con trỏ chuột `AimDirection` (nếu đang đứng yên).
  * Tạo chuỗi bóng mờ 2 lớp (`Body` + `Head`) phía sau bằng Object Pool (`AfterimageGhost`), không phát sinh rác bộ nhớ.
* **Cơ chế Chiến đấu (`PlayerCombat`, `AimController`, `Projectile`, `IDamageable`):**
  * Tách biệt khâu đọc Input và thực thi (`TryAttack`, `TryDash`) để sẵn sàng chuyển đổi lên `Rpc` khi làm Online.
  * Nhân vật đứng yên cho tới khi hoàn tất hoạt ảnh tấn công; khóa chéo không cho vừa đánh vừa lướt.
  * **Cận chiến (`Melee` - `K9`):** Quét `Physics2D.OverlapBoxAll` theo hướng chuột sau `windupDelay`.
  * **Tầm xa (`RangedProjectile` - `Wand`):** Bắn đạn `Fireball` bay thẳng tầm tối đa **`6` đơn vị**, tự xoay đầu đạn theo hướng bay và kích hoạt hoạt ảnh nổ `Wand_Boom` khi trúng `Enemy` hoặc `Obstacle`.

### 3.2. Giao diện Skill Bar dùng chung (`Assets/Scripts/UI/`, `Assets/Prefabs/UI/`)
* **Khay kỹ năng (`SkillBarUI` & `SkillSlotUI`):** Gồm **4 ô kỹ năng chính** (chọn bằng phím `1/2/3/4` hoặc click chuột trái, mặc định chọn ô 1, tại 1 thời điểm chỉ chọn 1 ô) và **1 ô Dash cố định bên phải** (luôn ở trạng thái khung `none`, kích hoạt bằng `Space`), khoảng cách giữa các ô đúng `0.2` đơn vị.
* **Tương tác & Hồi chiêu:** Chọn ô trống click chuột sẽ không ra đòn; click lên UI không làm nhân vật chém nhầm; hiệu ứng hồi chiêu làm hiện dần Art từ **trên xuống dưới** (`Image.FillMethod.Vertical`, `OriginVertical.Top`).
* **Dùng chung đa nhân vật:** Chỉ dùng **1 Prefab `SkillHUDCanvas.prefab` duy nhất**; khi chuyển đổi nhân vật Active (`K9` ↔ `Wand`), `SkillBarUI` tự động nạp bộ `skillIcons` từ `PlayerCombat` của nhân vật đó.

### 3.3. Hệ thống Main Camera 2D (`Assets/Scripts/Camera/`)
* **`CameraController2D`:** Đặt độc lập ngoài Scene (không gắn làm con của Prefab nhân vật), tự động bám mượt theo nhân vật đang Active và hỗ trợ giới hạn biên bản đồ (`Map Bounds`).
* **Chiếu Cutscene / Hướng dẫn trên Map (`CameraFocusTrigger2D`):** Hỗ trợ lia máy mượt qua 1 điểm hoặc chuỗi nhiều điểm neo (`Transform`) kèm thu phóng `Orthographic Size`, tạm khóa điều khiển nhân vật khi đang chiếu xa rồi tự lướt về lại nhân vật.
* **Tùy chọn Cài đặt (`Settings-ready`):** Hỗ trợ bật/tắt **Nhích nhẹ theo trỏ chuột (`Mouse Look-Ahead`)** và **Rung chấn nhẹ (`Camera Shake`)** khi đánh trúng/nổ đạn, lưu tự động vào `PlayerPrefs`.

### 3.4. Cấu hình Hiển thị (Sorting Layers & Y-Sorting)
* **Trục sắp xếp:** Bật `Transparency Sort Mode = Custom Axis` với `X = 0, Y = 1, Z = 0` trên `Assets/Settings/Renderer2D.asset`.
* **Danh sách Sorting Layers (từ dưới lên trên):**

| Sorting Layer | Order in Layer | Đối tượng áp dụng | Ghi chú |
| :--- | :--- | :--- | :--- |
| **`Ground`** | `-10` / `-5` | Tilemap nền đất, cỏ, đường đá, chi tiết mặt đất | Không gắn Collider |
| **`Entities`** | `0` | Nhân vật (`Player`), Quái/`Dummy`, Tilemap tường/vật cản, Đạn (`Order = 5`), Bóng mờ Dash (`Order = -1`) | Tự động Y-Sorting theo trục Y |
| **`Overhead`** | `0` | Tán cây cao, mái nhà, cổng vòm, hiệu ứng thời tiết | Luôn che phủ phía trên nhân vật |
| **`WorldUI`** | `10` | Thanh máu trên đầu mục tiêu, số sát thương nhảy lên | Luôn hiển thị rõ trên cùng |

### 3.5. Cấu hình Vật lý (Physics 2D Layers)
* **`Obstacle` (Layer 6):** Gắn cho Tilemap tường, rào chắn, cây cối và vật cản cứng.
* **`Player` (Layer 7):** Gắn cho nhân vật người chơi.
* **`Enemy` (Layer 8):** Gắn cho mục tiêu tập đánh (`Dummy`) và quái vật.
* **`PlayerProjectile` (Layer 9):** Gắn cho đạn của người chơi (đã tắt va chạm với `Player` và `PlayerProjectile`).
* **`EnemyProjectile` (Layer 10):** Gắn cho đạn của quái vật (đã tắt va chạm với `Enemy` và `EnemyProjectile`).

---

## 4. Cấu trúc Thư mục Dự án (`Assets/`)

```text
Assets/
├── Animations/          # AnimationClip & AnimatorController chia theo nhân vật (K9/, Wand/)
├── Audio/               # Tài nguyên âm thanh & nhạc nền
├── Editor/              # Công cụ Editor (BuildSprite/, BuildAnimation/, Setup UI/Camera/Wand)
├── Instructions/        # Tài liệu thiết kế, hướng dẫn công cụ & nhật ký sửa lỗi (.md)
├── LPC/                 # Tài nguyên ảnh phân lớp gốc từ Universal LPC (K9/, Wand/)
├── Prefabs/             # Chia theo nhóm: Characters/, Enemies/, Environment/, Projectiles/, UI/
├── Scenes/              # Các màn chơi (TrainingRoom.unity)
├── Scripts/             # Chia theo miền: Camera/, Combat/, Effects/, Enemies/, Player/, UI/
├── Settings/            # Cấu hình URP 2D (Renderer2D.asset) & InputSystem_Actions
├── Sprites/             # Sprite đã cắt: Characters/, Enemies/, Environment/, UI/ (Common, SkillFrame, Characters)
└── Tiles/               # Các Tile .asset dùng cho Tilemap (Base/, Dirt/, Fence/, Floor/, Tree/)
```

---

## 5. Tiến độ Hiện tại & Lộ trình Tiếp theo

### Đã hoàn thành (Prototype Offline)
- [x] Công cụ tự động hóa `Build Sprite` (v1.1) và `Build Animation` (v1.0) hỗ trợ tách 2 lớp `Body` & `Head`.
- [x] Màn chơi thử nghiệm `TrainingRoom.unity` với nền Tilemap, vật cản môi trường và mục tiêu `Dummy` (`TrainingDummy`).
- [x] Điều khiển di chuyển 8 hướng (quy tắc xoay đầu/thân riêng), ngắm chuột (`AimController`), và kỹ năng Lướt `Space` 2 đơn vị kèm bóng mờ (`AfterimageGhost`).
- [x] Hai nguyên mẫu chiến đấu: cận chiến `Sword` (`K9.prefab`) và đánh xa `Wand` bắn `Fireball` tầm 6 đơn vị nổ `Wand_Boom` (`Wand.prefab`).
- [x] Giao diện `SkillHUDCanvas` dùng chung (4 ô chọn skill + 1 ô Dash, hồi chiêu từ trên xuống, tự đổi icon theo nhân vật Active).
- [x] Hệ thống `CameraController2D` bám nhân vật, lia điểm Cutscene/hướng dẫn trên Map, kèm công tắc `Mouse Look-Ahead` & `Camera Shake`.

### Lộ trình tiếp theo
1. **Mở rộng Hệ thống Kỹ năng (Skill 2, 3, 4):** Thiết kế cấu trúc dữ liệu kỹ năng (`ScriptableObject`) cho phép gắn và thi triển nhiều chiêu thức khác nhau trên 4 ô của từng lớp vũ khí (`Strike`, `[X] Arrow`, v.v.).
2. **Chỉ số Nhân vật, Thanh máu & Sát thương nổi (`WorldUI`):** Hiển thị thanh HP/MP của nhân vật, thanh máu trên đầu `Dummy`/Quái và hiệu ứng số sát thương nảy lên.
3. **Menu Cài đặt (Settings UI) & Thay đổi Trang bị động (`Sprite Library`):** Đưa công tắc bật/tắt `Camera Shake`, `Mouse Look-Ahead`, âm lượng vào Menu Cài đặt; thử nghiệm thay đổi trang bị trực tiếp trên nhân vật.
4. **Chuyển đổi Kiến trúc Mạng (Online Multiplayer):** Tích hợp Netcode, đồng bộ vị trí, hướng ngắm và chuyển các hàm `TryAttack` / `TryDash` sang mô hình Server-Authoritative / RPC.
