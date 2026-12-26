# WA_HANDOFF: Speed Runner

Tệp cục bộ, dành cho phiên Claude nhận việc từ WhaleHub qua bộ nối của Factory để **làm tiếp**, không làm lại từ đầu.

- **Trạng thái tệp:** SR-10 (khu 2) đã làm xong cả hai phần ngày 2026-12-25, xem mục 3.4 và 3.5; chủ dự án duyệt trên web là bước cuối. Việc kế tiếp là SR-11 (khu 3). Cảnh `World.unity` đã dựng lại, khớp với dữ liệu mới. Bản U1 đã duyệt nằm nguyên trong bản sao lưu `20261225-before-SR-10`; bản trước phần 2 ở `20261225-before-SR-10-part2`.
- **Người bàn giao:** phiên Claude Code chính của Speed Runner (`83bc9ec2-eac6-42c8-b07e-24c613d5bd85`).

## 0. Đọc trước tiên

1. **Chỉ làm việc trong thư mục gốc chính:** `/Volumes/PRO-G40/AI-Game-Factory`. Từ 2026-12-26 game nằm cạnh Factory, ở `/Volumes/PRO-G40/AI-Game-Projects/SpeedRunner3D`, có kho Git riêng; `projects/SpeedRunner3D` là tên Factory gọi nó. Danh sách tệp: `Handoff/manifest.sha256`. Bản sao Git riêng (worktree) mà WA Agent tạo từ commit sẽ **không có** dự án này. Nếu thư mục làm việc của bạn không phải thư mục gốc chính: dừng, không tạo lại dự án, báo chủ dự án.
2. **Mỗi lúc chỉ một agent được sửa `projects/SpeedRunner3D`.** Khóa Unity (`tools/unity_lock.py`) lưu trong thư mục gốc của từng bản sao, nên khóa ở worktree không chặn được agent ở thư mục chính.
3. **Không commit, push, stash, reset, checkout, clean hay xóa thay đổi.** Kho không có remote. Bản sao lưu ngoài kho nằm trong `~/Game/AI-Game-Factory-Backups`, mỗi việc có sửa tệp một thư mục; chỉ đọc, không sửa hay xóa.
4. **Không tải mã nguồn, asset, ảnh chụp hay log lên WhaleHub.** Không dùng `wa-task upload`, `wa-task result --file` hoặc `--dir`. Kết quả chỉ là lời tóm tắt và số đếm.
5. Báo cáo với chủ dự án bằng tiếng Việt. Tài liệu kỹ thuật trong kho bằng tiếng Anh.

### 0.1 Kết nối WhaleHub (kiểm 2026-12-24 16:20, cập nhật 2026-12-25)

| Mục | Kết quả |
|---|---|
| WA Agent | 1.0.3, đã ghép máy, nối được máy chủ, đã đăng ký kho `ai-game-factory` |
| MCP `wa` | Đã thêm vào Claude Code (cấp người dùng), 28 công cụ. Chủ dự án đã đổi sang tài khoản khác lúc 16:20; tài khoản dùng bây giờ sở hữu hai workspace **Game Roblox** và **Apps**. Nếu `whoami` không cho thấy hai workspace này: dừng, đang sai tài khoản. Chưa thêm vào Codex |
| Workspace máy này đã ghép | **Game Roblox** (dự án Game 3D), theo phiên chỉ đọc |
| Dự án cho Speed Runner | **Có**: `speed-runner`, workspace Game Roblox. Agent `factory-local` (runtime `manual`), không ghép runner, 13 ticket nháp chỉ để theo dõi. SR-01 đã chạy trọn vòng và được duyệt ngày 2026-12-25 |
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
- Vẫn phải hỏi trước mỗi lần: commit, push, build hoặc cài lên điện thoại, cài gói, tải về, mua, tạo asset trả phí (gồm Meshy), phát hành.

## 2. Đường dẫn chính xác

| Mục | Đường dẫn |
|---|---|
| Kho | `/Volumes/PRO-G40/AI-Game-Factory` (nhánh `main`, HEAD `d93f21b` lúc 18:03 ngày 2026-12-24, không commit nào chứa Speed Runner, không có remote) |
| Dự án Unity (P) | `/Volumes/PRO-G40/AI-Game-Projects/SpeedRunner3D` |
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
| **U2** | Khu 2 và 3 đầy đủ | Khu 2 xong (SR-10), chờ chủ dự án duyệt; khu 3 là SR-11 và SR-12, chưa làm |
| U3 | Màn hình chính, giày, vệt, bản đồ, cài đặt đủ, âm thanh | Chưa làm |
| U4 | Build điện thoại | Chưa làm, cần duyệt riêng |

