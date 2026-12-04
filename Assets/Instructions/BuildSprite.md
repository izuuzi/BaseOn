# Tài liệu mô tả tool Build Sprite

**Version:** 1.1  
**Môi trường:** Unity Editor (`6000.6.3f1`, sử dụng `com.unity.2d.sprite`)

---

## 1. Mô tả

Công việc chính của tool này là đọc tất cả các file ảnh trong thư mục đã chọn (Ví dụ: `Assets/LPC/K9`), sau đó cắt tất cả các file ảnh thành từng frame, ghép các layer lại thành từng sprite (hoặc sprite sheet hoàn chỉnh theo từng animation) và lưu vào `Assets/Sprites`.

Mục tiêu là tự động hóa việc chuyển đổi bộ tài nguyên phân tách nhiều lớp (layer) xuất từ Universal LPC Spritesheet Character Generator thành sprite sẵn sàng dùng trong Unity, đảm bảo đúng thứ tự hiển thị (sorting order), đúng hệ tọa độ pixel và cấu hình import chuẩn cho pixel art.

---

## 2. Khởi tạo

- Tool là các script chạy trong Unity Editor và được lưu trong `Assets/Editor/BuildSprite/`:
  - `BuildSpriteModels.cs`: khai báo cấu hình, model dữ liệu và `LayerOrderResolver` (sắp xếp layer + phân loại Body/Head).
  - `BuildSpriteProcessor.cs`: xử lý quét thư mục, cắt frame, ghép layer (Merged hoặc tách Body/Head) và slice sprite.
  - `BuildSpriteWindow.cs`: giao diện `EditorWindow` chính.
  - `DualLayerCharacterSetup.cs`: tool thiết lập nhân vật 2 lớp `Body` & `Head` (`Idle` & `Walk`).
- Thư mục đích mặc định là `Assets/Sprites/Characters/<TênNhânVật>` (ví dụ: `Assets/Sprites/Characters/K9`). Nếu chưa có thư mục đích hoặc thư mục con theo tên nhân vật thì tool tự động tạo.
- Cách mở tool:
  - Qua thanh menu Unity: `Tools/LPC/Build Sprite` (mở cửa sổ `EditorWindow`).
  - Qua thanh menu Unity: `Tools/LPC/Setup Body & Head (Idle & Walk)` (mở cửa sổ thiết lập nhanh nhân vật 2 lớp Body/Head).
  - (Tùy chọn) Qua menu chuột phải trong cửa sổ Project khi chọn một thư mục dưới `Assets/LPC/...`: `Assets/Build Sprite From Folder`, tự động điền đường dẫn thư mục nguồn vào cửa sổ tool.

---

## 3. Cấu trúc thư mục đầu vào & đầu ra

### 3.1. Đầu vào (Input)

Ví dụ với thư mục `Assets/LPC/K9`:

```text
Assets/LPC/K9/
├── character.json              # Cấu hình layer (zPos, layerNum, supportedAnimations...)
├── credits/
│   └── metadata.json           # Danh sách animation & layer đã export, frameSize
├── standard/                   # Các animation chuẩn (cell 64x64)
│   ├── walk/
│   │   ├── 005 solid__tan_.png
│   │   ├── 009 arming_sword__steel_.png
│   │   ├── 010 body_color__light_.png
│   │   ├── 100 shadow__brown_.png
│   │   └── ...
│   ├── idle/
│   └── ...
└── custom/                     # Các animation mở rộng (cell 128x128)
    ├── slash_128/
    ├── backslash_128/
    └── halfslash_128/
```

Tool chỉ xử lý các file `.png` nằm trong các thư mục con của `standard/` và `custom/` (hoặc thư mục animation trực tiếp nếu người dùng chọn một bộ ảnh đơn lẻ), bỏ qua file `.meta`, `.asset`, thư mục `credits/` và các file JSON.

### 3.2. Đầu ra (Output)

Lưu vào `Assets/Sprites/Characters/<TênNhânVật>/` (ví dụ `Assets/Sprites/Characters/K9/`):

