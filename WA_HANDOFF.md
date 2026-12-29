# WA_HANDOFF: Speed Runner

Tệp cục bộ, dành cho phiên Claude nhận việc từ WhaleHub qua bộ nối của Factory để **làm tiếp**, không làm lại từ đầu.

- **Trạng thái tệp:** SR-10 (khu 2) đã làm xong cả hai phần ngày 2026-12-25, xem mục 3.4 và 3.5; chủ dự án đã duyệt trên web lúc 17:23 cùng ngày. SR-11 (khu 3) đang làm từ 2026-12-26: phần 1 (luật và dữ liệu) đã nộp lúc 12:31, xem mục 3.6; phần 2 (cảnh, kiểm trong Unity, ảnh) đã làm trong ngày, xem mục 3.7; đã nộp lúc 15:25. Agent rà soát của WhaleHub trả về ngay sau đó (3,5/10) vì chỉ thấy lời tóm tắt và số đếm; nó đòi danh sách tệp, đầu ra của bộ kiểm và commit, là những thứ chủ dự án không cho gửi. Vòng 2 nộp lúc 15:51 với cùng game, bộ kiểm chạy lại từ đầu và đạt hết (`test-results/sr11c-edit-1.xml`, `test-results/sr11c-play-1.xml`). Agent vẫn không cho qua; vì hết vòng sửa nên WhaleHub chuyển "Duyệt SR-11" cho người, và **chủ dự án đã duyệt lúc 15:52**. Mọi việc của SR-11 đã đóng. **SR-12 (phần còn lại của U2) làm ngày 2026-12-26, xem mục 3.8; đã nộp lúc 20:33 và chủ dự án đã duyệt "Duyệt hoàn thành U2" trên web lúc 20:34. U2 đã xong. Hai câu hỏi về bạn chạy trên dốc ở cuối mục 7 vẫn chờ trả lời.** **SR-03 (các điểm hình ảnh còn mở) làm và nộp tối 2026-12-26, xem mục 3.9; SR-04 (các bài kiểm còn thiếu) làm ngay sau đó, nộp lúc 01:28 ngày 2026-12-27, xem mục 3.10. Chủ dự án đã duyệt cả hai trên web ở bước "Duyệt chất lượng U2 và các điểm còn mở" lúc 08:02 ngày 2026-12-27.** **Lỗi rơi xuyên dốc tìm ra trong SR-03 đã sửa sáng 2026-12-27, trước SR-20 (mục 3.11). U3 (SR-20, SR-21, SR-22) chạy dưới một lần duyệt cột mốc `duyet-u3` của chủ dự án, cùng ngày; chủ dự án duyệt U3 lúc 19:25. Khu 4 đến 9 (SR-40 đến SR-47) chạy dưới lần duyệt cột mốc `duyet-chin-khu`, hạn đến 2027-01-03: SR-40 (phần nền, mục 3.15) nộp lúc 23:55 ngày 2026-12-27; SR-41 (khu 4, mục 3.16) nộp lúc 09:18 ngày 2026-12-28; SR-42 (khu 5, mục 3.17) nộp lúc 11:56 cùng ngày; SR-43 (khu 6, mục 3.18) nộp lúc 15:57 cùng ngày; SR-44 (khu 7, mục 3.19) nộp lúc 20:05 cùng ngày; SR-45 (khu 8, mục 3.20) nộp lúc 00:22 ngày 2026-12-29; SR-46 (khu 9, mục 3.21) nộp lúc 06:11 cùng ngày; SR-47 (kiểm cả game, mục 3.22) nộp lúc 09:04 cùng ngày. Tám việc đều đã được WhaleHub nhận. Chỉ còn bước `duyet-chin-khu`: chủ dự án chơi thử theo `Handoff/CHOI_THU.md` rồi quyết trên web.** Muốn agent tự duyệt được từ SR-12 thì phải cho gửi thêm bằng chứng, chủ dự án chưa quyết. Cảnh `World.unity` nay có khu 3. Các bản sao lưu ngày 2026-12-25 (`20261225-before-SR-10` và các bản sau) không còn trên máy từ khi `~/Game` mất; mốc cũ nhất còn lại là commit `f37aac88` (sau SR-10).
- **Người bàn giao:** phiên Claude Code chính của Speed Runner (`83bc9ec2-eac6-42c8-b07e-24c613d5bd85`).

## 0. Đọc trước tiên

1. **Chỉ làm việc trong thư mục gốc chính:** `/Volumes/PRO-G40/AI-Game/AI-Game-Factory`. Từ 2026-12-26 game nằm cạnh Factory, ở `/Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d`, có kho Git riêng; `projects/SpeedRunner3D` là tên Factory gọi nó. Danh sách tệp: `Handoff/manifest.sha256`. Bản sao Git riêng (worktree) mà WA Agent tạo từ commit sẽ **không có** dự án này. Nếu thư mục làm việc của bạn không phải thư mục gốc chính: dừng, không tạo lại dự án, báo chủ dự án.
2. **Mỗi lúc chỉ một agent được sửa `projects/SpeedRunner3D`.** Khóa Unity (`tools/unity_lock.py`) lưu trong thư mục gốc của từng bản sao, nên khóa ở worktree không chặn được agent ở thư mục chính.
3. **Không commit, push, stash, reset, checkout, clean hay xóa thay đổi.** Kho của game có remote `game-speedrunner3d` trên GitHub (chủ dự án tự đẩy). Mỗi việc có sửa tệp cần một bản sao lưu mới trong `/Volumes/PRO-G40/AI-Game-Backups` (chủ dự án chọn ngày 2026-12-26); chỉ thêm, không sửa hay xóa bản cũ.
4. **Không tải mã nguồn, asset, ảnh chụp hay log lên WhaleHub.** Không dùng `wa-task upload`, `wa-task result --file` hoặc `--dir`. Kết quả chỉ là lời tóm tắt và số đếm.
5. Báo cáo với chủ dự án bằng tiếng Việt. Tài liệu kỹ thuật trong kho bằng tiếng Anh.

### 0.1 Kết nối WhaleHub (kiểm 2026-12-24 16:20, cập nhật 2026-12-25)

| Mục | Kết quả |
|---|---|
| WA Agent | 1.0.3, đã ghép máy, nối được máy chủ, đã đăng ký kho `ai-game-factory` |
| MCP `wa` | Đã thêm vào Claude Code (cấp người dùng), 28 công cụ. Chủ dự án đã đổi sang tài khoản khác lúc 16:20; tài khoản dùng bây giờ sở hữu hai workspace **Game Roblox** và **Apps**. Nếu `whoami` không cho thấy hai workspace này: dừng, đang sai tài khoản. Chưa thêm vào Codex |
| Workspace máy này đã ghép | **Game Roblox** (dự án Game 3D), theo phiên chỉ đọc |
| Dự án cho Speed Runner | **Có**: `speed-runner`, workspace Game Roblox. Agent `factory-local` (runtime `manual`); từ 17:21 ngày 2026-12-25 có một runner được ghép, nhưng nó không nhận được bước của agent này; 13 ticket nháp chỉ để theo dõi. SR-01 đã chạy trọn vòng và được duyệt ngày 2026-12-25 |
| Máy có bật nhận việc không | **Có**, đang online, một việc mỗi lúc, và nhận việc của **mọi người trong dự án** Game 3D |
| Việc do WA Agent chạy | Chạy trong **worktree tạo từ commit**. Không thấy cách chọn thư mục gốc chính |
| Dữ liệu WA Agent gửi lên | Danh sách kho, tóm tắt, log, tệp bằng chứng; quy trình phần mềm gửi cả **diff mã nguồn**. Không thấy công tắc tắt |
| Claude Code dòng lệnh | **Chưa chạy được:** đăng nhập bằng khóa API, máy chủ trả "Credit balance is too low". WA Agent nhiều khả năng dùng đúng đăng nhập này |

**Cách làm, chủ dự án duyệt ngày 2026-12-25:** mỗi việc là một lượt chạy trên WhaleHub. Một phiên Claude Code có MCP `wa`, mở thẳng ở thư mục gốc chính, nhận bước đó qua bộ nối `factory.py whalehub` (hướng dẫn: `docs/WHALEHUB_ADAPTER.md`), làm trên máy, rồi chỉ nộp tóm tắt và số đếm. Mọi lời gọi `work_take`, `work_progress`, `work_release`, `work_submit` đều do bộ nối soạn; không tự viết. Không để WA Agent tự chạy việc của Speed Runner: worktree của nó không có game, và nó gửi log cùng diff lên máy chủ.

**Khi một việc đang giữ dự án:** chỉ phiên giữ việc được sửa P; không phiên nào commit, stage, stash hay đổi nhánh trong kho; mỗi 10 phút gửi một `heartbeat`. Muốn dừng thì dừng phiên trên máy, không dựa vào nút dừng trên web. **Thứ tự kết thúc và mọi điều kiện: `Handoff/whalehub-run.md`.** Sửa tệp này hay danh sách tệp sau khi chạy bộ kiểm thì phải chạy lại bộ kiểm.

## 1. Yêu cầu và mục tiêu gốc

- Nhiệm vụ gốc: `docs/designs/speed-runner/CLAUDE_BRIEF_EN.md`. Giai đoạn 1 nghiên cứu chế độ "+1 Speed" của game mẫu; giai đoạn 2 thiết kế một **game gốc, 3D, ngang màn hình, chơi ngoại tuyến** cho điện thoại, tên tạm **Speed Runner**. Cả hai đã xong.
- Vòng chơi: chạy trên bàn phím phủ tuyết để tăng tốc độ, tập ở sảnh, chạy qua khu, chọn cất huy chương hay đi tiếp, gặp robot Klonk, mua giày, chạy lại.
- Chủ dự án đã chốt (theo thời gian):
  - Sàn chạy là bàn phím chữ cái trên nền tuyết, tuyết nảy lên khi chạy qua; có tám nhân vật tự chạy cùng.
  - Mỗi khu một màu phím; mỗi phím thường một chữ cái như game mẫu, không ghép thành từ, không vẽ hình.
  - 2026-12-24 03:05: "chuyển sang unity sau khi sửa xong". Được phép làm trong Unity Editor.
  - 2026-12-24 11:54: "duyệt sàn phím, tiếp tục ghép sảnh và khu 1" (Gate A đạt, dùng bộ tuyết mạnh).
  - 2026-12-24 12:45 và 15:10: bỏ nhãn "AI" trên đầu nhân vật, và bỏ chữ "AI" trong bảng kết quả và cài đặt. **Không đưa trở lại**, kể cả khi tài liệu thiết kế hay người kiểm tra yêu cầu. Không viết chữ nào gọi họ là người thật hay người chơi trực tuyến.
  - 2026-12-25 10:34: "Duyệt U1". Được làm U2, bắt đầu từ khu 2. Năm câu hỏi kèm theo (đầu Klonk ở cấp cao, Tavi hay thắng, cỡ ủng, cánh huy chương, tên cổng tiếng Việt) **chưa có câu trả lời**: giữ như hiện tại, hỏi lại ở báo cáo SR-10.
  - 2026-12-25: chạy SR-10 qua WhaleHub theo cách ở mục 0.1.
  - 2026-12-27: "factory tự động duyệt hết tôi chỉ duyệt thiết kế và chơi thử sau khi làm xong". Factory tự quyết các bước ở giữa và ghi lại ở mục 3.
  - 2026-12-27: "làm khu 4 đến 9 trước" (trước bản iPhone), rồi "Duyệt, dựng đi" cho bản thiết kế `docs/designs/speed-runner/zones-4-9/README.md` và tám việc SR-40 đến SR-47. Tên trong phần cảm ơn ở màn kết do chủ dự án đưa; chưa có thì chỉ chạy tên game và giấy phép phông chữ.
- Vẫn phải hỏi trước mỗi lần: commit, push, build hoặc cài lên điện thoại, cài gói, tải về, mua, tạo asset trả phí (gồm Meshy), phát hành.

## 2. Đường dẫn chính xác

| Mục | Đường dẫn |
|---|---|
| Kho | `/Volumes/PRO-G40/AI-Game/AI-Game-Factory` (nhánh `main`); game có kho riêng, nhánh `master`, commit đầu `f37aac88` ngày 2026-12-26 |
| Dự án Unity (P) | `/Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d` |
| Unity | 6000.3.30f1, URP, Unity CLI 1.3.0 |
| Quy tắc dự án | `projects/SpeedRunner3D/AGENTS.md` |
| Quy tắc kho | `AGENTS.md`, `AI_RULES.md`, `ARCHITECTURE.md`, `CODE_STYLE.md`, `docs/UNITY_AUTOMATION.md`, `docs/CLAUDE_CODE.md` |
| Thiết kế (đóng băng, chỉ đọc) | `docs/designs/speed-runner/` |
| Bằng chứng: ảnh, kết quả kiểm, log | `artifacts/speed-runner-unity/` (Git bỏ qua) |
| Báo cáo của các agent | `projects/SpeedRunner3D/Handoff/` |

Không mở phần còn lại của `artifacts/`. Không in phần đầu log Unity vì có thể chứa mã truy cập; chạy `tools/redact_unity_logs.py` trước.

## 3. Trạng thái

### 3.1 Các mốc

| Mốc | Nội dung | Trạng thái |
|---|---|---|
| Giai đoạn 1, 2 | Nghiên cứu và thiết kế | Xong, đã duyệt |
| Gate A | Sàn phím và tuyết | Xong, đã duyệt |
| **U1** | Sảnh, khu 1, quảng trường, xem trước sân Klonk tới mét 56, thất bại và chạy lại, tám bạn chạy, lưu tiến độ | Chơi được từ đầu đến cuối trong Editor; đã sửa lỗi sau kiểm tra; **chủ dự án duyệt 2026-12-25** |
| **U2** | Khu 2 và 3 đầy đủ | Khu 2 xong (SR-10), chủ dự án duyệt 2026-12-25; khu 3 (SR-11) xong: luật và dữ liệu ở mục 3.6, cảnh ở mục 3.7, chủ dự án duyệt 2026-12-26; SR-12 (bạn chạy ở khu 3, quảng trường 2 và 3, cổng 4) xong, mục 3.8; **chủ dự án duyệt U2 ngày 2026-12-26 20:34**; các điểm hình ảnh còn mở sửa trong SR-03, mục 3.9, chờ duyệt chung với SR-04 |
| U3 | Màn hình chính, giày, vệt, bản đồ, cài đặt đủ, âm thanh | Màn hình chính, bản đồ, giày và vệt xong (SR-20, mục 3.12); cài đặt, hướng dẫn, trợ giúp và Overdrive xong (SR-21, mục 3.13); âm thanh và hai bản nhạc xong (SR-22, mục 3.14); **chủ dự án duyệt U3 lúc 19:25 ngày 2026-12-27** |
| **Khu 4 đến 9** | Sáu khu còn lại, đoạn rượt đuổi và màn kết | **Chủ dự án duyệt thiết kế và cách dựng ngày 2026-12-27** ("Duyệt, dựng đi"), chọn làm trước bản điện thoại; tám việc SR-40 đến SR-47, một lần duyệt cuối `duyet-chin-khu` khi chơi thử. SR-40 (phần nền) ở mục 3.15, SR-41 (khu 4) ở mục 3.16, SR-42 (khu 5) ở mục 3.17, SR-43 (khu 6) ở mục 3.18, SR-44 (khu 7) ở mục 3.19, SR-45 (khu 8) ở mục 3.20, SR-46 (khu 9) ở mục 3.21, SR-47 (kiểm cả game) ở mục 3.22. **Đã nộp hết ngày 2026-12-29 09:04, chờ chủ dự án chơi thử** |
| U4 | Build điện thoại | Chưa làm, cần duyệt riêng, sau khu 9 |

### 3.2 U1 đã có
- 14 assembly, khoảng 38.000 dòng C#, 62 tệp kiểm thử. Luật chơi thuần C# trong `Scripts/Domain`.
- Cảnh `Assets/Game/Scenes/World.unity` do `WorldBuilder.BuildWorld` tạo. Không sửa YAML bằng tay.
- Asset tự làm bằng script Blender trong `ArtSource/blender`; mọi bản ghi còn là "candidate". Chỉ con người được chuyển sang "approved".
- Người chơi tự động chạy hết vòng chơi: 11/11 mục, 184 giây.
- Âm thanh có từ SR-22, xem mục 3.14.

### 3.3 Điểm dừng an toàn (2026-12-24 19:07)
Quy trình nền `wf_ccae0960-b29` đã kết thúc: ghép, chơi thử, ba lượt kiểm tra, sửa lỗi và lượt soát thứ hai. Không còn việc nền nào của Speed Runner. Khóa Unity: `lease: null`. Không có gì được stage hay commit.

Bước sửa lỗi có đổi hai tệp đóng băng, có lý do: `Data/Areas/hall.json` (hai bạn chạy chào Tavi ngay lần đầu) và `Contracts.cs` (thêm `HudModel.ClearTop`, `ResultModel.AtFence`, vài trường của `CameraCues`). `DevTools/formats.md` đã theo.

### 3.4 SR-10 phần 1: luật và dữ liệu của khu 2 (2026-12-25)

Kiểm ngoài Unity (373/373), chưa có gì chạy trong Unity. WhaleHub nhận báo cáo phần 1 lúc 12:47.

- **Dữ liệu:** `zone2.json` `closedAt` = 0 (sân mở hết 110 m, 675 phím). Trường mới `plaza.json` `go.shutFrom` = 2 (`GoData.shutFrom` trong `Contracts.cs`): quảng trường đầu tiên có cổng đi tiếp bị đóng, vì khu 3 chưa dựng. Sau cổng đóng không có sàn, không có tường hở. SR-11 đổi số này.
- **Luật chơi:** cổng hoàn thành ở mét 110 tính là xong khu 2; bệ ở quảng trường 2 trả 3 huy chương, một lần; cổng đóng giữ được Tavi ở mọi cấp. `RunRules.GateShut` cho giao diện biết để không hiện "GO FOR".
- **Klonk:** bốn ô dùng chung một nhịp, nhảy theo từng hàng rào, không ra ngoài ô.
- **Bạn chạy:** chơi hết sân theo luật sân ở cả bốn ô, qua cổng ở mét 110 và cất huy chương ở quảng trường 2. Vòng giẫm lúc Klonk tập ở ô A được tính là vòng của ô A. Ai vào một ô mà vòng đã khóa rồi thì đi luôn. Ai tới quảng trường 2 cũng cất huy chương, kể cả người đang đứng cổ vũ Tavi. Nếu Tavi đứng lại trong ô A thì vòng ở đó cũng được chừa 5 m.
- **Bản đóng ở mét 56 vẫn chạy được** (`Rig.ClosedCourse()` trong bộ kiểm), nên có thể quay lại nếu cần.

**Giới hạn của bộ kiểm:** mọi giới hạn cũ giữ nguyên cho đoạn tới hàng rào B. Đoạn mới (ô C, D, quảng trường 2) có giới hạn riêng, ghi kèm số đo ở từng bài: có người trong đường của Tavi quá 0,5 giây (đo 5,2 trong 100 lượt, giới hạn 6), hai người đứng quá gần (đo 2,7 giây một lượt, giới hạn 4), và người thứ tám bị giữ lại vì đã đủ bảy người trong hình (đo 2,2 trong 100, giới hạn 3).

**Điểm yếu còn lại của phần này:** khi Tavi né sang bên ở ô C và D, vạt đường trước mặt anh ấy quét qua người đang đứng chờ. Lâu nhất đo được là 1,3 giây ở cấp 0 đến 8, và 1,8 giây ở cấp cao. Ở cấp 34 trở lên, ô D và quảng trường 2 vắng hơn (có người trong hình khoảng ba phần tư thời gian ở ô D, một phần ba đến một nửa ở quảng trường 2). Hàng chờ trong của quảng trường nằm ở u -5,4, lệch 0,1 m so với `plaza.json`, để hai người cạnh nhau đủ 1,5 m.

**Rà soát độc lập phần 1:** không có lỗi chặn; các điểm nêu ra đã sửa hoặc có lý do, xem `Handoff/reports/21-review-zone2-rules.json`. Bản sửa đã được xem lại trong lượt rà soát đầu của phần 2 (`22-review-zone2-scene.json`).

### 3.5 SR-10 phần 2: sân Klonk đầy đủ trong Unity (2026-12-25)

- **Cảnh:** `World.unity` có đủ sân 110 m: bốn ô, bốn vạch trắng, bốn hàng rào với miệng lệch, 675 phím, hai khán đài (`prop-yard-stand`, khán giả là hình chốt đơn giản), rồi cổng ở mét 110 và quảng trường 2. Cổng đi tiếp của quảng trường 2 đóng bằng một cửa chắn có biển "Sẽ mở ở phiên bản sau", bảng tên là "3 TUMBLE HILL". Sau cổng chỉ còn cảnh nền.
- **Bộ kiểm cảnh (`Audit`) có thêm:** bảng tên của cổng phải gọi đúng khu ở phía sau; sau cổng đóng không có sàn.
- **Ánh sáng:** ở quảng trường 2 giữ ánh sáng của khu 2, vì sau cổng đóng không có khu nào.
- **Giao diện:** trước cổng đóng không có "GO FOR", không có biển mời sang khu 3, các phím trên sàn không chỉ vào cổng; bệ mời đúng phần thưởng của khu 2. Mũi tên báo Klonk tắt sau hàng rào cuối (trường mới `HudModel.DangerPassed` trong tệp đóng băng `Contracts.cs`); nhãn vẫn tránh vòng khóa còn ở đó.
- **Người chơi tự động:** dừng ở ô B, C và D tới khi vòng khóa, chạy ra qua từng miệng hàng rào, rồi cất huy chương trước cổng đóng.
- **Ngân sách vẽ:** sân dày phím gấp gần bốn lần khu 1 và lúc đầu vượt giới hạn tam giác. Giới hạn giữ nguyên. Nơi nặng nhất của sân đo được khoảng 113.000 trên 120.000 tam giác (mét 10). Đã giảm ở: khoảng cách chi tiết của phím trong sân (`KeyLod`, gần bằng mức ở sảnh), mũ tuyết của bạn chạy (`SnowCrown`), viền chữ giao diện (`InkOutline`, 8 bản thay vì 12), khán đài. `BudgetTests` đo sân mỗi 8 m và liệt kê mọi chỗ vượt trong một lần chạy.
- **Klonk:** giữ nguyên mô hình đã có (4.494 trên 4.500 tam giác).
- **WhaleHub** nhận báo cáo phần 2 lúc 14:20.
- **Rà soát độc lập:** hai lượt, `Handoff/reports/22-review-zone2-scene.json` và `23-second-look-zone2.json`. Không có lỗi luật chơi; lỗi chặn duy nhất của lượt hai là ngân sách tam giác, đã sửa.

### 3.6 SR-11 phần 1: luật và dữ liệu của khu 3 (2026-12-26)

Kiểm ngoài Unity (427/427), lúc đó chưa có gì chạy trong Unity. WhaleHub nhận báo cáo phần 1 lúc 12:31. Cảnh của khu 3 và việc mở cổng của quảng trường 2 nằm ở phần 2, mục 3.7.

- **Dữ liệu:** `zone3.json` đã đủ từ trước và khớp bản thiết kế, không đổi. Không đổi tệp đóng băng nào.
- **Lốp lăn (`TyreClock.cs`):** đồng hồ chạy từ lúc Tavi qua cổng, nên lượt nào cũng gặp đúng các hàng như nhau, có hay không có bạn chạy. Bốn hàng đã ở trên dốc, hàng sau rơi khỏi máy thả cứ 3,4 giây một lần, 9 m/giây. Từ mét 52 trở xuống chỉ lốp giữa của hàng lăn tiếp. Thân lốp mới làm ngã; dải báo dài 13,5 m phía trước chỉ báo. Lốp đứng vuông góc với mặt dốc còn người đứng thẳng, nên phía dưới dốc lốp chạm người từ 2,58 m, phía trên từ 1,82 m. Chỗ nào lốp chạm được thì trước đó đều có dải báo. Nhảy không qua được lốp.
- **Chỗ trú (`HillShelter.cs`, `CourseMap.AddShelters`):** ba mái dốc ở mét 40, 80, 120, chỉ mở phía dưới dốc. Có tường hai bên và lưng ở độ sâu 2,6 m, nơi mái thấp hơn người. Lốp lăn lên mái rồi rơi xuống phía trước cửa. Trình duyệt thử của bản thiết kế cho chạy xuyên qua; ở đây thì không, vì đầu trên của mái chỉ cao 0,35 m.
- **Tự quyết, thiết kế không nói:** tới chân dốc (mét 6) lốp chìm vào tuyết, vì sáu mét đầu là chỗ an toàn. Từ lúc Tavi ngã, mọi lốp đứng yên ngay, kể cả dưới bảng kết quả, như Klonk; nếu lốp lăn tiếp thì nó cán qua người đang nằm trước nó. Chiếc lốp vừa rơi khỏi mái chỗ trú lúc đó thì hình của nó rơi nốt xuống dốc (phần 2).
- **Hai mối nguy cùng lúc:** `DangerView.Marks` giờ có thể chứa vòng của Klonk và các dải của lốp. Ai cần vòng của Klonk thì gọi `KlonkClock.TryRing`, không đọc `Marks[0]`.
- **Bạn chạy:** chỉ chạy tới quảng trường 2 rồi cất huy chương, kể cả khi cổng mở. Khi Tavi lên dốc, ai khuất khỏi hình thì rời đường. Bạn chạy ở khu 3 là SR-12.
- **Cất huy chương ở quảng trường 1 sau khi quay lại từ cổng:** bạn chạy không còn nhận nhầm phần thưởng của khu sau. Luật giờ hỏi đang ở quảng trường nào, không hỏi số khu.
- **Người chơi tự động của khu 3 (`HillPilot.cs`):** tính trước bốn giây và chọn làn. `RunPilot` chưa gọi nó; nối ở phần 2. Bộ kiểm luật chơi dùng nó, nên `Tests.Domain` nay tham chiếu `Playtest` (ghi trong `AGENTS.md`).
- **Bài kiểm dốc của khu 3 (`MotorTests.Slope`)** nay đo ở làn 1, vì đường giữa đâm vào lưng chỗ trú thứ ba. Giới hạn giữ nguyên.
- **Rà soát độc lập:** hai lượt, `Handoff/reports/24-review-zone3-rules.json`. Không có lỗi chặn. Một lỗi cũ từ SR-10 để lại cho phần 2: điểm 17 ở mục 7.

**Khoảng trống ở cấp 9 (khu 2):** chạy thẳng giữa đường qua sân Klonk không trúng đòn nào ở cấp 9 đến 16 và từ 22 trở lên. Đã thử tính cách dời miệng hàng rào B và C ra ngoài 2 m: **không chặn được**. Chủ dự án chọn cách xử lý ở phần 2, xem mục 3.7.

### 3.7 SR-11 phần 2: Tumble Hill trong Unity (2026-12-26)

**Người chơi vào được khu 3.** Từ sảnh chạy qua ba khu, qua cổng ở mét 160 của dốc, cất 8 huy chương ở quảng trường 3; cổng "4 GUST ALLEY" ở đó đóng.

