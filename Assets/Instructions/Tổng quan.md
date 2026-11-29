# Tổng quan Dự án Game 2D Top-Down Action RPG (Unity)

Tài liệu tổng hợp các quy chuẩn kỹ thuật, thiết kế hệ thống nhân vật và lộ trình triển khai hiện tại của dự án (lấy cảm hứng từ lối chơi *Thời Đại Hiệp Sĩ*).

---

## 1. Quy trình Đồ họa & Tự động hóa Asset (Pixelorama -> Unity)

* **Chuẩn kích thước & Thông số Import:**
  * **Nhân vật & Trang bị:** Lưới `64x64` pixel, đặt `Custom Pivot` tại lòng bàn chân (ví dụ: `X = 0.5, Y = 0.08`) để đồng bộ tọa độ khi ghép chồng nhiều lớp.
  * **Tileset môi trường:** Lưới `32x32` pixel.
  * **Cài đặt Unity Inspector:** `Sprite Mode = Multiple`, `Pixels Per Unit (PPU) = 32`, `Filter Mode = Point (no filter)`, `Compression = None`, `Max Size = 4096`.
* **Quy trình tách lớp (Pixelorama):**
  * Nhập Sprite Sheet gốc từ Universal LPC theo chế độ lưới `64x64`.
  * Tách riêng từng bộ phận cơ sở (thân, đầu, biểu cảm mặt, cánh tay) sang các Layer độc lập để làm khuôn vẽ đè trang bị (giáp, mũ, găng tay) và xuất file `.png` tách rời theo từng món.
* **Công cụ Editor tự động (`Assets/Editor/LPCLayerSetupWindow.cs`):**
  * Đọc trực tiếp file `.json` manifest của Universal LPC.
  * Tự động tạo các GameObject con cho từng bộ phận, gắn component `Sorting Group` lên đối tượng gốc và thiết lập `Order in Layer` theo tiền tố tên file (`010` cho thân, `100` cho đầu, `101` cho biểu cảm mặt).

---

## 2. Thiết kế Hệ thống Nhân vật & Luật chơi (Game Design)

### 2.1. Chủng tộc & Tương khắc Nguyên tố / Địa hình (6 Races)

| Chủng tộc | Giới tính | Nội tại (I) | Nội tại (II) & Điều kiện |
| :--- | :--- | :--- | :--- |
| **Human** | Nam / Nữ | Tăng `15%` EXP từ mọi nguồn | Có thể học tất cả các Class |
| **Elf** | Nam / Nữ | Tăng `15%` tốc độ di chuyển; tăng `15%` sát thương tại địa hình rừng (*Jungle Field*) | Yêu cầu đạt `STR = 250` để sử dụng lớp vũ khí *GreatSword* |
| **IceGuy** | Nam / Nữ | Tăng `15%` sát thương Băng; `+30%` kháng Băng; `-40%` kháng Lửa; `-25%` tốc độ trên *Fire Field* | Cấm dùng kỹ năng hệ Lửa; miễn nhiễm hiệu ứng bất lợi hệ Băng |
| **FireGuy** | Nam / Nữ | Tăng `15%` sát thương Lửa; `+30%` kháng Lửa; `-40%` kháng Băng; `-25%` tốc độ trên *Ice Field* | Cấm dùng kỹ năng hệ Băng; miễn nhiễm hiệu ứng bất lợi hệ Lửa |
| **Undead** | Không | Tăng `15%` sát thương Bóng Tối; `+30%` kháng Bóng Tối; `-30%` kháng Ánh Sáng; `-15%` kháng Lửa; `-25%` tốc độ trên *Holy Field* | Giảm `15%` sát thương kỹ năng hệ Ánh Sáng; cấm học *Priest*; tự hồi sinh sau `300s` (PvP) / `600s` (Normal) *(sẽ cân bằng lại sau)* |
| **Angel** | Nam / Nữ | Tăng `15%` sát thương Ánh Sáng; `+30%` kháng Ánh Sáng; `-30%` kháng Bóng Tối; `-15%` tốc độ trên *Dark Field* | Cấm dùng kỹ năng hệ Bóng Tối |

### 2.2. Vũ khí chính (Main Weapon)

| Vũ khí chính | Kỹ năng cơ bản | Quy tắc & Ghi chú | Trạng thái |
| :--- | :--- | :--- | :--- |
| **Sword** | NA / Strike / Skill 3... | Mặc định không dùng được phép (có thể học *Mage* để phá luật) | Triển khai |
| **GreatSword** | NA / Counter / Skill 3... | Mặc định không dùng được phép | Triển khai |
| **Wand** | NA / `[X]` Arrow / Skill 3... | Mang nguyên tố `[X]`; cấm dùng kiếm/dao; cấm học *Mage* | Triển khai |
| **Book** | NA / `[X]` Ball / Skill 3... | Mang nguyên tố `[X]`; cấm dùng kiếm; cấm học *Mage* | Triển khai |
| **Knife** | NA / Dart / Skill 3... | Có thể sử dụng một số kỹ năng phép | Triển khai |
| **Bow** | — | — | Tạm hoãn (`Not implement`) |

