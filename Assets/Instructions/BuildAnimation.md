# Tài liệu mô tả tool Build Animation

**Version:** 1.0  
**Môi trường:** Unity Editor (`6000.6.3f1`)

---

## 1. Mô tả

Tool **Build Animation** dùng để chuyển đổi các sprite sheet đã được slice (hoặc các đoạn `Sprite` rời nhập thủ công) thành các file `AnimationClip` (`.anim`) hoàn chỉnh và lưu vào thư mục chỉ định.

Mục tiêu chính là tự động hóa quá trình tạo `AnimationClip` cho các hành động của nhân vật (như `Idle`, `Walk`, `Slash`, `Combat`, `Hurt`, v.v.) theo đúng quy ước đặt tên, tốc độ khung hình (FPS), chế độ lặp (`Loop Time`), và hỗ trợ đầy đủ kiến trúc 2 lớp **Body & Head** giống bộ animation `K9`.

---

## 2. Khởi tạo & Vị trí Script

- Toàn bộ script của tool được đặt trong `Assets/Editor/BuildAnimation/`:
  - `BuildAnimationModels.cs`: khai báo cấu hình (`BuildAnimationSettings`), dữ liệu từng mục animation (`AnimationBuildEntry`), chế độ `AnimationLayerMode` / `AnimationInputType`, và báo cáo kết quả (`AnimationBuildReport`).
  - `BuildAnimationProcessor.cs`: xử lý quét thư mục sprites, tự động nhận diện hướng (`up`, `left`, `down`, `right`, hoặc `single`), cắt khoảng frame, và tạo/cập nhật `.anim`.
  - `BuildAnimationWindow.cs`: giao diện `EditorWindow` chính.
- Cách mở tool:
  - Qua thanh menu Unity: **`Tools/LPC/Build Animation`**.
  - Qua menu chuột phải trong cửa sổ Project khi chọn thư mục trong `Assets/Sprites/...`: **`Assets/Build Animation From Folder`**.

---

## 3. Chế độ hoạt động & Cấu trúc Đầu ra

### 3.1. Chế độ `Merged`

Dùng cho nhân vật chỉ có 1 lớp sprite duy nhất (không tách đầu và thân):
- **Đầu vào:** quét các file `.png` nằm trực tiếp trong `Sprites Folder` (ví dụ `Assets/Sprites/Characters/K9/*.png`) hoặc nhập thủ công.
- **Đầu ra:** xuất thẳng các file `.anim` vào `Output Folder` (ví dụ `Assets/Animations/K9/`):
  - `Assets/Animations/K9/K9_Slash_Up.anim`
  - `Assets/Animations/K9/K9_Slash_Down.anim`
  - `Assets/Animations/K9/K9_Slash_Left.anim`
  - `Assets/Animations/K9/K9_Slash_Right.anim`

### 3.2. Chế độ `SplitBodyAndHead`

Dùng cho nhân vật tách 2 lớp **Body** và **Head**:
- **Đầu vào:** tự động quét và ghép cặp theo tên file trong 2 thư mục con `Body/` và `Head/` của `Sprites Folder` (ví dụ `Assets/Sprites/Characters/K9/Body/slash_128.png` và `Assets/Sprites/Characters/K9/Head/slash_128.png`).
- **Đầu ra:** tự động tạo 2 thư mục con `Body/` và `Head/` bên trong `Output Folder` và xuất clip theo đúng chuẩn:
  ```text
  Assets/Animations/<CharacterName>/
  ├── Body/
  │   ├── <CharacterName>_Body_<AnimName>_Up.anim
  │   ├── <CharacterName>_Body_<AnimName>_Down.anim
  │   ├── <CharacterName>_Body_<AnimName>_Left.anim
  │   └── <CharacterName>_Body_<AnimName>_Right.anim
  └── Head/
      ├── <CharacterName>_Head_<AnimName>_Up.anim
      ├── <CharacterName>_Head_<AnimName>_Down.anim
      ├── <CharacterName>_Head_<AnimName>_Left.anim
      └── <CharacterName>_Head_<AnimName>_Right.anim
  ```
  *(Ví dụ: `K9_Body_Slash_Up.anim`, `K9_Head_Slash_Up.anim`.)*

---

## 4. Giao diện người dùng (EditorWindow)

