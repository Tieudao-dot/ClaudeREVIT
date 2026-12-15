# Checklist thử tay giai đoạn 6 (bộ cài một file)

> Cập nhật 11/12/2026 (bước gộp đợt LV1): cửa sổ **Giới thiệu** đã bỏ. Nút **Giới thiệu** trên ribbon nay mở khung chat ở **Cài đặt > Kiểm tra hệ thống**, khối "Thông tin phiên bản" có đủ các dòng cũ và nút **Chép thông tin**. Chỗ nào bên dưới nói "cửa sổ Giới thiệu" thì đọc là khối đó.

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình. Mục đích: xem file cài
`AIchatREVIT-Setup-<phiên bản>.exe` **cài được mà không cần quyền admin**, tự tìm đúng các đời Revit trên máy, chép đúng
bản add-in vào từng đời, và **cài đè, gỡ, cài lại** đều sạch, không đụng Claude Code hay skill của cậu.

Bản trên nhánh `rvt/gd6-bo-cai` là add-in của giai đoạn 2 (khung chat, đăng nhập, **chưa vẽ được**). Phần "vẽ được sau
một lần đăng nhập" thử lại khi bộ cài được gộp với giai đoạn 3–5 (bước gộp `rvt/gop-gd4-gd5-gd6`); mục 6 dưới đây ghi
cách thử.

Thấy gì khác "Phải thấy" thì chụp màn hình và ghi lại. Thời gian: khoảng 30 phút.

## Chuẩn bị

- Máy Windows 10 / 11 có ít nhất một đời Revit 2024, 2025, 2026 hoặc 2027. Tốt nhất có **hai đời khác nhóm** (vd 2024 và
  2025, hoặc 2024 và 2027) để thử mục 5.
- **Đăng nhập Windows bằng tài khoản thường** nếu có (không phải tài khoản quản trị). Không có thì dùng tài khoản đang
  dùng; bộ cài vẫn không hỏi quyền admin.
- Gỡ bản thử chép tay của các giai đoạn trước, nếu có: đóng Revit, **Windows + R**, gõ
  `%AppData%\Autodesk\Revit\Addins\2025`, Enter (làm cho từng đời đã chép), xoá file `AIchatREVIT.addin` và thư mục
  `AIchatREVIT`. (File `.addin` mang tên cũ của bản thử trước khi đổi tên thì bộ cài tự xoá nếu đúng là của add-in này;
  thư mục dll tên cũ cậu xoá tay nếu muốn.)
- Đóng hết Revit.

## Bước 1. Tải file cài

1. Mở repo `Tieudao-dot/ClaudeREVIT` trên GitHub (tài khoản `Tieudao-dot`), tab **Actions**.
2. Bấm lần chạy **CI** mới nhất của nhánh **`rvt/gd6-test`** (hoặc nhánh mới hơn luồng chính báo).
3. Cuối trang, mục **Artifacts**, tải **`AIchatREVIT-Setup-…`** (file `.zip`).
4. **Trước khi giải nén:** chuột phải file `.zip` → **Properties** → tích **Unblock** nếu có → **OK**. Rồi giải nén:
   bên trong có một file `AIchatREVIT-Setup-<phiên bản>.exe`.

## Bước 2. Cài lần đầu

1. Bấm đúp `AIchatREVIT-Setup-….exe`.
2. **Phải thấy: Windows SmartScreen** báo "Windows protected your PC" (vì file **chưa ký số**, xem mục cuối). Bấm
   **More info** → **Run anyway**. Ghi lại nếu không thấy nút **Run anyway**.
3. **Phải thấy:** **không có** hộp UAC hỏi quyền admin (hộp nền tối "Do you want to allow this app to make changes…").
   Có hộp này là lỗi: chụp lại.
4. **Phải thấy:** bộ cài **tiếng Việt** (cả nút: **Tiếp >**, **< Quay lại**, **Hủy**), trang chào "Chào mừng bạn đến với
   bộ cài AIchatREVIT". Bấm **Tiếp**.