- **Chế độ Sprite Sheet theo animation (khuyến nghị):**
  - `Assets/Sprites/Characters/K9/<animation>.png` (hoặc chia thư mục `standard/` và `custom/` nếu bật tùy chọn giữ cấu trúc).
  - Mỗi file `.png` chứa đầy đủ các hướng (hàng) và các frame hợp lệ (cột) đã được ghép tất cả layer, đồng thời được slice sẵn thành nhiều `Sprite` con trong `.meta`.
- **Chế độ tách từng frame lẻ (tùy chọn):**
  - `Assets/Sprites/Characters/K9/<animation>/<animation>_<dir>_<index>.png` (ví dụ: `walk_down_0.png`).
  - Phù hợp khi cần chỉnh sửa thủ công từng frame hoặc dùng với pipeline khác.
- **Chế độ tách lớp Body & Head (`Layer Split Mode = SplitBodyAndHead`):**
  - Tự động tách các layer phần thân/trang bị/vũ khí vào `Assets/Sprites/Characters/<TênNhânVật>/Body/<animation>.png` và các layer phần đầu/tóc/mũ/mắt/tai/râu vào `Assets/Sprites/Characters/<TênNhânVật>/Head/<animation>.png`.
  - Giúp điều khiển hướng nhìn của đầu và thân độc lập trong runtime.

---

## 4. Giao diện người dùng (EditorWindow)

Cửa sổ `Build Sprite` gồm các thành phần chính:

1. **Nguồn & Đích:**
   - `Source Folder`: chọn thư mục nhân vật (`DefaultAsset` kéo thả hoặc nút `Browse...`, ví dụ `Assets/LPC/K9`).
   - `Output Folder`: mặc định tự suy ra `Assets/Sprites/Characters/<TênThưMụcNguồn>`, cho phép chỉnh sửa thủ công.
2. **Tùy chọn cắt & ghép:**
   - `Output Mode`: `SpriteSheetPerAnimation` (ghép thành 1 sheet/animation) hoặc `IndividualFramePngs` (xuất từng frame riêng).
   - `Layer Split Mode`: `Merged` (ghép toàn bộ layer thành 1 ảnh) hoặc `SplitBodyAndHead` (tách riêng nhóm Body và nhóm Head vào 2 thư mục con `Body/` và `Head/`).
   - `Keep standard/custom Subfolders` (mặc định `false`): giữ phân cấp thư mục `standard/` và `custom/` trong thư mục đích.
   - `Trim Empty Trailing Frames` (mặc định `true`): tự động bỏ qua các cột trống hoàn toàn ở cuối mỗi hàng (ví dụ file `walk` rộng `832px` = 13 cột nhưng chỉ có 9 frame thực tế).
   - `Use character.json Layer Order` (mặc định `true`): ưu tiên đọc thứ tự `zPos` từ `character.json` nếu tồn tại.
   - `Overwrite Existing` (mặc định `true`): ghi đè file đã có trong `Assets/Sprites/<TênNhânVật>`.
3. **Cấu hình Import cho Sprite đầu ra:**
   - `Pixels Per Unit`: mặc định `32` (cho phép nhập số bất kỳ >= `1` hoặc chọn nhanh bằng các nút `16`, `32`, `64`, `100`).
   - `Filter Mode`: mặc định `Point` (không làm mờ pixel art).
   - `Compression`: mặc định `None` (`TextureImporterCompression.Uncompressed`).
   - `Pivot Preset`: mặc định `Center (0.5, 0.5)`, hỗ trợ `BottomCenter (0.5, 0)` hoặc `Custom`.
   - `Sprite Name Format`: quy ước đặt tên sprite khi slice (mặc định `{anim}_{dir}_{frame}`).
4. **Danh sách xem trước (Preview List):**
   - Hiển thị các animation quét được từ thư mục nguồn: tên animation, loại (`standard`/`custom`), kích thước cell (`64` hoặc `128`), số hướng (`1` hoặc `4`), số frame thực tế/tối đa, số layer tìm thấy.
   - Nút `Select All` / `Select None` để chọn hoặc bỏ chọn nhanh toàn bộ danh sách, đồng thời cho phép tick chọn từng animation và mở rộng xem thứ tự layer chi tiết.
