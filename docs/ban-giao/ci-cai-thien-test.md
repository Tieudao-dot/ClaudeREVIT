# Bàn giao: test bước "cải thiện CI" (14/12/2026)

Nhánh `rvt/ci-cai-thien-test`, tách từ `origin/rvt/ci-cai-thien` @ `cd606fa`. Agent test chưa viết phần nào của bước này.
Chưa chạy trên Windows thật, chưa chạy net48 thật (chỉ biên dịch), chưa xem CI (chờ chủ dự án xem).

## Đã kiểm

### 1. `DeviceStateStore.cs` (mất dòng ghi khi hai phiên Revit cùng ghi)

- Đọc mã: `FairGate` xếp hàng đúng thứ tự, đường hết hạn xử lý đủ (được trao khoá đúng lúc hết hạn vẫn tính là đã vào), không có
  đường nào quên `Exit` (nằm trong `finally`). Không có chờ vô hạn: mọi chờ đều có hạn (`StateLockWait` = 3 giây cho cổng và
  khoá file; đọc thử lại tới hạn đó). Không đọc được thì không ghi (trả bản đọc được để chỗ gọi chạy tiếp, như thiết kế).
- Hai tiến trình thật: viết chương trình thăm dò ngoài repo (4 tiến trình .NET cùng ghi một file, mỗi tiến trình tự đếm số lần
  ghi của mình rồi so). Giữ khoá vài micro giây như dùng thật: 5 lượt x 4 tiến trình x 300 lần ghi, không mất dòng nào.
  Khi một bên giữ khoá rất lâu (callback ngủ 150-300 ms, tổng quá 3 giây) thì bên kia hết hạn chờ và bỏ lượt ghi một cách
  im lặng: đúng thiết kế (không treo), nhưng `FairGate` chỉ công bằng trong một tiến trình; giữa hai tiến trình vẫn là
  khoá file không công bằng. Với add-in thật callback chỉ là sửa vài trường nên khó gặp. Không sửa; ghi lại ở đây.
- Chặn luồng: `Update` chặn luồng gọi tới 3 giây trong trường hợp xấu nhất (như trước bước này, khi khoá file chờ 3 giây). Gọi từ
  `DeviceService.SafeUpdate` (bấm "Đã đọc", `Start`, `CheckBeforeTurn`), nên khi một phiên Revit khác treo giữ khoá thì luồng
  giao diện / luồng khởi động có thể chậm tới ~3 giây rồi chạy tiếp (không treo vô hạn). Thời gian chờ cổng và chờ khoá file
  dùng chung một mốc hết hạn nên không cộng dồn thành 6 giây. Lỗi đọc kéo dài: tối đa 3 giây rồi bỏ lượt ghi, không kẹt.
- Gọi lồng nhau (`Update` trong callback của `Update` cùng file) sẽ chờ hết 3 giây rồi bỏ lượt ghi; không có chỗ nào gọi như vậy
  (kiểm `DeviceService`), và trước bước này khoá file cùng tiến trình cũng không cho vào lần hai.
- net48: chỉ dùng `ConcurrentDictionary`, `LinkedList`, `SemaphoreSlim.Wait(TimeSpan)`, `File.Replace` / `File.Move`: có ở net48. Đã biên dịch ba nền.
- Con số thời gian mới là số kỹ thuật bên trong (3 giây là `DeviceLimits.StateLockWait` có từ trước; 5 / 10 / 20 ms thử lại không
  ai nhìn thấy), không phải số khách thấy.
- Test Device chạy 30 lần liên tiếp trên net10 (174 test mỗi lần): 30 / 30 đạt.

### 2. `build/ci-scope.ps1`, `ci.yml`