### 3.2 U1 đã có
- 14 assembly, khoảng 38.000 dòng C#, 62 tệp kiểm thử. Luật chơi thuần C# trong `Scripts/Domain`.
- Cảnh `Assets/Game/Scenes/World.unity` do `WorldBuilder.BuildWorld` tạo. Không sửa YAML bằng tay.
- Asset tự làm bằng script Blender trong `ArtSource/blender`; mọi bản ghi còn là "candidate". Chỉ con người được chuyển sang "approved".
- Người chơi tự động chạy hết vòng chơi: 11/11 mục, 184 giây.
- **Chưa có âm thanh nào** (kế hoạch để ở U3).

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

## 4. Tệp liên quan

Mọi tệp dưới P và `docs/designs/speed-runner` đều chưa commit. Danh sách đầy đủ kèm mã SHA-256: `Handoff/manifest.sha256` (tạo ở điểm dừng an toàn; đường dẫn tính từ thư mục gốc của kho).

| Phần | Nơi |
|---|---|
| Luật chơi, bạn chạy, Klonk | `Assets/Game/Scripts/Domain/` (`CrewDirector*.cs`, `CrewBrain*.cs`, `KlonkClock.cs`, `DangerClock.cs`, `RunnerMotion.cs`) |
| Điều phối trò chơi | `Assets/Game/Scripts/Gameplay/` (`RunSession.cs`, `GameModule.cs`, `HudPresenter.cs`, `ProgressService.cs`, `SpeedCamera.cs`) |
| Giao diện, chữ | `Assets/Game/Scripts/UI/`, `Assets/Game/Data/Text/text.json` |
| Sàn phím, tuyết | `Assets/Game/Scripts/{Keys,Floor}/`, `Assets/Game/Shaders/` |
| Tạo cảnh, kiểm toán | `Assets/Game/Scripts/Editor/` (`WorldBuilder.cs`, `WorldColliders.cs`, `Audit.cs`) |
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
| **EditMode, bản cuối SR-10** (2026-12-25 14:08) | 687/687 | `test-results/sr10-edit2.xml` |
| **PlayMode, bản cuối SR-10** (2026-12-25 14:18) | 174/174 | `test-results/sr10-play4.xml` |
| **Sau khi chuyển sang `AI-Game-Projects`** (2026-12-26 09:43 đến 09:56) | EditMode 687/687, PlayMode 174/174 | `test-results/games-home-editmode-1.xml`, `test-results/games-home-playmode-1.xml`; ảnh ở `u2/` vẫn là ảnh của SR-10 |
| Kiểm toán cảnh | sạch, đối chiếu 76.722 điểm | `logs/sr10-audit-2.log` |
| Tự chơi | 12/12 mục, 196 giây, 1 lần ngã, 1 lần bị giẫm, cất 3 huy chương ở quảng trường 2 | `u2/play/timeline.json` |
| Ngân sách vẽ, có giao diện | sảnh 109.303/120.000 tam giác, 113/120 lô; sân 113.047 tam giác, 107 lô | trong kết quả PlayMode |
| Ảnh so với tranh thiết kế | 150 ảnh, có tiếng Việt, tạm dừng, cài đặt, sân đủ bốn ô, cổng đóng | `u2/zone2-beside-06-07.jpg`, `u2/sheet-beside-concepts.png`, `u2/play/*.jpg`, `u2/vi-*.jpg` |
| U1, để đối chiếu (2026-12-24) | EditMode 637/637, PlayMode 155/155 | `test-results/u1-fix-edit3.xml`, `test-results/u1-fix-play5.xml`, ảnh ở `u1/` |

**Chưa kiểm:** mọi thứ trên điện thoại (tốc độ khung hình, cảm giác chạm, rung, nóng máy, bộ nhớ). Chưa có người chơi thử. Chưa thoát và mở lại game bằng tay.

**Ngưỡng đã đổi trong bước sửa lỗi:** có bạn chạy trong hình ở phiên đầu 92% → 90% (đúng tiêu chí A3 của thiết kế); số bạn chạy ở sân trong bài kiểm bộ nhớ 6 → 5; tốc độ xoay camera 170 → 180 độ mỗi giây; bài kiểm bộ nhớ cho phép 30/240 bước.

## 7. Lỗi và điểm còn mở

Không có lỗi chặn. Điểm 1 đến 12 theo lượt soát thứ hai của U1 (`Handoff/reports/20-second-look.json`), điểm 13 đến 16 theo hai lượt rà soát của SR-10.

