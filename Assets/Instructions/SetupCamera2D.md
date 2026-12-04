# Tài liệu mô tả tool Setup Main Camera 2D & Cutscene Focus

**Version:** 1.0  
**Môi trường:** Unity Editor (`6000.6.3f1`)

---

## 1. Mô tả

Bộ công cụ **Camera Setup** cùng các script trong `Assets/Scripts/Camera/` thiết lập hệ thống `Main Camera` 2D hoạt động độc lập ngoài Scene:
- Trong điều kiện bình thường: tự động bám mượt theo nhân vật người chơi đang Active (`K9`, `Wand`, hoặc `Local Player` khi lên Online).
- Khi kích hoạt sự kiện bản đồ / Cutscene / Hướng dẫn: lia máy êm tới một hoặc một chuỗi tọa độ điểm neo (`Transform`) đã đăng ký trên Map (hỗ trợ thu phóng góc nhìn và khóa điều khiển nhân vật tạm thời), sau khi chiếu xong tự động lướt về lại nhân vật.
- Hỗ trợ bật/tắt **Nhích nhẹ theo trỏ chuột (`Mouse Look-Ahead`)** và **Rung chấn nhẹ (`Camera Shake`)** có lưu `PlayerPrefs` sẵn sàng nối vào Menu Cài đặt trong game.

---

## 2. Khởi tạo & Vị trí Script

- **Script Editor:** [`Assets/Editor/CameraSetupEditor.cs`](file:///d:/Game/BaseOn/Assets/Editor/CameraSetupEditor.cs)
  - Menu **`Tools/LPC/Setup Main Camera 2D`**: tách `Main Camera` ra độc lập ở gốc Scene (nếu đang lồng trong object khác), gắn [`CameraController2D.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Camera/CameraController2D.cs) và căn tâm theo nhân vật đang Active.
  - Menu **`Tools/LPC/Create Camera Focus Zone`**: tạo nhanh một cụm đối tượng mẫu `CameraFocusZone` (có sẵn `BoxCollider2D` trigger + `CameraFocusTrigger2D` + điểm đích `CamPoint_Target`) để kéo thả thiết kế đoạn lia máy hướng dẫn ngay trên Scene View.
- **Script Runtime (`Assets/Scripts/Camera/`):**
  - [`CameraController2D.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Camera/CameraController2D.cs): điều khiển chính gắn trên `Main Camera`.
  - [`CameraFocusTrigger2D.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Camera/CameraFocusTrigger2D.cs): gắn trên vùng sự kiện bản đồ để đăng ký danh sách điểm chiếu Cutscene.

---

## 3. Các Tính năng & Thông số Chính

### 3.1. Bám mục tiêu & Giới hạn biên Map (`CameraController2D`)
- **Follow Target:** Tự động tìm `PlayerController` đang Active nếu để trống hoặc khi người chơi đổi nhân vật (`K9` ↔ `Wand`). Di chuyển mượt trong `LateUpdate()` bằng `SmoothDamp` (`followSmoothTime = 0.12s`).
- **Map Bounds (Tùy chọn):**
  - Kéo một `Collider2D` (`BoxCollider2D` hoặc `CompositeCollider2D` bật `Is Trigger`) bao quanh rìa bản đồ vào ô **`Map Bounds Collider`**, *hoặc* bật **`Use Manual Bounds`** (`manualMinBounds` / `manualMaxBounds`, có vẽ khung Gizmo xanh trên Scene View) để chặn Camera không chiếu lòi khoảng trống ngoài bản đồ.

### 3.2. Chiếu điểm Cutscene / Hướng dẫn trên Map (`CameraFocusTrigger2D`)
Mỗi bước trong danh sách **`Focus Steps`** (`CameraFocusStep`) gồm:
- `targetPoint`: `Transform` của Empty GameObject đặt tại vị trí cần chiếu trên Map (vẽ đường nối Gizmo màu vàng từ vùng kích hoạt tới từng điểm).
- `holdDuration`: thời gian dừng máy tại điểm đó (giây).
- `panSmoothTime`: độ mượt khi lướt tới điểm đó (mặc định `0.35s`).
- `customOrthoSize`: độ phóng góc nhìn tại điểm đó (ví dụ `5.5` để zoom gần vào mục tiêu; để `<= 0` nếu muốn giữ nguyên góc nhìn mặc định `7`).

**Cách kích hoạt bằng Code (nếu không dùng vùng Trigger bước vào):**
```csharp
// Chiếu tới 1 điểm đơn lẻ trong 2 giây rồi tự quay về nhân vật:
CameraController2D.Instance.FocusOn(bossGatePoint, holdDuration: 2f, customOrthoSize: 5.5f);

// Hủy sớm Cutscene (ví dụ người chơi bấm nút Bỏ qua / Skip) và trả về nhân vật ngay:
CameraController2D.Instance.ReturnToPlayer();
```
*(Mẹo test nhanh: Trong lúc đang Play, chuột phải vào component `CameraFocusTrigger2D` trong Inspector → chọn **`Test Focus In Play Mode`** để xem thử đường lia máy ngay lập tức).*

### 3.3. Công tắc dành cho Menu Cài đặt (Settings Menu)
- **Nhích theo trỏ chuột (`EnableMouseLookAhead`):** Dịch tâm camera lệch nhẹ tối đa `0.75` đơn vị về phía con trỏ chuột (tự động tắt tạm thời khi đang chiếu Cutscene).
- **Rung chấn nhẹ (`EnableCameraShake`):** Rung nhẹ khi đòn cận chiến chém trúng mục tiêu hoặc khi đạn `Fireball` phát nổ (`TriggerShake`).
- **Kết nối vào UI `Toggle` trong Menu Cài đặt sau này:**
  - Gắn sự kiện `Toggle.onValueChanged` gọi trực tiếp `CameraController2D.Instance.SetMouseLookAheadEnabled(bool)` và `CameraController2D.Instance.SetCameraShakeEnabled(bool)`.
  - Khi `saveSettingsToPlayerPrefs = true` (mặc định bật), lựa chọn của người chơi được lưu tự động dưới khóa `Setting_CameraLookAhead` và `Setting_CameraShake`.