### 2.3. Nghề phụ (Sub Class — Tối đa 2 ô)

| Nghề phụ | Hiệu ứng & Kỹ năng | Điều kiện & Giới hạn | Trạng thái |
| :--- | :--- | :--- | :--- |
| **Mage** | Cho phép dùng kỹ năng phép như Wand/Book với `80%` hiệu quả | Chiếm toàn bộ ô nghề phụ (trừ khi dùng *Knife*); không thể học nếu đang dùng *Wand* hoặc *Book* | Triển khai |
| **Chef** | — | — | Tạm hoãn (`Not implement`) |
| **Crafter** | — | — | Tạm hoãn (`Not implement`) |
| **Blacksmith** | — | — | Tạm hoãn (`Not implement`) |
| **Priest** | — | Bị cấm đối với chủng tộc *Undead* | Tạm hoãn (`Not implement`) |

### 2.4. Quy tắc ngoại lệ & Hệ thống Trang bị 2 tay
* **Cơ chế Override (Phá luật):** Nhân vật sử dụng **Sword** có thể học nghề phụ **Mage** để mở khóa khả năng dùng phép (hiệu quả 80%).
* **Tương thích chủng tộc:** **Undead** vẫn có thể trang bị **Wand** hoặc **Book** (bao gồm cả nguyên tố Ánh Sáng với sát thương bị giảm 15%).
* **Quản lý 2 tay (`MainHandSlot` & `OffHandSlot`):** Hỗ trợ phân loại vũ khí theo 3 nhóm (`OneHanded`, `OffHandOnly`, `TwoHanded`) để xử lý cầm kết hợp Kiếm + Khiên, Song kiếm hoặc vũ khí 2 tay (Cung, Đại kiếm, Trượng dài).

---

## 3. Kiến trúc Chiến đấu & Cấu hình Scene trong Unity

### 3.1. Cơ chế Điều khiển & Chiến đấu
* **Ngắm định hướng (`AimController`):** Xoay hướng tấn công tự do theo vị trí con trỏ chuột.
* **Khóa mục tiêu & Vận sức:** Hỗ trợ khóa mục tiêu theo vị trí trên bản đồ và cơ chế gồng/vận sức (Charge) cho các kỹ năng đánh xa.

### 3.2. Cấu hình Hiển thị (Sorting Layers & Y-Sorting)
* **Trục sắp xếp:** Bật `Transparency Sort Mode = Custom Axis` với thông số `X = 0, Y = 1, Z = 0` trong `Graphics` (hoặc `Renderer2D` nếu dùng URP).
* **Danh sách Sorting Layers (từ dưới lên trên):**

| Sorting Layer | Order in Layer | Đối tượng áp dụng | Ghi chú |
| :--- | :--- | :--- | :--- |
| **`Ground`** | `-10` / `-5` | Tilemap nền đất, cỏ, đường đá, chi tiết mặt đất | Không gắn Collider |
| **`Entities`** | `0` | Nhân vật (`Player`), Quái/Dummy, Tilemap tường (`Walls`), Vũ khí rời, Đạn | Tilemap `Walls` đặt `Mode = Individual` để Y-Sorting chuẩn xác |
| **`Overhead`** | `0` | Tán cây cao, mái nhà, cổng vòm, hiệu ứng thời tiết | Luôn che phủ phía trên nhân vật |
| **`WorldUI`** | `10` | Thanh máu trên đầu mục tiêu, số sát thương nhảy lên | Luôn hiển thị rõ trên cùng |

### 3.3. Cấu hình Vật lý (Physics 2D Layers)
* **`Obstacle`:** Gắn cho Tilemap `Walls` và vật cản cứng.
* **`Player`:** Gắn cho nhân vật người chơi.
* **`Enemy`:** Gắn cho mục tiêu tập đánh (`Dummy`) và quái vật.
* **`PlayerProjectile`:** Gắn cho đạn kỹ năng của người chơi (tắt va chạm với `Player` và `PlayerProjectile` trong *Layer Collision Matrix*).
* **`EnemyProjectile`:** Gắn cho đạn của quái vật (tắt va chạm với `Enemy` và `EnemyProjectile`).

---

## 4. Lộ trình Triển khai Tiếp theo (Giai đoạn Combat Sandbox)

1. **Dựng bản đồ thử nghiệm:** Tạo `Grid` và `Tile Palette` từ bộ tileset `32x32`, tô lớp nền `Ground` và tường bao `Walls` (gắn `Tilemap Collider 2D` + `Composite Collider 2D`), đặt mục tiêu `Dummy`.
2. **Hoàn thiện Prefab Nhân vật:** Lắp sprite cơ sở vào cấu trúc lớp đã tạo, viết script di chuyển 2D top-down và tích hợp `AimController`.
3. **Thử nghiệm Chiến đấu & Trang bị:** Xây dựng khung đòn đánh thường và kỹ năng mẫu cho 1 vũ khí cận chiến (`Sword`) + 1 vũ khí đánh xa (`Wand`/`Book`), đồng thời tích hợp `Sprite Library` để kiểm tra tính năng thay đổi trang bị trực tiếp.