- **Tệp đóng băng:** chỉ đổi `Data/Areas/plaza.json`, `go.shutFrom` 2 → 3, để mở cổng của quảng trường 2.
- **Cảnh:** dốc 17 độ (`Scripts/Editor/RoadSlope.cs` tính chỗ đặt), bốn vạch chia làn, ba chỗ trú, máy thả ở mét 154, máy nhấc ở mét 52, quảng trường 3. Mô hình mới do `ArtSource/blender/sr_hill_props.py` tạo: `tumble-tyre`, `hill-shelter`, `tyre-launcher`, `sign-gate-4`; bản ghi còn là "candidate".
- **Lốp:** `Gameplay/TyreView.cs` vẽ lốp, `Floor/TyreMarks.cs` và `WarnTab.cs` vẽ dải báo và mấu. Lốp mờ dần khi Tavi đã qua, hiện dần từ 130 m, tung tuyết dọc hai bên. Mũi tên và mã âm `sfx-machines` báo hàng lốp đang tới; chưa có tệp âm thanh nào, như mọi âm khác (U3). Vạch mũi tên của dải báo chạy theo đồng hồ của lốp, nên đứng yên khi tạm dừng, khi ngã và khi bật giảm chuyển động.
- **Mái chỗ trú che Tavi thì mờ đi** (`HillShelter.Hides`, `TyreView`), khi camera nhìn xuống dốc. Nhìn lên dốc thì mái không bao giờ che Tavi. Mỗi chỗ trú là một lô vẽ riêng.
- **Klonk ra đòn sớm hơn với người chạy nhanh (chủ dự án chọn ngày 2026-12-26).** Ở lần đi đầu tiên sau khi nhảy sang ô mới, nếu người chạy sẽ ra khỏi ô trước lúc vòng khóa thì Klonk nhắm ngay. Vòng vẫn đi theo đủ 0,35 giây rồi nằm yên đủ 0,9 giây. Kết quả khi chạy thẳng từ cổng: tới cấp 21 không ai qua sân được; từ cấp 24 vẫn qua được, là phần thưởng cho người đã tập; cấp 22 và 23 tùy chỗ chạy. Ai đứng chờ ở ô A tới khi Klonk rút được chân rồi mới chạy thì ở cấp 24 cũng có thể trúng (tính tay, chưa có bài kiểm). Luật khác với chữ của `LEVEL_DESIGN.md` mục 4.2, ở đó Klonk luôn đi đủ 1,5 giây. Bài kiểm: `KlonkTests.RunningStraightAheadIsNoWayThrough`.
- **Người chơi tự động** chạy hết khu 3 bằng `HillPilot`, và từ nay chờ vòng của Klonk trong sân ở mọi cấp.
- **Ngân sách vẽ:** từ sân Klonk nhìn thấy cả dốc nên lúc đầu vượt giới hạn 120.000 tam giác. Giới hạn giữ nguyên. Lan can cách trên 40 m và cây thông cách trên 80 m nay hiện bằng bản sao đơn giản (`SceneryBatches`, `AreaStreamer.Pairs`).
- **Tuyết ở chân dốc** không còn phủ lên phím (`DeckMeshBuilder`).
- **Bạn chạy chưa lên dốc:** đó là SR-12.
- **Thay đổi ngoài thư mục được giao:** gói soạn mã của Unity tự viết lại `.vscode/settings.json` khi mở dự án. Chủ dự án đã xem và chấp nhận (13:40).
- **Rà soát độc lập:** `Handoff/reports/25-review-zone3-scene.json`.

### 3.8 SR-12: bạn chạy ở khu 3, quảng trường 2 và 3, cổng 4 (2026-12-26)

**Bạn chạy lên dốc cùng Tavi** theo cùng luật với anh ấy, qua cổng ở mét 160 và cất huy chương ở quảng trường 3. Cổng 4 ở đó đóng, có biển "4 GUST ALLEY". Không đổi tệp đóng băng nào.

- **Cách họ leo dốc (`CrewBrain.Hill.cs`, `HillRows.cs`):** năm lần mỗi giây, và mỗi khi hàng lốp trước mặt đổi, mỗi người tính thử vài đường đi trong khoảng ba giây tới và chọn đường tốt nhất. Họ tránh lốp, tường chỗ trú, làn của Tavi và nhau, đọc hàng lốp ở mét 34, 74, 114, và có thể vào chỗ trú.
- **Thời gian tính:** một bước luật trên dốc tốn khoảng 0,12 mili giây trên máy này (bản đầu của SR-12 tốn 1,4). Mục tiêu của kế hoạch là 0,3 mili giây mỗi khung hình trên điện thoại thử; **chưa đo trên điện thoại**. Bài kiểm `HillTests.TheCrewThinksFastOnTheHill` chặn việc nó chậm đi nhiều lần.
- **Cú ngã:** thẻ lỗi được rút trước khi Tavi chạy. Người giữ thẻ chờ tối đa 12 giây tới lúc Tavi nhìn thấy được, rồi mới đọc sai một hàng lốp. Ở cấp 17 trở lên, ngoài tầm nhìn của Tavi có lúc một người không giữ thẻ bị lốp chạm; người đó biến mất ngay và chạy lượt mới sau.
- **Lượt mới ở cổng 3 và trên dốc:** sân Klonk dùng hết người dự bị, nên ai đã cất huy chương hoặc đã bị hạ có thể là người xuất phát ở cổng 3, và ai khuất hẳn khỏi Tavi trên 10 giây được bắt đầu một lượt mới. Người vừa cất huy chương cũng nghỉ 10 giây ngoài tầm nhìn trước đã.
- **Thay đổi ở khu 2 đi kèm:** người đã cất huy chương ở quảng trường 1 hoặc bị bỏ lại ở khu 1 có thể vào sân Klonk; từ mét 56 của sân, người dự bị cuối cùng được giữ lại cho dốc; khi Tavi đã ở quảng trường 2, người còn trong sân mà khuất trên 10 giây được cất đi.
- **Quảng trường 2:** cổng mở nên có người khởi động sau cổng, có người chọn cất huy chương. Luôn có người ra chỗ bệ khi Tavi cất ở đó.
- **Hai lỗi cũ đã sửa trong lúc làm:** người đang khởi động sau cổng 3 bị gọi ra đường quá sớm rồi kẹt ở vạch cổng; và khi người tới lượt cổ vũ ở quá xa thì không ai cổ vũ nữa.
- **Người chơi tự động (`HillPilot.cs`)** không còn đứng kẹt sát tường một chỗ trú.
- **`DevTools/check_layout.py`** nay chờ cổng đóng đầu tiên là 3, khớp `plaza.json`.

**Khác với chữ của thiết kế, có lý do:**
- **Chỉ tiêu A3 (tiêu chí 22 của `GDD.md`) chưa đạt trên dốc, và khoảng cách không nhỏ.** Thiết kế muốn máy tự chơi có người trong tầm nhìn 90% thời gian ở **từng lượt**, và không bao giờ một mình quá 5 giây. Đo ở cấp 8:

  | Kiểu chơi | Có người trong tầm nhìn, trung bình | Thấy được trong ảnh thật | Một mình lâu nhất |
  |---|---|---|---|
  | Người chơi mẫu, có dừng đôi chút ở quảng trường và trước hàng lốp | 86 đến 87% (nhiều lượt, mọi cấp thử); 91 đến 93% trong 24 lượt của bài kiểm | hơn 60% | 10,6 giây; cứ sáu lượt có một lượt quá 5 giây |
  | Máy tự chơi, dừng 3 giây ở mỗi quảng trường | khoảng 78%, từng lượt đôi từ 62 đến 90% | khoảng 55% | 6,1 giây |
  | Máy tự chơi, chạy một mạch | khoảng 62%, từng lượt đôi từ 41 đến 82% | khoảng 36% | 9,1 giây |

  "Ảnh thật" đã trừ phần bị giao diện che. Lý do: ở quảng trường bạn chạy dừng lại để chọn cất hay đi tiếp, đúng thiết kế, nên cả nhóm tụt lại 5 đến 15 m, ngoài khung hình. Cách bù còn lại đều là đổi tốc độ hoặc đặt người lên trước theo khoảng cách, thứ mà mục 11 và 14.2 của `AI_CO_PLAYERS.md` cấm. Đã thử trên bản sao: cho cả người xuất phát bị lạc 10 giây chạy lại ở phía trước chỉ thêm 7 điểm phần trăm cho người chạy một mạch và 4 điểm cho người có dừng, vẫn dưới 90%, nên không đưa vào game.
- **Ngưỡng của bài kiểm trên dốc thấp hơn thiết kế, để giữ mức đã đạt chứ không chứng minh A3:** trong Unity `CrewWorldTests.SomebodyRunsAlongOnTheHill` nay cho máy tự chơi dừng 3 giây ở quảng trường (`RunPilot.RestOnPlaza`) và đòi có người quanh Tavi 60% thời gian (trước 85%), trong ảnh 50% (trước 60%), một mình dưới 7 giây (trước 5); ngoài Unity cho phép 20% số lượt có quãng một mình quá 5 giây (đo được 17%). `CrewRoomTests.WhoeverNeverLooksAroundHasLessCompanyOnTheHill` giữ hai dòng cuối của bảng. Hai người chồng lên nhau trên dốc được phép tới 0,4 giây mỗi lượt (đo được 0,32 đến 0,33; nơi khác 0,33), và số lượt có hai người chồng lên nhau quá một giây nay đếm riêng cho dốc và cho phần trước dốc, mỗi phần cùng mức cho phép cũ (đo được 5 đến 8 trên 1.000 lượt, cho phép 12).
- **Lỗi hiếm tìm ra ở phút cuối, đã sửa:** cứ khoảng hai nghìn người lên dốc thì một người cố vượt đỉnh quá muộn và bị lốp chạm ngay dưới máy thả, trước mắt Tavi, dù không có thẻ lỗi. Nay họ không tính tới việc lách qua máy thả ở giây chót (`HillRows.Doubt`); bài kiểm `CrewRunTests.NobodySetsOffForTheCrestTooLate` chơi lại đúng hai lượt đã hỏng.
- **Rà soát độc lập:** ba lượt, `Handoff/reports/26-review-hill-crew.json`; không có lỗi chặn. Sau lượt ba chỉ còn đổi bài kiểm và chữ.
- **Hai việc về quy trình:** (1) khóa Unity của lần chạy PlayMode thứ hai hết hạn lúc 19:15 khi bộ kiểm còn chạy, vì phiên quên gia hạn trước đó; không ai khác ghi vào dự án trong lúc ấy, khóa được trả bình thường và các bộ kiểm sau chạy dưới khóa mới. (2) Một lần báo giữ việc (`call-7`) được ghi vào sổ trước khi có câu trả lời thật; WhaleHub vẫn nhận lần báo đó.
- **Ảnh `hill-crew` là khoảnh khắc được chọn, không phải khoảnh khắc thường gặp:** đó là lúc đầu tiên trong tối đa sáu lượt, có dừng 5 giây ở quảng trường, mà một chiếc lốp lăn bên cạnh và ít nhất ba bạn chạy trong khung hình (hai bạn từ mét 100), tính cả người bị lốp che. Trong ảnh hiện có, đúng góc máy của tranh 08 thấy hai bạn; đúng góc máy của người chơi chỉ thấy rõ một, bạn kia nằm sau chiếc lốp bên trái. Tranh 08 vẽ bốn đến năm bạn, nên dốc còn vắng hơn tranh.
- **Người bị lạc được đặt lên trước ở cổng 3 và trên dốc.** Luật 6.3 nói ai đã bị Tavi vượt thì không được đặt lên trước nữa trong cùng khu, chỉ được tới từ phía sau. Ở đây sau 10 giây khuất hẳn, người đó tính là một lượt mới và có thể xuất hiện phía trước. Mã không đợi tới lúc hết người dự bị: chỗ đầu tiên ở cổng 3 hỏi người chạy lại trước, và trên dốc thì chọn người có cấp cao nhất, dù là người mới hay người chạy lại. Thiết kế cũng nói khi Tavi đứng yên thì người mới tới từ phía sau; ở đây mã thử phía trước trước, và chỉ thử phía sau khi phía trước không có chỗ khuất và Tavi đã đứng 3 giây.
- **Người chạy sau Tavi nhìn hàng lốp nhanh hơn** (một phần tư thời gian đọc), giống khu 1, vì họ đã thấy anh ấy đi qua. Đọc chặt mục 14.2 thì đây là đuổi theo dựa vào khoảng cách, nên **chủ dự án quyết giữ hay bỏ**. Bỏ đi thì chỉ còn khoảng 81% thời gian có người trong tầm nhìn. Ngoài ra vị trí của Tavi còn ảnh hưởng tới làn họ chọn (nhường đường), tới lúc người giữ thẻ lỗi phạm lỗi, và cho người đang khuất sau anh ấy được chọn đi chậm lại; không bao giờ cho ai chạy nhanh hơn cấp của mình.
- Trên dốc, một bạn chạy có thể ở trong đường của Tavi lâu hơn 0,5 giây: 1,4 giây ở lượt giữa, dài nhất 6,2 giây trong một nghìn lượt, khi người đó leo ngay trước anh ấy với cùng tốc độ. Đứng yên trong đường của anh ấy thì hiếm và dưới 2 giây ở cấp cao. Mỗi hàng lốp chỉ chừa hai trong năm làn, nên giá cao hơn làm họ tụt lại và Tavi chạy một mình.
- Khi Tavi chạy một mạch qua ô D, mọi người khác còn đứng chờ Klonk. Lúc đó anh ấy có thể một mình vài giây đầu của dốc, vì luật 6.3 cấm đặt người đã bị vượt lên trước trong 10 giây.
- Người tới sau xuất hiện phía trên mái thấp của chỗ trú, có khi xa hơn 40 m tới 15 m.
- Ở cấp cao hơn khu, dốc vắng hơn: có người trong tầm nhìn 68% thời gian ở cấp 12 và khoảng 61% từ cấp 17 trở lên, quãng một mình dài nhất 17,5 giây. Người chơi tự động tính trước bốn giây, không bao giờ dừng lại đọc hàng lốp và bỏ cả nhóm lại sau 5 đến 15 m; người thật chưa chơi thử. Chỉ tiêu A3 của thiết kế chỉ đặt cho đúng cấp của khu (cấp 8).

### 3.9 SR-03: các điểm hình ảnh còn mở (2026-12-26)

Sáu điểm hình ảnh ở mục 7 đã sửa: 1, 2, 4, 5, 6 và 7. Mỗi điểm có ảnh trước và sau (`u2/sr03/pairs/`, bên trái là trước) và một bài kiểm đo đúng điểm đó. Không đổi tệp đóng băng, dữ liệu khu, bộ tuyết đã duyệt hay góc máy của thiết kế. Luật chơi giữ nguyên: lúc Klonk nhấc chân, lúc đáp và vùng trúng đòn không đổi.

- **Mặt Klonk (điểm 1):** cú giẫm trong ô nay cao 1,9 m thay cho 3,2 m, đủ để chân qua đầu người chạy; chỉ cú nhảy qua hàng rào còn cao 3,2 m. Trong cú giẫm Klonk ngả lưng tới 20 độ để cúi nhìn Tavi. Phần khung hình trước cú đáp có thấy mặt, ở 16:9:

  | Cấp | Trước | Sau |
  |---|---|---|
  | 5 | 19% | 57% |
  | 12 | 14% | 58% |
  | 24 | 13% | 52% |
  | 52 | 4% | 26% |

  Ở cấp 52 Tavi đã chạy vượt qua Klonk trước khi nó đáp, nên giới hạn của bài kiểm ở cấp này đặt theo số đo được (20%), không phải là "đạt". Muốn hơn nữa phải đổi góc máy, xem mục 7. Bài kiểm: `KlonkFaceTests`, `KlonkTests`.
- **Cảnh bị giẫm (điểm 2):** Tavi lăn ra cách chỗ bị giẫm 1,7 m nên không còn nằm trong mũi ủng, và hình quay về phía không có cột gôn chắn. Trong khoảng 0,1 giây đầu, khi hình chưa kịp quay, cột vẫn đứng cạnh anh ấy. Ở chỗ chụp ảnh, trước và sau gần như giống nhau; bằng chứng của điểm này là bài kiểm ở mười chỗ khác, không phải cặp ảnh. Bài kiểm: `WorldCameraTests.NoPostPassesBeforeAKnockOut` (mười chỗ trong bốn ô), `YardTests`, `SessionTests`.
- **Ngã cạnh đảo (điểm 4):** máy quay tìm phía trống quanh nơi Tavi rơi tới, đứng yên ở đó khi anh ấy được tung lên, và chỉ quay về khi đã cao hơn mặt phím. Mỗi cú ngã chọn phía riêng, kể cả khi người chơi vừa kéo tay xoay camera hoặc ngã hai lần liền; trước đây hai trường hợp này làm máy quay đi vào trong đảo. Khi quay đi hình xoay nhanh tới 260 độ mỗi giây, khi quay về tối đa 175. Từ lúc được tung lên, cần điều khiển tính theo hướng đường; vì vậy hướng nhìn mà người chơi vừa chọn bằng tay trước khi ngã được thay bằng hướng đường. Khi tuyết tung Tavi lên, máy quay ngước theo vừa đủ để cả tóc còn trong hình; trước đây, nếu người chơi vừa kéo máy quay lên hoặc xuống, đầu anh ấy ra khỏi mép trên tới nửa giây. Bài kiểm: `WorldCameraTests.AFallIsSeenFromOutsideTheIsland`, `ASecondFallIsSeenFromItsOwnSide`, `TheStickAgreesAfterAFallWithTheViewTurned`, `AQuietFallTurnsNothing`, `AJumpDownTheSlopeTurnsNothing`.
- **Bạn chạy sát máy quay (điểm 5):** ai lại gần hơn 5,5 m thì mờ hẳn trong khoảng 0,2 giây và hiện lại khi xa hơn 6,5 m, nên không ai còn đứng yên thành hình chấm. Thiết kế ghi 4 và 7 m, xem mục 7.
- **Cột sáng ở bệ (điểm 6):** cột có vật liệu riêng (`SR_MarkLight`) và bắt đầu cao hơn đầu người, nên không còn nhuộm màu mũ của ai. Bài kiểm: `BankLightTests`.
- **Bạn chạy ăn mừng (điểm 7):** hai người đứng ở chỗ mà bảng thưởng không che, trên cả ba quảng trường, ở 16:9 và 20:9. Khi mọi chỗ trong hình đã có người (hiếm, chỉ gặp ở cấp 17 và 34), người thứ hai đứng cạnh bệ, không đứng trên phím Bank, không đứng giữa Tavi và máy quay. Bài kiểm: `CrewWorldTests.WhoCheersIsBesideThePanel`, `CrewRoomTests.ABankedTaviIsCheered`; `CrewWatch` soi mọi lượt mô phỏng.

**Rà soát độc lập:** `Handoff/reports/27-review-open-pictures.json`, năm lượt. Lượt một thấy ba chỗ tưởng đã xong mà chưa: hai bạn cổ vũ dừng quá xa, cảnh ngã chưa đổi gì, và cách sửa cột sáng làm màn sáng ở cổng xuất phát sớm trong sảnh biến mất. Lượt hai thấy camera ngã bị kẹt sau khi kéo tay. Lượt ba, bốn và năm không có lỗi lớn nào trong mã. Lượt năm soát cách máy quay ngước theo Tavi khi tuyết tung anh ấy lên và đề nghị một công thức gọn, đúng hơn; công thức đó đã dùng nhưng sau đó chưa ai soát lại.

**Lỗi luật chơi tìm ra trong lúc làm, không sửa trong SR-03 vì ngoài phạm vi:** Tavi nhảy khi chạy ngược xuống dốc thì rơi xuyên qua dốc. Đã sửa sau đó, mục 3.11.

**Biết và để nguyên:**
- Tavi chạy ngược về phía máy quay rồi rơi khỏi đầu gần của một đảo (đo ở mét 44 và 70) thì đảo vẫn che anh ấy khoảng 19 khung hình lúc rơi và 6 đến 20 khung hình lúc lên. Trước lần sửa này cũng vậy.
- Khi người chơi kéo máy quay ngay trước lúc ngã như vậy: kéo xuống thì lúc chạy lại được hình còn lệch khoảng 5 độ so với cần điều khiển trong chốc lát; kéo lên thì mép đảo lướt qua trước Tavi trong 4 khung hình lúc lên.
- Bạn chạy tới ăn mừng có thể lướt qua trước Tavi trong chốc lát; ảnh `plaza3-panel` chụp đúng lúc đó (10,9 m/s). Không ai đứng lại ở đó.
- Hai bạn cổ vũ đứng gần nhau trong hình, mũ người này có thể che một phần người kia. Khi mọi chỗ trong hình đã có người (hiếm), bạn thừa ra nhắm tới chỗ cách đường nhìn từ máy quay tới Tavi ít nhất 1,7 m; người chạy nhanh dừng lệch tới 0,4 m, nên chắc chắn được khoảng 1,3 m.
- Điểm 3 và 21 (sân và dốc vắng): chờ hai câu trả lời về bạn chạy ở cuối mục 7.
- Điểm 8 (BANK và GO FOR hiện hai lần): `UI_DESIGN.md` đã duyệt vẽ đúng như vậy.
- Điểm 13: chỗ đứng quanh vòng khóa theo `AI_CO_PLAYERS.md`. Điểm 14 và 20: thuộc bộ tuyết đã duyệt.
- Điểm 15, 16, 18, 19, 22: cần người chơi thử, cần điện thoại, hoặc chưa ai thấy trong game.

### 3.10 SR-04: các bài kiểm còn thiếu (2026-12-26 và 27)

Ba phần còn thiếu nay có bài kiểm: rác bộ nhớ khi Tavi đang chạy, khung hình không đều, thoát và mở lại game. **Mã của game không đổi một dòng nào**; chỉ có tệp trong `Assets/Game/Tests/PlayMode/`. Mỗi phép đo được làm lại trên một thứ cố ý làm hỏng ngay trong bài kiểm, và phải nhận ra chỗ hỏng; nếu không thì chính bài kiểm báo trượt.

| Bài kiểm | Chứng minh | Chỗ cố ý làm hỏng, phải bị phát hiện |
|---|---|---|
| `RunMemoryTests.ARunMakesNoGarbage`, khu 1, 2, 3 | Lúc chạy 6 giây có đủ bạn chạy, Klonk và lốp: 0 đến 1 trong 360 bước và 0 đến 2 trong 360 hình tạo rác (giới hạn 8) | Mỗi bước chân, và cứ 20 hình, tạo một mẩu rác |
| `RunMemoryTests.TheWholeSceneMakesNoGarbage` | Unity tự chạy cả cảnh: mọi mã trong bước, trong hình và lúc vẽ lại giao diện. Máy tự chơi ở khu 1: 1 trong 360 hình có rác. Ngón tay chạy và nhảy ở sảnh trên màn hình cảm ứng, rồi mở bảng tạm dừng: 6 trong 360 hình, 80 mẩu, trong đó 68 mẩu là lúc bảng mở ra; bốn cú chạm để nhảy không tạo rác | Rác ở từng phần trong bốn phần của một hình |
| `RunMemoryTests.RunAfterRunNothingStaysBehind` | Sáu lượt chạy liền từ sảnh tới quảng trường 1, mỗi lượt có ngã và cất huy chương: bộ nhớ và số đối tượng không tăng | Giữ lại rác và lưới hình sau mỗi lượt |
| `UnevenFramesTests.WhatIsSeenMovesWithTheClock`, `TheCrewIsSeenBetweenTwoSteps` | Với hình dài 8 đến 100 mili giây xen nhau, Tavi và máy quay lệch tối đa 0,0005 m, bạn chạy không lệch (giới hạn 0,002 m) | Hình lấy thẳng vị trí của bước cuối: lệch 0,07 và 0,14 m |
| `UnevenFramesTests.TheRunDoesNotDependOnThePictures`, khu 1, 2, 3 | 720 bước giống nhau tới chữ số cuối với hình đều và không đều: Tavi, bạn chạy, Klonk, lốp, tia lửa, huy chương | Bạn chạy đi theo từng hình |
| `UnevenFramesTests.ATapOfAFingerJumpsOnce`, `ADragTurnsAsFarInAnyPictures` | Một chạm là một cú nhảy, một đường kéo là cùng một góc, ở mọi độ dài hình | Game quên ngón tay trong hình không có bước nào; một chạm thừa |
| `UnevenFramesTests.ALongHaltThrowsNobodyAhead` | Máy đứng thật 1,5 giây: game chỉ bù 20 bước (2 m) | Cho bù hết: 91 bước, Tavi văng 9 m |
| `ReopenTests.TheGameOpensWhereItMust` | Đóng game ở bảy thời điểm, theo hai cách (thoát hẳn; ra nền rồi bị máy tắt), mở lại từ đúng những gì có trên đĩa lúc đó: về sảnh, còn đủ mọi thứ, và chơi tiếp được trọn một lượt | `AGameThatIsNotSavedIsNoticed` (mất tia lửa), `AnOldFileIsNoticed` (mất huy chương) |
| `ReopenTests.OpeningAgainAndAgainLeavesNothingBehind` | Mở và đóng năm lần: số đối tượng không tăng | Để lại một lưới hình mỗi lần |

`Fingers.cs` là màn hình cảm ứng dùng chung cho `TouchTests`, `UnevenFramesTests` và `RunMemoryTests`; `WorldFixture.OpenFromDisk` mở game như sau khi máy đã tắt nó.

**Rà soát độc lập:** `Handoff/reports/28-review-tests.json`, bốn lượt. Lượt một thấy ba bài kiểm dễ quá: một bài đo nhầm vòng tập của Klonk, bài chạm không dùng màn hình cảm ứng, và giới hạn rác quá rộng. Lượt ba thấy một lỗi do chính lần sửa trước gây ra. Mọi điểm đã sửa, trừ hai ghi chú không cần sửa.

**Bài kiểm không bao gồm:**
- Điện thoại thật. Mọi số ở trên đo trong Unity Editor trên máy này.
- Klonk và lốp **như được vẽ** ở khung hình không đều; vị trí của chúng theo luật chơi thì có đo.
- Đồng hồ thật của giao diện (`UiClock`) khi hình không đều: Unity bị đặt độ dài hình nên giao diện đi theo nhánh dùng để quay phim. Chỉ bài đứng máy 1,5 giây chạy theo đồng hồ thật.
- Rác ở luồng khác, trong phần vẽ hình của Unity và lúc Unity nhận sự kiện cảm ứng (trước mọi mã của cảnh); rác lúc ngã, lúc bị giẫm và lúc nhận thưởng.
- Hết pin giữa lúc đang ghi tệp: `SaveTests` kiểm tệp hỏng và tệp dự phòng, không phải ở đây.

### 3.11 Sửa lỗi rơi xuyên dốc (2026-12-27, trước SR-20)

Điểm 23 cũ của mục 7. Trước đây Tavi nhảy khi chạy ngược xuống dốc thì rơi xuyên qua dốc và bị đưa về khu 1, mất cả quãng đường.

- **Cách sửa (`RunnerMotion.Settle`):** khi đang ở trên mặt đường, độ cao của mặt đường ngay dưới chân được lấy làm "sàn" của cú nhảy. Trước đây game giữ độ cao của chỗ bật nhảy, mà dốc thì thấp dần, nên game tưởng anh ấy đã rơi khỏi đảo. `RunnerMotion.Travel` không phải đổi vì nó dùng cùng con số đó. Ở nơi bằng phẳng hai độ cao bằng nhau nên mọi thứ như cũ.
- **Lỗi thứ hai, do bài kiểm mới tìm ra:** ở cấp rất cao (đo ở cấp 52), nhảy ngược lên dốc thì mặt dốc dâng nhanh hơn cú nhảy và Tavi chìm vào dốc tới 0,6 m. Nay anh ấy lướt trên mặt dốc cho tới khi cú nhảy kết thúc.
- **Bài kiểm:** `MotorTests.AJumpOnTheHillLandsOnTheHill` ở cấp 0, 1, 8, 12, 17, 34 và 52, bốn hướng, nhảy ngắn và nhảy giữ, cứ bốn mét một lần từ mét 2 tới 158. Trên mã cũ bài này trượt ở cả bảy cấp.

### 3.12 SR-20: màn hình chính, bản đồ, hai cửa hàng, giày và vệt chạy (2026-12-27)

Game nay mở ra ở màn hình chính. Từ đó và từ sảnh người chơi vào được bản đồ, cửa hàng giày và cửa hàng vệt; mua gì thì thấy ngay trong thế giới. Theo `UI_DESIGN.md` mục 6.1 đến 6.6 và 6.9, bài kiểm T9 và V14.

