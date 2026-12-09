# Bàn giao: ảnh giao diện khung chat (xem trước, chưa phải Revit thật)

Nhánh `rvt/anh-giao-dien`, tách từ `4acd137` (`rvt/gop-gd4-gd5-gd6` cộng quy tắc mới nhất). Chủ dự án chọn "Làm ngay, song
song" ngày 09/12/2026: xem được giao diện AIchatREVIT trên điện thoại trước khi có Revit thật. Máy làm việc là cloud Linux
(không chạy được WPF), nên ảnh chỉ vẽ trên CI Windows.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Chương trình chụp ảnh, bước CI, test | `8925e5a` | Test 1028/1028 (net10.0, Linux). CI `48275249871`: hai lần chạy đỏ vì hai test có sẵn chập chờn (xem mục CI), bước chụp ảnh bị bỏ qua |
| Bước chụp ảnh chạy cả khi test đỏ | `440616a` | CI `48277009316` xanh. Chụp được 16/32 ảnh; cảnh 05, 06 lộ lỗi thanh cuộn (mục "Lỗi tìm được") |
| Sửa lỗi thanh cuộn, test chặn khoá trùng | `c6c7e43` | Test 1029/1029. Bốn đời build 0 cảnh báo. CI `48278265856` xanh, đủ 32/32 ảnh |
| Log báo chữ bị cắt, hạ ngưỡng "ảnh trơn" | `769e30d` | Test 1029/1029 (Linux). CI `48279675202`: bước chụp ảnh đạt hai lần (32/32 ảnh, `exit=0`); bước build và test đỏ cả hai lần vì test có sẵn chập chờn (mục CI) |
| Bàn giao | `eb11285` | Xong lượt đầu (chưa nhìn được ảnh) |
| In ảnh 100% ra log CI (lượt thêm để lấy ảnh, luồng điều phối giao) | `2a69642` | Test 1029/1029 (Linux). CI `48281872849` **xanh toàn bộ** (build, test ba nền, bộ cài, thử cài, PDF, ảnh 32/32); 17 file lấy từ log, đúng số byte và sha256 |
| Xem ảnh, cập nhật bàn giao | commit chỉ sửa tài liệu này | Xong |

## Đã làm gì

- `tests/AIchatREVIT.UiSnapshot/`: chương trình Windows ngoài solution, giống `tests/AIchatREVIT.PdfProbe`, build ba nền
  (net48, net8.0-windows, net10.0-windows); CI chạy bản net8.0-windows. Nó dựng đúng control WPF thật của
  `src/AIchatREVIT.Chat` (`ChatPane`, `FirstRunPanel`, `SkillsPanelView`, `SkillEditorWindow`, `ConfirmWindow`) với view
  model thật của `src/AIchatREVIT.Chat.Core`. Chỉ thay phần bên ngoài bằng bản giả (`SampleData.cs`):
  - bên trả lời giả (`ScriptedBackend`) chạy kịch bản: báo trạng thái, báo dùng skill, gửi câu trả lời markdown, báo lỗi
    bằng câu thật của add-in (`AgentTexts.ServerBusy`), hoặc chờ mãi (cảnh "đang chạy");
  - tài khoản giả: dòng trạng thái tạo bằng chính bộ đọc `AuthStatusParser` của add-in;
  - kho skill thật (`SkillLibrary`) trên thư mục tạm: hai skill mẫu Default thật (chép từ
    `src/AIchatREVIT.Addin/DefaultSkills/`), một skill You tự tạo, một skill You sửa từ Default, hai skill Admin (một đã
    xem và bật, một chưa xem nên hiện thẻ "Admin vừa thêm skill");
  - máy in PDF giả không bao giờ xong, để chụp dòng "Đang tạo PDF…";
  - hộp thoại giả chỉ ghi lại hộp mà view model định mở; chương trình dựng đúng cửa sổ WPF đó với đúng chữ đó.