5. Trang **Chọn đời Revit**. **Phải thấy:** bốn dòng Revit 2024 → 2027; đời có trên máy **đã tích sẵn**, ghi "đã tìm
   thấy"; đời không có ghi "không thấy trên máy" và không tích. Ghi lại nếu đời có trên máy mà bộ cài không thấy (kèm
   chỗ cài Revit của cậu, vd `C:\Program Files\Autodesk\Revit 2025`).
6. Bỏ hết dấu tích rồi bấm **Tiếp**. **Phải thấy:** hộp báo "Hãy tích ít nhất một đời Revit…". Tích lại các đời có
   trên máy, bấm **Tiếp**.
7. Nếu máy **chưa có Claude Code**: **phải thấy** trang **Cài Claude Code** có lệnh `irm https://claude.ai/install.ps1 | iex`,
   nút **Mở trang hướng dẫn cài Claude Code** (bấm thử: trình duyệt mở trang code.claude.com) và nút **Kiểm lại**. Bấm
   **Tiếp** để bỏ qua (cài Claude Code sau). Máy **đã có** Claude Code thì trang này không hiện.
8. Trang **Sẵn sàng cài** liệt kê các đời đã chọn và thư mục `…\AppData\Roaming\Autodesk\Revit\Addins\<đời>`. Bấm
   **Cài đặt**.
9. **Phải thấy:** trang **Hướng dẫn dùng** (4 bước: mở Revit, tab AIchatREVIT, đăng nhập một lần, gõ yêu cầu). Đọc
   xem có dễ hiểu không, rồi **Tiếp** → **Xong**.
