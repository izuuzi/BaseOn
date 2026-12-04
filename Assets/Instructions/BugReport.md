# Bug Report & Lịch Sử Khắc Phục

Tài liệu tổng hợp các lỗi/vấn đề đã phát hiện trong quá trình phát triển dự án, kèm nguyên nhân và cách khắc phục.

---

## Tổng hợp theo thời gian

| # | Thời gian | Vấn đề / Bug | Trạng thái |
|---|---|---|---|
| 1 | `2026-11-27` (Giai đoạn Idle/Walk) | Clip `Idle`/`Walk` không lặp hoặc chạy quá nhanh | Đã xử lý |
| 2 | `2026-11-27` (Giai đoạn Idle/Walk) | Di chuyển chéo xuống-phải (`S + D`) thân quay `Down` thay vì `Right` | Đã xử lý |
| 3 | `2026-11-27` (Giai đoạn Idle/Walk) | Sprite `Body`/`Head` bị đặt PPU = `64` thay vì chuẩn `32` | Đã xử lý |
| 4 | `2026-11-27` (Giai đoạn Tool) | Cảnh báo API cũ Unity 6 & `CS0649` trong Editor scripts | Đã xử lý |
| 5 | `2026-11-27 03:22` | Lỗi compile `CS1644` (`default` literal) trong `PlayerCombat.cs` | Đã xử lý |
| 6 | `2026-11-27 05:43` | Đổi tùy chọn trong `Build Sprite` làm reset toàn bộ dấu tick | Đã ghi nhận |
| 7 | `2026-11-27 05:58` | Thiếu tham chiếu `System.dll` khi compile check `BuildAnimationProcessor` | Đã xử lý |
| 8 | `2026-11-27 23:07` | `Player` bị gắn trùng 2 lần `PlayerCombat` và `AimController` | Đã xử lý |
| 9 | `2026-11-27 23:07` | Đòn đánh `Slash` không trúng `dummy_0` | Đã xử lý |
| 10 | `2026-11-27 23:34` | `Player` bị cản lại khi chạm vào `dummy_0` | Đã xử lý |
| 11 | `2026-11-27 23:37` | `EnemyProjectile × EnemyProjectile` còn bật va chạm | Đã xử lý |
| 12 | `2026-11-27 23:42` | Y-sorting chưa hoạt động (`Transparency Sort Mode = Default`) | Đã xử lý |
| 13 | `2026-11-27 23:47` | Hoạt ảnh `Slash` và vùng gây sát thương lệch hướng nhau | Đã xử lý |
| 14 | `2026-11-27 23:53` | `Player` vẫn di chuyển được khi đang thực hiện động tác `Slash` | Đã xử lý |
| 15 | `2026-11-28 03:07` | Hướng xoay của `Fireball` bị lệch `90°` so với đường bay | Đã xử lý |
| 16 | `2026-11-28 03:24` | `Fireball.prefab` bị Missing Animator/Animation & anim chạy chậm | Đã xử lý |
| 17 | `2026-11-28 04:16` | `Wand` ở trạng thái `Idle` đứng im không có động tác thở | Đã xử lý |
| 18 | `2026-12-03 21:48` | Khung `Frame` của ô Skill UI che khuất hình `Art` bên trong | Đã xử lý |

---

## Chi tiết từng Bug

### 1. Clip `Idle` / `Walk` không lặp và chạy quá nhanh
- **Thời gian:** `2026-11-27` (trước `03:18`)
- **Nguyên nhân:** Một số clip (`K9_Idle_Right`, `K9_Idle_Up`, `K9_Walk_Up`) bị tắt `Loop Time` (`m_LoopTime: 0`), đồng thời `SampleRate` mặc định để `12` khiến clip Idle chỉ có 2 frame phát quá nhanh.
- **Cách khắc phục:** Bật `Loop Time` cho toàn bộ clip `Idle`/`Walk` và đặt `Samples = 4` cho `Idle`, `Samples = 10` cho `Walk` (đồng bộ luôn trong `DualLayerCharacterSetup.cs`).