- Cách vẽ (`Renderer.cs`): khung chat đặt làm gốc một cửa sổ ẩn (`HwndSource`) để sự kiện `Loaded` chạy như trong Revit
  (khung chat tự kiểm tài khoản, nút "Mở bằng" tự đánh dấu); cửa sổ mở ở ngoài vùng màn hình. Đo và xếp bố cục rồi vẽ
  bằng `RenderTargetBitmap` + `PngBitmapEncoder` trên luồng STA, ở 96 DPI (100%) và 144 DPI (150%, có
  `VisualTreeHelper.SetRootDpi` để chữ nét theo đúng tỉ lệ). Khung chat rộng 380 px logic, cao theo nội dung trong khoảng
  560–1100 px.
- Mỗi ảnh ghi vào log: cỡ, số màu (ít quá thì báo `BLANK`), tỉ lệ điểm trong suốt; từ `769e30d` thêm danh sách dòng chữ bị
  cắt (`trimmed=`), thay cho việc nhìn ảnh khi không tải được ảnh về.
- Bước CI còn in ảnh 100% và `index.html` ra log dạng base64 (mục "Tải ảnh").
- `index.html` ghép mọi ảnh theo cảnh, xem được trên điện thoại (ảnh 150% hiện bằng cỡ logic, bấm vào để xem cỡ thật).
- CI (`.github/workflows/ci.yml`): bước "Chụp ảnh giao diện khung chat" chạy sau bước thử PDF, `continue-on-error: true`,
  `if: ${{ !cancelled() }}` (ảnh chỉ cần build được; một test chập chờn không làm mất ảnh), in `== UI snapshot exit=…
  images=…`; bước "Lưu ảnh giao diện" lưu `out/_kiem-tra/ui/` thành artifact `AIchatREVIT-ui-<commit>` (giữ 14 ngày).
  Không sửa `build.ps1`, bộ cài, solution.
- Test: `tests/AIchatREVIT.Tests/UiSnapshotTests.cs` (bước CI có và không chặn CI, artifact nằm sau bước lưu `out/`,
  chương trình ngoài solution / bộ cài / `build.ps1`, không mở tiến trình hay P/Invoke);
  `tests/AIchatREVIT.Tests/Chat/ThemeKeyCollisionTests.cs` (mục "Lỗi tìm được").

## Ảnh có

Mỗi cảnh 4 ảnh: `<cảnh>-sang-100.png`, `-sang-150.png`, `-toi-100.png`, `-toi-150.png` (32 ảnh), cùng `index.html` và
`ui-snapshot-net8.txt` (log).

| Cảnh | Nội dung |
| --- | --- |
| `01-khung-chat` | Đang trò chuyện: câu "Vẽ lưới trục 5 x 4, bước 6 m"; tin hệ thống "Đang dùng skill vẽ luoi-truc-va-tang."; câu trả lời có tiêu đề, danh sách, chữ đậm, chữ nghiêng, mã trong dòng và đoạn mã; câu thứ hai lỗi ("Lỗi: Máy chủ Claude đang quá tải…", màu báo lỗi), dòng trạng thái "Có lỗi, xem tin hệ thống"; dòng tài khoản đã đăng nhập |
| `02-khung-chat-dang-chay` | Claude đang chạy lệnh: câu trả lời đang hiện dần, dòng trạng thái "Claude đang dùng lệnh Tạo tầng…", nút chính là "Dừng" |
| `03-chua-dang-nhap` | Khung chat trống, dòng tài khoản "Chưa đăng nhập Claude Code · Claude Code 2.1.340", nút Đăng nhập / Đăng xuất / Kiểm lại |
| `04-lan-chay-dau` | Màn hình lần chạy đầu (bước dữ liệu và an toàn) phủ lên khung chat |
| `05-skill-ve` | Mục Skill vẽ mở: thẻ "Admin vừa thêm skill", nút Tạo / Thêm / Lưu cách vẽ vừa rồi, "Mở bằng" Markdown / Word / PDF (chỉ xem), PDF đang chọn, lọc nhãn, danh sách đủ ba nhãn Default / You / Admin, dòng "Đang tạo PDF của skill "luoi-truc-va-tang"…" kèm nút Huỷ |
| `06-skill-xem` | Cửa sổ xem skill Default `luoi-truc-va-tang` (bấm Xem) |
| `07-hop-xac-nhan-xoa-skill` | Hộp xác nhận xoá skill You `cot-vuong-400` (cửa sổ WPF của add-in) |
| `08-hop-xac-nhan-dang-xuat` | Hộp xác nhận đăng xuất Claude Code |