10. Kiểm file: **Windows + R**, gõ `%AppData%\Autodesk\Revit\Addins\2025`, Enter (thay đời). **Phải thấy:** file
    `AIchatREVIT.addin` và thư mục `AIchatREVIT` (bên trong các file `.dll` bắt đầu bằng `AIchatREVIT.`). Đời không chọn
    thì không có. (Bước gộp:) trong `AIchatREVIT\skills\` có **hai thư mục skill mẫu** `luoi-truc-va-tang` và
    `tuong-bao-va-san`, mỗi thư mục một file `SKILL.md`, ở **mọi đời** đã cài.
11. **Windows + R**, gõ `%LocalAppData%\Programs\AIchatREVIT`. **Phải thấy:** `unins000.exe`, `unins000.dat`,
    `HuongDan.txt`. Không có gì của AIchatREVIT trong `C:\Program Files`.

## Bước 3. Mở Revit, thấy nút

1. Mở Revit (đời đã cài). Hộp **Security - Unsigned Add-In** hiện ra (add-in chưa ký số): bấm **Always Load**.
2. **Phải thấy:** tab **AIchatREVIT** trên ribbon, nút **Chat**. Bấm **Chat**: khung chat mở bên phải.
3. Làm nhanh bước đăng nhập và gõ `xin chào` như `docs/checklist-gd2.md` bước 3–5 (chưa vẽ được ở bản này). Đăng nhập
   **một lần**: đóng Revit, mở lại, khung chat vẫn báo "Đã đăng nhập".

## Bước 4. Revit đang mở thì bộ cài chờ

1. Để Revit mở. Chạy lại file cài, đi tới **Cài đặt**.
2. **Phải thấy:** hộp "Revit đang mở. Hãy lưu công việc và đóng mọi cửa sổ Revit, rồi bấm Thử lại." Bộ cài **không tự
   đóng** Revit.
3. Bấm **Hủy** trong hộp đó. **Phải thấy:** bộ cài dừng, báo chưa cài được vì Revit đang mở. Revit vẫn chạy bình thường.
4. Đóng Revit, chạy lại file cài, lần này cài hết (cài đè, xem bước 6).

## Bước 5. Máy có hai đời khác nhóm (nếu có)

1. Mở lần lượt hai đời (vd Revit 2024 và Revit 2025). **Phải thấy:** cả hai có tab **AIchatREVIT**, khung chat mở được,
   gõ `xin chào` có trả lời. Bấm **Giới thiệu** trên tab AIchatREVIT ở mỗi đời: dòng thông tin ghi đúng đời Revit và
   nền (.NET Framework 4.8 cho 2024, .NET 8 cho 2025 / 2026, .NET 10 cho 2027).

## Bước 6. Cài đè giữ skill và dữ liệu của cậu

1. Tạo thử một "skill của cậu": **Windows + R**, gõ `%AppData%`, Enter; tạo thư mục `AIchatREVIT\skills\thu-cua-toi`
   và trong đó một file chữ `SKILL.md` gõ vài chữ bất kỳ. (Giai đoạn 5 mới có mục Skill vẽ; ở đây chỉ để kiểm bộ cài
   không xoá.)
2. Đóng Revit, chạy lại file cài. **Phải thấy:** ở trang **Chọn đời Revit**, các đời đã cài ghi "đã có AIchatREVIT, sẽ
   cập nhật", đã tích sẵn và **không bỏ tích được** (đời đã cài luôn được cập nhật cùng; muốn bỏ hẳn thì dùng Gỡ cài
   đặt). Bấm Tiếp, cài như bước 2.
3. **Phải thấy:** cài xong không báo lỗi; file `SKILL.md` vẫn còn; thư mục `%LocalAppData%\AIchatREVIT` (thư mục làm
   việc của khung chat) vẫn còn; trong **Settings → Apps → Installed apps** chỉ có **một** dòng **AIchatREVIT**.
4. Mở Revit: add-in vẫn chạy, vẫn đã đăng nhập.

Thêm ở bước gộp (bản có giai đoạn 4 và 5):

5. Trước khi cài đè: mở khung chat, bấm **Tôi đã hiểu và đồng ý** ở màn hình giới thiệu (nếu còn hiện), tạo một skill
   bằng nút **Tạo mới** trong mục **Skill vẽ** (nhãn `You`), tắt một skill mẫu, gõ một yêu cầu bất kỳ để nhật ký lệnh
   có dòng. Đóng Revit. Rồi mở `%AppData%\Autodesk\Revit\Addins\2025\AIchatREVIT\skills\luoi-truc-va-tang\SKILL.md`
   bằng Notepad, gõ thêm một dòng bất kỳ, lưu (giả như file skill mẫu bị sửa nhầm).
6. Cài đè. **Phải thấy:** mở lại file `SKILL.md` skill mẫu ở trên: **dòng vừa gõ đã mất** (bộ cài chép lại bản gốc);
   mở Revit, khung chat **không** hiện lại màn hình giới thiệu; skill `You` vừa tạo vẫn còn; skill mẫu đã tắt vẫn tắt;
   `%LocalAppData%\AIchatREVIT\logs\commands.log` vẫn còn các dòng cũ.

## Bước 7. Gỡ cài đặt

1. Đóng Revit. **Settings → Apps → Installed apps** (Windows 10: **Apps & features**), tìm **AIchatREVIT** → **Uninstall**.
2. **Phải thấy:** không hỏi quyền admin; câu hỏi tiếng Việt "Bạn có chắc muốn gỡ AIchatREVIT không? Chỉ các file của
   add-in bị xóa…". Bấm **Có**. Cuối cùng "Đã gỡ xong AIchatREVIT khỏi máy."
3. **Phải thấy:** trong `%AppData%\Autodesk\Revit\Addins\<đời>` không còn `AIchatREVIT.addin` và các file `.dll`;
   `%LocalAppData%\Programs\AIchatREVIT` không còn; file `SKILL.md` ở bước 6 **vẫn còn**; Claude Code vẫn chạy (mở
   PowerShell gõ `claude --version` thấy số phiên bản). (Bước gộp:) thư mục skill mẫu
   `…\Addins\<đời>\AIchatREVIT\skills` **không còn**; `%AppData%\AIchatREVIT\skills\` (skill `You`),
   `%AppData%\AIchatREVIT\skills-settings.json`, `%LocalAppData%\AIchatREVIT\settings\first-run.json` và
   `%LocalAppData%\AIchatREVIT\logs\` **vẫn còn**.
4. Mở Revit: **không còn** tab AIchatREVIT, **không** có hộp báo lỗi nạp add-in.
5. Thử gỡ khi Revit đang mở (cài lại trước): **phải thấy** hộp "Revit đang mở nên chưa gỡ được…" có **Thử lại** /
   **Hủy**.

## Bước 8. Cài lại

1. Chạy file cài lần nữa, cài một đời. **Phải thấy:** cài được như bước 2; mở Revit thấy tab AIchatREVIT; vẫn đã đăng
   nhập (đăng nhập là của Claude Code, gỡ add-in không làm mất). (Bước gộp:) không hiện lại màn hình giới thiệu; mục
   **Skill vẽ** có lại hai skill mẫu và skill `You` của bước 6.

## Bước 9 (khi bộ cài đã gộp với giai đoạn 3–5). Vẽ được sau một lần đăng nhập

Chỉ làm với file cài của nhánh gộp (`rvt/gop-gd4-gd5-gd6` hoặc mới hơn). Cài trên máy chỉ có Revit (và Claude Code), mở
một dự án mới từ template mặc định, đăng nhập một lần, gõ `Vẽ lưới trục 3 x 3, bước 6 m`. **Phải thấy:** Revit vẽ
lưới trục; mục **Skill vẽ** có các skill mẫu đi kèm bộ cài. Máy chưa từng dùng AIchatREVIT: lần mở khung chat đầu
tiên **phải thấy** màn hình giới thiệu phủ cả khung chat (kể cả mục Skill vẽ, không bấm được gì bên dưới); bấm **Tôi đã
hiểu và đồng ý** rồi mới gửi được tin nhắn.

## Cài im lặng (cho người quản trị nhiều máy, không bắt buộc thử)

Mở PowerShell ở thư mục có file cài:

```
.\AIchatREVIT-Setup-<phiên bản>.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /REVIT=2024,2025
```

`/REVIT=` chọn đời; bỏ đi thì bộ cài dùng các đời nó tự tìm thấy. Đời đã có AIchatREVIT luôn được cập nhật cùng, kể cả
khi `/REVIT=` không ghi đời đó. `/REVIT=` có đời không hỗ trợ (vd `2023`) thì bộ cài dừng, không cài gì (mã thoát 7). Gỡ im lặng:
`& "$env:LOCALAPPDATA\Programs\AIchatREVIT\unins000.exe" /VERYSILENT`.

## Gửi kết quả

Ví dụ:

> Windows 11, tài khoản thường, Revit 2024 + 2025, chưa có Claude Code. Bước 2: SmartScreen có Run anyway, không UAC,
> trang Chọn đời tích sẵn 2024 + 2025, trang Claude Code hiện. Bước 3 đạt cả hai đời. Bước 4 đạt. Bước 6 đạt. Bước 7:
> gỡ xong, Revit mở lại không lỗi, SKILL.md còn. Bước 8 đạt.

Kèm ảnh ở các bước có chụp. Ghi rõ phiên bản Windows và các đời Revit.

## Vì sao Windows và Revit cảnh báo

File cài và các file `.dll` **chưa ký số** (chưa có chứng thư ký số). Hệ quả khách sẽ thấy: SmartScreen "Windows protected
your PC" khi chạy file cài, và hộp "Security - Unsigned Add-In" của Revit lần đầu mở. Cả hai bấm qua được. Mua hay dùng
chứng thư là việc cậu quyết (xem `docs/ban-giao/gd6.md`, mục "Ký số").

## Bổ sung 10/12/2026. Trang "Dữ liệu add-in gửi cho chủ plugin" và bản cài thử

Chi tiết ở `docs/ban-giao/bc-fix-trang-du-lieu.md`.

- Ở Bước 2, trang "Dữ liệu add-in gửi cho chủ plugin": khung chữ có thanh cuộn, ô "Tôi đồng ý" thấy ngay dưới khung, trong cửa
  sổ, bấm được; Tiếp mờ tới khi tích. Thử ở Windows 100%, 125%, 150%, 200% và cỡ chữ lớn.
- Bản thử `AIchatREVIT-Setup-<phiên bản>-thu.exe` (artifact `AIchatREVIT-SetupThu-<commit>`, không có quản lý thiết bị): không có
  trang dữ liệu; cài, mở Revit, khung chat báo chưa nối máy chủ quản lý; gỡ cài đặt bình thường.