**Đã sửa:** gờ tuyết quanh bệ huy chương; cảm giác thưởng khi cất huy chương; hình trên phím ở xa; khăn của Tavi; màn hình đầu ở sảnh; chữ giải thích ở hàng rào cuối; bạn chạy ở khu 1 kể cả cấp cao; ngân sách vẽ có tính giao diện; bài kiểm bấm các nút; bài kiểm lưu và tệp dự phòng; rác bộ nhớ mỗi bước; tạm dừng khi mất tiêu điểm; Playtest không còn vào bản build.

**Còn mở, Major (sửa được một phần)**
1. Klonk ở cấp cao: từ khoảng cấp 12 đầu bị cắt ở mép trên khi Klonk đáp gần Tavi (`u1/play/yard-stop.jpg`). Cấp 5 và 6 đã ổn. Chưa có bài kiểm đo mặt Klonk.
2. Cảnh bị giẫm: khung đầu Tavi còn nằm trong mũi ủng, cột gôn trắng đứng chắn phía trước (`u1/play/series-knock-out-every-67ms.jpg`).

**Còn mở, nhỏ**
3. Sân vắng hơn khu 1, rõ nhất ở ô D và quảng trường 2 từ cấp 34 (số đo ở mục 3.4).
4. Sau một kiểu ngã, đảo che Tavi trong 7/89 khung hình; trước là 3/89.
5. Bạn chạy quá gần camera hiện thành chấm trong suốt (`u1/play/gear-panel.jpg`).
6. Mép dưới cột sáng ở bệ còn cắt màu mũ của nhân vật.
7. Bảng thưởng ở màn hình 16:9 che mất bạn chạy ăn mừng.
8. BANK và GO FOR hiện hai lần ở quảng trường; biển hàng rào bị che. ("+3" trong sân nay đúng: quảng trường 2 trả 3 huy chương.)
9. Bài kiểm rác bộ nhớ trong cảnh thật đo khi Tavi đứng yên. Lúc chạy trong sân thì có bài kiểm cả bước (`FullStepTests`), ghép riêng, không phải cảnh thật.
10. Mới kiểm ở 30, 45 và 60 khung hình đều; chưa kiểm khung hình không đều.
11. Ngân sách còn ít chỗ: sảnh 113/120 lô, sân 113.047/120.000 tam giác. Khu 3 cần tính trước.
12. Dọn: `Domain/NumberText.cs` là tệp thừa; tài liệu thiết kế lệch với mã ở vài con số (danh sách trong `Handoff/reports/19-repair-in-unity.json`).
13. Một bạn chạy đứng cạnh vòng khóa có thể che một phần mép gần của vòng (`u2/yard-spring-player.jpg`); phần còn lại và mọi mấu của vòng vẫn thấy rõ.
14. Đám tuyết tung quanh chiếc ủng bị kẹt gần như không thấy (`snow-tiers.json`, `puff-cloud`), có từ U1; thuộc bộ tuyết đã duyệt nên chưa đổi.
15. Khi đi bộ trong sân, một dải phím cách 10 m có thể đổi chi tiết hơi rõ (cạnh vát và tuyết đọng hiện cùng lúc); ảnh tĩnh không cho thấy, cần người chơi thử nhìn.
16. Hàng sau của khán đài còn góc cạnh khi nhìn gần; số "+" có lúc nằm đè lên mặt hoặc mấu vòng trong một khoảnh khắc.

**Chờ chủ dự án quyết**
- Đầu Klonk ở cấp cao: đưa camera ra xa hơn mức thiết kế, thu nhỏ Klonk, hay chấp nhận.
- Ai thường thắng: hiện Tavi về cổng đầu tiên trong 766/1.000 lượt mô phỏng.
- Tên cổng khu 1 khi chọn tiếng Việt: hiện vẫn là "WARM-UP WAY".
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
4. **SR-10, khu 2 Klonk's Yard đầy đủ: đã làm xong ngày 2026-12-25** (mục 3.4 và 3.5), chủ dự án duyệt trên web.
5. **SR-11, khu 3 Tumble Hill: việc kế tiếp.** Bắt đầu từ `zone3.json` và số `go.shutFrom` trong `plaza.json` (mở cổng của quảng trường 2). Phạm vi và tiêu chí: `Handoff/backlog.md`, `UNITY_PLAN.md` mục 9. Cần chủ dự án cho phép bắt đầu.
6. **Sửa các điểm còn mở ở mục 7 (SR-03, SR-04).** Đạt khi: từng điểm có ảnh trước và sau hoặc bài kiểm mới, và một người kiểm tra độc lập xác nhận.
7. **Phần còn lại của U2 (SR-12), rồi U3, U4** theo `UNITY_PLAN.md` mục 1.3 và 9. U4 cần duyệt riêng.

Backlog đầy đủ: `Handoff/backlog.md`.