## Ảnh không có, và vì sao

- **Hộp xác nhận xoá / sửa nhiều phần tử trong mô hình** (giai đoạn 4): là `TaskDialog` của Revit
  (`src/AIchatREVIT.Addin/RevitConfirmation.cs`), không phải cửa sổ WPF của add-in; ngoài Revit không dựng được. Ảnh 07 là
  hộp xoá skill, cùng kiểu với mọi hộp WPF khác của add-in.
- **Danh sách gợi ý skill khi gõ `/`** và **danh sách "Xuất"**: là `Popup` (cửa sổ nổi riêng), `RenderTargetBitmap` của
  trang không vẽ được cửa sổ nổi.
- **Ribbon, cửa sổ Giới thiệu**: ngoài phạm vi được giao; cửa sổ Giới thiệu cần chữ chẩn đoán do add-in lấy từ Revit.
- **Thanh tiêu đề của hộp thoại**: do Windows vẽ, không nằm trong ảnh (ảnh chỉ có phần trong cửa sổ).

## Ảnh khác Revit thật ở đâu

- Không có Revit xung quanh: không có khung dock, thanh tiêu đề "AIchatREVIT" của bảng, ribbon, vùng vẽ. Ảnh chỉ là phần
  bên trong bảng.
- Màu là màu ước lượng trong `RevitTheme.cs` (Autodesk không công bố mã màu); ảnh đúng với file theme, không chứng minh
  giống Revit.
- Phông: máy CI là Windows Server có Segoe UI và Consolas như Windows 10 / 11, nhưng bản phông và cách khử răng cưa có thể
  khác máy khách; `RenderTargetBitmap` vẽ chữ khử răng cưa xám, không có ClearType như trên màn hình thật.
- 150%: vẽ bằng `RenderTargetBitmap` ở 144 DPI trên máy CI để 100%; Revit trên màn hình 150% thật có thể làm tròn khác
  một chút.
- Không có chuột: nút "Chép" chỉ hiện khi rê chuột nên không có trong ảnh; không có ô đang được chọn bằng bàn phím (trừ
  nút Đồng ý của màn hình lần chạy đầu, vốn tự nhận focus).
- Dữ liệu là dữ liệu mẫu (câu hỏi, câu trả lời, skill You / Admin), không phải Claude trả lời thật.

## Lỗi tìm được và đã sửa

**Thanh cuộn làm WPF ném lỗi khi vẽ (lỗi rõ, đã sửa ở `c6c7e43`).** Trong `src/AIchatREVIT.Chat/Theming/Styles/RevitStyles.xaml`,
kiểu của thanh kéo (Thumb) có khoá `CR.ScrollThumb`, trùng khoá màu `ThemeKeys.ScrollThumb` của file theme. RevitStyles được
gộp sau bộ màu (`ThemeResources.Attach`), nên `{DynamicResource CR.ScrollThumb}` trong mẫu thanh kéo lấy nhầm Style thay cho
màu: ngay khi một thanh cuộn hiện ra là `InvalidCastException: Unable to cast object of type 'System.Windows.Style' to type
'System.Windows.Media.Brush'` lúc vẽ. Ảnh chụp bắt được ở cảnh 05 (mục Skill vẽ dài) và 06 (cửa sổ xem skill); trong Revit
lỗi này sẽ xảy ra ngay khi danh sách tin nhắn dài quá khung (thanh cuộn hiện) hoặc khi mở cửa sổ xem / sửa skill, và có thể
làm hỏng khung chat hay Revit. Cách sửa: đổi khoá kiểu thành `CR.ScrollThumbStyle` (hai chỗ dùng trong cùng file); màu không
đổi. Test mới `ThemeKeyCollisionTests.XamlResourceKeys_NeverShadowThemeKeys` báo lỗi nếu khoá `x:Key` nào trong XAML trùng
khoá theme (đã kiểm: test đỏ với file cũ, xanh với file đã sửa). Các bước trước không thấy vì máy Mac / Linux không chạy
được WPF và test giao diện chỉ kiểm tên khoá có tồn tại hay không. **Chủ dự án nên thử lại trên Revit thật:** gửi đủ nhiều
tin để danh sách tin nhắn có thanh cuộn, và mở "Xem" một skill.