5. **Thao tác thực thi:**
   - Nút `Scan Folder`: quét lại thư mục nguồn và cập nhật danh sách preview.
   - Nút `Build Sprites`: thực hiện cắt, ghép, xuất file và slice sprite, kèm thanh tiến trình (`EditorUtility.DisplayProgressBar`) có nút Cancel.
   - Nút `Setup Body & Head`: tự động tách sprite `idle` & `walk` sang `Body/` và `Head/` (nếu chưa có) hoặc đồng bộ PPU, tạo 16 `AnimationClip` (`Idle` 4fps, `Walk` 10fps, bật `Loop`), tạo 2 `AnimatorController` (`<Tên>_Body_Animator.controller` & `<Tên>_Head_Animator.controller` dùng 2D Simple Directional Blend Tree với `MoveX`, `MoveY`, `IsMoving`), và gắn lên GameObject `Player` (`BodyVisual`, `HeadVisual`, `SortingGroup`, `PlayerController`).

---

## 5. Quy trình xử lý (Pipeline)

### Bước 1: Quét dữ liệu & Xác định thứ tự Layer

Với mỗi thư mục animation:
1. Lấy toàn bộ file `.png` trong thư mục.
2. Sắp xếp các layer từ dưới lên trên (vẽ trước -> vẽ sau):
   - **Ưu tiên 1 (`character.json`):** Đối chiếu layer theo `zPos` và `layerNum` trong `character.json` (và/hoặc `credits/metadata.json`).
   - **Ưu tiên 2 (Fallback theo tên file):** Tách tiền tố số ở đầu tên file (ví dụ `005`, `010`, `060`, `140`).
   - **Ngoại lệ bắt buộc về bóng đổ (Shadow):** File `100 shadow__brown_.png` có tiền tố `100` trong tên file nhưng `zPos` thực tế trong `character.json` (và `K9_Profile.asset`) là `0`. Tool phải nhận diện layer bóng đổ (`shadow`) và luôn đặt ở lớp dưới cùng (`sortingOrder = 0`), tránh việc bóng đè lên thân và đầu nhân vật.
   - **Trường hợp trùng tiền tố số:** Khi hai file có cùng tiền tố (ví dụ `060 armour__steel_.png` và `060 plate__steel_.png`), giữ đúng thứ tự như trong `character.json` (`arms_armour` trước `torso_armour_plate`) hoặc theo thứ tự ổn định trong `metadata.json`.

### Bước 2: Đọc ảnh nguồn an toàn

- Các file `.png` trong `Assets/LPC/...` mặc định có `isReadable = 0` và có thể bật nén ở platform settings.
- Không sửa trực tiếp `.meta` của thư mục nguồn `Assets/LPC`; thay vào đó dùng `File.ReadAllBytes(fullPath)` kết hợp `Texture2D` tạm (`TextureFormat.RGBA32`, `mipChain = false`) và `ImageConversion.LoadImage(tex, bytes)` để lấy đúng dữ liệu pixel gốc RGBA32.
- Kiểm tra tất cả layer trong cùng một animation phải có cùng kích thước (`width x height`). Nếu lệch kích thước thì ghi `Debug.LogWarning` và bỏ qua layer lỗi hoặc dừng animation đó.

### Bước 3: Xác định lưới cắt frame (Grid & Directions)

1. **Kích thước cell (`cellSize`):**
   - Thư mục `standard/`: mặc định `64 x 64`.
   - Thư mục `custom/`: nếu tên thư mục kết thúc bằng `_128` (như `slash_128`, `backslash_128`, `halfslash_128`) thì `cellSize = 128 x 128` (hoặc suy ra theo `imageHeight / 4` nếu là 4 hướng).
2. **Số hướng (`rows = imageHeight / cellSize`):**
   - `rows == 4`: Animation có 4 hướng. Thứ tự các hàng từ **trên xuống dưới** trong file PNG gốc theo chuẩn LPC:
     - Hàng 0 (trên cùng): `up` (Hướng lên / North)
     - Hàng 1: `left` (Hướng trái / West)
     - Hàng 2: `down` (Hướng xuống / South)
     - Hàng 3 (dưới cùng): `right` (Hướng phải / East)
   - `rows == 1`: Animation không phân hướng (`climb`, `hurt`), dùng tên hướng mặc định (ví dụ `default` hoặc bỏ hậu tố hướng).
   - *Lưu ý tọa độ Unity:* `Texture2D.GetPixels` / `SetPixels` tính `y = 0` từ **đáy ảnh**, vì vậy hàng `pngRow` (0 tính từ đỉnh) tương ứng với tọa độ pixel `y = imageHeight - (pngRow + 1) * cellSize`.