- `actionlint` sạch. Chạy script bằng `pwsh` trên kho git thật: before toàn số 0, before rỗng, before không tồn tại (đẩy ép),
  chạy tay có và không `full`, nhánh `rvt/lv1-gop*`: đều rơi về "chạy hết" hoặc mức thường đúng như tài liệu. Shallow clone:
  script tự `git fetch --depth=1 origin <before>` rồi so hai commit (so cây, không cần lịch sử), nên checkout độ sâu 1 vẫn
  đúng; không lấy được thì "chạy hết".
- Chỉ đổi `server/apps-script`: chỉ chạy Node. Bước bị dời in "MOVED TO A FINAL RUN (not a pass)". Không bước kiểm tra nào
  biến mất (`CiScopeTests` đã giữ danh sách). Cổng máy riêng (`CI_ALLOW_INSTALL_TESTS`, `AICHAT_CI_DISPOSABLE_MACHINE`, quyền admin,
  không có Revit thật) còn nguyên ở hai script và ở `if:` của workflow; `runs-on` theo `vars.CI_RUNNER`; `concurrency` giữ;
  không có lệnh xoá cache NuGet hay SDK.

## Lỗi tìm thấy và đã sửa

1. **`ci-scope.ps1` đọc sai tên file có chữ Việt.** `git diff --name-only` in `installer/Hướng dẫn cài.txt` thành
   `"installer/H\306\260\341\273\233ng ..."` (có ngoặc kép, mã bát phân) vì `core.quotepath` mặc định bật. Mẫu `^installer/` không
   khớp: sửa file có dấu trong `installer/` (hay `build/`, `src/AIchatREVIT.Chat/`...) **không bật bước nặng** tương ứng (hướng
   nguy hiểm: bước nặng im lặng bị dời), còn file `docs/` hoặc `server/apps-script/` có dấu bị coi là cần build .NET. Sửa: gọi
   `git -c core.quotepath=false diff --name-only -z` rồi tách theo ký tự NUL. Thêm test
   `CiScopeTests.Scope_ReadsFileNamesWithVietnameseLettersAndSpacesFromGit` dựng kho git tạm có tên file chữ Việt và dấu cách;
   thử bản script cũ thì test đỏ, bản mới xanh.

## Điều còn lo (không sửa, ghi lại)

- **Lần đẩy bị huỷ che bước nặng.** Phạm vi tính theo lần đẩy ngay trước. Lần đẩy 1 đổi `installer/` bị lần đẩy 2 (chỉ đổi file
  khác) huỷ qua `concurrency`: bước thử cài không bao giờ chạy cho thay đổi của lần 1 cho tới lần chốt. Đã thêm lưu ý vào
  `docs/huong-dan-may-ci-rieng.md` mục 10 (luôn chạy lần chốt trước khi tin bản cài). Cách chặt hơn (so với commit gốc của nhánh)
  là việc thiết kế lại, chưa làm.
- Khoá file giữa hai tiến trình vẫn không công bằng (xem mục 1); bỏ lượt ghi im lặng khi một phiên khác giữ khoá quá 3 giây.
- Bước thử ký (tự ký, chứng thư tạo trong `Cert:\CurrentUser\My` của tài khoản runner rồi xoá trong `finally`) không có cổng
  máy riêng; chạy được trên máy có Revit thật nhưng chỉ chạm kho chứng thư của tài khoản runner. Hướng dẫn đã xếp nó vào nhóm
  an toàn cùng build; nếu muốn nghiêm hơn thì thêm điều kiện `CI_ALLOW_INSTALL_TESTS`.

## Hướng dẫn máy riêng (`docs/huong-dan-may-ci-rieng.md`)

Đọc như người không rành kỹ thuật: các bước đủ thứ tự (cài công cụ, tài khoản riêng, đăng ký runner, kiểm Idle, chống ngủ, đặt
biến), cảnh báo rõ nhóm thử cài chỉ chạy trên máy sạch không có Revit, nhắc ba lần "token dán ở máy, không gửi vào chat".
Không thấy chỗ sai nguy hiểm. Việc thêm: lưu ý đẩy liên tiếp ở trên. Chưa thử trên máy Windows thật.