## Thấy khi xem ảnh

Xem tận mắt 16 ảnh 100% (sáng và tối) lấy từ log CI lần chạy `48281872849` (commit `2a69642`, cách lấy ở mục "Tải ảnh"); ảnh
150% chỉ có trong artifact, kiểm qua log (đủ 16, không trơn).

- **Chữ tiếng Việt hiện đúng** ở mọi ảnh, kể cả chữ có dấu trong phông mã (Consolas) ở đoạn mã của câu trả lời và ô nội
  dung của cửa sổ xem skill. Không thấy ô vuông hay dấu rời.
- **Sáng / tối khác nhau rõ** ở mọi cảnh: sáng nền trắng, khung xám nhạt; tối nền xám xanh đậm, chữ sáng. Dòng lỗi đỏ, tin
  người dùng có nền riêng, viền xanh ở thẻ "Admin vừa thêm skill" và ở nút đang nhận focus, đều đổi theo bộ màu.
- Không ảnh nào trơn, lệch hay bị cắt nửa. Thanh cuộn hiện đúng ở danh sách skill (ảnh 05) và ô nội dung skill (ảnh 06):
  xác nhận lỗi thanh cuộn đã sửa.
- Markdown trong khung chat hiện đủ: tiêu đề "Kết quả", danh sách chấm, chữ đậm, chữ nghiêng (*Ctrl+Z*), mã trong dòng và
  khối mã có nền riêng.
- Ảnh 02 (đang chạy): nút chính là "Dừng", Đăng nhập / Đăng xuất bị mờ trong lúc chạy, dòng trạng thái "Claude đang dùng
  lệnh Tạo tầng…", dấu "…" của câu trả lời đang hiện dần nằm dòng riêng.
- Ảnh 03 (chưa đăng nhập): nút Đăng xuất mờ, Đăng nhập và Kiểm lại dùng được.
- Ảnh 04 (lần chạy đầu): che kín khung chat, nội dung đọc được, đường dẫn nhật ký hiện nguyên, nút "Tôi đã hiểu và đồng ý"
  có viền focus.

Điểm cần chủ dự án để ý (không sửa ở bước này):

1. **Dòng tài khoản bị cắt** ở bề rộng 380 px: "Đã đăng nhập bằng tài khoản Claude (gói Pro, Max, Team…) · Claud…", mất số
   phiên bản Claude Code (vẫn có ở chú thích khi rê chuột). Thiết kế của giai đoạn 2; muốn hiện đủ thì phải đổi chữ hoặc cho
   xuống dòng, việc của chủ dự án quyết.
2. **"Mở bằng" ở ảnh 05 đánh dấu Markdown trong khi dòng "Đang tạo PDF…" đang chạy.** Do cách dựng cảnh: chương trình chọn
   PDF sau khi danh sách nút đã hiện, mà nút "Mở bằng" chỉ đọc lựa chọn lúc vừa hiện (sự kiện `Loaded` trong
   `SkillsPanelView.xaml.cs`), không gắn hai chiều với view model. Khi người dùng tự bấm thì không lệch; chỉ lệch nếu sau
   này mã tự đổi lựa chọn. Ghi lại cho giai đoạn 7, không sửa.