1. **Cấu hình Nguồn, Đích & Chế độ:**
   - `Layer Mode`: chọn `Merged` hoặc `SplitBodyAndHead`.
   - `Sprites Folder`: chọn thư mục chứa sprite (kéo thả `DefaultAsset`, nhập path, hoặc bấm `Browse...`).
   - `Output Folder`: thư mục xuất file `.anim` (bấm `Auto` để tự đặt thành `Assets/Animations/<TênNhânVật>`).
   - `Character Name` & `Prefix tên nhân vật`: bật/tắt tiền tố `<CharacterName>_` ở đầu tên file `.anim`.
   - `Overwrite Existing`: ghi đè lên các file `.anim` đã tồn tại hoặc bỏ qua.
2. **Thanh thao tác:**
   - `Scan Sprites Folder`: quét lại thư mục sprites (giữ nguyên trạng thái tick/bỏ tick của các mục đã quét trước đó).
   - `+ Add Sheet`: thêm thủ công 1 mục nhập bằng `Texture2D` (Sprite Sheet đã slice).
   - `+ Add Segment`: thêm thủ công 1 mục nhập bằng danh sách `Sprite` rời (kéo thả từng frame `Sprite` và đặt hậu tố hướng như `up`, `down`, `left`, `right`).
   - `Build Animations`: tiến hành tạo/cập nhật toàn bộ các `AnimationClip` đang được tick chọn.
3. **Danh sách Animation:**
   - Nút `Select All` / `Select None` để chọn hoặc bỏ chọn nhanh.
   - Mỗi dòng cho phép chỉnh trực tiếp:
     - **Checkbox:** bật/tắt mục cần build.
     - **Output Anim Name:** tên animation xuất ra (mặc định tự chuẩn hóa từ tên file, ví dụ `slash_128` → `Slash`).
     - **FPS:** tốc độ khung hình (mặc định gợi ý: `idle`/`combat` = `4`, `walk` = `10`, `slash`/`run`/`hurt` = `12`).
     - **Loop:** bật/tắt `Loop Time` (mặc định `true` cho `idle`/`walk`/`run`, `false` cho `slash`/`hurt`/`spellcast`/`shoot`/`thrust`/`jump`).
   - Khi mở rộng (foldout) mỗi dòng, có thể chọn `Input Type` (`SpriteSheetTexture` hoặc `ManualSpriteSegment`), gắn lại Texture/Sprites, và giới hạn khoảng frame (`Start Frame` → `End Frame`).

---

## 5. Quy trình xử lý (Pipeline)

1. **Đọc & Phân nhóm Sprite:**
   - Với `SpriteSheetTexture`: nạp toàn bộ `Sprite` con từ `Texture2D` bằng `AssetDatabase.LoadAllAssetsAtPath`, phân nhóm theo hướng (`up`, `left`, `down`, `right`, hoặc `single` nếu không có hậu tố hướng) và sắp xếp theo chỉ số frame ở cuối tên sprite (`_0`, `_1`, `_2`, ...).
   - Với `ManualSpriteSegment`: lấy danh sách `Sprite` hợp lệ theo đúng thứ tự người dùng đã sắp xếp.
2. **Cắt đoạn Frame (nếu có):**
   - Áp dụng `Start Frame` và `End Frame` (`-1` là lấy đến frame cuối cùng).
3. **Tạo Keyframe & Lưu `.anim`:**
   - Tạo `EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite")`.
   - Gán `ObjectReferenceKeyframe` cho từng sprite với khoảng cách thời gian `1f / fps`.
   - Cấu hình `AnimationClipSettings.loopTime` và `stopTime = frames.Count * (1f / fps)`.
   - Gọi `AssetDatabase.CreateAsset` (nếu tạo mới) hoặc `EditorUtility.SetDirty` (nếu ghi đè), sau đó `AssetDatabase.SaveAssets()` và `AssetDatabase.Refresh()`.

---

## 6. Xử lý lỗi & Mở rộng tương lai

- **Texture chưa slice:** hiển thị cảnh báo màu đỏ ngay trên dòng tương ứng (`Texture chưa được slice thành Sprite`) và bỏ qua khi build để tránh tạo clip rỗng.
- **Hướng mở rộng (Version 1.1+):**
  - Tùy chọn tự động thêm `AnimationClip` vừa tạo vào `AnimatorController` (`BlendTree` 4 hướng + `Trigger`/`Bool` transition).
  - Hỗ trợ kéo thả nhiều `Sprite` cùng lúc vào vùng `ManualSpriteSegment` để thêm nhanh danh sách frame.
