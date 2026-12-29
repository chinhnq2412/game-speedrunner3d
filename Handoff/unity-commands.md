# Lệnh Unity cho Speed Runner

Mỗi khối là **một** lần gọi Bash riêng, đứng tại `/Volumes/PRO-G40/AI-Game/AI-Game-Factory`. Hook AG-AUTO v4.2 từ chối lệnh gộp, biến shell, here-doc, `rm` và cờ lạ. Bị từ chối thì tách lệnh hoặc báo lại, không tìm cách đi vòng.

`<LEASE>` và `<FENCE>` lấy từ kết quả của `acquire`. `<NAME>` là tên mới cho mỗi lần chạy. Mỗi lúc chỉ một tiến trình Unity và một tiến trình Blender.

## Khóa

```
python3 -I -B tools/unity_lock.py status --project-path /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d
```

```
python3 -I -B tools/unity_lock.py acquire --project-path /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d --editor-state closed --ttl 1800 --max-duration 28800 --approval "<tối đa 80 ký tự>" --task-id sr-u1 --description "<nội dung>" --file ProjectSettings/ProjectSettings.asset --file ProjectSettings/QualitySettings.asset --file ProjectSettings/EditorBuildSettings.asset
```

`renew` khi chạy lâu; luôn kết thúc bằng `release … --result "<kết quả>"`. Có khóa của người khác thì dừng, không lấy đè.

## Chạy phương thức Editor

```
python3 -I -B tools/unity_lock.py run --project-path /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d --lease <LEASE> --fence <FENCE> -- unity run /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d --timeout 1500 --log-file /Volumes/PRO-G40/AI-Game/AI-Game-Factory/artifacts/speed-runner-unity/logs/<NAME>.log --no-tail -- -executeMethod SpeedRunner.EditorTools.WorldBuilder.BuildWorld > /Volumes/PRO-G40/AI-Game/AI-Game-Factory/artifacts/speed-runner-unity/logs/<NAME>.out 2>&1
```

Phương thức được phép: `ProjectSetup.Apply`, `FloorLabBuilder.Build`, `ArtImport.All`, `ShaderCheck.Run`, `LabCapture.GateA`, `WorldBuilder.BuildWorld`, `Audit.Run`. `Capture.Run` không chạy được qua `unity run`; ảnh do bài PlayMode `CaptureTourTests` chụp.

## Bài kiểm

```
python3 -I -B tools/unity_lock.py run --project-path /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d --lease <LEASE> --fence <FENCE> -- unity test /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d --mode EditMode --output /Volumes/PRO-G40/AI-Game/AI-Game-Factory/artifacts/speed-runner-unity/test-results/<NAME>.xml > /Volumes/PRO-G40/AI-Game/AI-Game-Factory/artifacts/speed-runner-unity/logs/<NAME>.out 2>&1
```

Đổi `EditMode` thành `PlayMode` cho bộ thứ hai. Không dùng `--filter`. EditMode mất khoảng 3 phút, PlayMode khoảng 8 phút.

## Log

Chạy sau mỗi lần dùng Unity, trước khi đọc log:

```
python3 -I -B tools/redact_unity_logs.py /Volumes/PRO-G40/AI-Game/AI-Game-Factory/artifacts/speed-runner-unity/logs/<NAME>.log
```

Chỉ tìm các dòng `[SpeedRunner]`, `error CS`, `Shader error`, `FAILED`, `Exception`. Không in phần đầu log vì có thể chứa mã truy cập.

## Không cần Unity

```
bash /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d/DevTools/compile.sh
```

```
bash /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d/DevTools/domain_tests.sh
```

```
python3 -I -B /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d/DevTools/check_layout.py
```

Thêm `FLOATS=float32` trước `domain_tests.sh` để tính như trên điện thoại; cần chạy cả hai cách.