3. Các chỗ log báo thiếu 2–3 px (nút "Đăng xuất", mã skill, dòng "6 skill · 4 đang bật") là **báo nhầm**: trong ảnh các chữ
   này hiện đủ. Nguyên nhân: chương trình đo bằng `FormattedText` kiểu "Ideal", giao diện vẽ kiểu "Display".
4. Ô nhập: chữ gợi ý "Nhập yêu cầu… (Enter để gửi, Shift+Enter để xuống dòng)" xuống hai dòng ở bề rộng 380 px; đọc được.
5. Hộp xác nhận (ảnh 07, 08) không có thanh tiêu đề trong ảnh (Windows vẽ phần đó); trong Revit sẽ có thêm thanh tiêu đề
   cùng chữ.

## Tải ảnh

Artifact `AIchatREVIT-ui-<commit>` (cả 32 ảnh, khoảng 1,8 MB, giữ 14 ngày) tải được từ tab Actions. Máy cloud của bước này
**không tải được artifact**: `gh api …/artifacts/<id>/zip` chuyển hướng sang máy lưu trữ của GitHub
(`productionresultssa<số>.blob.core.windows.net`, số đổi mỗi lần chạy: đã gặp `sa31`, `sa17`), proxy mạng của phiên từ chối
(HTTP 403). Luồng điều phối quyết định (09/12/2026) lấy ảnh qua log CI, vì log tải được bằng
`gh api repos/Tieudao-dot/ClaudeREVIT/actions/jobs/<id>/logs`:

- bước CI in mọi ảnh 100% (16 ảnh) và `index.html` ra log dạng base64: dòng mở `=====UIFILE <tên> <số byte> <sha256>=====`,
  base64 chia dòng 4000 ký tự, dòng đóng `=====UIEND <tên>=====`. Tổng base64 quá 6 MB thì chỉ giữ ảnh 01, 03, 04, 05 và
  ghi tên ảnh bị bỏ (lần chạy `48281872849`: khoảng 497 KB base64, không bỏ ảnh nào; log cả job khoảng 1,1 MB);
- trên máy cloud: `tach_anh.py` (đặt ngoài repo, ở `/home/user/aichat-ui-anh/tach/`) bỏ tiền tố giờ đầu mỗi dòng log, ghép
  base64, kiểm số byte và sha256, ghi file. Lần chạy `48281872849`: 17/17 file đúng.
- `index.html` lấy qua log vẫn liệt kê ảnh 150%; các ô đó trống vì ảnh 150% chỉ có trong artifact.

## Cách tự chạy lại

Trên Windows có .NET SDK (8 hoặc 10):

```
dotnet build tests/AIchatREVIT.UiSnapshot/AIchatREVIT.UiSnapshot.csproj -c Release
tests\AIchatREVIT.UiSnapshot\bin\Release\net8.0-windows\AIchatREVIT.UiSnapshot.exe --out C:\tam\anh-giao-dien
```

Mở `C:\tam\anh-giao-dien\index.html`. Mã thoát: 0 đạt hết; 1 có ảnh vẽ lỗi hoặc ảnh trơn (xem `failed=` / `BLANK` trong
`ui-snapshot-net8.txt`); 3 quá 6 phút. Chương trình không gọi Claude Code, không đọc thư mục dữ liệu của add-in (kho skill
nằm ở thư mục tạm ngẫu nhiên, xoá khi xong). Trên CI: mở lần chạy trên tab Actions, tải artifact `AIchatREVIT-ui-<commit>`.

Thêm cảnh: thêm một `Scene` trong `Program.Scenes()`; dữ liệu mẫu ở `SampleData.cs`. Chữ mẫu chỉ nằm trong chương trình
này, không đổi chữ hay số khách thấy.

## CI