| Phần | Ở đâu |
|---|---|
| Màn hình chính, bản đồ, hai cửa hàng, thẻ khu | `Scripts/UI/HomeScreen.cs`, `MapScreen.cs`, `ZonePanel.cs`, `ShopScreen.cs`, `ShopCard.cs`; khung chung `MenuScreen.cs`, chỗ đặt `MenuLayout.cs` |
| Bốn nút ở sảnh và nút lớn tại bảng khu, cổng xuất phát, quầy vệt, máy phát | `Scripts/UI/HallMenu.cs` |
| Lệnh mới: rời màn hình chính, về màn hình chính, mua và mang vệt, xuất phát ở khu 1 đến 3 | `Contracts.cs` (`UiCommand`, `RunPhase.Home`), `RunSession.cs`, `ProgressRules.cs` |
| Bạn chạy khi xuất phát ở khu 2 và 3 | `CrewDirector.Road.cs` |
| Vệt chạy trong thế giới: sáu loại, cho Tavi và bạn chạy | `Scripts/Floor/TrailPieces.cs`, `TrailShape.cs`, `TrailMesh.cs`, `RunnerTrails.cs`, `Scripts/Gameplay/TrailFollower.cs` |
| Tám đôi giày trên chân Tavi và trên năm kệ | `Scripts/Gameplay/ShoeRack.cs`, từ khoá `_SR_SLOTS` của `SRVertexLit.shader`, vật liệu `SR_VertexLitSlots` |
| Bảy ảnh giao diện, dựng lại từ cảnh Blender của thiết kế | `ArtSource/blender/sr_ui_pictures.py`, `Art/Interface` |

**Quyết định Factory tự lấy** (chủ dự án chỉ duyệt thiết kế và chơi thử; mọi điểm đổi lại được):

1. Màn hình chính và bản đồ dùng tranh đã duyệt, có tuyết rơi nhẹ; không dựng cảnh 3D sống phía sau. Khi tranh che kín thì thế giới không được vẽ.
2. Khu 4 đến 9 trên bản đồ bị khoá, ghi "Sẽ mở ở phiên bản sau". Overdrive bị khoá ở sảnh cho tới SR-21.
3. CHẠY ở màn hình chính đưa vào sảnh. Xuất phát ở khu 1 miễn phí và bắt đầu trước cổng; khu 2 và 3 trả phí theo bảng, đứng sau cổng GO, và không nhận giải của quảng trường trước đó.
4. Sau khi xuất phát ở khu 2 hoặc 3, bạn chạy chờ tối đa 2,5 giây cho tới khi Tavi chạy.
5. Tavi luôn mang đôi tốt nhất; kệ đầu tiên bày đôi đang mang, các kệ sau bày những đôi tiếp theo, hết hàng thì để trống. Vệt thì chọn được.
6. Vệt gồm các mảnh màu phẳng bay theo người chạy rồi rơi lại, dài tối đa khoảng 5,5 m và luôn ở trước máy quay; tối đa 100 mảnh cho mọi người. Bạn chạy mang cùng vệt với Tavi, thưa và ngắn hơn. Bật "Ít chuyển động" thì còn 40% số mảnh.
7. Không lưu việc người chơi đã nhìn thấy chấm báo ở nút cửa hàng; mở lại game thì chấm nhảy lại.
8. Máy tính bảng tỉ lệ 4 : 3 không có tranh trong thiết kế. Factory tự đặt chỗ: cửa hàng xếp hai thẻ một hàng, nút CHẠY hẹp hơn một chút, ghim của bản đồ đứng cạnh thẻ khu và có đường nối dài hơn. Hai khung hình của thiết kế giữ nguyên.
9. Sau khi bấm CHẠY hoặc Quay lại, các nút của màn hình chơi chờ 0,4 giây mới nhận ngón tay, để bấm đúp không thành nhảy hay tạm dừng. Cần điều khiển nhận ngay.
10. Ghim bản đồ có vùng chạm từ 108 tới 168 điểm, rộng tới đâu tùy chỗ trống. Thiết kế muốn 168; những ghim đứng sát nhau chỉ được 108.
11. Biển trên kệ giày cho biết số tia của đúng đôi đang bày (từ +1 tới +15); kệ trống thì không có biển và đèn tắt.

**Sau rà soát độc lập** (`Handoff/reports/29-review-menus-gear.json`, ba người rà soát, không có lỗi chặn): đã sửa màn hình 4 : 3, bấm đúp, biển và đèn của kệ giày, mảnh vệt bay vượt người chạy khi anh ấy dừng, vệt chìm vào chân dốc, cú nhảy ngược dốc bị tính là nhảy ngắn. Bài kiểm nay hỏi hệ thống chạm xem ngón tay gặp gì tại chỗ bấm, thay vì gọi thẳng nút.

**Lỗi do lượt PlayMode đầu tìm ra:** bản đồ hỏi cấp khuyên dùng của cả chín khu, còn `SpeedLadder` chỉ biết ba khu, nên khung hình đầu tiên đã hỏng (262 trên 296 bài trượt vì một lỗi này). Bảng nay có đủ chín khu theo `GDD.md` mục 6, và `TableTests.Hint` kiểm khu 4 tới 9 mà không cần Unity.

**Lỗi do xem ảnh và lượt PlayMode thứ hai tìm ra:** ảnh khu trong thẻ của bản đồ bị nhuộm tím tối (`ZonePanel.cs` giữ màu nền của ô trống); câu "You … Needed …" tiếng Anh gãy giữa số và đơn vị. Cả hai đã sửa, màu ảnh có bài kiểm. Cửa hàng vệt vẽ gần 20.000 tam giác, mở trong sảnh thì gần chạm trần 120.000: `ShapeMesh` nay chia đường cong theo kích thước và vẽ mối nối của nét mảnh bằng sáu cạnh (còn khoảng 15.300), và `BudgetTests` đo cả cảnh này. Phép đo mới đó thấy 121 lô vẽ trên 120 khi cửa hàng vệt mở trong sảnh: khung xem trước nay không còn vùng cắt riêng (mảnh vệt mờ dần trước viền), và lớp nút nghỉ hẳn khi một màn hình menu đã che nó (`GameUi.ShowHud`). Tên "Bong Bóng Xà Phòng" dài hơn chỗ trên thẻ 6 px, chỗ của tên đã nới. Ở tỉ lệ 4 : 3 tên của sảnh nằm ngoài mép trái bản đồ nên được ẩn. Bảy bài trượt còn lại là bài kiểm chưa theo luật mới: nút HOME chỉ có khi tạm dừng ở sảnh, nút nhảy chờ 0,4 giây sau màn hình chính, lưới giày không cho đọc lúc chạy.

**Bạn chạy sau khi xuất phát ở khu 2 và 3.** Bốn lỗi hiếm, chỉ lộ ra khi xuất phát thẳng ở khu 2 hoặc 3, đã sửa: bạn chạy nhanh trượt qua đầu mở của chỗ trú rồi đứng ép vào vách (90 trên 600 lần thử ở cấp 30, `CrewBrain.Hill.cs`); bạn rời chỗ trú hay chạy tới đỉnh dốc mà không tính hàng lốp sắp tới (cùng tệp); bạn trúng ủng rơi xuống ngay trước mắt Tavi rồi biến mất (`CrewRunner.cs`); bạn đã bị vượt lại vào từ phía trước khi Tavi quay camera (`CrewDirector.Road.cs`). Bài kiểm: `HeadStartTests.cs` (cả lượt chạy từ khu 2 và 3, bốn lượt từng sai được ghim lại theo số) và `CrewHillTests.cs` (từng bạn chạy ở chỗ trú và sau cú ủng). Đường trước mặt Tavi không trống tuyệt đối: đo 2.000 lượt mỗi khu, 12% số lượt có người ở trước anh ấy quá 0,5 giây tới hàng rào B (lâu nhất 1,0 giây), 7% sau đó (1,8 giây), trên dốc 9% có người đứng trước quá 0,5 giây (2,3 giây) và 4% có người chạy trước quá 3 giây (5,4 giây). Luật cũ cho số gần như vậy; bài kiểm giữ các giới hạn này.

**Bài kiểm mới của SR-20:** `MenuBuildTests`, `MenuLayoutTests` (EditMode); `MenuTests`, `MenuPictureTests` (PlayMode, bấm qua hệ thống chạm); `TrailTests`, `HeadStartTests`, `CrewHillTests` (chạy được ngoài Unity). Ảnh mọi màn hình ở hai cỡ điện thoại và hai ngôn ngữ, tám đôi giày, sáu vệt ở sảnh và ba khu: `artifacts/speed-runner-unity/u3/menus/`.

### 3.13 SR-21: cài đặt, hướng dẫn, trợ giúp, đường chữ và Overdrive bậc 1 (2026-12-27)

Người chơi mới được chỉ từng bước ngay trong lúc chơi; ai cần thì làm game dễ thở hơn mà giải thưởng không đổi; từ cấp 21 đổi được cấp lấy hệ số tia cao hơn. Theo `UI_DESIGN.md` mục 6.7, 6.10, 6.11, 7 và 8, `LEVEL_DESIGN.md` mục 6, bài kiểm T12 và V12.

| Phần | Ở đâu |
|---|---|
| Cài đặt ba thẻ Trò chơi, Thế giới, Trợ giúp; hai câu hỏi trước khi xóa tiến độ | `Scripts/UI/SettingsPanel.cs`, `SettingRow.cs` và các loại hàng, `ResetView.cs` |
| Cỡ chữ 100, 115, 130%; nút lớn; nút nhảy bên trái | `Scripts/UI/TextSteps.cs`, `HudLayout.cs`, `Scripts/Domain/ThumbControls.cs`, `Scripts/Gameplay/GameInput.cs` |
| Sáu lời chỉ dẫn, mỗi lời hết khi người chơi đã làm được | `Scripts/UI/CoachGuide.cs`, `CoachMarks.cs`, `CoachSlots.cs`, `Scripts/Domain/Deeds.cs` |
| Thanh an toàn: một lần quay lại miễn phí mỗi lượt | `Scripts/Domain/RunRules.cs`, `ArrivalTimeline.cs`, `Scripts/UI/SafetyChip.cs` |
| Nguy hiểm chậm lại 20% | `Scripts/Domain/DangerClock.cs`, `KlonkClock.cs`, `TyreClock.cs`, `CrewBrain.Hill.cs`, `CrewBrain.Yard.cs` |
| Dấu báo nguy hiểm đậm hơn; hình cho tiếng cảnh báo | `Scripts/Floor/WarnTab.cs`, `TyreMarks.cs`, `Scripts/Gameplay/KlonkView.cs`; `Scripts/Domain/SoundCaption.cs`, `Scripts/UI/CaptionChip.cs` |
| Đường phím sáng dẫn tới việc nên làm tiếp | `Scripts/Keys/KeyPath.cs`, `PathGoal.cs`, `PathRun.cs`, `Scripts/Floor/PathLight.cs`, `Scripts/Domain/GuideRule.cs`, `Scripts/Gameplay/PathGuide.cs` |
| Overdrive: thẻ, hai lần xác nhận, cảnh đổi 2,4 giây, máy phát ở sảnh, khu nhà Station Row sáng đèn hổ phách | `Scripts/UI/OverdrivePanel.cs`, `OverdriveChange.cs`, `OverdriveStamp.cs`, `Scripts/Domain/DistrictLight.cs`, `Scripts/Gameplay/OverdriveSigns.cs` |
| Rung: tắt được, bước chân không bao giờ rung | `Scripts/Gameplay/Haptics.cs` |

**Quyết định Factory tự lấy** (chủ dự án chỉ duyệt thiết kế và chơi thử; mọi điểm đổi lại được):

1. Bỏ ba chỗ của thiết kế vì trái yêu cầu của chủ dự án (không chữ "AI", không nhãn trên đầu bạn chạy): câu về AI và mục giới thiệu bạn chạy trong thẻ Thế giới, công tắc tên bạn chạy, và lời chỉ dẫn số 6.
2. Phiên bản này chỉ có Overdrive bậc 1 (cấp 21). Các bậc sau ghi là sẽ có ở phiên bản sau.
3. Xóa tiến độ chỉ làm được ở màn hình chính, sau hai lần hỏi. Cài đặt giữ nguyên, tệp dự phòng cũng được viết mới.
4. Thanh trượt nhảy từng nấc: âm lượng 5%, tốc độ camera 10%. Khi bật nút lớn, hình nút tạm dừng giữ 124 điểm, vùng chạm vẫn 168. Chữ từ cỡ 60 trở lên không phóng thêm.
5. Sau lần quay lại miễn phí, Tavi điều khiển được sau 1,35 giây ở mét 2 của khu; Klonk bắt đầu lại từ ô A, lốp lăn tiếp. Phí, giải và thời gian của lượt giữ nguyên.
6. "Nguy hiểm chậm lại" chỉ đổi khi bắt đầu lượt hoặc khi bước vào khu kế tiếp, không bao giờ đổi giữa khu. Hệ quả: chạy thẳng thoát Klonk được từ cấp 15 thay vì 22.
7. Bước chạy trong vòng quay không tính cho lời chỉ dẫn về bước chân; mỗi lần xoay camera bằng ngón tay đều tính là đã biết kéo.
8. Đường phím sáng hiện ở lần vào sảnh thứ nhất và thứ hai; về sau chỉ khi đứng yên 6 giây; ở quảng trường thì cho tới lần cất thưởng đầu tiên.
9. Sau Overdrive hoặc xóa tiến độ, bạn chạy cũng bắt đầu lại theo cấp mới của Tavi, không ai reo mừng vì việc đó.
10. Mô hình máy phát không có ổ khóa mở. Khi bậc đã sẵn sàng thì ổ khóa biến mất và lõi chuyển màu hổ phách. Muốn thấy ổ khóa bật mở thì phải sửa mô hình.
11. Bạn chạy bị hất ra sau hàng rào sân nay rơi xuống tuyết bên cạnh. Đây là chỗ duy nhất khác SR-20 khi mọi trợ giúp đều tắt.

**Sau rà soát độc lập** (`Handoff/reports/30-review-settings-help-overdrive.json`, hai người rà soát, không có lỗi chặn): đã sửa một ngón tay nhấc chậm trả lời luôn câu hỏi thứ hai; "Nguy hiểm chậm lại" bật ở sảnh không có tác dụng trong lượt đó; lốp đứng im khi Tavi đang quay lại; cuộc gọi đến giữa lúc quay lại không làm game tạm dừng; chấm báo và câu thông báo sau khi xóa tiến độ.

**Lượt PlayMode đầu** (321 trên 330) có chín bài trượt với bốn nguyên nhân, tất cả nằm trong bài kiểm chứ không trong game: máy ảnh của bài chụp không được cất khi bài đó trượt, kéo theo năm bài khác; hai ảnh đem so chưa bỏ khung hình đầu; lời chỉ dẫn khởi động đồng hồ lưu sớm hơn tia đầu tiên.

**Lượt EditMode đầu** (1233 trên 1235) tìm ra lỗi có từ SR-20: tên, lợi ích và câu giải thích trong hai cửa hàng nằm thẳng trên tranh nền nên không chắc đủ tương phản, và chữ "x1,3" chạm viền huy hiệu. Ba dòng chữ nay có viền mực 4 điểm, huy hiệu của cửa hàng vệt to từ 150 lên 176, và chữ trong cả hai huy hiệu tự nhỏ lại khi dài. `MenuBuildTests.EveryTextStandsOut` nay xem lần lượt từng món.

**Các lượt sau** (chiều 2026-12-27; máy bị khởi động lại lúc 14:27 làm đứt lượt PlayMode thứ hai, bước được nhận lại lúc 15:53): PlayMode hai lượt 330 trên 333, EditMode 1233 trên 1235 rồi 1235 trên 1235. Một lỗi của game: số "+15" ở đôi giày thứ 7 còn sát viền huy hiệu, nay chữ nhỏ hơn một chút. Ba bài trượt còn lại do bài kiểm: bài tìm cửa sổ của khu Station Row thiếu quảng trường 2 trong danh sách và không đọc được các mô hình chỉ nằm trên bộ nhớ đồ họa; hai bài so ảnh "Hiện rõ nguy hiểm" so từng điểm ảnh, trong khi hai ảnh của cùng một khoảnh khắc đã lệch nhau ở vài điểm đơn lẻ (điểm 29 mục 7). Nay so màu trung bình của từng ô 12 × 12 điểm. Xem ảnh thì sửa thêm: khi không còn bậc Overdrive nào, thẻ từng đặt ổ khóa ngay cạnh "x1,3" như thể hệ số đang có bị khóa; nay là "x1,3", mũi tên, rồi ổ khóa ở chỗ của hệ số sau.

**Bài kiểm mới của SR-21:** `SettingsTests`, `TextSizeTests`, `TextStepsTests`, `CoachMarkTests`, `CoachGuideTests`, `CoachSlotTests`, `ChipTests`, `CaptionHoldTests`, `OverdrivePanelTests`, `OverdriveChangeTests` (EditMode); `ThumbSideTests`, `HelpOptionTests`, `FloorHelpTests`, `OverdriveSignsTests` và hai bài chụp trong `MenuPictureTests` (PlayMode); `CalmDangersTests`, `CalmRunTests`, `SafetyBarTests`, `DeedsTests`, `SoundCaptionTests`, `CrewAnewTests`, `ThumbTests`, `GuideRuleTests`, `DistrictLightTests`, `PathTests`, `PathRunTests`, `ClearDangerTests` (chạy được ngoài Unity). Ảnh ở hai cỡ điện thoại, hai ngôn ngữ, cỡ chữ 100 và 130%: `artifacts/speed-runner-unity/u3/menus/`.

### 3.14 SR-22: âm thanh và hai bản nhạc (2026-12-27)

Mỗi việc trong game nay có tiếng của nó, sảnh và đường chạy có nhạc riêng. Tất cả do `ArtSource/blender/sr_sounds.py` tính ra từ các con số trong tệp đó: không có bản thu, không có mẫu tải về, hai giai điệu viết riêng cho game này. Theo `GDD.md` mục 8, danh sách âm trong `ART_DIRECTION.md`, `SURFACE_AND_CREW.md` mục 4.8.

| Phần | Ở đâu |
|---|---|
| 31 tệp WAV: 27 tiếng ngắn (trong đó bước chân và tuyết mỗi loại bốn biến thể), 2 vòng lặp của máy, 2 bản nhạc 42,7 giây | `ArtSource/blender/sr_sounds.py`, `Assets/Game/Art/Audio/`, bản ghi trong `art-manifest.json` |
| Luật nhập và danh sách tiếng cho bộ âm thanh của kit | `Scripts/EditorArt/AudioRules.cs`, `Scripts/Editor/SoundLibrary.cs`, `Data/Art/SR_AudioCues.asset` |
| Tiếng nào kêu lúc nào | `Scripts/Gameplay/SoundBoard.cs`, `SessionEffects.cs`, `RunSession.cs` |
| Nhạc đổi theo chỗ, tiếng vòng quay và tiếng lốp gần nhất | `Scripts/Domain/MusicMix.cs`, `MachineMix.cs`, `Scripts/Gameplay/LoopPlayer.cs`, `LoopFollower.cs` |
| Hình của tiếng cảnh báo hiện đúng bằng độ dài của tiếng | `Scripts/Domain/SoundCaption.cs` |

Hai bản nhạc dài bằng nhau, cùng hợp âm ở cùng thời điểm và chạy song song, một bản im, nên đổi qua nhau ở đâu cũng khớp. Bước chân của Tavi là 3 bước mỗi giây, đúng nhịp nhạc chạy (180 nhịp mỗi phút). Tiếng bước cao dần theo vành của đồng hồ Speedo.

**`Contracts.cs` đổi một chỗ, có lý do:** thêm `IGameUi.Tapped`. `UI` không được tham chiếu `Gameplay`, mà tiếng bấm nút thuộc về `SoundBoard`, nên giao diện phải báo ra ngoài rằng có nút được bấm.

**Quyết định Factory tự lấy** (mọi điểm đổi lại được sau khi chủ dự án nghe):

1. Tệp nguồn WAV chiếm khoảng 16 MB, cao hơn mức 10 MB kế hoạch muốn cho phần hình và tiếng. Giữ vì là tệp nguồn; bản build dùng bản nén.
2. Tiếng ngắn đã kêu thì kêu nốt khi tạm dừng, dài nhất khoảng 2 đến 3 giây. Nhạc lùi xuống 40%, máy im.
3. Khi bật "Nguy hiểm chậm lại", tiếng cảnh báo cũng chậm và trầm hơn theo, để vẫn hết đúng lúc ủng chạm đất.
4. Mười hai tiếng cùng lúc thay vì tám của kit (`SR_KitTuning.asset`), để bước chân không đẩy mất tiếng cảnh báo.
5. Nhiều cấp lên trong một giây chỉ reo một lần. Nút nào có tiếng riêng (mua giày, Overdrive) thì không kèm tiếng bấm.
6. Bạn chạy nghe nhỏ hơn Tavi 12 dB, trong vòng 12 m, tối đa hai tiếng bước cùng lúc, và im khi có cảnh báo. Họ reo hoặc chào nhiều nhất 10 giây một lần, tiếng chào nhỏ hơn.
7. Kéo thanh âm lượng thì nghe ngay một tiếng bấm ở đúng độ lớn mới.

**Rà soát độc lập:** `Handoff/reports/31-review-sounds.json`, 15 điểm, không có lỗi chặn; đã sửa 13, hai điểm giữ và ghi ở trên (1 và 2).

**Lượt PlayMode đầu** (347 trên 348): bài trượt chờ Klonk nhảy tập hơn một lần, trong khi thiết kế chỉ cho một. Bài kiểm nay xem cú nhảy tập rồi cú nhắm vào Tavi. Loa tắt trong lúc chạy PlayMode; mọi tiếng vẫn được phát để kiểm.

**Trang nghe thử:** `artifacts/speed-runner-unity/u3/nghe-thu-am-thanh.html` của Factory, đủ 31 tiếng với đúng độ lớn trong game, bấm được nhiều tiếng chồng lên nhạc.

**Bài kiểm mới của SR-22:** `SoundTests` (PlayMode), `MusicMixTests`, `MachineMixTests` và `SoundCaptionTests` mở rộng (chạy được ngoài Unity). Bài kiểm chỉ chứng minh đúng tiếng, đúng lúc, đúng độ lớn; **hay hoặc dở, có mệt tai không thì phải người nghe**.

### 3.15 SR-40: phần nền cho chín khu (2026-12-27)

Con đường dài từ ba khu lên chín khu và tám quảng trường trong dữ liệu và luật chơi. **Game chơi được vẫn dừng ở cổng 4 như trước:** `plaza.json` `go.shutFrom` là 3. Mỗi việc sau xây xong một khu thì nâng số này lên một, đến 0 là hết đường tới quảng trường Crown. Mọi chỗ khác hỏi `CourseMap.LastZone`, không chỗ nào ghi cứng số khu nữa.

| Phần | Ở đâu |
|---|---|
| Danh sách khu, quảng trường và cách đếm chung | `Contracts.cs`: `AreaId` (19 nơi), `Road` |
| Sáu tệp khu mới: từng đoạn sàn, kiểu hàng phím, độ uốn, độ dốc thoải | `Data/Areas/zone4.json` đến `zone9.json`, giải thích ở `DevTools/formats.md` mục 1 |
| Đường chạy, tường, chỗ hở hai bên, lỗ trên sàn | `Scripts/Domain/CourseMap.cs` và các tệp `Part*.cs`, `RoadLine.cs` |
| Phím của sáu khu, mười nhóm phím | `Data/Keys/keys-zone4.json` đến `keys-zone9.json` (từ `sr_key_layout.py`), `Scripts/Keys/`, `Scripts/Floor/` |
| Sáu màu phím và ánh sáng khởi đầu của sáu khu | `Data/Art/sr-palette.json` |
| Năm bậc Overdrive, mỗi bậc thắp một quận | `Scripts/Domain/DistrictLight.cs`, `Scripts/Gameplay/OverdriveSigns.cs` |
| Tiến độ lưu chín khu | `ProgressData.zones`, `ProgressRules.Repair` |
| Số liệu của tám bạn chạy ở chín khu, chạy nối đuôi trên sàn hẹp | `Data/Crew/crew.json`, `Scripts/Domain/Crew*.cs` |

**`Contracts.cs` và `Data/Areas` đổi, có lý do:** hai chỗ này đóng băng; chủ dự án đã duyệt thiết kế khu 4 đến 9 và việc SR-40 yêu cầu mở rộng chúng. Năm tệp khu cũ không đổi.

**Quyết định Factory tự lấy** (đổi lại được sau khi chơi thử):

1. Khu 4, 5, 6 và 8 bằng phẳng; chỉ khu 7 và 9 lên dốc thoải, vì bản thiết kế chỉ ghi số cho hai khu đó. Dốc thoải không làm ai chậm lại; chỉ dốc thật (khu 3, nhịp 1 của khu 9) mới làm chậm.
2. Tiến độ lưu giữ nguyên phiên bản 1. Tệp của bản ba khu mở ra không mất gì, sáu khu sau bắt đầu từ trống.
3. Overdrive đủ năm bậc trong mã, nhưng một bậc chỉ được mời khi quận của nó đã tới được: ba khu có một bậc như bản hiện tại, bốn khu có hai, sáu khu có ba, tám khu có bốn, chín khu có đủ năm.
4. Quận 1 sáng dần từng nhà như trước; quận 2 đến 5 sáng cùng một lúc. Overdrive luôn được bấm ở sảnh, nơi sương che các quận xa, nên không ai thấy thứ tự của chúng.
5. Cảnh nạp sẵn cả mười một tệp khu; cổng đóng một mình quyết định đường dài tới đâu.
6. Cửa cổng rộng hơn sàn 6 m của khu 4, 7 và 8. Hai mét cuối của quảng trường có bệ chắn góc tròn hai bên, mặt trước nghiêng 20 độ, để người đi qua mép cổng trượt vào sàn chứ không rơi cạnh nó. Khu 5 và 6 (rộng 12 m) cũng có bệ này, để không ai lọt qua khe sau lan can cổng. Tường hai bên đoạn uốn đi theo đường tim trơn chứ không theo bậc của từng hàng phím, để người trượt dọc tường không bị khựng.
7. Chỗ hở hai bên tính theo từng đoạn: khu 4 có thành chắn ở cột 1, 2 và các ngăn nghỉ, từ cột 3 mới rơi được; khu 8 có thành ở hai đầu và chỗ nghỉ; khu 9 chỉ hở ở nhịp 4.
8. Ánh sáng của sáu khu mới là số khởi đầu, chỉnh khi dựng từng khu cạnh tranh thiết kế.
9. Trên sàn hẹp của khu 4 và 8 không bạn nào chạy ngang Tavi, dù bản thiết kế cho phép một bạn: tất cả chạy nối đuôi. Khu 9, khúc cong của đoạn rượt đuổi (m 405 đến 555) cũng tính là chỗ phải nối đuôi, dù sàn rộng 12 m.

**Bạn chạy ở khu 4 đến 9** (mới có đường, chưa có bẫy):

