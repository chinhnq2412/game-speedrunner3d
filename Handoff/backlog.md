# Backlog Speed Runner

Đã có trên WhaleHub từ 2026-12-25: dự án `speed-runner` và 13 ticket nháp (SR-03 đến SR-32, không có SR-01 và SR-02), chỉ để theo dõi. Mỗi việc được làm là một lượt chạy riêng, nhận qua bộ nối của Factory (`WA_HANDOFF.md` mục 0.1). Nội dung gửi lên chỉ gồm tên việc, mô tả ngắn, tiêu chí nhận và số đếm; chi tiết ở lại trên máy.

## Dự án và ánh xạ kho

| Mục | Đề xuất |
|---|---|
| Dự án WhaleHub | **Speed Runner** (khóa `speed-runner`), riêng, trong workspace **Game Roblox** (nơi máy này đã ghép) |
| Vai trò của WhaleHub | **Bảng theo dõi việc.** WA Agent không tự chạy ticket: nó làm trong worktree tạo từ commit và gửi log, diff lên máy chủ |
| Kho trên máy | `ai-game-factory` → `/Volumes/PRO-G40/AI-Game/AI-Game-Factory`. Ghi trong mô tả dự án; hồ sơ kho của WhaleHub đòi `origin` và chỉ nhận `go`, `next`, `flutter`, nên chưa khai được |
| Ticket | Không gắn mục tiêu (`areas`), để không ticket nào tự chạy được |
| Phạm vi được sửa | `projects/SpeedRunner3D/**` và `artifacts/speed-runner-unity/**` |
| Chỉ đọc | `docs/designs/speed-runner/**`, quy tắc của kho |
| Agent | Một phiên Claude Code có MCP `wa`, **một việc mỗi lúc**, không chạy song song |
| Nơi chạy | Mở thẳng tại thư mục gốc chính, không dùng worktree khi chưa commit |
| Bằng chứng gửi lên | Tóm tắt và số đếm. Không mã nguồn, asset, ảnh, log |

Từ 2026-12-26 game nằm ở `/Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d` và có kho Git riêng; `projects/SpeedRunner3D` là tên Factory gọi nó. Chưa đăng ký kho này trên WhaleHub.

## Việc

| Mã | Ưu tiên | Việc | Phụ thuộc | Tiêu chí nhận |
|---|---|---|---|---|
| SR-01 | P0 | Kiểm quyền truy cập, chỉ đọc. **Đã chạy qua WhaleHub và được duyệt 2026-12-25** | - | Đúng thư mục gốc chính; `manifest.sha256` khớp; đọc được khóa Unity; biên dịch 23/23; không đổi tệp nào |
| SR-02 | P0 | Xác nhận U1 sau bước sửa lỗi. **Đã xong 2026-12-24 18:45**, tạo ở trạng thái hoàn thành hoặc bỏ qua | - | Kiểm toán sạch; EditMode 637/637; PlayMode 155/155; tự chơi 11/11; khóa đã trả |
| SR-03 | P1 | Hình ảnh còn mở: Klonk ở cấp cao, cảnh bị giẫm, camera sau khi ngã, bạn chạy hóa chấm gần camera, sân và hàng rào vắng, biển trùng ở quảng trường, bảng thưởng ở 16:9, mép cột sáng, đám tuyết mờ quanh ủng kẹt, bạn chạy che mép gần của vòng khóa. **Đã làm xong 2026-12-26, được duyệt trên web 2026-12-27:** `WA_HANDOFF.md` mục 3.9, ở đó cũng ghi những điểm để nguyên | SR-01 | Ảnh trước và sau cho từng điểm; bài kiểm mặt Klonk ở cấp 5, 12, 24, 52; ngân sách vẽ không vượt; người kiểm tra độc lập xác nhận |
| SR-04 | P1 | Kiểm thử còn thiếu: rác bộ nhớ khi Tavi đang chạy, khung hình không đều, thoát và mở lại game. **Đã làm xong và được duyệt trên web 2026-12-27:** `WA_HANDOFF.md` mục 3.10 | SR-01 | Bài kiểm mới đạt, và sẽ báo lỗi khi cố ý làm hỏng tính năng |
| SR-05 | P1 | **Chủ dự án chơi thử và duyệt U1** trong Editor. **Đã duyệt 2026-12-25 10:34**; các câu hỏi mở chưa trả lời | - | Chủ dự án trả lời các câu hỏi mở và duyệt |
| SR-06 | P2 | Dọn: xóa tệp thừa `NumberText.cs` qua Editor; ghi chỗ tài liệu thiết kế lệch với mã | SR-01 | Bộ kiểm đạt; danh sách lệch đã được chủ dự án xem |
| SR-10 | P2 | U2: sân Klonk đầy đủ, bốn ô. **Đã làm xong và được duyệt trên web 2026-12-25** | SR-05 | Mục 9 của kế hoạch cho khu 2: T6, T7, V4, V5, V6, V8 |
| SR-11 | P2 | U2: khu 3 Tumble Hill, dốc và lốp lăn, ba chỗ trú; mở cổng của quảng trường 2 (`go.shutFrom`). **Đã làm xong và được duyệt trên web 2026-12-26:** `WA_HANDOFF.md` mục 3.6 và 3.7 | SR-10 | Như trên cho khu 3; khoảng trống giữa đường ở cấp 9 đã xử lý |
| SR-12 | P2 | U2: phần còn lại của quảng trường 2, quảng trường 3, cổng 4, bạn chạy ở khu 3. **Đã làm xong và được duyệt trên web 2026-12-26:** `WA_HANDOFF.md` mục 3.8 | SR-11 | Tự chơi qua khu 3; ảnh cạnh tranh 06, 07, 08 |
| SR-20 | P3 | U3: màn hình chính, giày, vệt, bản đồ, menu | SR-12 | T9, V14 cho mọi màn hình |
| SR-21 | P3 | U3: cài đặt đủ ba thẻ, hướng dẫn, trợ giúp, đường chữ, Overdrive bậc 1 | SR-20 | T12, V12 |
| SR-22 | P3 | U3: âm thanh và hai bản nhạc tự tổng hợp | SR-20 | Một người đã nghe và đồng ý |
| SR-30 | P3 | Chuẩn bị U4: duyệt bản ghi asset, kiểm chuỗi chữ cái (S22), dung lượng đĩa | SR-05 | Chủ dự án duyệt từng bản ghi |
| SR-31 | P3 | U4: APK thử nghiệm, đo trên máy thật | SR-30 và **duyệt riêng** | Có số đo khung hình, chạm, rung, bộ nhớ |
| SR-32 | P3 | U4: bản iPhone | SR-31 và **duyệt riêng** | Chạy được trên iPhone của chủ dự án |

## Việc chỉ chủ dự án làm được
- Quyết định commit Speed Runner. Khi đã commit trên một nhánh riêng, WA Agent mới dùng được worktree an toàn.
- Duyệt U1, duyệt asset, duyệt build điện thoại.