### 2. Di chuyển chéo xuống-phải (`S + D`) thân quay `Down` thay vì `Right`
- **Thời gian:** `2026-11-27` (trước `03:18`)
- **Nguyên nhân:** Trong `2D Simple Directional Blend Tree`, các node được xếp theo thứ tự `Left` → `Down` → `Right`. Khi vector nhập chéo `(0.71, -0.71)` cho trọng số bằng nhau, Unity ưu tiên node đứng trước (`Down`).
- **Cách khắc phục:** Thêm `SnapCardinal()` và chế độ `BodyDiagonalMode.UpOnDiagonalUp_SidewaysOnDiagonalDown` trong [`PlayerController.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Player/PlayerController.cs) để khóa hướng thân về ngang (`Left`/`Right`) khi đi chéo xuống.

### 3. PPU của sprite `Body`/`Head` bị đặt `64` thay vì chuẩn `32`
- **Thời gian:** `2026-11-27` (trước `03:18`)
- **Nguyên nhân:** Cấu hình import trước đó để `64`, lệch với chuẩn dự án (`32` PPU).
- **Cách khắc phục:** Đổi toàn bộ `.meta` của sprite `K9` về `32`, bổ sung ô nhập PPU tự chọn + nút chọn nhanh (`16`, `32`, `64`, `100`) trong [`BuildSpriteWindow.cs`](file:///d:/Game/BaseOn/Assets/Editor/BuildSprite/BuildSpriteWindow.cs) và hàm `EnsureSpritesPixelsPerUnit` trong [`DualLayerCharacterSetup.cs`](file:///d:/Game/BaseOn/Assets/Editor/BuildSprite/DualLayerCharacterSetup.cs).

### 4. Cảnh báo API cũ Unity 6 & `CS0649` trong Editor scripts
- **Thời gian:** `2026-11-27` (trước `03:18`)
- **Nguyên nhân:** `Object.FindFirstObjectByType` và `TextureImporter.spritePixelsToUnits` bị deprecated trên Unity 6; các model deserialize JSON chưa gán giá trị trực tiếp gây cảnh báo `CS0649`.
- **Cách khắc phục:** Đổi sang `FindAnyObjectByType`, `importer.spritePixelsPerUnit`, và bọc `#pragma warning disable/restore 0649` trong [`BuildSpriteModels.cs`](file:///d:/Game/BaseOn/Assets/Editor/BuildSprite/BuildSpriteModels.cs).

### 5. Lỗi compile `CS1644` (`default` literal) trong `PlayerCombat.cs`
- **Thời gian:** `2026-11-27 03:22`
- **Nguyên nhân:** Khai báo `[SerializeField] private LayerMask hitLayers = default;` sử dụng cú pháp C# 7.1, không tương thích khi kiểm tra bằng trình biên dịch Mono C# 7.0 mặc định.
- **Cách khắc phục:** Đổi thành `= new LayerMask();` trong [`PlayerCombat.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Player/PlayerCombat.cs).

### 6. Đổi tùy chọn trong `Build Sprite` làm reset toàn bộ dấu tick
- **Thời gian:** `2026-11-27 05:43`
- **Nguyên nhân:** Mỗi lần thay đổi `Trim Empty Trailing Frames` hoặc `Use character.json Order`, [`BuildSpriteWindow.cs`](file:///d:/Game/BaseOn/Assets/Editor/BuildSprite/BuildSpriteWindow.cs#L179-L190) gọi lại `ScanFolder()`, tạo mới danh sách với `enabled = true` mặc định.
- **Cách khắc phục:** Hướng dẫn dùng nút `Select None` trước khi chọn animation cần build; đồng thời áp dụng cơ chế `preserveSelection` khi quét lại trong tool mới [`BuildAnimationWindow.cs`](file:///d:/Game/BaseOn/Assets/Editor/BuildAnimation/BuildAnimationWindow.cs).

### 7. Thiếu tham chiếu `System.dll` khi kiểm tra biên dịch `BuildAnimationProcessor.cs`
- **Thời gian:** `2026-11-27 05:58`
- **Nguyên nhân:** `Regex` nằm trong `System.dll`, chưa được truyền vào lệnh `mcs` khi kiểm tra compile độc lập.
- **Cách khắc phục:** Bổ sung `-r:System.dll` vào lệnh kiểm tra compile; kết quả 0 errors, 0 warnings.

### 8. `Player` bị gắn trùng 2 lần `PlayerCombat` và `AimController`
- **Thời gian:** `2026-11-27 23:07`
- **Nguyên nhân:** GameObject `Player` trong [`SampleScene.unity`](file:///d:/Game/BaseOn/Assets/Scenes/SampleScene.unity#L461-L530) bị add trùng 2 component `PlayerCombat` và 2 `AimController`, dẫn đến mỗi cú click chuột gọi `TryAttack()` 2 lần.
- **Cách khắc phục:** Chọn `Player` trong Hierarchy → Remove bớt 1 `PlayerCombat` và 1 `AimController`.

### 9. Đòn đánh `Slash` không trúng `dummy_0`
- **Thời gian:** `2026-11-27 23:07`
- **Nguyên nhân:** `PlayerCombat.hitLayers` đang để `Nothing` (`m_Bits: 0`) và `dummy_0` đang ở Layer `Default` (`0`) thay vì `Enemy` (`8`).
- **Cách khắc phục:** Chọn `Hit Layers = Enemy` trong `PlayerCombat` và đổi Layer của `dummy_0` sang `Enemy`.

### 10. `Player` bị cản lại khi va chạm `dummy_0`
- **Thời gian:** `2026-11-27 23:34`
- **Nguyên nhân:** `CapsuleCollider2D` của `dummy_0` tắt `Is Trigger` (`m_IsTrigger: 0`), kích thước phủ toàn thân (`0.90625 x 1.4375`), và cặp `Player × Enemy` đang bật trong `Layer Collision Matrix`.
- **Cách khắc phục:**
  - Nếu muốn đi xuyên: bật `Is Trigger` trên `dummy_0` hoặc bỏ tick `Player × Enemy` trong `Physics 2D`.
  - Nếu muốn cản ở chân nhưng đi lách sau đầu được: giữ `Is Trigger = false` và thu nhỏ `CapsuleCollider2D` của `dummy_0` xuống phần chân.

### 11. `EnemyProjectile × EnemyProjectile` còn bật va chạm trong `Layer Collision Matrix`
- **Thời gian:** `2026-11-27 23:37`
- **Nguyên nhân:** Chưa bỏ tick ô giao nhau `EnemyProjectile × EnemyProjectile` trong `Edit → Project Settings → Physics 2D`.
- **Cách khắc phục:** Bỏ tick `EnemyProjectile × EnemyProjectile` (và tùy chọn bỏ tick `PlayerProjectile × EnemyProjectile` nếu không muốn đạn 2 phe triệt tiêu nhau).

### 12. Y-sorting chưa hoạt động (`Transparency Sort Mode = Default`)
- **Thời gian:** `2026-11-27 23:42`
- **Nguyên nhân:** Project dùng URP 2D và file [`Renderer2D.asset`](file:///d:/Game/BaseOn/Assets/Settings/Renderer2D.asset#L29-L30) đang để `m_TransparencySortMode: 0` (`Default`) dù `m_TransparencySortAxis` đã là `(0, 1, 0)`.
- **Cách khắc phục:** Mở `Assets/Settings/Renderer2D.asset` → đổi **Transparency Sort Mode** sang **`Custom Axis`** với trục `(0, 1, 0)`.

### 13. Hoạt ảnh `Slash` và vùng gây sát thương lệch hướng nhau
- **Thời gian:** `2026-11-27 23:47`
- **Nguyên nhân:** `PlayerController.Update()` ghi đè `MoveX`/`MoveY` trên cả `bodyAnimator` và `headAnimator` mỗi frame bằng `_lastBodyDir`/`_lastHeadDir`, làm mất hướng chuột vừa được `PlayerCombat` set khi bắt đầu chém.
- **Cách khắc phục:** Thêm `PlayerCombat.IsAttacking` và `PlayerController.SetFacingDirection()` trong [`PlayerCombat.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Player/PlayerCombat.cs) và [`PlayerController.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Player/PlayerController.cs); khi `IsAttacking == true`, `PlayerController` không ghi đè `MoveX`/`MoveY`.

### 14. `Player` vẫn di chuyển được trong lúc đang thực hiện động tác `Slash`
- **Thời gian:** `2026-11-27 23:53`
- **Nguyên nhân:** `PlayerController` vẫn đọc `moveAction` và gán `linearVelocity` cho `Rigidbody2D` trong khi đang tấn công.
- **Cách khắc phục:** Thêm `lockMovementWhileAttacking = true` trong [`PlayerController.cs`](file:///d:/Game/BaseOn/Assets/Scripts/Player/PlayerController.cs); khi `IsAttacking == true`, đưa `_moveInput` và `_rb.linearVelocity` về `Vector2.zero` đến khi chém xong.

### 15. Hướng xoay của `Fireball` bị lệch `90°` so với đường bay
- **Thời gian:** `2026-11-28 03:07`
- **Nguyên nhân:** Sprite gốc trong [`fireball.png`](file:///d:/Game/BaseOn/Assets/Sprites/Characters/Wand/fireball.png) được vẽ theo chiều dọc (đầu tròn hướng lên trên `+Y`, đuôi lửa hướng xuống dưới), trong khi `Projectile.ApplyRotation()` mặc định coi hướng gốc là sang phải (`+X`).
- **Cách khắc phục:** Đặt `rotationOffsetDegrees = -90f` trong [`Fireball.prefab`](file:///d:/Game/BaseOn/Assets/Prefabs/Projectiles/Fireball.prefab) và [`WandCharacterSetup.cs`](file:///d:/Game/BaseOn/Assets/Editor/WandCharacterSetup.cs).

### 16. `Fireball.prefab` bị Missing Animator/Animation & anim bay quá chậm
- **Thời gian:** `2026-11-28 03:24`
- **Nguyên nhân:** Trong [`WandCharacterSetup.cs`](file:///d:/Game/BaseOn/Assets/Editor/WandCharacterSetup.cs), `AssetDatabase.DeleteAsset` xóa `.controller` cũ và tạo mới nhưng không gọi `AssetDatabase.SaveAssets()` trước khi lưu `Fireball.prefab`, khiến Prefab bị Missing reference; đồng thời `m_Speed = 1` (`10 FPS`) chậm hơn thời gian bay `0.75s` (6 đơn vị / tốc độ 8).
- **Cách khắc phục:** Bổ sung `AssetDatabase.SaveAssets()` ngay sau khi tạo `Wand_Fireball_Animator.controller`, gắn lại controller cho `Fireball.prefab`, và tăng `Speed` của state `Fireball` lên `3` trong [`Wand_Fireball_Animator.controller`](file:///d:/Game/BaseOn/Assets/Animations/Wand/Skill1/Wand_Fireball_Animator.controller).

### 17. `Wand` ở trạng thái `Idle` đứng im không có động tác thở
- **Thời gian:** `2026-11-28 04:16`
- **Nguyên nhân:** Lúc chạy `WandCharacterSetup.cs`, thư mục `Assets/Sprites/Characters/Wand/Body/` và `Head/` chưa có `idle.png` nên tool tạo tạm 8 clip `Wand_*_Idle_*` chỉ có 1 frame tĩnh (`walk_{dir}_0`).
- **Cách khắc phục:** Xuất `Assets/LPC/Wand/standard/idle` bằng `Build Sprite` (`SplitBodyAndHead`, `PPU = 32`), sau đó dùng `Build Animation` xuất đè 8 clip `Wand_Body_Idle_*` và `Wand_Head_Idle_*` (4 FPS, Loop = true).

### 18. Khung `Frame` của ô Skill UI che khuất hình `Art` bên trong
- **Thời gian:** `2026-12-03 21:48`
- **Nguyên nhân:** Trong Unity UI (`Canvas`), đối tượng con tạo sau (nằm dưới trong Hierarchy) sẽ vẽ đè lên đối tượng tạo trước. Lòng giữa của sprite `frame_none.png` / `frame_selected.png` là nền trắng đặc không trong suốt, nên khi `Frame` nằm sau `ArtFill` thì phần nền trắng che mất icon kỹ năng.
- **Cách khắc phục:** Đảo thứ tự khởi tạo trong [`SkillBarUISetup.cs`](file:///d:/Game/BaseOn/Assets/Editor/SkillBarUISetup.cs): tạo `Frame` đầu tiên (lớp dưới cùng làm nền) → `ArtDim` → `ArtFill` (lớp trên cùng).