- `CrewFiles.cs` tìm các đoạn không ai nhường ai được; `CrewBrain.Lane.cs` là cách chạy và chờ ở đó; `CrewDirector.Lane.cs` quyết định ai được ở gần Tavi (nhiều nhất ba bạn trong 30 m). Luật bẫy của từng khu gắn vào `ThinkLane`.
- Số liệu của từng bạn cho chín khu nằm trong `crew.json`: `mistakes`, `slips`, `letOnePass`, `startsAfter`. Hai số cuối đã được đọc và kiểm nhưng chưa bẫy nào dùng.
- Ba khu cũ không đổi một bước nào: `CrewSameTests` giữ 13 kiểu ván, mỗi kiểu 30 lượt, thành một con số cho mỗi chế độ số thực. Các số này đã so với mã trước SR-40. Ai cố ý đổi cách chạy ở khu 1 đến 3 thì ghi số mới.
- Đo trên đường mở hết, 100 lượt mỗi kiểu, sáu khu, bốn kiểu chơi (`CrewLaneTests`): không ai rơi, không ai kẹt lại, không ai ở trong dải của Tavi lâu hơn 0,47 giây (giới hạn 0,5), chỗ gần mép hở nhất là 0,65 m (giới hạn 0,6).
- **Còn yếu, chỉnh khi dựng từng khu:** thời gian có bạn chạy trong hình là 58% ở khu 9 và 68 đến 72% ở vài kiểu chơi của khu 7 và 8; đích là 90%. Bài kiểm giữ mức sàn cho từng khu; việc sau nâng dần lên.
- **Bạn thứ tám:** khi bảy bạn đang hiện, bạn thứ tám ngoài hình bị giữ lại (luật cũ của khu 1 đến 3). Tavi đứng trên phím cất ở quảng trường 7 hoặc 8 thì bạn này có thể đứng trên sàn cho tới khi Tavi đi. Xử lý ở SR-44 và SR-45.
- Chỗ chờ sau cổng 4 (m 25 và 28,5) nằm trong cột quạt 2, chỗ chờ sau cổng 8 nằm dưới cặp gối đầu tiên: phải đặt lại cùng lúc với bẫy. Chưa có chòi tuyết nên chưa ai xuất hiện được phía trước Tavi ở sáu khu này (`CrewDirector.Road.cs`, nhánh `default` của chỗ chọn nơi xuất hiện trả về `false`).
- Chỗ khởi động sau cổng của khu 4 đến 9 là chỗ tạm. Cuối khu 9 các bạn đứng thành hàng bên lề cho tới khi có đất sau khu 9.

**Trước khi nâng `shutFrom` lên 4 (việc SR-41):**

- `RunRules.TickZone` chưa biết làm gì với người rơi khỏi sàn ở ngoài khu 1: Tavi sẽ rơi mãi. Khu 2 và 3 có tường hai bên nên không ai rơi được. Từ khu 4, rơi là hạ gục; phải viết phần này trước khi mở cổng.
- Bốn chỗ cố ý ghi cổng đóng đầu tiên là 3 và phải đổi theo mỗi lần mở khu: `DevTools/check_layout.py` ("first shut Go gate"), `AreaFileTests.NestedNumbersArrive`, `LongRoadTests.NothingLiesBehindTheShutGate`, `KeyLayoutTests.TheFloorEndsBehindTheThirdPlaza`.
- `SpeedCamera` coi riêng khu 3 là dốc; khu 7 và 9 cũng lên cao và sẽ cần như vậy.
- Đất tuyết hai bên dừng thành một mép hở nơi sàn treo trên mây (khu 4, 7, 8 và nhịp 4 của khu 9); lớp mây phải che mép đó.
- Khi mở đủ chín khu, lưới của sàn phím nặng khoảng 82 MB và dựng mất khoảng 2,6 giây trên máy này. Đo trên điện thoại rồi mới quyết có phải chỉ dựng các khu ở gần hay không.
- Khu 5, 6 và 9 rộng như sân khu 2 nhưng chưa được giảm chi tiết sớm như sân (`FloorPlan.LevelFor`). Đo cả khung hình khi dựng khu 5; nếu vượt giới hạn thì cho mọi khu rộng từ 12 m dùng mức của sân. Số "key triangles" do `LabCapture` in ra tính cả phần sau lưng, không dùng làm ngân sách.

**Rà soát độc lập:** hai phần, chín và tám điểm, đều đã trả lời: `Handoff/reports/32-review-foundation.json` (đường, sàn, dữ liệu, giao diện) và `33-review-crew.json` (bạn chạy). Điểm nặng nhất: bạn chạy đứng mãi trên sàn hẹp khi Tavi dừng ở quảng trường sau nó; đã sửa và có bài kiểm.

**Bài kiểm mới:** `OldRoadTests`, `LongRoadTests`, `LongRunTests`, `CrewSameTests`, `CrewLaneTests` (kèm `CrewLaneTrial`), `RoadSpaceTests`, `WholeRoadTests`, `PartDeckTests`, thêm trường hợp trong `RulesTests`, `KeyLayoutTests`, `ContrastTests`, `CrewHillTests`. `Audit` nay kiểm cảnh có đủ mười một tệp khu và mười một tệp phím.

**Ảnh:** `LabCapture.GateA` chụp đủ mười sàn (`artifacts/speed-runner-unity/gate-a/player-*.png`, `picture-*.png`); người chạy trong `FloorLab` nay đi theo đường cong. Màu phím và chữ khớp tranh `concepts/35-keys-all-zones.jpg`. Bầu trời, mây và đồ vật của sáu khu chưa làm.

### 3.16 SR-41: khu 4 Gust Alley (2026-12-28)

Người chơi đi được qua cổng 4, chạy khu 4 và cất Medal ở quảng trường 4; đường dừng ở cổng 5 (`go.shutFrom` là 4).

| Phần | Ở đâu |
|---|---|
| Số liệu gió và chòi tuyết | `Data/Areas/zone4.json` (`wind`, `huts`), giải thích ở `DevTools/formats.md` mục 1 |
| Đồng hồ gió, sức đẩy, luật rơi khỏi sàn | `Scripts/Domain/WindClock.cs`, `WindLean.cs`, `RunRules.cs`, `KnockOutTimeline.cs` |
| Bạn chạy: chờ gió, lái ngược gió, ra từ chòi, ngã | `Scripts/Domain/CrewBrain.Wind.cs`, `CrewDirector*.cs`, `Data/Crew/crew.json` |
| Khung chung cho bẫy của khu 4 trở đi | `Scripts/Gameplay/ZoneView.cs`, `LampFaces.cs`; khu 4 dùng `WindView.cs` |
| Cảnh khu 4 | `Scripts/Editor/AlleyPlan.cs` (chỗ đứng của mọi đồ vật), `WindMeshes.cs`, `SlopeShade.cs`, `WorldScenery.cs`, `WorldColliders.cs` |
| Shader mới | `SRWind` (cánh quạt, dải cờ), `SRGust` (dải gió, hạt tuyết), `SRLamp` (mặt đèn), `SRSky` (bầu trời) |
| Sườn núi, biển mây, thị trấn | `Scripts/Floor/GroundMeshBuilder.cs`, `ArtSource/blender/sr_backdrop_layout.py`, `Data/Art/backdrop.json` |
| Hai tiếng mới | `fan_spin`, `wind_gust` trong `ArtSource/blender/sr_sounds.py` |
| 12 mô hình khu 4 | `ArtSource/blender/sr_alley_props.py`: thành thấp (hai kiểu tuyết), thanh sọc, trụ cầu, quạt và cánh quạt, đèn, cột cờ và dải cờ, chòi tuyết và ban công, bảng cổng 5; bản ghi còn là "candidate" |
| 7 bản đơn giản cho phía xa | cùng tệp nguồn, tên có đuôi `-far`: thành thấp, thanh sọc, trụ cầu, quạt, đèn, cột cờ, chòi tuyết; 8 đến 84 tam giác mỗi món |
| Ba ký hiệu trên đèn (✓, đồng hồ cát, ✕) | ô 61 đến 63 của bảng chữ, `ArtSource/blender/sr_legend_atlas.py`; bảng chữ nay đã đầy, 61 ô cũ giữ nguyên từng điểm ảnh |
| Ảnh thẻ khu 4 ở bản đồ | `ui-zone-4.jpg`, cắt từ tranh 28 bằng `ArtSource/blender/sr_ui_pictures.py` |

**Blender (2026-12-28):** chủ dự án cho phép Claude tự viết script và chạy Blender trên máy này để làm đồ vật khu 4 đến 9 (sáng 2026-12-28, nguyên văn: "tự đông cho phép tất cả các quyền"). Không tải, không mua, không dùng dịch vụ tạo hình trả phí.

**`Contracts.cs` và `Data/Areas` đổi, có lý do:** thiết kế khu 4 đã duyệt cần gió, chòi tuyết và kiểu thua "rơi khỏi sàn", ba thứ bản cũ không có chỗ ghi. Đổi: `HitCause.Fall`, `AreaData.wind`, `AreaData.huts`, `WindData`, `HutData`, `DangerView.Wind`; `zone4.json` thêm `wind`, `huts` và màu trời `#4FA3E0` (màu cũ `#98ECE3` lấy từ LEVEL_DESIGN.md, trước khi có tranh 28); `plaza.json` nâng `go.shutFrom` lên 4.

**Quyết định Factory tự lấy** (đổi lại được sau khi chơi thử):

1. Đồng hồ gió bắt đầu bằng một cơn thổi đủ dài đúng lúc Tavi qua cổng.
2. Mũi tên trắng nằm ở hàng phím đầu và cuối mỗi cột quạt, chỉ hướng gió đẩy; các phím khác giữ chữ.
3. Bầu trời khu 4 chuyển từ cam sang xanh ngay trên đường chân trời như tranh 28. Mỗi khu nay có số riêng cho việc này (`skyReach`); khu 1 đến 3 giữ nguyên hình cũ.
4. Bóng dài của cầu và quạt trên sườn tuyết được vẽ sẵn lúc dựng cảnh, vì nó nằm quá xa bóng tính theo thời gian thực.
5. Sườn tuyết và mây cạnh khu 4 có màu ấm riêng (`snowGolden`, `cloudGolden`). Ánh sáng chung vẫn phải giữ đúng màu phím chủ dự án đã chọn, nên không dùng ánh sáng để nhuộm được.
6. Khi gió đẩy Tavi, máy quay giữ nguyên hướng (`CameraCues.CarriedAside`). Trước đó nó xoay theo chân tới gần 30 độ trong mỗi cơn gió, và cần điều khiển đổi nghĩa giữa chừng.
7. Hai quạt của mỗi cột đứng ở mét 2,4 và 5 của cột, sát nhau hơn tranh 28, để bóng của cột quạt không bao giờ phủ lên hàng phím có mũi tên.
8. Cửa chòi tuyết chỉ là lối ra của bạn chạy. Tavi chạy vào đó thì đứng lại ở mép sàn như ở thành thấp.
9. Quạt, đèn, dải cờ và chòi không chặn máy quay (lý do ở `DevTools/world-wiring.md` mục 6).
10. "Clear dangers" làm dải gió đậm hơn, mặt đèn sáng hơn và vòng quanh đèn dày hơn. Thanh sọc ở mép sàn không đổi.
11. Đổi "Calm dangers" giữa đường: chỉ các bẫy ở phía trước đổi nhịp. Bẫy ở phía sau giữ nhịp cũ và chạy tiếp (lỗi cũ: bánh lốp khu 3 đứng im sau khi qua cổng 4).
12. Từ dốc khu 3 nhìn thấy cả khu 4, nên hình ở dốc và ở sảnh từng vượt mức 120 lô vẽ. Cánh quạt, mặt đèn, bóng trên sườn tuyết và huy chương trên phím Bank chỉ vẽ trong vòng 100 m (`SceneryBatches.ShowWithin`). Vật đổ bóng của mọi khu chỉ vẽ trong vòng 70 m (`ShadesAway`): bản đồ bóng dừng ở 40 m và bóng dài nhất là 23 m, nên hình không đổi. Hai cổng vòm của mỗi quảng trường là một lưới. Mặt tuyết cắt thành mảnh dài 84 m thay cho 60 m (`GroundMeshBuilder.PieceLength`).
13. Máy quay được nhìn xuống tới 33 độ (trước là 28), để chân Tavi còn trong khung khi gió đẩy anh rơi khỏi cầu.
14. Từ 40 m trở ra, đồ vật khu 4 hiện bằng bản đơn giản (tệp có đuôi `-far`, cùng dáng và màu, không có chi tiết nhỏ), như lan can và cây thông. Không có chúng, hình nhìn từ dốc khu 3 vượt mức 120.000 tam giác. `PropList.FarOf` cho tên bản đơn giản, `SceneryBatches.Merge` ghép chúng; các khu sau dùng lại cách này. Dải cờ còn 7 đoạn (trước là 11), cánh quạt và dải cờ là hai lưới, mỗi nửa khu một lưới.
15. Khối ẩn tạo bóng của thành thấp, quạt và chòi nằm gọn trong mô hình; khối nào lòi ra sẽ vẽ đốm xám lên chính mô hình đó.

**Bạn chạy ở khu 4, đo bằng luật ngoài Unity** (1.000 lượt vào thẳng khu 4 ở cấp 5 đến 52; trong ngoặc: 377 lượt đi từ sảnh đến được khu 4):

| | Đo được | Mục tiêu |
|---|---|---|
| Có ít nhất một bạn trong khung hình | 91,6% (90,0%) | 90% |
| **Lượt có hơn 5 giây không thấy ai** | **44 (65), dài nhất 8,4 giây (19,4 giây)** | **0** |
| Nhiều nhất trong 30 m quanh Tavi | 3 (3) | 3 |
| Số lượt có người chắn đường Tavi quá 0,5 giây | trong ngõ gió 0 (0); ở quảng trường 4: 2 (1), dài nhất 0,87 giây (1,23 giây) | 0 |
| Cú ngã Tavi nhìn thấy | 352 trên 375 (73 trên 74) | mọi cú |

- **Chưa đạt thiết kế:** bảng nghiệm thu của thiết kế ghi "không bao giờ quá 5 giây không thấy ai". Khu 4 không giữ được. Nguyên nhân: Tavi vượt cả hai người chạy trước, và người vừa bị vượt chỉ được ra lại từ chòi sau 10 giây cộng quãng đường của họ. Bỏ luật đó thì người vừa bị vượt sẽ hiện ra trước mặt Tavi, nên Factory giữ luật và để số đo ở đây. Xem lại ở SR-47 khi đủ chín khu.
- Trong bài thử riêng, khi Tavi cố tình lượn khắp mặt cầu hoặc quay đầu, có tới 23% lượt vượt 0,5 giây, dài nhất 1,08 giây: bạn chạy 7,7 m/s không kịp tránh ngang khi gió thổi 5 m/s. Giới hạn của bài thử này ở khu 4 vì thế rộng hơn ba khu đầu (1,2 giây, 30% số lượt); khu 5 đến 9 giữ giới hạn cũ.
- **Bạn chạy ngã ít hơn bảng của thiết kế**, khoảng một nửa. Lý do: luật chung cho cả game là khoảng 40% ván không ai mắc lỗi, và một cú ngã chỉ diễn ra khi Tavi nhìn thấy. Quyết định Factory tự lấy: giữ luật chung. Muốn đông cú ngã hơn thì rút nhiều thẻ hơn ở cổng 4 (`CrewDeck.DrawAtGate`).

**Rà soát độc lập:** ba phần, mười một, sáu và năm điểm, đều đã trả lời: `Handoff/reports/34-review-alley.json` (gió, rơi, cảnh, shader), `35-review-alley-crew.json` (bạn chạy) và `36-review-alley-art.json` (mô hình). Hai điểm nặng nhất đã sửa: "Calm dangers" bật giữa đường làm bạn chạy ở phía sau tính sai nhịp của bẫy; mô hình thật làm hình nhìn từ dốc khu 3 vượt mức tam giác (điểm 14 ở trên).

**Còn lại, làm sau khi việc này được nhận:** sáu lưới cũ `SR_Batch_plaza3-l18`, `-l18-far`, `-l19`, `-r18`, `-r18-far`, `-r19` trong `Prefabs/Areas/Batches` không còn ai dùng. Không xóa được trong lúc việc đang chạy, vì xóa một tệp sẽ dừng việc.

### 3.17 SR-42: khu 5 Press Hall (2026-12-28)

Người chơi đi được qua cổng 5, chạy qua sáu cặp máy ép và cất Medal ở quảng trường 5; đường dừng ở cổng 6 (`go.shutFrom` là 5).

| Phần | Ở đâu |
|---|---|
| Nhịp máy ép | `Data/Areas/zone5.json` (`press`), giải thích ở `DevTools/formats.md` mục 1 |
| Đồng hồ, cửa cuốn, phím đỏ, ai bị ép | `Scripts/Domain/PressClock.cs`, `PressWay.cs`, `RunRules.cs`, `KnockOutTimeline.cs` |
| Bạn chạy: xếp hàng trước cửa cuốn, chờ ở chỗ nghỉ, lỗi, ngã sang bên | `Scripts/Domain/CrewBrain.Press.cs`, `CrewDirector.Press.cs`, `CrewCover.cs`, `CrewRunner.cs` |
| Hình: máy ép, vạch báo, cửa cuốn, đèn nhịp | `Scripts/Gameplay/PressView.cs`, `LampFaces.cs` |
| Cảnh khu 5 | `Scripts/Editor/PressPlan.cs` (chỗ đứng của mọi đồ vật), `PressMeshes.cs`, `MeshSheet.cs`, `WorldScenery.cs`, `WorldColliders.cs` |
| Shader | mới: `SRPress` (12 đầu máy và 12 cặp pít-tông trong một lần vẽ); đổi: `SRLamp` (mỗi đèn một trạng thái), `SRUrp.hlsl` (nắng chỉ vào qua giếng trời) |
| Mô hình khu 5 | `ArtSource/blender/sr_press_props.py` (tường, sườn, giếng trời, bánh răng, ống, cửa sổ tròn, máy ép, cửa cuốn, mặt ngoài nhà máy), `sr_course_props.py` (bảng cổng 6); bản ghi còn là "candidate" |
| Ba tiếng mới | `press_shake`, `press_land`, `press_lift` trong `ArtSource/blender/sr_sounds.py` |
| Người chơi tự động | `Scripts/Playtest/PressPilot.cs` |
| Ảnh thẻ khu 5 ở bản đồ | `ui-zone-5.jpg`, cắt từ tranh 29 |

**`Contracts.cs` và `Data/Areas` đổi, có lý do:** thiết kế khu 5 đã duyệt cần nhịp máy ép và kiểu thua "bị ép", hai thứ bản cũ không có chỗ ghi. Đổi: `HitCause.Press`, `AreaData.press`, `PressData`, `PressStep`, `PressPhase`, `DangerView.Presses` và `PressTime`; `zone5.json` thêm `press`; `plaza.json` nâng `go.shutFrom` lên 5.

**Quyết định Factory tự lấy** (đổi lại được sau khi chơi thử):

1. Đồng hồ máy ép chạy từ lúc Tavi qua vạch cổng đi tiếp. Cửa cuốn mở sau đúng một nhịp đầy đủ, nên ai cũng nhìn thấy một lần máy rơi trước khi vào.
2. Phím dưới cả cặp máy chuyển đỏ từ lúc máy rung cho đến lúc máy nhấc lên.
3. Đầu máy chỉ chạm người khi thấp hơn 1,9 m. Nó rơi từ 5,2 m trong 0,2 giây, nên người chạy còn khoảng 0,1 giây sau khi máy bắt đầu rơi.
4. Đầu máy nằm giữa máy quay và Tavi thì mờ đi khi hạ xuống, như Klonk ở khu 2. Đầu máy còn có thể rơi trúng Tavi thì luôn đặc.
5. Người bị ép văng sang bức tường gần hơn, không văng ra sau, để không nằm dưới máy.
6. Dùng Safety bar trước cửa cuốn, hoặc quay lại chơi tiếp miễn phí: nhịp bắt đầu lại từ đầu và cửa cuốn đóng lại.
7. "Calm dangers" bật giữa đường có hiệu lực ở khu 5 từ lúc qua cổng, không phải ở vạch đầu khu, vì nhịp đã chạy trước đó.
8. Trong nhà máy, nắng tắt dưới trần kín và sáng đủ dưới giếng trời. Shader tự tính, không vẽ bóng, nên không tốn lần vẽ nào.
9. Không có ảnh nào nhìn thấy trần từ dưới đường chạy ngoài các giếng trời, nên trần chỉ có khung.

**Bạn chạy ở khu 5, đo bằng luật ngoài Unity** (trong ngoặc: các lượt đi từ sảnh đến được khu 5):

| | Đo được | Mục tiêu |
|---|---|---|
| Có ít nhất một bạn trong khung hình | 97,6% (94,6%) | 90% |
| Lâu nhất không thấy ai | 3,0 giây (**9,2 giây**, 2 trên 377 lượt quá 5 giây) | 5 giây |
| Lâu nhất có người chắn đường Tavi | **0,63 giây**, 1 trên 1.000 lượt quá mức (**1,00 giây**, 6 trên 377 lượt) | 0,5 giây |

- Cấp 16 qua khu trong 17,9 giây không phải đợi ở cặp nào. Cấp 9 qua trong 33,3 giây và phải đợi ở từng chỗ nghỉ; mỗi lần chạy qua chỉ dư 0,06 giây.
- Bạn chạy còn dưới cấp 9 thì tập lên cấp 9 trước cửa cuốn, lúc Tavi không nhìn thấy hoặc khi khởi động tại chỗ. Ai vẫn chưa đủ lúc phải chọn thì cất Medal ở quảng trường 4. `CrewWatch` cho phép đúng một kiểu lên cấp không qua bước chân này: ở quảng trường trước cửa cuốn, đúng cấp khu sau cần, ngoài tầm mắt Tavi.
- **Chưa đạt thiết kế, xem lại ở SR-47 khi đủ chín khu, cùng với số của khu 4:**
  - Các số in đậm trong bảng. Hai lượt vắng lâu là khi Tavi vượt cả bảy bạn ở khu 4, không còn ai dự bị để đón phía trước. Khi Tavi chạy sát tường thì có lúc 1,07 giây có người ở trước anh, vì cạnh tường không còn chỗ tránh.
  - Ở bài thử riêng với cấp đề nghị, phần thời gian có bạn trong hình là 87,6%.
  - Thiết kế muốn thấy hai bạn trong vòng một giây quanh cổng. Đi thẳng vào khu 5 thì luôn đạt. Chạy bộ từ khu 4 sang mà không dừng ở quảng trường thì 30 trên 48 lượt thấy hai bạn, 3 lượt không thấy ai.
  - Thiết kế ghi bạn chạy không bao giờ ở dưới đầu máy khi còn 0,9 giây là máy rơi. Không giữ được: cấp 9 chỉ dư 0,06 giây. Bài kiểm chỉ đòi ai chạy ra thì ra trước khi máy chạm sàn.

**Sửa một lỗi cũ (`CourseMap.cs`):** khi Tavi chạm góc tường, thứ tự các bức tường phụ thuộc vào số khu trong bản dựng, làm vị trí lệch khoảng 1 cm. Nay thứ tự cố định. Chín mã so sánh trong `CrewSameTests` và mười mã trong `OldRoadTests` mang theo độ lệch đó nên đã ghi lại; mã của khu 4 không đổi. Đã đo trên đường khu 1 đến 3: 24 trên 672 đường chạy thử có lệch, tất cả ở góc cột cổng; lúc vừa chạm góc lệch nhiều nhất 2 cm, trừ một đường bắt đầu ngay trong lòng cột. Bài kiểm mới `NothingChangesBeforeTheHall` chạy cùng một lượt với và không có khu 5, hai bên trùng nhau từng bước.

**Sửa lỗi cũ thứ hai (`RunSession.cs`):** sau khoảng nửa giờ chơi liền, đồng hồ của Unity kiểu số thực ngắn mất độ chính xác, làm Tavi và máy quay lệch tới 4 mm mỗi khung hình. Bài `WhatIsSeenMovesWithTheClock` bắt được lỗi này khi lượt kiểm dài hơn 30 phút. Nay phần hình dùng đồng hồ kiểu số thực dài.

**Rà soát độc lập:** hai phần, mỗi phần mười điểm, đều đã trả lời: `Handoff/reports/37-review-press.json` (luật, bạn chạy, bài kiểm) và `38-review-press-art.json` (mô hình, shader, cảnh, tiếng). Nặng nhất: bạn chạy cấp 8 đứng mãi trước cửa cuốn; đèn nhịp bị sườn tường che một nửa; cột nắng quay lưng về người chơi; vòng máy ép đầu tiên trước cửa cuốn không có tiếng. Cả bốn đã sửa.

**Lỗi còn lại lúc nộp, biết trước khi nộp nhưng để SR-43 sửa:** ba tiếng của máy ép thiếu một phần âm. `sr_sounds.py` đưa số mẫu vào chỗ cần số giây, nên 10 trên 12 tiếng gõ của `press_shake`, 3 trên 4 nốt của `press_land` và cả hai nốt đi lên của `press_lift` không vào tệp. Máy ép vẫn có tiếng, chỉ mỏng hơn dự định. Sửa ở đầu SR-43 (mục 3.18).

### 3.18 SR-43: khu 6 Belt Town (2026-12-28)

Người chơi đi được qua cổng 6, chạy trên bốn khối băng chuyền phím và cất Medal ở quảng trường 6; đường dừng ở cổng 7 (`go.shutFrom` là 6).

| Phần | Ở đâu |
|---|---|
| Nhịp băng chuyền, bốn khối, ba làn | `Data/Areas/zone6.json` (`belts`), giải thích ở `DevTools/formats.md` mục 1 |
| Đồng hồ băng chuyền, đường, con lăn, ai bị hất | `Scripts/Domain/BeltClock.cs`, `BeltRoad.cs`, `DangerClock.cs` (`Ride`, `BeginsAnew`), `RunRules.cs`, `RunnerMotion.cs` |
| Bạn chạy: chọn làn, đọc đèn, nhảy con lăn, chui lên từ nắp | `Scripts/Domain/CrewBrain.Belts.cs`, `CrewDirector.Belts.cs`, `CrewRunner.cs`, `CrewCover.cs` |
| Phím chạy theo băng | `Scripts/Keys/KeyBelts.cs`, `KeyMap.cs`, `Scripts/Floor/KeyFloor.cs` (`Carry`, `Travels`), `KeyMeshBuilder.cs`, `SnowKick.cs`; `SRKeyCap` có thêm từ khóa `_MOVES`, chỉ bật ở khu có phím rời chỗ |
| Hình: con lăn, khung đèn, vạch nối, tấm lược | `Scripts/Gameplay/BeltView.cs`, `LampFaces.cs`; `SRLamp` thêm hai dấu |
| Cảnh khu 6 | `Scripts/Editor/BeltPlan.cs` (chỗ đứng của mọi đồ vật), `BeltMeshes.cs`, `WorldScenery.cs`, `WorldColliders.cs` |
| Mô hình khu 6 | `ArtSource/blender/sr_belt_props.py`; bản ghi còn là "candidate" |
| Tiếng | `belt_tick`, `belt_roller`, tiếng băng chạy; sửa ba tiếng máy ép của khu 5 |
| Người chơi tự động | `Scripts/Playtest/BeltPilot.cs` |
| Ảnh thẻ khu 6 ở bản đồ | `ui-zone-6.jpg`, cắt từ tranh 30 |

**`Contracts.cs` và `Data/Areas` đổi, có lý do:** thiết kế khu 6 đã duyệt cần băng chuyền và kiểu thua "bị con lăn hất", hai thứ bản cũ không có chỗ ghi. Đổi: `HitCause.Roller`, `AreaData.belts`, `BeltData`, `BeltBlockData`, `BeltPhase`, `DangerView.BeltTime`, `IKeyFloor.Carry`; `zone6.json` thêm `belts` và ba `crew.entryM`; `plaza.json` nâng `go.shutFrom` lên 6.

**Quyết định Factory tự lấy** (đổi lại được sau khi chơi thử):