Đọc bằng `gh api` (repo riêng tư, kiểm 09/12/2026). Ba lượt sửa theo CI đã dùng hết (`440616a`, `c6c7e43`, `769e30d`), cộng hai
lần bấm chạy lại không đổi mã.

| Lần chạy | Commit | Build bốn đời + test ba nền | Bộ cài, thử cài, PDF | Chụp ảnh |
| --- | --- | --- | --- | --- |
| `48275249871` lần 1 | `8925e5a` | Đỏ: `Gd4AttackTests.Redactor_StaysFast_OnLongAdversarialText("a.")` 5,95 s, hạn 3 s | Bỏ qua | Bỏ qua (`if: success()`) |
| `48275249871` lần 2 | `8925e5a` | Đỏ: `McpServerHardeningTests.EarlyRefusal_IsStillReadable_WhileTheClientIsStillSendingTheBody` (kết nối bị huỷ) | Bỏ qua | Bỏ qua |
| `48277009316` | `440616a` | Xanh | Xanh | 16/32 ảnh, lỗi thanh cuộn ở cảnh 05, 06, chương trình chết ở cảnh 06 (`exit=-1073740771`) |
| `48278265856` | `c6c7e43` | **Xanh** (1027 / 1029 / 1029 test) | **Xanh** (PDF ba nền `exit 0`) | **32/32 ảnh**; 4 ảnh bị báo "trơn" nhầm (ngưỡng 16 màu quá cao cho hộp nhỏ) |
| `48279675202` lần 1 | `769e30d` | Đỏ: `ClaudeWorkspaceTests.Prepare_ManyWindowsStartingTogether_AllSucceed` (IOException "file already exists") | Bỏ qua | **32/32 ảnh, `exit=0`**, artifact `AIchatREVIT-ui-769e30d…` |
| `48279675202` lần 2 | `769e30d` | Đỏ: `ClaudeCodeBackendTests.StartupTimeout_DoesNotHang_WhenPipeStaysOpen` (sai loại lỗi) | Bỏ qua | 32/32 ảnh, `exit=0` |
| `48281872849` | `2a69642` | **Xanh** | **Xanh** | **32/32 ảnh, `exit=0`**; 16 ảnh 100% và `index.html` in ra log (17 file) |

Bốn test đỏ là test có sẵn của các giai đoạn trước, mỗi lần một test khác, đều xanh ở lần chạy khác và xanh trên Linux;
bước này không sửa gì ở phần đó (chỉ đổi một khoá kiểu trong RevitStyles.xaml, thêm test và chương trình chụp ảnh). Có vẻ
máy CI Windows chậm / chập chờn: ba test phụ thuộc thời gian và một test chạy song song (`ClaudeWorkspace.Prepare` khi nhiều
Revit mở cùng lúc: có thể là lỗi tranh chấp thật, nên xem). **Chuyển cho bước test tổng thể / giai đoạn 7.** Sau đó lần chạy
`48281872849` (`2a69642`, thêm phần in ảnh ra log) xanh trọn vẹn.

## Quyết định tự chọn

1. Bước chụp ảnh chạy cả khi bước build / test trước nó đỏ (`if: ${{ !cancelled() }}`), vẫn `continue-on-error`, nên
   không bao giờ làm đỏ CI. Lý do: hai lần chạy đầu bị hai test có sẵn chập chờn làm đỏ và bước ảnh bị bỏ qua. Đổi lại
   dễ: sửa một dòng `if:`.
2. Chỉ chạy bản net8.0-windows trên CI (build cả ba nền để kiểm biên dịch): ảnh giống nhau giữa các nền, chạy một bản tiết
   kiệm phút CI.
3. Hộp xác nhận ở ảnh là hộp xoá skill và hộp đăng xuất (WPF của add-in), không vẽ lại TaskDialog của Revit cho hộp xoá
   phần tử.
4. Sửa lỗi thanh cuộn ngay trong bước này (đổi một khoá kiểu, không đổi màu, chữ hay số khách thấy) vì đây là lỗi rõ làm
   hỏng việc vẽ.
