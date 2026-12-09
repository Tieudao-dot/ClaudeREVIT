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
| Bàn giao | commit chỉ sửa tài liệu | Xong |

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

Máy làm việc **không tải được ảnh về** (xem mục "Tải ảnh"), nên chưa nhìn tận mắt ảnh nào. Thay vào đó, log của CI
(`ui-snapshot-net8.txt`, lần chạy `48279675202`) cho:

- Đủ 32/32 ảnh, không ảnh nào trơn (số màu: ảnh khung chat 27–134 màu ở 100%, 337–1551 màu ở 150%; hộp xác nhận nhỏ 14 màu
  ở 100%). Không ảnh nào có điểm trong suốt đáng kể (≤ 0,1%: góc của ô nhập bo tròn). Ảnh sáng và tối có số màu khác nhau
  ở mọi cảnh, đúng là hai bộ màu khác nhau; màu cụ thể chưa nhìn được.
- Cỡ ảnh (100%): khung chat 380 × 560–708 px; cửa sổ xem skill 624 × 561 (phần trong của cửa sổ 640 × 600); hộp xác nhận
  504 × 116 (xoá skill) và 504 × 176 (đăng xuất).
- Dòng chữ bị cắt (`trimmed=`):
  1. **Dòng tài khoản bị cắt bằng "…" ở bề rộng 380 px**: "Đã đăng nhập bằng tài khoản Claude (gói Pro, Max, Team…) · Claude
     Code 2.1.340" cần khoảng 435 px, chỉ có 368 px, nên phần số phiên bản Claude Code bị che (cả nội dung vẫn có ở chú
     thích khi rê chuột). Đây là thiết kế của giai đoạn 2 (`TextTrimming="CharacterEllipsis"` kèm chú thích), không phải lỗi
     vẽ; nếu muốn khách thấy đủ ở bề rộng thường dùng thì phải đổi chữ hoặc cho xuống dòng: việc của chủ dự án quyết, bước
     này không đổi.
  2. Các chỗ thiếu 2–3 px (nút "Đăng xuất" 55 / 53 px, mã skill "default/…" trong danh sách, dòng "6 skill · 4 đang bật")
     **nhiều khả năng là báo nhầm**: chương trình đo chữ bằng `FormattedText` kiểu "Ideal", còn giao diện vẽ chữ kiểu
     "Display" (làm tròn theo điểm ảnh), lệch khoảng 2%. Cần nhìn ảnh để chắc; nếu nút "Đăng xuất" thật sự mất nét cuối thì
     ghi lại khi thử trên Revit. Lần sửa sau của chương trình nên đo theo `TextOptions.TextFormattingMode` của chính chữ đó
     (đã hết 3 lượt sửa theo CI của bước này nên chưa sửa).
- Lỗi thanh cuộn ở mục trên là lỗi duy nhất làm hỏng việc vẽ; sau khi sửa, cảnh 05 (danh sách skill có thanh cuộn) và 06
  (cửa sổ xem skill) vẽ được.

Phần cần mắt người: màu sáng / tối so với Revit, khoảng cách, chữ tiếng Việt có dấu hiện đúng (phông Segoe UI có đủ dấu,
nhưng chưa nhìn), các đường kẻ chia dòng.

## Tải ảnh

Artifact `AIchatREVIT-ui-769e30d3e475ad93bb61b4472425bba43d7abc5e` (khoảng 1,8 MB, giữ 14 ngày) nằm ở lần chạy CI
`48279675202`. Máy cloud của bước này **không tải được**: `gh api …/artifacts/<id>/zip` chuyển hướng sang máy lưu trữ của
GitHub (`productionresultssa31.blob.core.windows.net`), proxy mạng của phiên từ chối máy này (HTTP 403, "no rule or
network setting allows this host"). Theo quy tắc của proxy, bước này không tìm đường khác. Cách lấy ảnh:

- chủ dự án mở tab Actions của repo trên điện thoại / máy tính, chọn lần chạy mới nhất của nhánh `rvt/anh-giao-dien`, tải
  artifact `AIchatREVIT-ui-<commit>`, giải nén, mở `index.html`; hoặc
- luồng điều phối xin chủ dự án cho phiên cloud đi tới máy lưu trữ artifact của GitHub (số `sa31` có thể khác giữa các lần
  chạy), rồi tải bằng `gh api` như kế hoạch.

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

Bốn test đỏ là test có sẵn của các giai đoạn trước, mỗi lần một test khác, đều xanh ở lần chạy khác và xanh trên Linux;
bước này không sửa gì ở phần đó (chỉ đổi một khoá kiểu trong RevitStyles.xaml, thêm test và chương trình chụp ảnh). Có vẻ
máy CI Windows chậm / chập chờn: ba test phụ thuộc thời gian và một test chạy song song (`ClaudeWorkspace.Prepare` khi nhiều
Revit mở cùng lúc: có thể là lỗi tranh chấp thật, nên xem). **Chuyển cho bước test tổng thể / giai đoạn 7.** Lần chạy gần
nhất xanh trọn vẹn là `48278265856` (`c6c7e43`); `769e30d` chỉ đổi chương trình chụp ảnh (ngoài solution, không vào test).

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