1. Đồng hồ băng chuyền chạy từ lúc Tavi đứng lên băng đầu tiên. Băng vẫn chạy trước đó, chỉ chưa đổi làn.
2. Tốc độ của Tavi trên đồng hồ không đổi khi băng chở anh; đường đi được cộng thêm hay trừ đi tốc độ của băng.
3. Con lăn chạm người trong 0,7 m quanh giữa khe và thấp hơn 0,45 m. Một cú nhảy ngắn là qua, ở mọi cấp từ 12 đến 52.
4. Người bị con lăn hất văng ngược về phía sau, qua mép khối băng.
5. Dùng Safety bar, hoặc quay lại chơi tiếp miễn phí: băng chuyền bắt đầu lại từ đầu.
6. Mỗi khối có hai khung đèn, một ở trước khe và một ở giữa khối, như tranh 30 (văn bản ghi một).
7. Ba nắp hầm ở ba chỗ nghỉ (m 60,4; 116,4; 172,4) để bạn chạy mới chui lên. Văn bản ghi ở giữa khối, nhưng ở đó băng kín từ tường này sang tường kia.
8. Dấu chân đi theo phím trên băng. Mọi hàng phím của một khối có cùng hình tuyết, để băng chạy qua không bị giật.
9. Khe của con lăn là một rãnh tối, không có tuyết. Phím của băng có lợi mang mũi tên đôi màu ngọc, các băng khác mang mũi tên đơn màu trắng chỉ về phía sau.

**Lỗi cũ của khu 5 đã sửa ở việc này:** ba tiếng máy ép thiếu phần lớn các nốt, vì chỗ đặt nốt nhận số mẫu trong khi hàm cần số giây (`press_shake` mất 10 trên 12 tiếng gõ, `press_land` mất 3 trên 4 nốt, `press_lift` mất cả hai nốt đi lên). Từ nay bộ tạo tiếng tự dừng và báo lỗi khi một nốt bắt đầu sau lúc tiếng đã hết.

**Hai lỗi chỉ lộ ra khi chạy trong Unity, đã sửa:**

- `JsonUtility` tạo một khối rỗng cho mối nguy mà tệp không ghi. Khu 6 vì thế có một khối "máy ép" rỗng, và bạn chạy sẽ nghĩ theo luật máy ép thay vì luật băng chuyền. `AreaFiles.LeaveOutEmpty` bỏ các khối rỗng; ai thêm một khối mới vào `AreaData` phải thêm một dòng ở đó. Bài kiểm: `RoadDataTests.ADangerThatIsNotNamedIsNotThere`.
- Lan can khu 6 được dựng ở độ cao 0 nên chìm dưới đất, vì khu nằm trên dốc của khu 3. Bài kiểm: `BeltWorldTests.TheRailsStandOnTheRoad`, xét lan can của mọi khu và mọi quảng trường.

**Bạn chạy ở khu 6, đo bằng luật ngoài Unity trên bản cuối, 1.000 lượt ở cả hai kiểu số, ghi số xấu hơn** (trong ngoặc: 58 lượt đi từ sảnh đến được khu 6):

| | Đo được | Mục tiêu |
|---|---|---|
| Có ít nhất một bạn trong khung hình | 96% (**82,3%**) | 90% |
| Lâu nhất không thấy ai | **5,9 giây**, 1 trên 1.000 lượt quá 5 giây (**10,9 giây**, 3 trên 58 lượt) | 5 giây |
| Lâu nhất có người chắn đường Tavi | **1,40 giây**, 42 trên 1.000 lượt quá mức (**1,35 giây**, 3 trên 58 lượt) | 0,5 giây |

**Ba lỗi hiếm chỉ lộ ra ở 1.000 lượt, đã sửa trước khi nộp** (`CrewBrain.Belts.cs`, `CrewBrain.Walk.cs`; hai lỗi sau chỉ sửa từ khu 6 trở đi, khu 1 đến 5 giữ nguyên từng bước):

- Một bạn chạy bước sang bên ngay sát con lăn khi chưa đủ nhanh hơn băng, nên bị hất. Nay chạy đủ nhanh rồi mới sang bên.
- Một bạn đang tránh đường cho Tavi thì quay lại, cắt ngang ngay trước mặt anh. Nay chỉ quay lại khi sang bên kia rõ ràng nhanh hơn.
- Ở quảng trường 6, một bạn chạy tới chạy lui mãi vì chỗ đứng của mình bị chặn. Nay sau 6 giây thì nhận chỗ gần nhất đến được.
- Còn lại, chưa sửa: chạy thêm 3.600 lượt đứng ở quảng trường 6 thì hai lượt có người ở trong đường của Tavi 0,77 và 0,85 giây, cách anh 15 m.

- Cấp 22 đi đúng làn 2, 1, 2, 3 qua khu trong khoảng 12,6 giây; rời ba khối sau lúc đèn còn 0,63, 0,47 và 0,28 giây. Mọi cấp từ 12 đến 52 đều qua được, kể cả khi bật "nguy hiểm chậm".
- Bạn chạy tính đường trước 1,5 giây, đèn chỉ báo trước 0,8 giây. Để nguyên: thứ tự đổi làn cố định, người chơi thấy hai lần cũng biết.
- **Chưa đạt thiết kế, xem lại ở SR-47 cùng khu 4 và khu 5:**
  - Các số in đậm trong bảng. Sau chỗ nghỉ cuối (m 172) không còn nắp hầm, nên cuối khu có lúc vắng.
  - Tavi không chạm con lăn nào ở bài chạy thử riêng thì chỉ 70 đến 77% thời gian có bạn trong hình.
  - Khu 5, đi từ sảnh: số lượt vắng quá 5 giây tăng từ 2 lên 9 trên 377, vì cổng quảng trường 5 đã mở và bạn chạy đi tiếp thay vì đứng lại.

**Khác tranh 30:** nhà có mái hiên sọc thay cho dây cờ, đèn đường là cụm đèn sân vận động như các khu trước, cửa sổ sáng đều chứ không chói như trong tranh.

**Rà soát độc lập, phần hình:** `Handoff/reports/39-review-belts-art.json`, năm lỗi nặng và tám lỗi nhẹ, đều đã trả lời. Nặng nhất: vòng tuyết quanh phím giật theo từng hàng, khu 6 thiếu lan can, hai mép khe quay ngược, tuyết xuyên qua các tấm kim loại.

**Rà soát độc lập, phần luật:** `Handoff/reports/40-review-belts-rules.json`, hai lỗi nặng và tám lỗi nhẹ, đều đã trả lời. Nặng: một sửa đổi của bạn chạy chưa được chép vào game (nay đã có, kèm bài kiểm `CrewHallTests.NobodyWaitsRightBeforeARoller`), và cuối khu vắng người (để SR-47, xem trên). Lỗi nhẹ đáng kể: con lăn không có tiếng riêng, nay có `sfx-belt-roller`.

### 3.19 SR-44: khu 7 Fade Bridge (2026-12-28)

Người chơi đi được qua cổng 7, chạy trên cây cầu có phím rơi sau lưng và cất Medal ở quảng trường 7; đường dừng ở cổng 8 (`go.shutFrom` là 7).

| Phần | Ở đâu |
|---|---|
| Hai đoạn phím rơi, đảo ở giữa, đường uốn và ba lỗ hổng | `Data/Areas/zone7.json` (`fade`, `parts`, `huts`), giải thích ở `DevTools/formats.md` mục 1; `check_layout.py` kiểm hai đoạn rơi trùng với phần cầu không lan can |
| Đồng hồ phím rơi: hàng nào rơi lúc nào, lúc nào trở lại | `Scripts/Domain/FadeClock.cs`, `PartDeck.cs`, `CourseMap.cs`, `RunRules.cs` (xuất phát và hồi sinh ở trong cổng) |
| Bạn chạy trên cầu: ba người xuất phát trước, người bám gót, ai rơi, ngồi nghỉ trên đảo, xếp hàng lại sau hồi sinh | `Scripts/Domain/CrewBrain.Fade.cs`, `CrewDirector.Fade.cs`, `CrewDeck.cs` |
| Tư thế ngồi nghỉ | `CrewView.Sits`, `Scripts/Gameplay/RunnerPoses.cs`, `RunnerAnimator.cs`, clip `sit-snow` |
| Phím rung, rơi, lật và trở lại | `Scripts/Floor/KeyFloor.cs`, `KeyTray.cs`, `Scripts/Keys/KeyStatePacker.cs`, `SRKeyCap` |
| Dải phím mẫu rơi lặp lại bên cạnh đầu cầu | `Scripts/Floor/FadeStrip.cs` |
| Hình và tiếng | `Scripts/Gameplay/FadeView.cs`; tiếng `fade_crackle`, `fade_tick` |
| Vách đá, mây dưới cầu, trăng | `Scripts/Floor/GroundMeshBuilder.cs`, `sr_backdrop_layout.py`, `SRSky` |
| Người chơi tự động | `Scripts/Playtest/RunBot.cs`: vào khu nào mà cấp còn dưới mức sàn của khu đó thì được nâng lên cấp khuyên dùng, vì nó chỉ chơi một lượt qua mọi khu |
| Ảnh thẻ khu 7 ở bản đồ | `ui-zone-7.jpg`, cắt từ tranh 31 |

**`Contracts.cs` và `Data/Areas` đổi, có lý do:** thiết kế khu 7 đã duyệt cần đường rơi sau lưng người chơi, thứ bản cũ không có chỗ ghi. Đổi: `AreaData.fade`, `FadeData`, `FadeSectionData`, `IKeyFloor.Drop`, `HudModel.Behind` và `BehindMetres` (dấu báo nguy hiểm từ phía sau), `ResultModel.Zone`, `CrewView.Sits` (bạn chạy ngồi nghỉ); `zone7.json` thêm `fade` và `huts`; `plaza.json` nâng `go.shutFrom` lên 7.

**Quyết định Factory tự lấy** (đổi lại được sau khi chơi thử):

1. Xuất phát thẳng ở khu 7 và hồi sinh miễn phí đều đặt Tavi trong cổng quảng trường 6 (m 23), không ở m 2 của khu 7. Ở m 2 phím sẽ rơi dưới chân anh sau 0,6 giây dù anh chưa bước.
2. Dải phím mẫu treo bên cạnh đầu cầu (khu 7, m 12 đến 42, u -12,5), không ở cạnh quảng trường 6: chỗ đó là nền tuyết, phím sẽ rơi vào tuyết.
3. Phím thu nhỏ rồi biến mất trong 0,3 s cuối khi rơi, không chìm hẳn vào mây.
4. Lán tuyết của bạn chạy đứng trên đảo (m 145, u 7,3).
5. Nhảy trên đất vững không làm ba giây chờ phím trở lại phải đếm lại từ đầu.
6. Một hàng rơi khi vệt rơi chạm mép gần của nó, nên hàng cuối rơi ở giây 9,0 (văn bản tính 9,13). Cấp 26 vẫn qua được, cấp 25 thì không, đúng như thiết kế.

**Màu chỉnh theo tranh 31 trước khi nộp:** sương dưới cầu và mây chuyển sang xanh giờ chiều (`fog` của khu 7 là `#8490EA`, màu mới `cloudDusk` `#A3B2FF`), để mặt cầu sáng nằm trên vực tối và chỗ phím đã rơi nhìn rõ. Trước đó cả hai gần như trắng. Bảng màu có thêm số `mist` cho mỗi khu (`formats.md`): 0,8 như cũ, riêng khu 7 là 0,15, để chân trời dưới đường chìm ngay vào sương và chân các tòa nhà không treo lơ lửng.

**Khác tranh 31 và văn bản:** mây cách mặt cầu 19 m ở đầu và khoảng 38 m ở cuối (văn bản: khoảng 40 m); màu trời là `#3148B4`, theo tranh, không theo bảng ánh sáng của `LEVEL_DESIGN.md`; nhà phố ở hai bên giữ màu phấn chung của cả thành phố, sáng hơn trong tranh.

**Quảng trường 7 cũng treo trên mây** (`Footing.Hangs`), nên quanh nó không có cây, cột cờ hay nhà đứng cạnh; mây và phố của khu 7 đi tiếp bên dưới (`plaza7` trong `sr_backdrop_layout.py`).

**Bạn chạy ở khu 7, đo bằng luật ngoài Unity trên bản cuối, 1.000 lượt ở cả hai kiểu số, ghi số xấu hơn:**

| | Xuất phát từ khu 6 | Xuất phát thẳng ở khu 7 | Mục tiêu |
|---|---|---|---|
| Có ít nhất một bạn trong khung hình | 99,3% | 100% | 90% |
| Có từ hai bạn trong khung hình | 70,0% | 89,9% | bài kiểm đòi 67% |
| Lâu nhất không thấy ai | 3,5 giây | 0,0 giây | 5 giây |
| Lâu nhất có người chắn đường Tavi | 0,45 giây | 0,32 giây | 0,5 giây |

Ở đúng cấp khuyên dùng 29 (504 lượt mỗi kiểu số): 99,3%, 65,6%, 2,5 giây và 0,33 giây; khi bật "nguy hiểm chậm": 99,9%, 80,1%, 1,8 giây và 0,27 giây.

**Một lỗi hiếm chỉ lộ ra ở 1.000 lượt, đã sửa trước khi nộp** (`CrewDirector.Fade.cs`): sau hồi sinh, một bạn còn đứng trên đảo từ lượt trước ngồi xuống chiếm chỗ của người đáng lẽ chạy tiếp, nên lúc Tavi nghỉ trên đảo không có ai trong hình tới 8,7 giây. Nay lâu nhất 3,0 giây; hai lượt gây lỗi luôn nằm trong bài kiểm `CrewBridgeTests.WhenHeComesBackTheyLineUpAgain`.

**Lỗi hiếm thứ hai, do chính khu 7 gây ra ở các khu cũ, cũng đã sửa trước khi nộp:** bước `CrewDirector.TaviIsBack` tính lại ai được vẽ ở mọi khu, trong lúc hướng nhìn vẫn là hướng cũ, nên ở khu 2 một bạn đang chạy ẩn hiện ra ngay trước mặt Tavi lúc anh hồi sinh (3 trên 250 lượt chơi có bật thanh an toàn, với 91 lần hồi sinh). Nay chỉ tính lại khi các bạn xếp hàng lại ở đầu cầu. Ba lượt gây lỗi luôn nằm trong bài kiểm `SafetyBarTests.WholeRunsStayFair`.

**Bạn chạy, khác thiết kế:**

1. Người bám gót chỉ có từ khoảng cấp 33, cách 4 đến 6 m (thiết kế: từ cấp 26, 3,5 m). **Ở cấp khuyên dùng 29 không có ai bám gót**, vì vệt rơi khi đó ở quá sát sau lưng Tavi. Ở cấp 56 và 60 không bạn nào nhanh bằng anh.
2. Mỗi lượt có khoảng 0,4 đến 0,5 bạn rơi, ít hơn bảng thiết kế: ai rơi mà làm Tavi một mình quá 4 giây thì không rơi. Ở đoạn hai chỉ một bạn mắc lỗi.
3. Hai người chạy nối nhau cách nhau 6 m. Người chạy trước Tavi có lúc chỉ cách anh 14 m (thiết kế: 15 đến 28 m).
4. Sau hồi sinh miễn phí các bạn xếp hàng lại ngay ở chỗ chuyển cảnh, và không ai mắc lỗi ở đoạn đó.
5. Dưới cấp sàn của khu, các bạn luyện ở quảng trường 6 ngoài tầm nhìn, hoặc cất Medal.
6. Lúc Tavi đứng ở quảng trường 6, tối đa hai bạn chạy qua cổng trước anh.
7. Trong đường của Tavi quá 0,5 giây: 2 trên 2.000 lượt có hồi sinh (0,55 giây), và ở bài chạy thử riêng: 5 trên 1.200 lượt ở cuối đoạn hai (nhiều nhất 0,55 giây), 19 trên 1.200 lượt từ khu 6 tới quảng trường 6 (nhiều nhất 0,70 giây).
8. Tavi quay lại từ đầu một đoạn rồi chạy lại: chỉ khoảng nửa quãng có bạn trong hình, ở cấp 26 một mình tới 6,2 giây. Trên cầu không ai vượt được anh để lên trước.
9. Với cài đặt "ít bạn", anh một mình tới 8,2 giây.
10. Khi Tavi dừng lại nhiều lần từ khu 7 sang khu 8, 87,8% thời gian có bạn trong hình (mục tiêu 90%). Trên cầu là 99,9%; chỗ thiếu nằm ở quảng trường 7 và 40 m đầu khu 8, xem lại khi mở khu 8.
11. Xuất phát thẳng ở khu 7 thì Eski và Asti ít khi có mặt trong ba người đầu (17 và 9 trên 200 lượt).

**Rà soát độc lập:** `Handoff/reports/41-review-fade-art.json` (phần hình: bảy lỗi nặng, mười sáu lỗi nhẹ) và `42-review-fade-rules.json` (luật và bạn chạy: một lỗi chặn, năm lỗi nặng, mười ba lỗi nhẹ). Lỗi chặn là quyết định 1 ở trên.

**Lỗi chỉ lộ ra khi chạy trong Unity, đã sửa:**

- Mặt dưới của phím đang rơi là một mảng hồng phẳng, vì khay phím là "ánh sáng" ở mọi mặt. Nay mặt dưới tối, chỉ viền sáng màu san hô. Mặt không phát sáng mang alpha 0 trong màu đỉnh (`KeyTray`, `SRKeySkirt`).
- Một phím đang rung đúng lúc cầu trở lại thì giữ màu san hô mãi. `FadeView` nay đặt lại mọi phím thêm một bước sau khi đoạn cầu ngủ. Bài kiểm: `FadeWorldTests.TheRowsComeBack`.
- Bài đo màu phím so phím trên đảo với màu của khu 7, trong khi đảo dùng màu của sảnh. Nay so với màu của từng phần đường.

### 3.20 SR-45: khu 8 Swing Yard (2026-12-28)

Người chơi đi được qua cổng 8, băng qua sáu nhóm đệm đung đưa và cất Medal ở quảng trường 8; đường dừng ở cổng 9 (`go.shutFrom` là 8).

| Phần | Ở đâu |
|---|---|
| Sáu nhóm đệm, 22 cái, nhịp 4,2 giây; ba lều của bạn chạy | `Data/Areas/zone8.json` (`swing`, `huts`), giải thích ở `DevTools/formats.md` mục 1; `check_layout.py` kiểm đệm nằm trên phần cầu không lan can |
| Đồng hồ đệm: lúc nào mở đường, đệm ở đâu, quét về bên nào | `Scripts/Domain/SwingClock.cs` |
| Bị quét khỏi cầu: bay qua mép, rơi, đám mây tuyết | `Scripts/Domain/KnockOutTimeline.cs` (`BeginSwept`), `RunRules.cs`, `CourseMap.BesideRoad` |
| Bạn chạy: đợi nhịp ở chỗ nghỉ, giữ nửa cầu của mình, hai kiểu mắc lỗi, bị quét, bạn mới ra từ lều | `Scripts/Domain/CrewBrain.Swing.cs`, `CrewDirector.Swing.cs` |
| Cổng đỡ, cần, đệm, đèn, bóng trên mặt phím | `Scripts/Gameplay/SwingView.cs`, `Scripts/Floor/SwingShades.cs`, `Scripts/Editor/SwingPlan.cs`, `SwingMeshes.cs` |
| Camera sau cú quét, không chui vào đường của đệm | `Scripts/Gameplay/SwingRoom.cs`, `KnockOutPlace.cs`, `SpeedCamera.cs` |
| Mũi tên và tiếng gió báo trước | `HudPresenter.cs`, `SwingClock.TryThreat`; tiếng `swing_pass` |
| Mô hình | `ArtSource/blender/sr_swing_props.py`; bản ghi còn là "candidate" |
| Người chơi tự động | `Scripts/Playtest/SwingPilot.cs` |
| Ảnh thẻ khu 8 ở bản đồ | `ui-zone-8.jpg`, cắt từ tranh 32 |

**`Contracts.cs` và `Data/Areas` đổi, có lý do:** thiết kế khu 8 đã duyệt cần đệm đung đưa và kiểu thua "bị đệm quét", hai thứ bản cũ không có chỗ ghi. Đổi: `HitCause.Swing`, `AreaData.swing`, `SwingData`, `SwingGroupData`, `SwingPhase`, `DangerView.SwingTime`; `zone8.json` thêm `swing` và `huts`; `plaza.json` nâng `go.shutFrom` lên 8.

**Quyết định Factory tự lấy** (đổi lại được sau khi chơi thử):

1. Đệm là máy: chạy tiếp cả khi Tavi ngã hoặc hồi sinh, và không bắt đầu lại khi đổi cài đặt "nguy hiểm chậm", chỉ đổi nhịp.
2. Đường bị chặn khi đệm cách giữa cầu dưới 4,15 m (văn bản: 4,2 m). Với 4,2 m thì cấp 29 không còn lối qua.
3. Tiếng gió nhỏ kêu trước 0,9 giây, kêu to lúc đệm đi ngang; mũi tên ở mép màn hình chỉ về cái đệm sắp tới.
4. Nhóm đệm nằm giữa camera và Tavi thì mờ đi; nhóm Tavi đang đứng trong thì giữ đặc.
5. Sau cú quét, camera có thể xoay tới 120 độ quanh Tavi để tìm chỗ không vướng đệm và chân cổng.
6. Đèn nằm ở góc ngoài của phím, không đè lên chữ.

**Màu đêm, chỉnh theo tranh 32 khi thấy ảnh đầu tiên trong Unity:** mây trắng và nhà màu phấn ban ngày sáng hơn cả mặt cầu. Nay mây, nhà, cây và tuyết ngoài đường nhuộm màu đêm (bốn màu mới `cloudNight`, `townNight`, `woodNight`, `snowNight`, `formats.md` mục 5); cửa sổ có đèn giữ nguyên độ sáng. Đêm xuống dần trong 80 m, từ cổng đích của khu 7 tới giữa nhóm đệm thứ hai; tuyết dưới đất chỉ đổi từ quảng trường 8, vì trước đó đường treo trên mây. Bờ tuyết cạnh quảng trường tối dần từ mép đường ra ngoài. Ở đâu: `WorldScenery.PaintOf`, `GroundMeshBuilder.Night`, `DeckFaces`; bài kiểm `NightTests`. Khu 9 dùng tiếp đúng cách này.

**Khác tranh 32 và văn bản:** đèn ở góc ngoài thay vì giữa phím; đệm không có viền sáng; nắp hai đầu đệm nhô 5 cm thay vì 10 cm; mây sáng hơn trong tranh một chút; trời chưa có sao (sao tới cùng khu 9).

**Còn biết và để đó:** trên đường xoay 0,4 giây tới chỗ đứng cuối, camera còn lướt qua một chân cổng ở khoảng 1,6% các trường hợp tính thử.

**Bạn chạy ở khu 8, đo bằng luật ngoài Unity trên bản cuối, 1.000 lượt xuất phát thẳng ở khu 8, ở cả hai kiểu số, ghi số xấu hơn:**

| | Đo được | Mục tiêu |
|---|---|---|
| Có ít nhất một bạn trong khung hình | 97,9%; cấp kém nhất (52) 96,7% | 90% |
| Có từ hai bạn trong khung hình | 51,6% | không đặt |
| Lâu nhất không thấy ai | 5,05 giây (một lượt, cấp 30); ở cấp khuyên dùng 36: 1,5 giây | 5 giây |
| Lâu nhất có người chắn đường Tavi | 0,85 giây (một lượt); 6 trên 1.000 lượt quá 0,5 giây | 0,5 giây |
| Bạn chạy bị quét | 292 lần, Tavi thấy 291 lần; không ai bị quét mà không có thẻ mắc lỗi | 1 đến 4 trên mười lượt cho mỗi bạn |

**Lỗi nặng tìm ra khi chạy đủ 1.000 lượt từ khu 6 và 7, đã sửa trước khi nộp:** bạn chạy tới từ khu 7 với tốc độ cao trượt quá chỗ chờ trước nhóm đệm đầu tiên (m 5,8) và bị quét dù không có thẻ mắc lỗi: 10 đến 20 trên 1.000 lượt; có lúc hai bạn đứng chồng lên nhau ở đó 4 giây. Nay bạn chạy phanh sớm, giữ chỗ trước, và không rời chỗ chờ cùng lúc với bạn đứng cùng hàng (`CrewBrain.Swing.cs`: `GoesToPlace`, `MateGoesFirst`; `CrewPlans.IsOnDeck`). Cùng đợt sửa này:

- Có lúc bốn bạn dồn quanh Tavi giữa cầu, vì không đếm hai bạn đang chờ ở chỗ nghỉ kế tiếp (`ThreeAreBefore`).
- Có bạn hiện ra ngay trước máy quay khi Tavi chạy hết tốc độ (`CrewDirector.MayShowSoon`), và có bạn bước ra khỏi lều trong tư thế vấp cũ (`CrewBrain.BeginZone`, chỉ từ khu 8 trở đi: các khu trước vẫn chạy y như cũ từng bước, bài kiểm `CrewSame*`).
- Tavi ngã ở cuối khu 7 khi hai bạn đã chờ sau cổng 8: hai bạn ấy không chạy tiếp nên anh một mình tới 6,4 giây (`CrewDirector.Fade.cs`).
- Người kiểm luật trong bài kiểm (`CrewWatch`) bỏ sót lúc bắt đầu một khu mà không bạn nào xuất phát, nên báo nhầm "đã bị vượt mà lại ở phía trước". Đây là lỗi của bài kiểm, không phải của game.

Các lượt gây lỗi luôn nằm trong bài kiểm: `CrewTownTests.TheRunsThatBrokeARuleAreClean`, `CrewBridgeTests.WhenHeComesBackTheyLineUpAgain`.

**Bạn chạy, khác thiết kế:**

1. Trong đường của Tavi quá 0,5 giây: 6 trên 1.000 lượt, nhiều nhất 0,85 giây (lượt 104, cấp 52, m 173). Trên cầu rộng 6 m, khi anh lấn sang nửa cầu của một bạn đang ở dưới đệm thì bạn ấy không có chỗ tránh. Ở quảng trường 8, trên đường tới phím cất Medal: 0,58 giây ở 2 trên 100 lượt.
2. Một mình quá 5 giây: một trên 1.000 lượt (lượt 327, cấp 30, 5,05 giây). Sau hồi sinh ở khu 7: một trên 1.000 lượt (lượt 876, cấp 36, 6,5 giây).
3. Sau hồi sinh ở khu 8 có lúc bốn bạn ở gần anh thay vì ba: 45 trên 1.000 lượt, hầu hết chỉ trong 2,7 giây đầu.
4. Hai bạn từ khu 7 lồng vào nhau 0,27 giây ở một trên 1.000 lượt (lượt 648, cấp 29); các lượt khác nhiều nhất 0,12 giây.
5. Bạn chạy bị quét ít hơn bảng thiết kế: 0,3 đến 1,4 lần trên mười lượt cho mỗi bạn (thiết kế: 1 đến 4). Trong 748 thẻ mắc lỗi, 292 thẻ dẫn tới bị quét.

**Lỗi chỉ lộ ra khi chạy trong Unity, đã sửa:** người chơi tự động nay chạy một lượt qua tám khu nên vượt giới hạn 150 giây; giới hạn mới là 240 giây (`RunBot`). `PathRunTests.ThePathMakesNoGarbage` đếm cả bộ nhớ của Unity, thỉnh thoảng Unity tự lấy một khối 4 KB; mức mới là 32 KB, còn một vật nhỏ nhất ở mỗi khung hình sẽ là 57 KB.

**Rà soát độc lập:** `Handoff/reports/43-review-swing-art.json` (phần hình: ba lỗi nặng, tám lỗi nhẹ) và `44-review-swing-rules.json` (luật và bạn chạy: hai lỗi nặng, năm lỗi nhẹ), đều đã trả lời. Nặng nhất: camera kết quả đứng trong đường của đệm; cảnh báo tới muộn và thiếu mũi tên; chưa có bài kiểm nào chạy phần hình; đệm quay về đầu nhịp lúc hồi sinh nên quét cả bạn chạy đang ở dưới.