3. **Số frame thực tế (`frameCount`):**
   - `maxCols = imageWidth / cellSize`.
   - Nếu bật `Trim Empty Trailing Frames`: kiểm tra từng cột từ phải sang trái trên tất cả layer của animation; cột nào có toàn bộ pixel `alpha == 0` trên tất cả các hàng thì loại bỏ khỏi cuối sheet.

### Bước 4: Cắt frame & Ghép layer (Alpha Blending)

Với mỗi ô `(row, col)` hợp lệ:
1. Khởi tạo mảng pixel `Color32[cellSize * cellSize]` (hoặc `Color[]`) có giá trị ban đầu trong suốt hoàn toàn `(0, 0, 0, 0)`.
2. Duyệt từng layer từ thấp đến cao, đọc vùng `cellSize x cellSize` tại `(col * cellSize, unityY)` và trộn pixel theo công thức **Alpha Compositing (Porter-Duff Over)**:
   - Với mỗi pixel nguồn `src` (`alpha = src.a`) và đích `dst` (`alpha = dst.a`):
     - `outA = src.a + dst.a * (1 - src.a)`
     - Nếu `outA > 0`: `outRGB = (src.rgb * src.a + dst.rgb * dst.a * (1 - src.a)) / outA`
     - Nếu `outA == 0`: `outRGB = (0, 0, 0)`
   - Cách trộn chuẩn này giúp giữ nguyên độ trong suốt của bóng đổ (semi-transparent shadow) và tránh hiện tượng viền đen quanh nhân vật pixel art.

### Bước 5: Xuất PNG & Slice Sprite trong Unity

1. Tạo `Texture2D` đầu ra (`RGBA32`, `mipChain = false`):
   - Nếu xuất **Sprite Sheet**: kích thước `(frameCount * cellSize) x (rows * cellSize)`, ghi toàn bộ các ô đã ghép vào đúng vị trí `(col * cellSize, unityY)`.
   - Nếu xuất **Frame lẻ**: tạo từng ảnh `cellSize x cellSize` cho mỗi `(row, col)`.
2. Mã hóa bằng `ImageConversion.EncodeToPNG` và ghi ra thư mục đích trong `Assets/Sprites/...`.
3. Giải phóng ngay mọi `Texture2D` tạm bằng `Object.DestroyImmediate(tex)` để tránh rò rỉ bộ nhớ Editor.
4. Gọi `AssetDatabase.Refresh()` và cấu hình `TextureImporter` cho các file vừa tạo:
   - `textureType = TextureImporterType.Sprite`
   - `spriteImportMode = SpriteImportMode.Multiple` (với sheet) hoặc `SpriteImportMode.Single` (với frame lẻ)
   - `spritePixelsToUnits`: theo cấu hình (mặc định `32`)
   - `filterMode = FilterMode.Point`
   - `textureCompression = TextureImporterCompression.Uncompressed`
   - `mipmapEnabled = false`
   - `alphaIsTransparency = true`
5. Với `SpriteImportMode.Multiple`, dùng `SpriteDataProviderFactories` / `ISpriteEditorDataProvider` (từ package `com.unity.2d.sprite`) để tạo danh sách `SpriteRect` theo lưới `cellSize x cellSize`, gán `name`, `rect`, `alignment`, `pivot`, sau đó gọi `dataProvider.Apply()` và `AssetImporter.SaveAndReimport()`.

---

## 6. Tham chiếu thông số Animation chuẩn (từ bộ LPC mẫu `K9`)

Bảng dưới đây ghi lại thông số thực tế của bộ LPC K9 để kiểm tra kết quả cắt và ghép:

| Loại | Tên Animation | Kích thước ảnh gốc | Cell Size | Số hàng (Hướng) | Số cột tối đa | Số frame thực tế |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: |
| `standard` | `climb` | `832 x 64` | `64 x 64` | 1 | 13 | 6 |
| `standard` | `hurt` | `832 x 64` | `64 x 64` | 1 | 13 | 6 |
| `standard` | `idle` | `832 x 256` | `64 x 64` | 4 | 13 | 2 |
| `standard` | `combat` | `832 x 256` | `64 x 64` | 4 | 13 | 2 |
| `standard` | `emote` | `832 x 256` | `64 x 64` | 4 | 13 | 3 |
| `standard` | `sit` | `832 x 256` | `64 x 64` | 4 | 13 | 3 |
| `standard` | `jump` | `832 x 256` | `64 x 64` | 4 | 13 | 5 |
| `standard` | `slash` | `832 x 256` | `64 x 64` | 4 | 13 | 6 |
| `standard` | `1h_halfslash` | `832 x 256` | `64 x 64` | 4 | 13 | 6 |
| `standard` | `spellcast` | `832 x 256` | `64 x 64` | 4 | 13 | 7 |
| `standard` | `run` | `832 x 256` | `64 x 64` | 4 | 13 | 8 |
| `standard` | `thrust` | `832 x 256` | `64 x 64` | 4 | 13 | 8 |
| `standard` | `walk` | `832 x 256` | `64 x 64` | 4 | 13 | 9 |
| `standard` | `shoot` | `832 x 256` | `64 x 64` | 4 | 13 | 13 |
| `standard` | `1h_backslash` | `832 x 256` | `64 x 64` | 4 | 13 | 13 |
| `custom` | `slash_128` | `768 x 512` | `128 x 128` | 4 | 6 | 6 |
| `custom` | `halfslash_128` | `768 x 512` | `128 x 128` | 4 | 6 | 6 |
| `custom` | `backslash_128` | `1664 x 512` | `128 x 128` | 4 | 13 | 13 |

---

## 7. Xử lý lỗi & Mở rộng tương lai (Version sau)

### 7.1. Xử lý lỗi & Trường hợp biên

- **Thư mục nguồn không hợp lệ hoặc không có file PNG:** hiển thị `EditorUtility.DisplayDialog` thông báo rõ ràng, không chạy quy trình build.
- **Kích thước ảnh không chia hết cho `cellSize`:** cảnh báo trong Console (`Debug.LogWarning`) và bỏ qua file lỗi để không làm văng exception.
- **Hủy giữa chừng:** nếu người dùng bấm Cancel trên `ProgressBar`, dừng vòng lặp an toàn, dọn bộ nhớ tạm và `AssetDatabase.Refresh()` cho các file đã ghi xong.
- **Ghi đè file đã có:** khi `Overwrite Existing = false`, bỏ qua file đã tồn tại ở thư mục đích và ghi log thông báo.

### 7.2. Thay đổi ở Version 1.1 & Hướng mở rộng tiếp theo

- **Đã hoàn thiện ở Version 1.1:**
  - Tách kiến trúc code thành các module trong `Assets/Editor/BuildSprite/` (`BuildSpriteModels.cs`, `BuildSpriteProcessor.cs`, `BuildSpriteWindow.cs`, `DualLayerCharacterSetup.cs`).
  - Hỗ trợ `Layer Split Mode = SplitBodyAndHead` để tách riêng `Body/` và `Head/` phục vụ điều khiển hướng đầu & thân độc lập.
  - Bổ sung `Pixels Per Unit` tùy chỉnh tự do (mặc định `32`) kèm nút chọn nhanh (`16`, `32`, `64`, `100`) và đồng bộ PPU tự động trong `Setup Body & Head`.
  - Bổ sung nút `Select All` / `Select None` và tính năng `Setup Body & Head` tự động sinh `AnimationClip`, `AnimatorController` và cấu hình `BodyVisual` / `HeadVisual` trên `Player`.
- **Hướng mở rộng tiếp theo (Version 1.2+):**
  - Mở rộng tự động sinh `AnimationClip` & state trong `AnimatorController` cho các animation chiến đấu (`slash_128`, `combat`, `hurt`, v.v.).
  - Hỗ trợ xử lý hàng loạt nhiều thư mục nhân vật cùng lúc (ví dụ toàn bộ thư mục con trong `Assets/LPC/`).
  - Tùy chọn tách riêng từng nhóm layer trang bị (`Armor`, `Weapon`, `Shield`) phục vụ thay trang bị động (Sprite Library) trong runtime.
