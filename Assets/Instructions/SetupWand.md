# Tài liệu mô tả tool Setup Wand & Fireball Prefabs

**Version:** 1.0  
**Môi trường:** Unity Editor (`6000.6.3f1`)

---

## 1. Mô tả

Tool **Setup Wand & Fireball Prefabs** tự động hóa toàn bộ quy trình đóng gói nhân vật đánh xa **`Wand`** (2 lớp `Body` & `Head`) cùng đạn kỹ năng **`Fireball`** (bay thẳng tầm `6` đơn vị và phát nổ `Wand_Boom` khi va chạm).

Mục tiêu là giúp tạo nhanh hoặc tái tạo lại đầy đủ `AnimatorController` và `Prefab` chiến đấu tầm xa chỉ bằng 1 cú click mà không cần kéo nối thủ công từng tham chiếu trong Inspector.

---

## 2. Khởi tạo & Vị trí Script

- **Script nguồn:** [`Assets/Editor/WandCharacterSetup.cs`](file:///d:/Game/BaseOn/Assets/Editor/WandCharacterSetup.cs)
- **Cách chạy tool:**
  - Trên thanh menu Unity: **`Tools/LPC/Setup Wand & Fireball Prefabs`**.

---

## 3. Tài nguyên Đầu vào & Đầu ra

### 3.1. Đầu vào yêu cầu
- **Sprites (`Assets/Sprites/Characters/Wand/`):**
  - `Body/walk.png`, `Head/walk.png`
  - `fireball.png`, `boom.png`
  - Icon kỹ năng UI: `Assets/Sprites/UI/Characters/Wand/wand_skill1_fireball.png`
- **Animation Clips (`Assets/Animations/Wand/`):**
  - `Body/Walk/Wand_Body_Walk_*.anim`, `Body/Thrust/Wand_Body_Thrust_*.anim` (và tương tự cho `Head/`)
  - `Skill1/Fireball/Wand_Fireball.anim`, `Skill1/Effect/Wand_Boom.anim`
- **Input Actions:** `Assets/Settings/InputSystem_Actions.inputactions` (`Player/Move`, `Player/Attack`).

### 3.2. Đầu ra tự động sinh / cập nhật
1. **`Assets/Animations/Wand/Skill1/Wand_Fireball_Animator.controller`:**
   - Default state `Fireball` (`Wand_Fireball.anim`, `Loop = true`, `Speed = 3`).
   - State nổ `Wand_Boom` (`Wand_Boom.anim`, `Speed = 1.5`) nối từ `Any State` qua Trigger **`Boom`**.
2. **`Assets/Prefabs/Projectiles/Fireball.prefab`:**
   - Gán Layer `PlayerProjectile` (Layer 9), PPU đồng bộ `32`.
   - Gắn `SpriteRenderer` (`Entities`, `Order = 5`), `Animator`, `CircleCollider2D` (`Is Trigger = true`, `Radius = 0.25`), `Rigidbody2D` (`Kinematic`, `Gravity = 0`).
   - Gắn [`Projectile.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Combat/Projectile.cs): `speed = 8`, `maxRange = 6`, `damage = 10`, `rotationOffsetDegrees = -90` (bù góc vẽ dọc của sprite cầu lửa), va chạm với `Enemy` & `Obstacle`.
3. **`Wand_Body_Animator.controller` & `Wand_Head_Animator.controller`:**
   - Tạo tự động clip `Idle` nếu chưa có, thiết lập 3 Blend Tree 2D Simple Directional (`Idle`, `Walk`, `Thrust`) với các tham số `MoveX`, `MoveY`, `IsMoving`, `Attack`.
4. **`Assets/Prefabs/Characters/Wand.prefab`:**
   - Root gắn Tag `Player`, Layer `Player`, `SortingGroup` (`Entities`), `Rigidbody2D`, `CapsuleCollider2D` ở bàn chân.
   - 2 object con `BodyVisual` (`Order = 0`) và `HeadVisual` (`Order = 1`).
   - Gắn sẵn `PlayerController`, `AimController`, và `PlayerCombat` ở chế độ **`RangedProjectile`** (`projectileRange = 6`, gắn `Fireball.prefab` và icon `wand_skill1_fireball.png` vào ô kỹ năng số 1).

---

## 4. Lưu ý kỹ thuật

- Tool luôn gọi `AssetDatabase.SaveAssets()` ngay sau khi tạo mới `AnimatorController` trước khi lưu `.prefab` để đảm bảo GUID ổn định, tránh lỗi `Missing (Runtime Animator Controller)`.
- Khi thay đổi thông số hoặc cập nhật lại animation của `Wand`, có thể chạy lại menu `Tools/LPC/Setup Wand & Fireball Prefabs` để đồng bộ sạch toàn bộ Prefab.