### 3.21 SR-46: khu 9 Grand Sparkway, rượt đuổi, màn kết (2026-12-29)

Cổng 9 mở: đường đi trọn từ sảnh tới Vương Miện (`go.shutFrom` là 0, không còn cổng nào đóng). Người chơi leo đại lộ qua năm chặng, thắp năm trụ đèn, chạy thoát Klonk và về đích.

| Phần | Ở đâu |
|---|---|
| Năm chặng, năm trụ đèn, rượt đuổi | `Data/Areas/zone9.json` (`beacons`, `tyres`, `wind`, `press`, `belts`, `fade`, `swing`, `chase`), giải thích ở `DevTools/formats.md` mục 1 |
| Vương Miện: vạch đích, sân 24 m, bậc thềm | `Data/Areas/crown.json`, `Data/Keys/keys-crown.json` (90 phím) |
| Pin ba vạch, trụ đèn, chỗ hồi sinh | `Scripts/Domain/Battery.cs`, `Beacons.cs`, `RunRules.cs` |
| Klonk đuổi, bóng tuyết và vòng báo | `Scripts/Domain/ChaseClock.cs`, `Scripts/Gameplay/ChaseView.cs`, `RingMark.cs` |
| Đồng hồ của mọi khu lập từ dữ liệu | `Scripts/Domain/DangerClocks.cs`, `DangerClock.cs` |
| Trụ đèn, màn kết, pháo hoa, giấy màu | `Scripts/Gameplay/BeaconView.cs`, `FinishView.cs`, `FinishWalk.cs`, `FinishGuests.cs`, `Scripts/Floor/Finale*.cs` |
| Bạn chạy: năm chặng, ba vạch pin, sân cổ vũ trước đoạn rượt | `Scripts/Domain/CrewBrain.Grand.cs`, `CrewDirector.Grand.cs`, `BeatRoad.cs`, `HillBeat.cs` |
| Giao diện: ô pin, tin trụ đèn, bảng kết, trang ghi công | `Scripts/UI/BatteryChip.cs`, `BeaconNews.cs`, `FinishPanel.cs`, `CreditPages.cs`, `CreditLines.cs` |
| Mô hình và phố quanh khu 9 | `ArtSource/blender/sr_grand_props.py`, `sr_backdrop_layout.py`; bản ghi còn là "candidate" |
| Tên các mẻ lưới không được trùng | `Scripts/EditorArt/BatchNames.cs`, bài kiểm `BatchNamesTests` |
| Người chơi tự động | `Scripts/Playtest/ChasePilot.cs`, `RunPilot.cs` |

**`Contracts.cs` và `Data/Areas` đổi, có lý do:** thiết kế khu 9 đã duyệt cần trụ đèn, pin, rượt đuổi và bậc thềm, là những thứ bản cũ không có chỗ ghi. Đổi: `HitCause.Caught`, `HitCause.Snowball`, `BeaconData`, `ChaseData`, `StepsData`, `AreaData.beacons`, `chase`, `steps`, `WindData.first`, `PlacementReason.BeaconReturn`; `plaza.json` hạ `go.shutFrom` về 0.

**Quyết định Factory tự lấy** (đổi lại được sau khi chơi thử):

1. Sau khi mất một vạch pin, Tavi trở lại trên nền vững ngay trước trụ đèn: m 0,4, 96, 199, 297 và 395. Mọi đồng hồ của khu 9 chạy lại từ đầu nhịp.
2. Con lăn ở băng chuyền dốc cao 0,45 m thay vì 0,6 m, chỉ ở khu 9. Với 0,6 m thì chỗ nhảy vừa ở trên dốc chỉ rộng khoảng 1 m.
3. Gió đợi 0,8 giây rồi mới thổi, đệm đợi 0,1 giây, để người không dừng ở cấp khuyên dùng qua được.
4. Đệm ở chặng bốn đứng yên cho tới khi Tavi rời trụ đèn phía trước nó.
5. Cú ngã trong lúc bị đuổi: Klonk chỉ đặc lại khi chính ông ta bắt được Tavi, để không che máy quay.
6. Mưa giấy màu bớt mười mảnh so với bản đầu, để còn chỗ cho tuyết ở chân.
7. Trang ghi công chỉ có tên trò chơi và giấy phép phông chữ, tới khi chủ dự án cho tên (`CreditLines.Makers`).

**Ba điểm cân bằng để chủ dự án quyết khi chơi thử:**

- Cấp 29 (mức sàn trước đó) không về đích được: Klonk chạy 19 m/s, nhanh hơn Tavi ở cấp ấy. Về đích từ cấp 40.
- Từ khoảng cấp 33, một người chơi không mắc lỗi nào vẫn có thể thoát.
- Sau khi trở lại ở trụ đèn, 88% thời gian có bạn trong khung hình (mục tiêu 90%).

**Bạn chạy ở khu 9, đo bằng luật ngoài Unity trên bản cuối, ở cả hai kiểu số, ghi số xấu hơn.** Ba cột đầu là 1.000 lượt mỗi kiểu, cột cuối là 100 lượt:

| | Xuất phát thẳng ở khu 9 | Tavi mắc lỗi và trở lại trụ đèn | Đi bộ tới từ khu 8 | Đi cả đường từ khu 1 | Mục tiêu |
|---|---|---|---|---|---|
| Có ít nhất một bạn trong khung hình | 93,0% | 88,4% | 93,2% | 89,6% | 90% |
| Lâu nhất không thấy ai | 2,0 giây | 5,7 giây (một lượt); các lượt khác dưới 5 giây | 2,0 giây | 4,0 giây | 5 giây |
| Lâu nhất có người trong đường Tavi, từ chặng hai tới chặng bốn | 0,47 giây | 0,58 giây; 8 trên 1.000 lượt quá 0,5 giây | 0,52 giây; 25 trên 1.000 lượt quá 0,5 giây | 0,52 giây; 6 trên 100 lượt quá 0,5 giây (0,60 giây khi thử 300 lượt) | 0,5 giây |
| Như trên, ở dốc của chặng một | 0,73 giây | 1,08 giây | 0,73 giây | 1,13 giây | không đặt; ở dốc mọi người đổi làn liên tục, như khu 3 |
| Lâu nhất hai bạn lồng vào nhau | 0,42 giây | 0,65 giây | 0,58 giây | 0,43 giây | không đặt; giới hạn của bài kiểm là 0,85 giây |
| Bạn chạy bị trúng | 475 lần, Tavi thấy cả 475 | 325 lần, Tavi thấy 294 | 157 lần | 18 lần | 1 đến 4 trên mười lượt cho mỗi bạn |
| Bị trúng mà không có thẻ mắc lỗi | 0 | 0 | 0 | 0 | 0 |

Ở kiểu "nguy hiểm chậm": có bạn trong khung hình 93,4%, trong đường Tavi nhiều nhất 1,02 giây (44 trên 1.000 lượt quá 0,5 giây). Ở kiểu ít bạn chạy (ba bạn): 53%, và không đặt mục tiêu.

**Lỗi nặng tìm ra khi chạy đủ 1.000 lượt, đã sửa trước khi nộp:**

- Tavi trở lại trụ đèn thì đệm ở chặng bốn quay về đầu nhịp, nhưng một bạn đang chạy trên cầu vẫn giữ thời điểm cũ và bị đệm thứ hai quét dù không có thẻ mắc lỗi: 4 trên 1.000 lượt. Nay bạn ấy đứng lại và nhìn nhịp mới (`CrewDirector.Grand.cs`: `Regroup`; `CrewBrain.Grand.cs`: `LooksAnew`).
- Khi mọi cổng mở, có bạn hiện ra ở nơi máy quay còn nhìn thấy, cách Tavi hơn 170 m. Nay không ai được đặt vào 12 m cuối của tầm nhìn (`MaySee`).

**Lỗi nhỏ, đã sửa:** khi bắt đầu lượt mới trong cùng một lần mở trò chơi, bạn chạy còn nhớ tốc độ của Tavi ở lượt trước. Nay điều đó được xoá khi lượt mới bắt đầu (`CrewRunner.Reset`, `CrewBrain.ForgetsHisSpeed`). Không đo được ảnh hưởng nào lên lượt chạy: 96 cặp lượt so từng bước đều giống nhau khi chưa sửa.

Hai bạn đứng sẵn trên dốc khu 9 đổi bên ở mỗi lần bắt đầu, có chủ ý. Vì vậy `CrewGrandTests.AThirdStartIsLikeTheFirst` và `CrewSwingTests.ALaterRunIsLikeTheFirst` so lượt thứ ba với lượt đầu.

**Bài kiểm mới chạy cả đường từ khu 1 tới vạch đích** (`CrewGrandTests.TheWholeRoadBreaksNoRule`): 20 lượt khi chạy thường, 100 lượt khi `CREW_RUNS` là 1000, ở cấp 40, 44 và 52. Mọi lượt đều về đích, không luật nào bị vi phạm.

**Bạn chạy, khác thiết kế:**

1. Ở đoạn phím rơi của chặng bốn, hai bạn có thể ở cạnh Tavi cùng lúc: 334 trên 1.000 lượt, lâu nhất 2,9 giây; sau hồi sinh 476 trên 1.000 lượt, lâu nhất 3,1 giây.
2. Bạn đứng đợi Tavi trên đoạn phím rơi không tính là "ở lại trên cầu khi không có anh". Ở đó chỉ xét phím dưới chân có rơi hay không.
3. Sau khi Tavi trở lại trụ đèn, có tới hai bạn mà anh đã vượt lại đứng phía trước, như ở khu 7.
4. Bạn đã qua mép đoạn phím rơi trước khi nó bắt đầu rơi thì chạy tiếp tới sân, dù ở sau Tavi 8 tới 11 m.
5. Sau khi trở lại trụ đèn, 88,4% thời gian có bạn trong khung hình (mục tiêu 90%). Đi cả đường từ khu 1 là 89,6%, vì ở dốc chỉ 70%: tới đó còn ít bạn hơn.
6. Bạn chạy bị trúng ít hơn bảng thiết kế: khoảng 0,6 lần trên mười lượt cho mỗi bạn khi xuất phát thẳng (thiết kế: 1 đến 4).

**Lỗi hiếm đã biết và để đó, có số lượt trong bài kiểm; nhiều hơn chừng ấy lượt thì bài kiểm đỏ:**

- Tavi một mình 5,7 giây sau khi trở lại trụ đèn: một trên 1.000 lượt (lượt 541, cấp 52).
- Bốn bạn ở gần Tavi trên đoạn phím rơi thay vì ba, sau khi trở lại: lượt 507 và 934.
- Tavi đứng nghỉ ở mọi chỗ nghỉ: một bạn đợi quá lâu trước đệm cuối, phím rơi dưới chân và bạn ấy ngã dù không có thẻ (lượt 78, cấp 43).
- Tavi dừng rồi chạy khỏi chỗ nghỉ cuối: một bạn ở sau lưng, trong đường của anh 0,80 và 0,90 giây (`CrewLaneTests`, lượt 65 và 96). Khi anh quay lại rồi chạy tiếp: bốn bạn trên cầu cùng anh (lượt 82).
- Chỗ đường hẹp lại trước đoạn phím rơi (m 306): một bạn chạy cách mép 0,40 m thay vì 0,6 m, 6 trên 200 lượt (`CrewLaneTests`, Tavi hay dừng: lượt 52, 64, 74; hay quay lại: lượt 50, 58, 66). Không ai ngã.

Ba lỗi nữa chỉ thấy khi thử 1.000 lượt có nghỉ, nhiều hơn số lượt mà bài kiểm chạy (250), nên chỉ ghi trong chú thích của bài kiểm:

- Hai bạn gần như lồng vào nhau trên cùng nửa cầu: lượt 748 (0,06 m), 813 (0,15 m) và 936 (0,69 m).
- Một bạn trong đường Tavi tới 1,05 giây: lượt 619 và 930; 0,85 và 0,80 giây: lượt 617 và 874.
- Năm hoặc sáu bạn ở gần Tavi trên đoạn phím rơi: 7 lượt (317, 405, 589, 748, 936, 942 và 934).

**Đã sửa ở SR-47, số mới ở mục 3.22; đoạn này giữ lại để biết lỗi từ đâu ra. Khu 9 lấy mất hai bạn ở cuối khu 8.** Hai bạn phải đứng sẵn trên dốc và đỉnh dốc của khu 9 trước khi Tavi nhìn tới đó. Vì thế ở cuối khu 8 có ít bạn chạy trước anh hơn. Có ít nhất một bạn trong khung hình, 100 lượt mỗi kiểu chạy (theo thứ tự: chạy ở cấp khuyên dùng, chạy ở cấp sàn, hay dừng, hay quay lại):

| | Trò chơi trước đây, cổng 9 đóng | Đường thử, cổng 9 mở, khu 9 còn trống | Bây giờ, cổng 9 mở |
|---|---|---|---|
| Khu 8 (16 tới 33 giây) | 94,4 / 91,6 / 96,7 / 95,8% | 94,0 / 91,3 / 96,5 / 95,6% | 91,1 / 89,3 / 95,2 / 94,6% |
| Quảng trường 8 (1 tới 3 giây) | 48,0 / 48,4 / 28,3 / 67,1% | 82,9 / 81,7 / 99,1 / 97,2% | 48,3 / 63,7 / 96,9 / 90,8% |
| 40 m đầu của dốc khu 9 (3 tới 6 giây) | không tới được | 76,6 / 77,7 / 99,5 / 97,2% | 67,0 / 67,2 / 80,4 / 75,9% |

Người chơi chưa bao giờ thấy cột giữa: đó là đường chỉ có trong bài kiểm, với khu 9 chưa có lốp nào. So với trò chơi trước đây, khu 8 kém đi 1,2 tới 3,3 điểm, còn quảng trường 8 không kém đi.

- **Người chơi thấy gì:** khi Tavi rẽ vào phím cất Medal ở quảng trường 8, thường có một bạn đi sau lưng anh 2 tới 3 m trong khoảng 0,6 giây, nhiều nhất 0,92 giây. Quá 0,5 giây: 100 trên 999 lượt, trước khi có khu 9 là 44 trên 999.
- **Ba lượt trên 1.000 có lúc Tavi chạy một mình rất lâu ở cuối khu 8:** 10,7 giây (lượt 426), 9,0 giây (lượt 447) và 6,4 giây (lượt 562), đều ở cấp 29 và 30. Mọi lượt khác dưới 5,1 giây. Ba lượt này được gọi tên trong `CrewSwingTests` (`FirstAlone`, `MostAlone`, `AloneOnce`); thêm lượt nào thì bài kiểm đỏ.
- **Nguyên nhân đã thử:** tắt việc đặt hai bạn ấy thì số ở phím cất Medal trở lại đúng như trước (44 trên 999).
- **Giới hạn trong bài kiểm:** các hàng của khu 8 với cổng 9 mở có giới hạn riêng, theo số đo được. Bảy hàng mới chạy với cổng đóng (`BeforeAShutGate...`) giữ giới hạn cũ, chặt hơn, để lỗi của chính khu 8 vẫn lộ ra. Ở kiểu "hay dừng" giới hạn là 90% thay vì 94%: số 94 đo trên đường thử có cổng mở; với cổng đóng, trò chơi trước đây cũng chỉ được 91,5%. Cả bốn số với cổng đóng giống hệt trước khi có khu 9.
- **Đề nghị, chưa thử:** chỉ đặt trước một bạn, ở đỉnh dốc; bạn thứ hai lấy trong số những bạn Tavi đã vượt và không còn trong khung hình. Điều có thể hỏng: đoạn dốc khu 9 sẽ vắng hơn, mà nó đang là chỗ yếu nhất (81% khi đi bộ từ khu 8, 70% khi đi từ khu 1), và nếu lúc ấy chưa có bạn nào ở sau Tavi thì dốc không có ai. Đổi xong phải tính lại các số chuẩn của `CrewSame*` nào chạy qua cổng 9.

Mọi số về bạn chạy ở trên đo bằng chương trình chạy luật ngoài Unity.

**Hình ảnh, khác tranh 33, 34 và 12:**

- Vương Miện và cột sáng chỉ bật khi về đích, theo lời của bản thiết kế khu 9; tranh 33 và 34 vẽ chúng sáng sẵn.
- Giữa máy quay và Tavi chỉ vẽ 35% của Klonk, nếu không ông ta che mất đường. Tranh 34 nhìn qua vai Klonk và không phải góc chơi; ảnh `zone9-klonk-runs` nhìn từ phía trước để thấy cả người.
- Khu phố là khối nhà của các khu trước, không phải dãy nhà cao dày như trong tranh: ngân sách phố là 28.000 tam giác.
- Phần thềm của mô hình Vương Miện tròn (mặt bậc 1,3 m, cao 0,35 m), còn luật dùng ba bậc thẳng trong `crown.json`; không ai đi lên thềm trong lúc chơi.

**Rà soát độc lập:** `Handoff/reports/45-review-grand-art.json` (phần hình: một lỗi chặn, hai lỗi nặng, ba lỗi nhẹ) và `46-review-grand-rules.json` (luật và bạn chạy: ba lỗi nặng, hai lỗi nhẹ), đều đã trả lời. Lỗi chặn của phần hình: phố và đồ đạc ven đường dùng trùng tên mẻ lưới nên cái sau ghi đè cái trước.

**Lỗi chỉ lộ ra khi chạy trong Unity, đã sửa:**

- Bộ dựng cảnh tìm Vương Miện sai một cấp thư mục (`WorldBuilder.BuildFinish`); bộ kiểm toán coi hai ô để trống có chủ ý ở khu 9 là lỗi (`Audit.References`).
- `OverdriveSigns.Lit` tạo rác bộ nhớ ở mỗi khung hình trên cả đường (`Mathf.Max` với ba số lập một mảng mới). Lỗi này làm đỏ 16 bài kiểm bộ nhớ; nay so từng cặp số.
- Hai điểm trên dốc đầu khu 9 vượt mức 120.000 tam giác (121.750 ở m 35, 121.415 ở m 67). Dốc ấy rộng 25 m như sân khu 2, nên nay chi tiết mịn của phím (cạnh vát, tuyết vun) cũng hết sớm như ở sân ấy; chữ và ký hiệu trên phím không đổi (`FloorPlan.IsYard`, `KeyLod.CloseInYard`). Riêng phím bớt hơn 10.000 tam giác, và `PartDeckTests` giữ mức mới (dưới 31.000). Đo lại trong Unity: chỗ nặng nhất của khu 9 là 112.952 tam giác ở m 35.

**Lỗi do người rà soát hình của cả game tìm ra trong ảnh chụp, đã sửa trước khi nộp khu 9.** Mọi bài kiểm lúc ấy đều xanh, vì chưa bài nào so hình của sàn khu 9 (báo cáo đầy đủ nộp cùng SR-47):

- **Phần lớn phím trên dốc khu 9 biến mất** khi Tavi đã đi qua khu 6. Hai khu có băng chuyền dùng chung một bảng số trong `SRKeyCap.shader` và đếm phím từ cùng một số, nên số cũ của khu 6 kéo phím của khu 9 đi chỗ khác. Nay một khối băng chỉ dời phím nằm trên chính nó.
- **Hàng phím sát mỗi con lăn ở khu 6 bị cắt cụt.** Phím bị che được hạ xuống độ cao 0 của thế giới, trong khi đường khu 6 nằm cao 43 m. Nay hạ theo độ cao và độ dốc của đường.
- **Khối băng của khu 9 kết thúc lệch 3,67 m**, vì dốc đầu khu làm đường dài hơn quãng đi trong thế giới. Nay `KeyFloor.Carry` tính riêng từng đầu của khối. Phím trên băng lên dốc cũng đi theo độ dốc.
- **Băng chạy lùi mang mũi tên trắng chỉ về phía người chơi**, như tranh 30. Trước đây là chữ V lộn ngược, trông như dấu tích "đi được".
- **Biển tên ghi khu 4 khi Tavi đứng trước cửa khu 5.** Trên quảng trường, sau cổng đi tiếp, biển nay ghi khu sắp tới (`GameUi`).

Bài kiểm mới: `KeyFloorWorldTests.TheBeltsMoveNoOtherKey` so hình có băng với hình không băng ở sáu chỗ, `BeltWorldTests.TheFloorKnowsWhereTheBlocksLie`, `GameUiBuildTests.BehindAGateThePlateNamesTheNextZone`.

### 3.22 SR-47: kiểm cả game từ khu 1 đến khu 9 (2026-12-29)

Hai người rà soát độc lập đọc cả game: một người xem bản lưu, phần thưởng, cửa hàng và thời gian về đích (`Handoff/reports/47-review-game-economy.json`), một người so ảnh của mọi khu và mọi màn hình với tranh thiết kế (`48-review-game-pictures.json`). Không có lỗi chặn. Người thứ ba đọc các bản sửa của chính bước này (`49-review-last-repairs.json`). Hướng dẫn cho chủ dự án chơi thử: `Handoff/CHOI_THU.md`.

**Đã sửa:**

| Lỗi | Nay |
|---|---|
| Khu vừa qua lần đầu bị quên nếu tắt trò chơi trước khi lượt chạy kết thúc | Ghi ngay khi Tavi qua cổng vòm (`ProgressRules.ClearZones`, `ProgressService.ClearZones`, `RunSession`) |
| Có đủ năm lần Bứt tốc mà bảng vẫn hứa bản sau, máy phát vẫn mang ổ khóa | Bảng nói đã đủ, có dấu tích; máy phát mất ổ khóa (`OverdrivePanel`, `HallMenu`, `OverdriveSigns`) |
| Con lăn, mất vạch pin, về đích, trụ đèn không có hình phụ đề; bóng tuyết mang hình chiếc ủng | Mỗi thứ một hình. Ba thứ đầu xảy ra lúc các nút đang mờ, nên hình ở lại thêm tối đa 0,9 giây (`SessionEffects`, `CaptionChip`, `CaptionHold`, `IconSet`) |
| Biển khu 7 không nói phím rơi; ghim khu 5 nằm trên Vương Miện; dấu nhắc cất huy chương che huy chương; bảng đèn che mặt người ở màn hình 16:9 | Đã chỉnh cả bốn (`HomeScreen`, `MenuLayout`, `CoachSlots`, `GameUi`) |
| Nhà bên cầu khu 7 treo giữa trời, lộ đáy; nhà đồ chơi của chân trời trôi cạnh cầu, mang màu ban ngày trong đêm | Nhà đứng cách 127 đến 173 m sau một dải mây kín; chân trời tan vào sương ở quảng trường 6, 4 m cuối qua lưới lỗ nhỏ để không tắt trong một khung hình (`sr_backdrop_layout.py`, `AreaStreamer.HorizonEnds`, `SRVertexLit` có `_Veil`). Script tự kiểm: từ mọi chỗ của khu 7 và 8 không thấy chân nhà |
| Khu 4: vệt gió còn bay ngang khi đèn đã báo đi | Vệt gió tắt trong 0,3 giây cuối của cơn gió (`WindView`) |
| Khu 9, chặng bốn: đèn sàn lơ lửng cạnh cầu | Đèn có tay nối vào mép cầu (`sr_swing_props.py`, `SwingPlan.ArmInwards`) |
| Cột sáng Vương Miện màu xám nâu | Shader riêng `SRBeam`, màu vàng |
| Khu 9 lấy mất hai bạn ở cuối khu 8; hai bạn ngồi lồng vào nhau ở chỗ nghỉ | Xem bảng bạn chạy ở dưới (`CrewDirector.Grand.cs`, `CrewDirector.Road.cs`) |

**Công tắc chơi thử.** Trong Cài đặt, trang trò chơi, có hàng "Chơi thử: mở mọi khu". Nó mở mọi khu, không lấy huy chương, đặt cấp khuyên dùng của khu, và dùng bản lưu riêng (`playtest`); bản lưu thật chỉ được đọc cài đặt, không bao giờ bị ghi. Nút Bản đồ, Giày và Vệt có ngay từ đầu; trong trò chơi thật chúng chỉ hiện sau lần cất huy chương đầu tiên (`GameUi.HasMenus`). Hàng này chỉ có khi bản build chứa tệp `Assets/Game/Resources/speedrunner-playtest.txt`. **Tệp đó không nằm trong dự án**: chỉ bản sao dùng để dựng bản chơi thử mới có, nên bản phát hành không thể lộ công tắc.

**Thư mục hợp đồng (đóng băng) có thêm một tệp, có lý do:** `Scripts/Contracts/IPlayTest.cs`. Giao diện cần hỏi công tắc mà không được biết phần điều phối. `Contracts.cs` và `Data/Areas` không đổi.

**Bạn chạy ở mọi khu, đo bằng luật ngoài Unity, kiểu số của điện thoại.** Khu 1 đến 4: 1.000 lượt từ sảnh, đủ mọi cấp người chơi có thể có. Khu 5 đến 8: 1.000 lượt bắt đầu ở khu ấy. Khu 9: 1.000 lượt, năm chặng trước đoạn rượt:

| Khu | Có ít nhất một bạn trong khung hình | Lâu nhất không thấy ai | Lượt quá 5 giây |
|---|---|---|---|
| 1 | 98,5% | 9,1 giây | 10 |
| 2 | 84,8% | 8,5 giây | 98 |
| 3 | 86,8% | 9,2 giây | 64 |
| 4, từ sảnh | 89,8% (377 lượt tới được) | 15,7 giây | 65 |
| 4, bắt đầu ở khu 4 | 91,3% | 8,4 giây | 44 |
| 5 | 97,4% | 3,0 giây | 0 |
| 6 | 96,0% | 5,9 giây | 1 |
| 7 | 99,2% | 3,4 giây | 0 |
| 8 | 97,8% | 5,1 giây | 1 |
| 9 | 93,0% | 2,0 giây | 0 |
| 9, sau khi mất một vạch pin | 88,4% | 5,7 giây | 1 |

Mục tiêu của thiết kế là 90% và không bao giờ quá 5 giây. Khu 2, 3 và 4 không giữ được: người vừa bị Tavi vượt chỉ được ra lại sau 10 giây, và luật đó giữ cho không ai hiện ra trước mắt anh. Factory giữ luật; chủ dự án quyết sau khi chơi thử.

**Chỗ nối khu 8 và khu 9, trước và sau khi sửa** (kiểu số xấu hơn; ba số là chạy ở cấp khuyên dùng, ở cấp sàn, hay dừng):

| | Trước | Nay |
|---|---|---|
| Lượt một mình quá 5,1 giây ở khu 8 (1.000 lượt) | 3, dài nhất 10,7 giây | 0, dài nhất 5,05 giây |
| Có bạn trong khung hình ở khu 8, cổng 9 mở | 91,1 / 89,3 / 95,2% | 95,1 / 91,8 / 96,0% |
| 40 m đầu dốc khu 9, đi bộ từ khu 8 | 81,4% | 84,6% |
| 40 m đầu dốc khu 9, đi từ khu 1 | 64,1% | 86,6% |
| Có bạn trong đường Tavi quá 0,5 giây ở phím cất của quảng trường 8 | 100 trên 999 lượt | 45 trên 998 lượt |
| Hai bạn lồng vào nhau ở chỗ nghỉ, lâu nhất | 13,95 giây | 0,57 giây |

**Bạn chạy, khác thiết kế, thêm ở bước này:**

1. Bạn mà Tavi đã vượt ở khu 8 có thể bắt đầu lượt mới trên dốc khu 9 sau 4 giây khuất mắt anh thay vì 10 giây, nhưng chỉ khi anh không thể tới gần bạn ấy dưới 30 m trước khi đủ 10 giây. Sớm nhất đo được là 12,9 giây.
2. Khi Tavi còn ở khu 8 và không thấy ai, bạn đang ở quảng trường 8 đứng lại chờ, không đi tiếp tới cổng 9.
3. Đỉnh dốc khu 9 chỉ có bạn đứng sẵn khi có ít nhất bốn bạn đã khuất mắt Tavi quá 10 giây.

