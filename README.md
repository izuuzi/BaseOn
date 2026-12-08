# BaseOn

Game 2D Top-Down Action RPG làm bằng Unity.

## Công nghệ

- Unity `6000.6.3f1`
- Universal Render Pipeline (2D Renderer)
- New Input System
- Sprite nhân vật dựa trên [Universal LPC Spritesheet Generator](https://liberatedpixelcup.github.io/Universal-LPC-Spritesheet-Character-Generator/)

## Cách chạy

1. Cài Unity `6000.6.3f1` qua Unity Hub.
2. Clone repo: `git clone https://github.com/izuuzi/BaseOn.git`
3. Mở thư mục dự án bằng Unity Hub (lần đầu import sẽ lâu do tạo `Library/`).
4. Mở scene `Assets/Scenes/TrainingRoom.unity` rồi bấm **Play**.

## Điều khiển

Dùng New Input System, cấu hình trong `Assets/Settings/InputSystem_Actions.inputactions`.

## Nhân vật

| Nhân vật | Skill 1 | Skill 2 |
|---|---|---|
| K9 (cận chiến) | Chém | **Strike**: chém 2 lần về phía trước, sát thương phạm vi 2 lần, CD 4s |
| Wand (phép thuật) | Fireball | **FireArrow**: cast tối thiểu 1s (Enter → Idle → Release), bay thẳng 8 đơn vị, chậm 1 đơn vị đầu rồi nhanh dần, nổ khi va chạm. Hướng bay khóa tại lúc kích hoạt |

## Quái vật: Slime (4 nguyên tố)

`Hydro` (thủy), `Pyro` (hỏa), `Cryo` (băng), `Geo` (nham/đất).

- **Trung lập:** đi tuần ngẫu nhiên trong bán kính 3 quanh điểm spawn, chỉ tấn công khi bị người chơi đánh trước.
- **Thù địch:** truy đuổi và tấn công.
  - Đánh gần: sát thương phạm vi nhỏ, tầm 1 đơn vị, CD 2s.
  - Đánh xa: bắn đạn nguyên tố bay vòng cung, bán kính 6, CD 4s.
- **Bán thù địch:** vượt quá 10 đơn vị quanh điểm spawn thì ngừng đuổi và quay về. Giữ trạng thái 5s; nếu kẻ địch vào trong 5 đơn vị thì thù địch lại, hết 5s thì về trung lập và hồi đầy máu.
- **Chết:** hồi sinh tại điểm spawn sau 8–12s.

## Cấu trúc thư mục

```
Assets/
├── Animations/     Animator Controller và clip (Characters/, Enemies/)
├── Editor/         Công cụ editor (BuildSprite, BuildAnimation, setup UI/Wand/Camera)
├── Instructions/   Tài liệu mô tả các tool
├── Prefabs/        Characters, Enemies, Projectiles, UI
├── Scenes/         TrainingRoom
├── Scripts/        Camera, Combat, Effects, Enemies, Player, UI
└── Sprites/        Sprite đã ghép sẵn (Characters, Enemies, UI)
```

## Ghi chú về repo

Các thư mục sau **không** nằm trong git (xem `.gitignore`):

- `Assets/LPC/`: ảnh nguồn LPC thô. Game vẫn chạy bình thường nhờ sprite đã ghép sẵn trong `Assets/Sprites/`; chỉ tool Build Sprite cần thư mục này.
- `Assets/Plugins/`: plugin cục bộ của từng máy.
- Unity MCP: không đưa vào repo.
- `Library/`, `Temp/`, `Logs/`, `UserSettings/`: do Unity tự sinh.

## Credits

Sprite nhân vật dựa trên tài nguyên Liberated Pixel Cup (LPC). Xem thông tin tác giả và giấy phép từng layer trong file credits do generator xuất ra.