**Lỗi hiếm đã biết và để đó, thêm ở bước này:**

- Đi bộ từ khu 8, dừng ở chỗ nghỉ khu 9 khi đang băng ngang đường: có thể không thấy ai tới 16,7 giây. Quá 5 giây trong 251 lượt: 25 lượt trước khi sửa, 32 lượt nay. Đó là cái giá của bản sửa.
- Đi bộ từ khu 8 và nghỉ ở mọi chỗ nghỉ, lượt 418 trong 1.000 lượt: Enta ở trên một phím đã rơi, sau Tavi 18 m.
- Đi từ khu 7, lượt 900 trong 1.000 lượt: hai bạn lồng vào nhau 0,42 giây ở chỗ nghỉ của khu 8. Lượt này có giới hạn riêng trong bài kiểm (0,45 giây); mọi lượt khác giữ 0,35 giây.
- "Nguy hiểm chậm", lượt 11: Tilda bị lốp xe húc trên dốc khu 9, không có thẻ lỗi, khi đang ở sau Tavi 44 m. Lượt 268: Tilda đứng trên một phím đã rơi, sau Tavi 85 m.
- Có một lỗi trên dốc, lượt 31: Tilda bị lốp xe húc, không có thẻ lỗi, khi đang ở sau Tavi 25 m.

**Kinh tế, theo mô hình của người rà soát:** người chơi về đích lần đầu sau trung bình 116 lượt và 3,3 giờ (thiết kế muốn 3 đến 5 giờ); người cẩn thận 147 lượt và 4,2 giờ. Đoạn dài nhất là từ khu 8 tới đích, khoảng 95 phút. Bứt tốc hầu như không rút ngắn đường tới đích lần đầu (3,3 so với 3,5 giờ). Không có Vòng quay thì khoảng 2,3 giờ. Giữ nguyên theo thiết kế, chủ dự án quyết. Trả huy chương để bắt đầu ở một khu, qua được khu ấy rồi tắt trò chơi ngay trên quảng trường: huy chương trả lại, khu vẫn tính là đã qua, không có thưởng của lượt đó (`RulesTests.AZoneStaysClearedWhenTheAppIsKilledOnThePlaza` giữ đúng như vậy).

**Hình ảnh và giao diện, khác thiết kế, để nguyên:**

- Bảng kết quả sau cú ngã ở khu 4 và khu 7 không có Tavi: anh đang ở trong mây.
- Đoạn rượt đuổi chạy qua đồi tuyết, không phải thành phố trên mây như tranh 34.
- Khu 6 sáng hơn tranh; mặt trời thấp và trời hồng đã đúng số liệu, tường tối hơn thì phải đổi màu.
- Ở khu 5, một đèn báo khuất sau cột.
- Trên màn hình 16:9 nút chạy che chân Tavi: dời hình sang trái thì một bạn chạy đứng dưới tên trò chơi.
- Dấu nhắc cất huy chương ở bên phải; mục 6.11 của `UI_DESIGN.md` viết bên trái, nhưng ở đó nó che huy chương.
- Giấy màu ở vạch đích có lúc bay ngang mặt người.

**Chưa ai xem được bằng cách tự động:** chuyển động, âm thanh, cảm giác trên điện thoại, và bóng của Klonk khi vươn quá Tavi (`zones-4-9/README.md` dòng 216).

### 3.23 Cho game mượt hơn trên máy Android (2026-12-29, sau SR-47)

Sáng 2026-12-29 game tự chơi trên một chiếc Galaxy A15 (SM-A155F, Mali-G57 MC2, Vulkan, 2340×1080, màn hình 90 Hz). Bản đo nằm trong Factory: `artifacts/speed-runner-unity/android/tu-chay-20261229-0958/so-do/`. Không lỗi nào; phần lớn khu ở 45 hình mỗi giây, khu 2 là 41,0, khu 3 là 39,6; lúc vào sảnh có một khung hình 488 ms, khu 1 có 200 ms, khu 5 có 133 ms. Chủ dự án trả lời "Sửa đi". Bản sao trước khi sửa: `/Volumes/PRO-G40/AI-Game-Backups/20261229-before-smooth`.

**Vì sao 45 mà không phải 60.** Điện thoại chỉ đưa ra được một phần nguyên của nhịp màn hình: đòi 60 trên màn hình 90 Hz thì được 45. Ở khu 3 chip đồ họa mất 25,5 ms mỗi hình, quá 22 ms của nhịp 45. Bỏ sàn phím thì còn 13,9 ms, nên sàn phím là phần nặng nhất.

| Việc | Cách làm |
|---|---|
| Sàn phím và tuyết nhẹ hơn, hình giữ nguyên | `SRCore.hlsl`, `SRKeyCap.shader`, `SRSnow.shader`: việc hiếm (nguy hiểm, phím rơi, phím cất, chữ, độ bóng) nằm trong nhánh riêng; khoảng cách tính ở đỉnh thay vì ở từng điểm ảnh; nhiễu tuyết và chữ chỉ đọc ở nơi có tuyết, có chữ |
| Tự giảm độ nét khi máy đuối | `Domain/PictureRules.cs` quyết, `Gameplay/PictureKeeper.cs` đo và làm. Bốn nấc: 0,8 (như dự án chọn), 0,72, 0,65, 0,58 bề ngang và bề cao màn hình. Giảm khi ít nhất 25% số hình của một giây bị trễ, hoặc hai giây liền trên 10%, và chip đồ họa là nguyên nhân (máy không cho biết thời gian của chip thì coi là nó). Chỉ thử nét lại ở chỗ yên (sảnh, quảng trường, kết quả) sau 45 giây êm. Chữ và nút không bị giảm nét |
| Máy mạnh không còn kẹt ở 45 | Khi 60 bị màn hình cắt xuống dưới 57, và chip cùng bộ xử lý cần dưới 70% thời gian trong 4 giây, game đòi nhịp cao: 90 Hz được 90, 144 Hz được 72, 165 Hz được 83. Rớt hai lần thì thôi |
| Bớt khựng hình | `Gameplay/PictureWarmUp.cs`: sau màn hình tiêu đề, vẽ trước một lượt mọi khu và mỗi loại vật liệu một lần, mỗi hình một chỗ. Ai bấm CHẠY sớm thì vào sảnh ngay, phần còn lại vẽ sau tiêu đề lần sau |

`PictureKeeper` và `PictureWarmUp` **chỉ có trên điện thoại** (`Application.isMobilePlatform`, trong `GameModule.Begin`); trong Editor mọi hình và mọi bài kiểm như trước. Luật chơi chạy theo bước cố định nên không đổi theo độ nét hay nhịp hình. Để gắn được độ nét, `SpeedRunner.Gameplay` tham chiếu thêm hai assembly của URP (ngoại lệ thứ hai, ghi trong `AGENTS.md`). `ProjectSettings`, `Contracts.cs` và `Data/Areas` không đổi. Không đổi chế độ màn hình của máy: tài liệu Unity không nói việc đó có tác dụng trên Android, lượt đo sau sẽ thử một lần cho biết.

**Rà soát độc lập (2026-12-29), đã sửa ngay:**

- Lượt vẽ trước bỏ sót tuyết bay, vòng khóa, vệt chạy, vạch lốp: cách tìm vật của Unity không trả về những vật tạo ra lúc chạy (`HideFlags.DontSave`). Nay đi từ gốc của cảnh; vật còn rỗng lưới thì vẽ thay bằng một tam giác cùng kiểu đỉnh. `PhonePictureTests` kiểm có tuyết và vệt chạy trong danh sách.
- Tải cảnh, cuộc gọi đến và lúc tạm dừng từng có thể làm giảm nét oan. Nay một khung hình dài hơn 0,25 giây bắt đầu lại nửa giây chờ, và lúc tạm dừng không tính.
- Bộ xử lý chậm, hay máy tự khóa nhịp 30 để tiết kiệm pin, không còn làm hình mờ đi vô ích. Một lần khựng của bộ xử lý không còn giữ hình mờ mãi.
- Thời gian tập ở sảnh không tính là bằng chứng rằng độ nét cao đã ổn, nên hình không đổi qua đổi lại mỗi lượt chạy.

**Còn để đó:** hai vật liệu hiếm chưa được vẽ trước (chân trời tan vào sương ở quảng trường 6, con lăn mờ dần ở khu 8). Chip đồ họa tự hạ xung khi rảnh, nên một máy mạnh màn hình 90 Hz có thể không bao giờ được coi là đủ nhanh cho 90; cần thử trên một máy như vậy.

**Đo lại trên cùng chiếc A15 (2026-12-29 13:00 đến 13:07)**, `artifacts/speed-runner-unity/android/tu-chay-20261229-1257/so-do/`: 0 lỗi, qua cả chín khu ngay lần đầu, kể cả khu 2.

| Nơi | Hình mỗi giây, trước → nay | Khung hình dài nhất (ms), trước → nay |
|---|---|---|
| Sảnh | 26,7 → 45,0 | 488 → 22 |
| Khu 1 | 44,7 → 45,1 | 200 → 22 |
| Khu 2 | 41,0 → 44,4 | 44 → 44 |
| Khu 3 | 39,6 → 44,7 | 44 → 44 |
| Khu 5 | 43,9 → 45,1 | 133 → 22 |
| Khu 4, 6, 7, 8, 9 | 44,5 đến 45,1 → 45,1 | nay 22 đến 23 |

- Khu 2 giữ nguyên độ nét 0,80. Đầu khu 3 máy tự xuống 0,65 rồi giữ tới khu 9, vì lượt tự chơi gần như không dừng ở quảng trường; ở bảng kết quả nó tự trở lại 0,80. Bộ xử lý đồ họa mất 21,7 ms ở khu 2, trước là 24,0, cùng độ nét.
- Thời gian của chip đọc được trong bản dựng có cài đặt như bản thường (`enableFrameTimingStats` tắt), ở cả hai nhóm `Render` và `Internal`.
- Đòi màn hình 60 Hz thì máy vẫn giữ 90 Hz. Vậy 45 là mức cao nhất của A15 khi màn hình để 90 Hz; mục tiêu 60 của thiết kế không đạt trên máy này.
- Lúc mở game hình đứng hai lần, 2,7 và 3,4 giây, gồm cả tải cảnh và lượt vẽ trước. Lần đo cũ không ghi khung hình dài hơn một giây nên không so được. Mở lại cảnh khi đang chạy (công tắc chơi thử) mất khoảng 2,6 giây.
- Chưa đo: máy để màn hình 60 Hz, máy mạnh màn hình 90 Hz, và chơi lâu tới khi máy nóng (lượt này pin từ 24,4 lên 26,0 độ).

### 3.24 Camera thôi lắc khi chạy (2026-12-29, từ lần chơi thử của chủ dự án)

Chủ dự án chơi bằng tay trên máy A15 và nói: "khi chơi di chuyển camera bị đảo đi đảo lại hơi khó chịu".

**Vì sao.** Camera xoay theo hướng chân của Tavi, còn cần điều khiển được hiểu theo camera. Lách trái thì hình xoay trái, người chơi phải kéo ngược lại, và hình lại xoay về. Máy tự chơi không thấy lỗi này vì nó tự trừ góc của camera. Bài đo mới giả một người lách trái phải mỗi 1,2 giây và phản ứng chậm 0,2 giây: trong 20 giây, hình xoay tổng cộng 1.087 đến 1.279 độ, lệch 41 đến 48 độ mỗi bên, đổi chiều 24 đến 34 lần. Nay là 0.

**Luật mới** (`CameraRules.GoalOf`):

- Trên đường và quảng trường, camera luôn nhìn dọc theo đường. Mọi khu đều chơi như đường thẳng (LEVEL_DESIGN, phần "Road geometry per zone"), nên không cần xoay.
- Ngón tay vẫn xoay được. Thả tay 0,8 giây thì hình tự về, nhanh nhất 60 độ mỗi giây (trước là 90), vào và ra êm trong 0,5 giây.
- Kéo quá 100 độ nghĩa là muốn nhìn ngược: khi đó camera theo hướng chạy như luật cũ, cho tới khi Tavi quay lại xuôi đường.
- Ở sảnh, hình đứng yên ở góc ngón tay để lại.
- Bạn chạy tới mừng ở quảng trường chọn chỗ theo hướng nhìn mới (`CrewDirector.PartyPlace`).

**Chủ dự án chơi lại bằng tay trên máy A15** (bản `artifacts/speed-runner-unity/android/ban-20261229-1408`) và trả lời: "Hết lắc rồi".

**Khác thiết kế:** GDD mục 3 và tiêu chí 29 nói camera về sau lưng Tavi trong 1,5 giây sau khi anh rẽ 90 độ. Lời của chủ dự án khi chơi thử thắng; tài liệu thiết kế đang đóng băng nên không sửa.

**Còn xoay có chủ ý:** ngã xuống tuyết ở khu 1 (vòng sang phía trống để đảo không che Tavi), cảnh bị hạ, cảnh nhận thưởng và màn kết. "Camera êm" hoặc "Ít chuyển động" tắt được ba cảnh đầu.

**Bạn chạy sửa theo camera mới.** Bạn chạy chỉ được hiện ra hay biến mất ở chỗ camera không thấy, nên đổi camera làm mọi lượt mô phỏng khác đi và lộ ra vài lỗi hiếm có từ trước:

- Ở quảng trường, bạn chạy cuối cùng còn đi cùng Tavi đứng chờ trước cổng, ngoài đường chạy của anh, cho tới khi anh đi qua bệ Bank (`CrewDirector.IsWithHimAlone`). Trước đó có lượt không ai mừng ở quảng trường 7: 7 trên 300 lượt với camera cũ, 15 với camera mới, nay 0 (`CrewBridgeTests.SomebodyCheersForHisPrize`).
- Người bị ủng giẫm ở sân luôn văng vào tuyết bên cạnh, không rơi sau hàng rào nữa (`CrewTumble.Begin`).
- Người vượt Tavi đang đứng ở quảng trường nhắm vào chỗ còn lọt qua cổng và qua đầu đường kế tiếp (`CrewBrain.BesideStanding`, `TimeToLine`).
- Hai người dừng cùng một chỗ nghỉ ở khu 9: người thứ hai đi chỗ khác (`CrewDirector.IsInSeat`).
- Dáng vấp ngã của lượt trước được xóa ở mọi khu, không chỉ từ khu 8. Quảng trường 2 cũng tính người còn có thể trượt trên đường (`MayFailFrom`).

Ở khu 9, khi Tavi đứng nghỉ, thời gian không thấy ai giảm từ 16,7 giây xuống 1,5 giây.

**Lượt hiếm đã biết và để nguyên**, ghi ngay trong bài kiểm: hai người lồng vào nhau ở khu 9 (lượt 101: 1,65 giây; lượt 181: 0,92 giây), ở khu 5 (lượt 406: 0,75 giây) và trên dốc (lượt 553: 2,4 giây); Tavi một mình 7,0 giây sau khi ngã khỏi cầu (lượt 65); một người ngồi lấn 10 cm vào mép đường của Tavi đang đứng (lượt 232: 9,4 giây). Lượt 181, 406 và 65 chỉ có với kiểu số của Editor, lượt 553 và 232 chỉ có với kiểu số của điện thoại.

**Giới hạn bài kiểm đã đổi:** mặt Klonk ở cấp 52 nay thấy trong 16% số hình trước khi đáp (trước 26%), vì hình không xoay theo nó nữa. Ở khu 4, một mình tối đa 14 giây thay vì 7: người bị bỏ lại phải sau ít nhất 10 giây mới được chạy lượt mới, và với camera cũ cũng vậy (40 trên 300 lượt dài hơn 7 giây, camera mới 38). Đứng dưới máy dập ở khu 5: 11,5 giây thay vì 10,5. Ở khu 6 khi chạy từ sảnh: một trong 9 lượt có hơn 5 giây không thấy ai, thay vì một trong 12. Mã `CrewSame*Tests` ghi lại ngày 2026-12-29 (31 trường hợp có bạn chạy).

## 4. Tệp liên quan

Chủ dự án đã commit và đẩy kho game lúc 11:58 ngày 2026-12-29 (`601808c9`). Lần commit đó rơi vào giữa một lượt kiểm, nên có lẫn năm tệp tạm của Unity (`Assets/InitTestScene…`, `Assets/__GameFactoryPhase03B_…`); trên đĩa chúng đã tự mất, lần commit sau sẽ bỏ chúng khỏi kho. Danh sách đầy đủ kèm mã SHA-256: `Handoff/manifest.sha256` (tạo ở điểm dừng an toàn; đường dẫn tính từ thư mục gốc của kho).

| Phần | Nơi |
|---|---|
| Luật chơi, bạn chạy, Klonk | `Assets/Game/Scripts/Domain/` (`CrewDirector*.cs`, `CrewBrain*.cs`, `KlonkClock.cs`, `TyreClock.cs`, `HillShelter.cs`, `DangerClock.cs`, `RunnerMotion.cs`) |
| Điều phối trò chơi | `Assets/Game/Scripts/Gameplay/` (`RunSession.cs`, `GameModule.cs`, `HudPresenter.cs`, `ProgressService.cs`, `SpeedCamera.cs`, `KlonkView.cs`, `TyreView.cs`) |
| Giao diện, chữ | `Assets/Game/Scripts/UI/`, `Assets/Game/Data/Text/text.json` |
| Sàn phím, tuyết, dải báo của lốp | `Assets/Game/Scripts/{Keys,Floor}/` (`TyreMarks.cs`, `WarnTab.cs`), `Assets/Game/Shaders/` |
| Tạo cảnh, kiểm toán | `Assets/Game/Scripts/Editor/` (`WorldBuilder.cs`, `WorldScenery.cs`, `RoadSlope.cs`, `SceneryBatches.cs`, `WorldColliders.cs`, `Audit.cs`) |
| Tự chơi, chụp ảnh | `Assets/Game/Scripts/Playtest/` |
| Dữ liệu khu (đóng băng) | `Assets/Game/Data/Areas/`, `Scripts/Contracts/Contracts.cs` |
| Kiểm không cần Unity | `DevTools/compile.sh`, `DevTools/domain_tests.sh`, `DevTools/check_layout.py` |

Các thay đổi chưa commit khác trong kho (`engine/`, `tools/`, `docs/`, `.claude/`, `AGENTS.md`, `workflows/`, PrisonEscape3D) thuộc phiên khác. Không đụng tới. Lưu ý: cấu hình AG-AUTO v4 (`tools/hooks/unattended_permissions.py`, `.claude/settings.local.json`, bản `AGENTS.md` mới) cũng chưa commit.

## 5. Tài liệu thiết kế

`docs/designs/speed-runner/`: `UNITY_PLAN.md` (kế hoạch bắt buộc; mục 1.2, 1.3, 8.4, 9, 10.4), `DECISIONS.md`, `GDD.md`, `LEVEL_DESIGN.md`, `UI_DESIGN.md`, `ART_DIRECTION.md`, `SURFACE_AND_CREW.md`, `AI_CO_PLAYERS.md`, `FEATURE_COVERAGE.md`, `REVIEW.md`, `design.json`, `concepts/`, `maps/`, `preview/index.html`.

Gói đã đóng băng; `FREEZE.sha256` khớp toàn bộ 24 tệp lúc 19:07 ngày 2026-12-24. Khi tranh và chữ khác nhau, chữ đúng. Quyết định mới của chủ dự án trong `projects/SpeedRunner3D/AGENTS.md` thắng tài liệu thiết kế.

## 6. Kết quả kiểm và ảnh

| Kiểm | Kết quả | Bằng chứng trong `artifacts/speed-runner-unity/` |
|---|---|---|
| Biên dịch ngoài Unity | 23/23, 0 lỗi, 0 cảnh báo | chạy lại bằng `DevTools/compile.sh` |
| Luật chơi ngoài Unity, SR-10 phần 1 (2026-12-25) | 373/373, cả hai chế độ số thực | `u2/part1/domain-float64.txt`, `u2/part1/domain-float32.txt`; chạy lại bằng `DevTools/domain_tests.sh` |
| Luật chơi ngoài Unity, bản cuối SR-10 (2026-12-25) | 373/373, cả hai chế độ số thực | `u2/part2/domain-float64.txt`, `u2/part2/domain-float32.txt` |
| Luật chơi ngoài Unity, SR-11 phần 1 (2026-12-26) | 427/427, cả hai chế độ số thực; biên dịch 23/23 | `u2/sr11-part1/domain-float64.txt`, `u2/sr11-part1/domain-float32.txt` |
| Luật chơi ngoài Unity, bản cuối SR-11 (2026-12-26 15:09) | 433/433, cả hai chế độ số thực; biên dịch 23/23 | `u2/sr11-part2/domain-float64.txt`, `u2/sr11-part2/domain-float32.txt` |
| Luật chơi ngoài Unity, bản cuối SR-12 (2026-12-26 20:14, 1.000 lượt) | 445/445, cả hai chế độ số thực; biên dịch 23/23 | `u2/sr12/domain-float64.txt`, `u2/sr12/domain-float32.txt` |
| Luật chơi ngoài Unity, bản cuối SR-03 (2026-12-26 22:47) | 447/447, cả hai chế độ số thực; biên dịch 23/23 | `u2/sr03/domain/domain-float64.txt`, `u2/sr03/domain/domain-float32.txt` |
| Luật chơi ngoài Unity, SR-04 (2026-12-26 23:42; mã luật chơi không đổi từ SR-03) | 447/447, cả hai chế độ số thực; biên dịch 23/23 | `u2/sr04/domain/domain-float64.txt`, `u2/sr04/domain/domain-float32.txt` |
| Luật chơi ngoài Unity, bản cuối SR-20 (2026-12-27 10:50) | 493/493, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| Dựng cảnh và kiểm toán, SR-20 (2026-12-27) | 7 khu, 733 vật, 239 lô, 0 khối xám; kiểm toán sạch | `logs/sr20-world-3.log`, `logs/sr20-audit-3.log` |
| Luật chơi ngoài Unity, SR-21 (2026-12-27) | 625/625, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| Dựng cảnh và kiểm toán, SR-21 (2026-12-27) | 7 khu, 733 vật, 240 lô, 0 khối xám; kiểm toán sạch | `logs/sr21-world-1.log`, `logs/sr21-audit-1.log` |
| **Bản mượt hơn cho Android** (2026-12-29 12:52, mục 3.23) | EditMode 2306/2306 (20 phút), PlayMode 623/623 (56 phút); 13 shader, 720 chương trình, 0 lỗi; biên dịch 23/23. Luật chơi ngoài Unity 1357/1357 ở cả hai kiểu số, chạy trước lần sửa cuối; lần sửa cuối chỉ đổi `PictureRules`, nhóm bài của nó chạy lại: 26/26 ở cả hai kiểu số. 71 ảnh khu 4 đến 9 lệch nhiều nhất 2 trên 255; ảnh tĩnh của sảnh và khu 1 đến 3 trùng, ảnh chụp lúc chạy lệch một nhịp chân nên chỉ so bằng mắt | `test-results/smooth-edit-2.xml`, `test-results/smooth-play-2.xml`, `logs/smooth-shader-2.log`, `logs/smooth-gate-3.log`, ảnh cũ ở `smooth/before/` |
| **Luật chơi ngoài Unity, bản cuối SR-47** (2026-12-29, 1.000 lượt) | 1337/1337 luật chơi và 387/387 bài về sàn, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| **EditMode và PlayMode, bản cuối SR-47** (2026-12-29 09:04, nộp 09:04) | EditMode 2280/2280 (19 phút), PlayMode 616/616 (54 phút). Lượt trước đó 614/616: nút Bản đồ không hiện khi chơi thử (lỗi thật, đã sửa) và một số mong đợi đã cũ trong `SaveTests`. Cả game cao nhất: 119.148 tam giác (khu 3, m 131), 119 lô (khu 6, m 59, và sảnh sau cửa hàng giày), 29 lượt vật liệu (khu 9, m 67, và khu 3, m 18), 191 hạt (vạch đích) | `test-results/sr47-edit-2.xml`, `test-results/sr47-play-2.xml` |
| Nhập tệp, dựng cảnh, kiểm toán, shader và ảnh, SR-47 (2026-12-29) | 19 khu, 2.922 vật, 567 lô, 0 khối xám; kiểm toán xong; 13 shader, 720 chương trình, 0 lỗi | `logs/sr47-art-1.log`, `logs/sr47-world-1.log`, `logs/sr47-audit-1.log`, `logs/sr47-shader-1.log`, `logs/sr47-gate-3.log` |
| **Luật chơi ngoài Unity, bản cuối SR-46** (2026-12-29, 1.000 lượt) | 1332/1332 luật chơi và 386/386 bài về sàn, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| **EditMode và PlayMode, bản cuối SR-46** (2026-12-29 06:10, nộp 06:11) | EditMode 2236/2236, PlayMode 603/603 (56 phút); khu 9 cao nhất: 112.952 tam giác ở m 35, 101 lô ở m 10, 29 lượt vật liệu ở m 67, 162 hạt ở m 404; vạch đích 191 hạt; đỉnh Crown 66.070 tam giác, 55 lô; cả game: 119.148 tam giác (khu 3, m 131), 120 lô (khu 6, m 59, đúng bằng mức trần) | `test-results/sr46-edit-3.xml`, `test-results/sr46-play-5.xml` |
| Nhập tệp, dựng cảnh, kiểm toán, shader và ảnh, SR-46 (2026-12-29) | 140 mô hình, 49 âm thanh, 4 ảnh, 0 lỗi; 19 khu, 2.939 vật, 577 lô, 0 khối xám; kiểm toán xong; 672 chương trình shader, 0 lỗi | `logs/sr46-art-1.log`, `logs/sr46-world-2.log`, `logs/sr46-audit-2.log`, `logs/sr46-shader-3.log`, `logs/sr46-gate-6.log` |
| **Luật chơi ngoài Unity, bản cuối SR-45** (2026-12-28 23:50, 1.000 lượt) | 1183/1183 luật chơi và 333/333 bài về sàn, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| **EditMode và PlayMode, bản cuối SR-45** (2026-12-29 00:21, nộp 00:22) | EditMode 1984/1984, PlayMode 541/541 (41 phút); khu 8 cao nhất: 73.180 tam giác ở m 75, 89 lô ở m 91, 24 lượt vật liệu, 96 hạt; các số cao nhất của cả game giữ như SR-44 (khu 3, khu 6 và sảnh) | `test-results/sr45-edit-3.xml`, `test-results/sr45-play-3.xml` |
| Nhập tệp, dựng cảnh, kiểm toán, shader và ảnh, SR-45 (2026-12-28) | 132 mô hình, 42 âm thanh, 4 ảnh, 0 lỗi; 17 khu, 2.057 vật, 514 lô, 0 khối xám; kiểm toán xong; 672 chương trình shader, 0 lỗi | `logs/sr45-art-1.log`, `logs/sr45-world-3.log`, `logs/sr45-audit-1.log`, `logs/sr45-shader-1.log`, `zones/zone8-*.png` |
| **Luật chơi ngoài Unity, bản cuối SR-44** (2026-12-28 19:59, 1.000 lượt) | 1084/1084 luật chơi và 332/332 bài về sàn, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| **EditMode và PlayMode, bản cuối SR-44** (2026-12-28 20:04, nộp 20:05) | EditMode 1880/1880, PlayMode 494/494 (38 phút); số cao nhất: khu 3 119.148 tam giác ở m 131 (sát giới hạn 120.000), khu 6 120 lô ở m 59 (đúng bằng giới hạn 120), sảnh 119 lô khi mở cửa hàng giày; khu 7 71.992 tam giác ở m 141, 80 lô ở m 92 | `test-results/sr44-edit-2.xml`, `test-results/sr44-play-3.xml` |
| Nhập tệp, dựng cảnh, kiểm toán, shader và ảnh, SR-44 (2026-12-28) | 126 mô hình, 41 âm thanh, 4 ảnh, 0 lỗi; 15 khu, 1.677 vật, 468 lô, 0 khối xám; kiểm toán xong; 672 chương trình shader, 0 lỗi | `logs/sr44-art-3.log`, `logs/sr44-world-5.log`, `logs/sr44-audit-1.log`, `logs/sr44-shader-2.log`, `zones/zone7-*.png` |
| **Luật chơi ngoài Unity, bản cuối SR-43** (2026-12-28 15:51, 1.000 lượt) | 1029/1029 luật chơi và 324/324 bài về sàn, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| **EditMode và PlayMode, bản cuối SR-43** (2026-12-28 15:56, nộp 15:57) | EditMode 1783/1783, PlayMode 470/470 (35 phút); số cao nhất: khu 3 119.144 tam giác ở m 131 (sát giới hạn 120.000) và 118 lô ở m 34, sảnh 119 lô khi mở cửa hàng giày; khu 6 80.194 tam giác ở m 117, 118 lô ở m 51 | `test-results/sr43-edit-1.xml`, `test-results/sr43-play-3.xml` |
| Nhập tệp, dựng cảnh, kiểm toán, shader và ảnh, SR-43 (2026-12-28) | 125 mô hình, 39 âm thanh, 0 lỗi; 13 khu, 1.499 vật, 438 lô, 0 khối xám; kiểm toán xong; 672 chương trình shader, 0 lỗi | `logs/sr43-import-2.log`, `logs/sr43-world-3.log`, `logs/sr43-audit-1.log`, `logs/sr43-shader-1.log`, `zones/zone6-*.png` |
| **Luật chơi ngoài Unity, bản cuối SR-42** (2026-12-28, 1.000 lượt) | 945/945 luật chơi và 324/324 bài về sàn, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| **EditMode và PlayMode, bản cuối SR-42** (2026-12-28 11:55, nộp 11:56) | EditMode 1689/1689, PlayMode 434/434 (30 phút); số cao nhất: khu 3 118.853 tam giác ở m 51 (giới hạn 120.000), sảnh 119 lô khi mở cửa hàng giày (giới hạn 120); khu 5 91.981 tam giác, 81 lô | `test-results/sr42-edit-3.xml`, `test-results/sr42-play-2.xml` |
| Nhập tệp, dựng cảnh, kiểm toán, shader và ảnh, SR-42 (2026-12-28) | 108 mô hình, 36 âm thanh, 0 lỗi; 11 khu, 1.188 vật, 327 lô, 0 khối xám; kiểm toán xong; 560 chương trình shader, 0 lỗi | `logs/sr42-import-2.log`, `logs/sr42-world-3.log`, `logs/sr42-audit-2.log`, `logs/sr42-shaders-2.log`, `zones/zone5-*.png` |
| **Luật chơi ngoài Unity, bản cuối SR-41** (2026-12-28 09:10, 1.000 lượt) | 870/870 luật chơi và 324/324 bài về sàn, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| **EditMode và PlayMode, bản cuối SR-41** (2026-12-28 09:17, nộp 09:18) | EditMode 1614/1614, PlayMode 404/404 (25 phút); số cao nhất: khu 3 119.463 tam giác ở m 51 (sát giới hạn 120.000) và 118 lô ở m 34; khu 4 87.943 tam giác, 89 lô | `test-results/sr41-edit-3.xml`, `test-results/sr41-play-4.xml` |
| Nhập tệp, dựng cảnh, kiểm toán, shader và ảnh, SR-41 (2026-12-28) | 97 mô hình, 33 âm thanh, 0 lỗi; 9 khu, 1.052 vật, 286 lô, 0 khối xám; kiểm toán sạch; 480 chương trình shader, 0 lỗi | `logs/sr41-import-5.log`, `logs/sr41-world-13.log`, `logs/sr41-audit-12.log`, `logs/sr41-shaders-4.log`, `zones/zone4-*.png` |
| **Luật chơi ngoài Unity, bản cuối SR-40** (2026-12-27 23:32, 1.000 lượt) | 805/805, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| **EditMode và PlayMode, bản cuối SR-40** (2026-12-27 23:54, nộp 23:55) | EditMode 1542/1542, PlayMode 367/367 (21 phút); số cao nhất: sảnh 119 lô, khu 2 113.687 tam giác, khu 3 116 lô, mọi chỗ dưới giới hạn | `test-results/sr40-edit-2.xml`, `test-results/sr40-play-1.xml` |
| Nhập tệp, dựng cảnh và kiểm toán, SR-40 (2026-12-27) | 7 khu, 733 vật, 240 lô, 0 khối xám; kiểm toán sạch; ảnh mười sàn | `logs/sr40-art-1.log`, `logs/sr40-world-1.log`, `logs/sr40-audit-1.log`, `gate-a/` |
| Luật chơi ngoài Unity, SR-22 (2026-12-27 17:54) | 639/639, cả hai chế độ số thực; biên dịch 23/23 | chạy lại bằng `DevTools/domain_tests.sh` |
| Nhập âm thanh, dựng cảnh và kiểm toán, SR-22 (2026-12-27) | 31 âm thanh, 0 lỗi; 7 khu, 733 vật, 240 lô, 0 khối xám; kiểm toán sạch | `logs/sr22-import-1.log`, `logs/sr22-world-1.log`, `logs/sr22-audit-1.log` |
| **EditMode và PlayMode, bản cuối SR-22** (2026-12-27 18:30, nộp 18:38) | EditMode 1249/1249, PlayMode 348/348; kiểm luật chạy lại sau đó 639/639 ở cả hai chế độ số thực | `test-results/sr22-edit-1.xml`, `test-results/sr22-play-2.xml` |
| **EditMode và PlayMode, bản cuối SR-21** (2026-12-27 17:21, nộp 17:30) | EditMode 1235/1235, PlayMode 333/333; số cao nhất ở sảnh sau thẻ Overdrive: 118 lô và 108.927 tam giác | `test-results/sr21-edit-4.xml`, `test-results/sr21-play-5.xml` |
| Ảnh màn hình mới, SR-21 | cài đặt ba thẻ, hai câu hỏi xóa tiến độ, lời chỉ dẫn, thanh an toàn, dấu báo thường và đậm, Overdrive, khu nhà trước và sau | `u3/menus/*.jpg`, `u3/marks/*.png` |
| **EditMode và PlayMode, bản cuối SR-20** (2026-12-27 11:57, nộp 11:58) | EditMode 893/893, PlayMode 301/301; cửa hàng vệt mở trong sảnh 117 lô và 114.410 tam giác, cửa hàng giày 119 lô và 106.683 | `test-results/sr20-edit-5.xml`, `test-results/sr20-play-4.xml` |
| Ảnh màn hình mới, SR-20 | màn hình chính, bản đồ, hai cửa hàng, sảnh, tám đôi giày, sáu vệt | `u3/menus/*.jpg` |
| **EditMode, bản cuối SR-04** (2026-12-27 01:12) | 766/766 | `test-results/sr04-edit-2.xml` |
| **PlayMode, bản cuối SR-04** (2026-12-27 01:28) | 286/286, thêm 34 bài so với SR-03 | `test-results/sr04-play-6.xml` |
| **EditMode, bản cuối SR-03** (2026-12-26 23:32) | 766/766 | `test-results/sr03-edit-1.xml` |
| **PlayMode, bản cuối SR-03** (2026-12-26 23:28) | 252/252 | `test-results/sr03-play-7.xml` |
| Tự chơi và ảnh trước/sau, SR-03 | 13/13 mục, 219 giây, 1 lần ngã, 1 lần bị giẫm; 16 cặp ảnh | `u2/play/timeline.json`, `u2/sr03/pairs/` |
| **EditMode, bản cuối SR-12** (2026-12-26 20:32) | 764/764 | `test-results/sr12-edit-2.xml` |
| **PlayMode, bản cuối SR-12** (2026-12-26 20:27) | 207/207 | `test-results/sr12-play-4.xml` |
| Tự chơi, SR-12 | 13/13 mục, 219 giây, 1 lần ngã, 1 lần bị giẫm, 10 hàng lốp lăn qua khu 3, cất 8 huy chương ở quảng trường 3 | `u2/play/timeline.json` |
| Ảnh so với tranh thiết kế, SR-12 | 211 ảnh, thêm `hill-crew` cạnh tranh 08; tranh 06 và 07 có bạn chạy quanh Tavi. Vẫn chỉ một số đo ngoài kế hoạch: `zone1-run-up-player`, có từ SR-10 | `u2/sheet-beside-concepts.png`, `u2/hill-crew*.jpg` |
| **EditMode, bản cuối SR-11** (2026-12-26 15:10) | 752/752 | `test-results/sr11b-edit-1.xml` |
| **PlayMode, bản cuối SR-11** (2026-12-26 15:23) | 205/205 | `test-results/sr11b-play-4.xml` |
| **EditMode, bản cuối SR-10** (2026-12-25 14:08) | 687/687 | `test-results/sr10-edit2.xml` |
| **PlayMode, bản cuối SR-10** (2026-12-25 14:18) | 174/174 | `test-results/sr10-play4.xml` |
| **Sau khi chuyển sang `AI-Game-Projects`** (2026-12-26 09:43 đến 09:56) | EditMode 687/687, PlayMode 174/174 | `test-results/games-home-editmode-1.xml`, `test-results/games-home-playmode-1.xml` |
| Kiểm toán cảnh, SR-11 (2026-12-26 14:21) | sạch, đối chiếu 111.833 điểm | `logs/sr11b-audit-3.log` |
| Tự chơi, SR-11 | 13/13 mục, 219 giây, 1 lần ngã, 1 lần bị giẫm, 10 hàng lốp lăn qua, cất 8 huy chương ở quảng trường 3 | `u2/play/timeline.json` |
| Ngân sách vẽ, có giao diện, SR-11 | số cao nhất ở điểm 11 mục 7; mọi chỗ đo đều dưới giới hạn | trong kết quả PlayMode |
| Ảnh so với tranh thiết kế, SR-11 | 207 ảnh, có tiếng Việt, tạm dừng, cài đặt, sân đủ bốn ô, dốc lốp, chỗ trú, cổng đóng ở quảng trường 3. Ngoài kế hoạch một số đo: ảnh `zone1-run-up-player` có lượng tuyết 0,554, giới hạn 0,55 (có từ SR-10) | `u2/hill-*.jpg`, `u2/sheet-beside-concepts.png`, `u2/play/*.jpg`, `u2/vi-*.jpg` |
| U1, để đối chiếu (2026-12-24) | EditMode 637/637, PlayMode 155/155 | `test-results/u1-fix-edit3.xml`, `test-results/u1-fix-play5.xml`, ảnh ở `u1/` |

**Trên iPhone thật (2026-12-28 14:56):** theo yêu cầu của chủ dự án, một bản có khu 1 đến khu 6 (trạng thái 13:07, trước ba sửa lỗi hiếm ở mục 3.18) đã cài lên iPhone 15 Pro Max; chủ dự án báo "Chạy được". Bản này dựng từ một bản sao, không từ thư mục game; tệp và lệnh ở `artifacts/speed-runner-unity/iphone/`.

**Chưa kiểm:** mọi con số trên điện thoại (tốc độ khung hình, cảm giác chạm, rung, nóng máy, bộ nhớ). Chưa có ý kiến sau khi chơi thử. Thoát và mở lại game đã có bài kiểm tự động (`ReopenTests`), chưa ai làm bằng tay.

**Ngưỡng đã đổi trong bước sửa lỗi:** có bạn chạy trong hình ở phiên đầu 92% → 90% (đúng tiêu chí A3 của thiết kế); số bạn chạy ở sân trong bài kiểm bộ nhớ 6 → 5; tốc độ xoay camera 170 → 180 độ mỗi giây; bài kiểm bộ nhớ cho phép 30/240 bước.

## 7. Lỗi và điểm còn mở

Không có lỗi chặn. Điểm 1 đến 12 theo lượt soát thứ hai của U1 (`Handoff/reports/20-second-look.json`), điểm 13 đến 16 theo hai lượt rà soát của SR-10, điểm 18 đến 20 theo hai lượt rà soát phần 2 của SR-11, điểm 23 tìm ra trong SR-03. Số của các điểm giữ nguyên, nên danh sách có chỗ trống.

**Đã sửa:** gờ tuyết quanh bệ huy chương; cảm giác thưởng khi cất huy chương; hình trên phím ở xa; khăn của Tavi; màn hình đầu ở sảnh; chữ giải thích ở hàng rào cuối; bạn chạy ở khu 1 kể cả cấp cao; ngân sách vẽ có tính giao diện; bài kiểm bấm các nút; bài kiểm lưu và tệp dự phòng; rác bộ nhớ mỗi bước; tạm dừng khi mất tiêu điểm; Playtest không còn vào bản build; điểm 17 (tuyết, tiếng và rung của cú đáp lặp lại dưới bảng kết quả khi Klonk bật chân về trúng Tavi); và trong SR-03 (mục 3.9) điểm 1 (mặt Klonk; cấp 52 mới được một phần), 2 (cảnh bị giẫm), 4 (đảo che Tavi khi ngã), 5 (bạn chạy hóa chấm gần camera), 6 (mép cột sáng ở bệ), 7 (bảng thưởng che bạn chạy ăn mừng); và trong SR-04 (mục 3.10) điểm 9 (rác bộ nhớ khi Tavi đang chạy trong cảnh thật) và 10 (khung hình không đều), nay đều có bài kiểm; và ngày 2026-12-27 điểm 23 (nhảy trên dốc thì rơi xuyên qua dốc, mục 3.11).

**Còn mở, nhỏ**

3. Sân vắng hơn khu 1, rõ nhất ở ô D và quảng trường 2 từ cấp 34 (số đo ở mục 3.4).
8. BANK và GO FOR hiện hai lần ở quảng trường; biển hàng rào bị che. ("+3" trong sân nay đúng: quảng trường 2 trả 3 huy chương.)
11. Ngân sách còn ít chỗ, số cao nhất đo ngày 2026-12-26 khi đã có bạn chạy trên dốc: sảnh 113/120 lô, sân 115/120 lô và 116.016/120.000 tam giác, dốc 115/120 lô và 113.060 tam giác (bốn bạn chạy, 13 chiếc lốp). Khu 4 cần tính trước.
12. Dọn: `Domain/NumberText.cs` là tệp thừa; tài liệu thiết kế lệch với mã ở vài con số (danh sách trong `Handoff/reports/19-repair-in-unity.json`).
13. Một bạn chạy đứng cạnh vòng khóa có thể che một phần mép gần của vòng (`u2/yard-spring-player.jpg`); phần còn lại và mọi mấu của vòng vẫn thấy rõ.
14. Đám tuyết tung quanh chiếc ủng bị kẹt gần như không thấy (`snow-tiers.json`, `puff-cloud`), có từ U1; thuộc bộ tuyết đã duyệt nên chưa đổi.
15. Khi đi bộ trong sân, một dải phím cách 10 m có thể đổi chi tiết hơi rõ (cạnh vát và tuyết đọng hiện cùng lúc); ảnh tĩnh không cho thấy, cần người chơi thử nhìn.
16. Hàng sau của khán đài còn góc cạnh khi nhìn gần; số "+" có lúc nằm đè lên mặt hoặc mấu vòng trong một khoảnh khắc.
18. Màu mặt phím ở khu 3 chỉ được đo ở mét 62 và 88. Ở tám mét đầu của dốc ánh sáng còn đang chuyển (đỏ lệch 13 trên 255, giới hạn 12), và ở mét 12 đến 19 bóng của máy nhấc nằm trên sàn (đỏ thấp hơn 35 đến 51). Kế hoạch muốn màu đúng trong mọi ánh sáng.
19. Khi Klonk nhắm sớm vào người chạy nhanh, vòng có thể nằm sau hàng rào của ô đó. Bạn chạy tính vòng theo chỗ nó nằm (`CrewBrain.NoticeLock`), nên nếu Tavi dừng lại và thoát, có bạn chờ lâu hơn trong ô này hoặc đi luôn qua ô sau. Cách tính có từ SR-10; điểm này do rà soát tính ra, chưa thấy trong game.
20. Hàng tuyết dọc hai bên lốp đúng chữ của thiết kế ("a low line of snow at both sides") nhưng mảnh hơn nhiều so với đám tuyết trong tranh 08. Cỡ hạt nằm trong bộ tuyết đã duyệt (`snow-tiers.json`, `tyre`) nên chưa đổi.

21. Trên dốc Tavi chạy một mình nhiều hơn thiết kế muốn (90% ở từng lượt): người chơi mẫu 86 đến 87%, máy tự chơi chạy một mạch khoảng 62% ở cấp 8; quãng dài nhất 10,6 giây. Bảng ở mục 3.8. Với người chơi mẫu, ở cấp 12 còn 68%, từ cấp 17 khoảng 61%. Người chơi tập kỹ ở sảnh tới dốc ở khoảng cấp này, nên đáng xem lại khi có người thật chơi thử.
22. Thời gian tính của bạn chạy trên dốc mới đo trên máy này, chưa đo trên điện thoại (mục tiêu 0,3 mili giây mỗi khung hình cho cả tám).
24. Hai ghim bản đồ đứng sát nhau chỉ có vùng chạm 108 điểm, thiết kế muốn 168 (mục 3.12, quyết định 10). Cần ngón tay thật trên điện thoại.
25. Khi Tavi đi ngang chỗ trú đúng lúc bạn chạy vào, hai người có thể lồng vào nhau: 8 trên 3.000 lần, lâu nhất 1,9 giây. Khi Tavi định vào chỗ trú thì không xảy ra (363 lần thử).
26. Bản đồ và màn hình chính ở tỉ lệ 4 : 3 do Factory tự xếp chỗ, thiết kế không có tranh (mục 3.12, quyết định 8).
27. Đổi "Nguy hiểm chậm lại" ở giữa khu thì phải tới khu kế tiếp hoặc lượt sau mới có tác dụng; màn hình cài đặt không nói điều này.
28. Rung, nút lớn và nút nhảy bên trái mới có bài kiểm tự động, chưa có ngón tay thật trên điện thoại.
29. Hai ảnh của cùng một khoảnh khắc lệch nhau ở những điểm ảnh đơn lẻ dọc mép phím, khoảng 0,2% khung hình (đo trên máy Mac, `u3/marks/`). Trên ảnh không ai thấy; cần nhìn trên điện thoại xem mép phím có lấp lánh khi Tavi đứng yên không.
30. Chưa ai nghe âm thanh: độ lớn giữa các tiếng, giai điệu, có mệt tai sau mười phút không. Trên điện thoại còn phải xem độ trễ của tiếng, loa nhỏ, và khi có cuộc gọi hoặc nhạc của ứng dụng khác.
31. Khu 4: khi chạy từ sảnh, khoảng một phần sáu số lượt có hơn 5 giây không thấy bạn chạy nào, dài nhất 19,4 giây; thiết kế muốn không bao giờ quá 5 giây. Bảng và nguyên nhân ở mục 3.16. Đo lại ở SR-47 (mục 3.22): 65 trên 377 lượt từ sảnh, dài nhất 15,7 giây (18,3 giây ở kiểu số của Unity Editor). Khu 2 và 3 cũng có lượt quá 5 giây. Giữ luật; chủ dự án quyết sau khi chơi thử.

**Chờ chủ dự án quyết**
- Bạn chạy trên dốc: thiết kế muốn có người trong tầm nhìn 90% thời gian ở từng lượt. Đo được trung bình 86 đến 87% với người chơi mẫu có dừng nghỉ, khoảng 78% với máy tự chơi dừng 3 giây ở quảng trường và khoảng 62% khi nó chạy một mạch. Chấp nhận, hay nới luật công bằng của thiết kế để chỉnh tiếp?
- Giữ hay bỏ luật người chạy sau Tavi đọc hàng lốp nhanh hơn (mục 3.8).
- Mặt Klonk ở cấp cao: chấp nhận như bây giờ (bảng ở mục 3.9), hay cho máy quay ngước lên thêm tới 10 độ khi Klonk giẫm gần. Tính trên bản sao thì cách đó cho khoảng 79 đến 90% ở cấp thấp và 65% ở cấp 52, nhưng nó đổi góc máy đã duyệt nên chưa làm.
- Bạn chạy sát máy quay: đang mờ hẳn ở 5,5 m và hiện lại ở 6,5 m; mục 7 của `AI_CO_PLAYERS.md` ghi mờ dần từ 7 tới 4 m. Theo đúng chữ thì lại có người đứng yên thành hình chấm.
- Tavi lăn xa 1,7 m sau mỗi cú trúng đòn, kể cả lốp; thiết kế không ghi số.
- Cột sáng ở bệ rất nhạt (khoảng 6% độ đục). Giữ, hay làm đậm hơn nay khi nó không còn chạm vào ai?
- Ai thường thắng: hiện Tavi về cổng đầu tiên trong 766/1.000 lượt mô phỏng.
- Tên cổng khu 1 khi chọn tiếng Việt: hiện vẫn là "WARM-UP WAY".
- Máy phát ở sảnh khi Overdrive sẵn sàng: ổ khóa biến mất (như bây giờ), hay sửa mô hình để thấy nó bật mở?
- "Nguy hiểm chậm lại" làm Klonk dễ chạy thoát hơn từ cấp 15 (bình thường cấp 22). Giữ, hay để Klonk giữ tầm với?
- Hàng phím đầu và cuối mỗi đảo không có chữ (đúng thiết kế đã duyệt).
- Ủng Klonk cao 1,6 m (theo chữ) hay khoảng 2,26 m (theo tranh); huy chương một hay hai cánh.
- Duyệt bản ghi asset; phông Kanit; cập nhật Unity CLI 1.4.0.
- Commit Speed Runner vào Git.

## 8. Skill và agent cần dùng

- **Agent** (`.claude/agents/`): `unity-developer` (lane A, người duy nhất chạy Unity), `qa-tester`, `reviewer`, `debugger`, `art-creator`, `optimization-specialist`, `ui-ux-designer`; thêm `audio-designer` cho U3, `build-release` và `device-operator` cho U4.
- **Skill** (`.claude/skills/`): `gamefactory-3d`, `-csharp`, `-scene`, `-testing`, `-ui`, `-level`, `-assets`, `-optimization`, `-debugging`, `-review`; `gamefactory-build` cho U4. Skill Unity: `unity-cli`, `fix-3d-physics-collisions`, `light-scene`, `optimize-audio`.
- **Chạy Unity:** lần lượt `acquire`, `run`, `release` của `tools/unity_lock.py`, mỗi lệnh gọi riêng, đứng tại thư mục gốc. Dạng lệnh chính xác: `Handoff/unity-commands.md`.

## 9. Bước tiếp theo và tiêu chí nhận

1. **Kiểm quyền truy cập, chỉ đọc (SR-01).** Đạt khi: thư mục làm việc là thư mục gốc chính; `shasum -a 256 -c` với `Handoff/manifest.sha256` không báo lỗi nào; đọc được trạng thái khóa Unity; `DevTools/compile.sh` báo 23/23; không tệp nguồn nào đổi.
2. **Xác nhận U1 (SR-02): đã đạt lúc 18:45 ngày 2026-12-24.** Không cần làm lại, trừ khi SR-01 thấy tệp đã đổi.
3. **Chủ dự án duyệt U1 (SR-05): đã đạt 2026-12-25 10:34.**
4. **SR-10, khu 2 Klonk's Yard đầy đủ: đã làm xong và được duyệt trên web ngày 2026-12-25** (mục 3.4 và 3.5).
5. **SR-11, khu 3 Tumble Hill: đã làm xong và được duyệt trên web ngày 2026-12-26** (mục 3.6 và 3.7). Các việc sau đi theo `docs/WHALEHUB_PORTFOLIO.md` của Factory. Quy trình `speed-runner-continuation` (sáu việc, ba lần duyệt) đã phát hành phiên bản 1 và có đúng một lượt chạy từ 16:09 ngày 2026-12-26, mã lượt `01a2b19c-f0ef-7e57-be1f-f513ecbc13da`; không tạo lượt thứ hai. Từ lượt này, người duyệt mọi bước duyệt trên web.
6. **SR-12, phần còn lại của U2: đã làm xong và được duyệt trên web ngày 2026-12-26** (mục 3.8).
7. **SR-03 và SR-04, dưới một lần duyệt cột mốc `duyet-qa`** (chủ dự án đã duyệt bằng lệnh `milestone-approve` ngày 2026-12-26). SR-03, các điểm hình ảnh còn mở, làm xong ngày 2026-12-26 (mục 3.9). SR-04, các bài kiểm còn thiếu, làm xong ngày 2026-12-27 (mục 3.10). Chủ dự án đã duyệt cả hai trên web lúc 08:02 ngày 2026-12-27.
8. **U3 (SR-20, SR-21, SR-22)**, dưới lần duyệt cột mốc `duyet-u3` (chủ dự án đã chạy `milestone-approve` ngày 2026-12-27, hạn bảy ngày), theo `UNITY_PLAN.md` mục 1.3 và 9. Ngày 2026-12-27 chủ dự án nói rõ: Factory tự quyết các bước ở giữa, chủ dự án chỉ duyệt thiết kế và chơi thử khi đã làm xong. Bước `duyet-u3` vẫn do chủ dự án quyết trên web, sau khi chơi và nghe thử. SR-20 làm xong ngày 2026-12-27 (mục 3.12), SR-21 (cài đặt đủ ba thẻ, hướng dẫn, trợ giúp, đường phím dẫn, Overdrive bậc 1) cùng ngày (mục 3.13), SR-22 (âm thanh và hai bản nhạc) cùng ngày (mục 3.14). **Chủ dự án duyệt `duyet-u3` lúc 19:25 cùng ngày** (trả lời "duyệt U3" trong phiên, phiên bấm giúp trên web, không kèm góp ý); cả ba việc đã đóng trên máy. Các quyết định Factory tự lấy (mục 3.12 đến 3.14) giữ nguyên; các câu hỏi ở mục 7 vẫn mở.
9. **Khu 4 đến 9 (SR-40 đến SR-47)**, dưới lần duyệt cột mốc `duyet-chin-khu` (chủ dự án đã chạy `milestone-approve` khoảng 20:25 ngày 2026-12-27, hạn bảy ngày). Quy trình mới có đúng một lượt chạy, mã `01a2b7a9-0fc2-7916-a11f-d5bc09c435fd`; không tạo lượt thứ hai. Thứ tự: SR-40 phần nền, SR-41 khu 4, SR-42 khu 5, SR-43 khu 6, SR-44 khu 7, SR-45 khu 8, SR-46 khu 9 với đoạn rượt đuổi và màn kết, SR-47 kiểm cả game. Nội dung và tiêu chí từng bước: `docs/designs/speed-runner/zones-4-9/README.md` mục 10 và 12. Mỗi bước cần một bản sao lưu mới trước khi sửa, và kết thúc bằng một game chơi được. Bước `duyet-chin-khu` do chủ dự án quyết trên web sau khi chơi thử. Đã nộp: SR-40, SR-41, SR-42; WhaleHub nhận ngay khi nộp, bước sau mở liền. Sáng 2026-12-28 chủ dự án cho phép viết script và chạy Blender trên máy để làm mảnh của khu 4 đến 9 (không tải, không mua).
   Đã nộp cả tám việc; SR-46 lúc 06:11 và SR-47 lúc 09:04 ngày 2026-12-29. Còn lại bước `duyet-chin-khu`: chủ dự án chơi thử (`Handoff/CHOI_THU.md`), trả lời bốn câu ở mục 5 của tệp đó, rồi quyết trên web. Bản chơi thử cho iPhone chưa dựng: cần chủ dự án đồng ý, rồi tự chạy `artifacts/speed-runner-unity/iphone/ban-choi-thu.sh` của Factory.
10. U4 (bản chạy trên điện thoại): sau khu 9, cần duyệt riêng.

Backlog đầy đủ: `Handoff/backlog.md`.
