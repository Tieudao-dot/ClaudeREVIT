# Chỗ cắm đợt nâng cấp 2 (M1…M5): phần khác đợt 1

Viết ở M0 (09/12/2026, nhánh `rvt/m0-cho-cam`). Đọc **sau** `docs/nang-cap/cho-cam.md`: mọi điều ở đó vẫn đúng, file này
chỉ ghi phần khác. Kế hoạch: `docs/nang-cap-2/ke-hoach.md` (mục 3.5, 3.6, 4). Bàn giao M0: `docs/ban-giao/m0.md`.

Chữ tắt như `cho-cam.md`: `TC` = `src/AIchatREVIT.Tools.Core/`, `T` = `src/AIchatREVIT.Tools/`, `TT` =
`tests/AIchatREVIT.Tests/`. `<k>` là số bước của đợt 2 (1…5).

## 1. Hậu tố, chỗ giữ, tên nhóm

| Chỗ | Đợt 1 | Đợt 2 |
| --- | --- | --- |
| Chỗ giữ trong `TC/ToolGroups.cs` | `// nc1:` … `// nc10:` | `// m1:` … `// m5:`, đặt sau `// nc10:`, cách nhau một dòng trống |
| Tên nhóm | `nc<N>-…` | `m<k>-…` (vd `m1-bulk`, `m2-export`), đăng ký ngay dưới `// m<k>:` của mình |
| File phụ | `X.Nc<N>.cs` | `X.M<k>.cs` (`ToolLimits.M1.cs`, `Backend.M1.cs`, `RevitWriter.M1.cs`, `RevitBackend.M1.cs`, `RevitCompat.M2.cs`, `FakeRevit.M1.cs`, `WriteToolSamples.M1.cs`, `SchemaSamples.M1.cs`) |
| Test riêng | `TT/Tools/Nc<N>/` | `TT/Tools/M<k>/`, `TT/NghiemThu/M<k>Tests.cs` |
| Khoá riêng của Revit giả | `"nc1.area"` | `"m1.number"` |
| Tên hàm mẫu (`[WriteToolSampleSet]`, `[SchemaSampleSet]`) | `Nc1` | `M1` |

Các test chung (`Nc0ChoCamTests`, `Nc0KiemLaiTests`, `StaticRulesTests`, `AdversarialToolTests`) đã nhận cả hai kiểu. M0
đã có sẵn `TC/ToolLimits.M0.cs` (số của đường lệnh xuất) và `TC/Files/` (thư mục xuất, đường dẫn an toàn); các bước sau
không sửa hai chỗ đó, chỉ dùng.

## 2. Đường lệnh xuất (M2)

Lệnh xuất không đổi mô hình nhưng ghi file ra ổ, nên vẫn khai `writes: true` và đi qua `ToolContext.Write` (cổng an toàn,
nhật ký lệnh, kiểm tài liệu chỉ đọc / family editor như lệnh ghi). Khác lệnh ghi ở bốn chỗ:

1. **Tên lệnh bắt đầu `export_`** (`WriteIntent.ExportToolPrefix`).
2. **Ý định dựng bằng `WriteIntent.ForExport(…)`**, không bằng `new WriteIntent(…)` (hàm dựng thường ném lỗi nếu nhận cách
   mở của lệnh xuất). `ForExport` đặt `ElementCount = 0` (lệnh xuất không vào cộng dồn phần tử của lượt), nhận số mục sẽ
   xuất (`exportItems` ≥ 1: số sheet / view / bảng), chữ "xuất gì" (vd `"24 sheet"`), định dạng (`"PDF"`), thư mục rút gọn
   khách thấy, và tuỳ chọn danh sách chi tiết (tên sheet) cho hộp hỏi.
3. **Cách mở** (`WriteScope`, tham số `scope` của `ForExport`):
   - `WriteScope.Export` (mặc định): PDF, DWG, Excel. Revit thật chạy việc **ngoài** Transaction (`RevitTransactions.RunExport`),
     từ chối nếu đang có Transaction mở; không có bước Ctrl+Z.
   - `WriteScope.ExportTemporaryTransaction`: IFC (`Document.Export(…, IFCExportOptions)` đòi tài liệu đang "modifiable").
     Revit thật mở Transaction `AIchatREVIT: <lệnh>` như lệnh thường, chạy việc, rồi **luôn `RollBack()`**, kể cả khi thành
     công: mô hình không đổi, không có bước Ctrl+Z. Cổng **luôn hỏi** với cách mở này.
   - Hai giá trị này chỉ được viết trong `TC/Groups/Export*.cs` (và các file lõi đã có: `Backend.cs`, `Safety.cs`,
     `SafetyPolicy.cs`, `SafetyTexts.cs`, `T/RevitTransactions.cs`): test `M0StaticTests.ExportScopes_AreUsedOnlyInTheDeclaredFiles`.
     Vì vậy file nhóm lệnh xuất phải tên `Export…cs` (vd `TC/Groups/ExportTools.cs`).
4. **Cổng an toàn:** hỏi khi `exportItems` > `ToolLimits.ConfirmAboveExportItems` (20) hoặc cách mở là
   `ExportTemporaryTransaction` (IFC); câu hỏi tiếng Việt riêng cho lệnh xuất (`SafetyTexts`), nút mặc định Không. Mỗi lượt
   chat chạy tối đa `ToolLimits.MaxExportsPerTurn` (10) lệnh xuất; quá thì từ chối, không hỏi. Lệnh bị từ chối hay bị khách
   bấm Không không bị đếm.

### 2.1. Thư mục và tên file: `TC/Files/ExportLocations.cs`

Lệnh xuất **không bao giờ nhận đường dẫn từ Claude** (không có tham số `path`, `folder`, `file`, `dir`, `location`,
`output`: test `M0StaticTests.ExportCommands_NeverTakeAPathFromClaude` sẽ quét lệnh `export_…` của M2). Cách viết một lệnh:

```csharp
prepare: args =>
{
    List<string> sheetNames = …;               // đọc tham số, KHÔNG có đường dẫn
    return context =>
    {
        // 1. Chọn thư mục (chưa tạo gì): Documents\AIchatREVIT\Xuat\<dự án làm sạch>\<yyyy-MM-dd_HHmmss>[_2…].
        //    Kiểm Documents có thật, không phải đường mạng, không qua lối tắt, ổ còn ≥ ExportMinFreeDiskMb. Lỗi: ToolException.
        ExportFolder folder = context.Exports.Plan(context.Backend.GetModelInfo().Title);

        // 2. Ý định: cổng hỏi (nếu cần) với đường dẫn rút gọn folder.DisplayPath.
        WriteIntent intent = WriteIntent.ForExport(ExportSheets, sheets.Count, sheets.Count + " sheet", "PDF",
            folder.DisplayPath, WriteScope.Export, details: sheetNames);

        // 3. Chỉ bên trong context.Write (sau cổng): tạo thư mục, đặt tên file, gọi lớp ghi.
        WriteOutcome<IReadOnlyList<string>> outcome = context.Write(intent, writer =>
        {
            folder.Create();                                   // thư mục MỚI, trống; trùng giây thì _2, _3…
            string file = folder.FilePath(sheetName, ".pdf");  // tên làm sạch, không trùng file đã có
            return writer.ExportSheetsPdf(…, folder.FullPath, …);
        });

        return JsonValue.NewObject().Add("folder", folder.DisplayPath) …;   // trả Claude đường dẫn rút gọn
    };
}
```

- `folder.Create()` chỉ được gọi bên trong `context.Write` và sau `Exports.Plan` (test
  `M0StaticTests.ExportGroups_GoThroughContextWrite_AndCreateTheFolderOnlyInsideIt`): khách bấm Không thì không có thư mục.
- `ExportLocations.CleanName(tên)`: bỏ dấu tiếng Việt, bỏ ký tự cấm của Windows, ký tự ngoài ASCII thành `_`, bỏ dấu chấm /
  khoảng trắng cuối, cắt `MaxExportFileNameChars` (80), tên thiết bị (`CON`…) thêm `_` phía trước, rỗng thì `AIchatREVIT`.
  `FilePath` dùng hàm này; muốn tên file khác (vd "A101 - Mặt bằng") thì truyền tên gốc, đừng tự làm sạch.
- Đuôi file do mã truyền (`".pdf"`, `".dwg"`, `".ifc"`, `".xlsx"`): đúng dạng `^\.[A-Za-z0-9]{1,8}$`.
- `FilePath` kiểm lối tắt trên mọi chặng từ `Documents\AIchatREVIT` tới file (bước test M0): gọi nó **ngay trước mỗi lần** Revit
  ghi một file, đừng đặt tên trước cả loạt rồi mới xuất.
- Dòng chi tiết, chữ "xuất gì", định dạng, thư mục truyền vào `ForExport` được làm thành một dòng (ký tự xuống dòng / điều khiển
  thành khoảng trắng, bước test M0): tên sheet do Claude đặt không chèn được dòng riêng vào hộp hỏi.
- `Document.Export(…)` của Revit chỉ được gọi trong `T/RevitWriter*.cs` / `T/RevitCompat*.cs`
  (`M0StaticTests.RevitExportCalls_AreOnlyInTheWriterLayer`). Revit ghi thẳng vào thư mục đã tạo; tên file Revit tự đặt (PDF,
  DWG) thì đặt qua tuỳ chọn của Revit bằng tên lấy từ `FilePath`.
- Gốc Documents: `IRevitBackend.ExportBaseFolder` (Revit thật: `Environment.SpecialFolder.MyDocuments`; Revit giả: thư mục
  tạm riêng). Lõi không tự đọc `SpecialFolder` (test).
- Xuất lỗi giữa chừng: file đã ghi nằm lại trong thư mục mới của lần đó (không đụng thư mục khác); lệnh báo lỗi như lệnh ghi.

### 2.2. Revit giả và mẫu test cho lệnh xuất

- `TT/Tools/FakeRevit.cs` (M0) đã có: `RunWrite` với cách mở xuất đánh dấu "đang xuất"; `WriteOp()` trong lúc đó **ném
  lỗi** (lệnh xuất không được đổi mô hình); mô hình giả được trả nguyên sau lệnh; `Committed` / `CommittedScopes` ghi lệnh xuất
  (cách mở `Export` hay `ExportTemporaryTransaction`) nhưng `UndoSteps` không tăng; lỗi thì `RolledBack`.
- Phần giả của M2 (`FakeRevit.M2.cs`) gọi **`ExportOp(WriteScope cáchMở, string path)`** đầu mỗi thao tác xuất (như
  `WriteOp()` của thao tác ghi): kiểm đang ở đúng cách mở, giả lỗi theo `FailAtWrite`, đòi thư mục đã có, ghi một file giả
  nhỏ, thêm vào `ExportedFiles`. Ví dụ đủ: `TT/Tools/M0/DemoExportTools.cs` (nhóm xuất thử, chỉ có trong test).
- `FakeRevit.ExportBaseFolder`: thư mục tạm `…/AIchatREVIT-tests/documents-<guid>` riêng cho mỗi Revit giả;
  `ToolHarness.Dispose()` xoá nó (`DeleteExportBaseFolder`). Test tự dựng `FakeRevit` mà chạy lệnh xuất thì tự gọi
  `DeleteExportBaseFolder()` khi xong. **Không test nào ghi vào Documents thật.**
- `WriteToolSamples.M2.cs`: mẫu lệnh xuất viết như lệnh ghi (một hàm `[WriteToolSampleSet] M2(FakeRevit revit)`), dưới
  ngưỡng hỏi (≤ 20 mục, không IFC thì không hỏi; mẫu IFC vẫn chạy được vì `ToolHarness` trả lời Có). Mẫu dựng sheet / view /
  bảng cần xuất bằng kho của Revit giả, chỉ dùng id do chính bộ của mình dựng. Các test chung chạy mẫu xuất như mẫu ghi (M0
  đã thử bằng cách tạm đăng ký nhóm xuất thử vào danh mục thật: các test cổng an toàn, tài liệu chỉ đọc, một lần hỏi trước
  Transaction đều đạt). `Nc0KiemLaiTests.EveryWriteTool_DeclaresAtLeastTheElementsItChanges_…` có nhánh riêng cho lệnh
  `export_…`: mô hình giả **không** đổi, khai 0 phần tử, và có ít nhất một file trong `ExportedFiles`.
- Mỗi lần gọi mẫu tạo một thư mục xuất mới trong thư mục tạm (không sao); đừng giả định thư mục trống trước lệnh.
- Mỗi lượt chat (mỗi `h.NewTurn()`) tối đa 10 lệnh xuất: test chạy nhiều lệnh xuất liền nhau thì gọi `h.NewTurn()` giữa
  chừng.

## 3. Đường dẫn an toàn cho M5: `TC/Files/SafePaths.cs`

`SafePaths.Problem(gốc, đườngDẫn, out full)` trả lý do (tiếng Anh, một câu, ghép được vào lỗi cho Claude) hoặc `null`.
Đường dẫn tương đối (trong gốc) hoặc tuyệt đối (phải nằm trong gốc). Từ chối: `..` (hay chặng chỉ toàn dấu chấm), đường mạng
/ thiết bị (`\\server`, `//server`, `\\?\`, `\\.\`), ngoài gốc (so theo thư mục: `C:\Xuat2` không nằm trong `C:\Xuat`),
chặng có `:`, tên thiết bị Windows (kể cả `COM¹`…`LPT³` với chữ số mũ), chặng có dấu chấm / khoảng trắng cuối, ký tự điều khiển, và đi qua junction / symbolic
link ở bất kỳ chặng nào đã có trên đĩa (kể cả gốc, trừ khi `checkRootForLink: false`). M5 dùng cho thư mục thư viện family:
`SafePaths.Problem(thưMụcThưViện, fileRfa, out string full)` trước khi đọc; thư mục thư viện là đường mạng thì
`SafePaths.IsNetworkPath` đã báo. Hàm phụ dùng riêng được: `IsInside`, `IsNetworkPath`, `HasParentSegment`,
`IsReservedDeviceName`, `PassesThroughLink`.

## 4. `TypeKind` mới (M3, M4)

| Giá trị | `kind=` | Revit thật | Revit giả (`FakeRevit.Kho.cs`) |
| --- | --- | --- | --- |
| `TypeKind.CurtainWall` | `curtain_wall` | `WallType` có `Kind == WallKind.Curtain` | "Curtain Wall: Storefront" (Walls), không có mặc định |
| `TypeKind.Mullion` | `mullion` | `MullionType` | "Rectangular Mullion: 50 x 150mm" (Curtain Wall Mullions), không có mặc định |

Trên Revit thật `kind=wall` vẫn liệt kê cả tường kính (như trước M0); Revit giả để tường kính riêng ở `curtain_wall`. Lỗi
dùng chữ `curtain wall type`, `mullion type` (`ToolContext.KindName`). Lệnh mới tìm loại bằng
`context.FindType(TypeKind.CurtainWall, tên, "curtain_wall_type", "Use list_types kind=curtain_wall.")`.

## 5. Cầu thang của M3 (đọc từ N2)

`RevitTransactions.RunStairsScope` (N2) đã đủ tổng quát, **M3 không sửa `T/RevitTransactions.cs`**:

- Thao tác ghi của M3 (trong `T/RevitWriter.M3.cs`) gọi `RevitTransactions.StartNewStairs(doc, tầngDưới, tầngTrên)` (bắt đầu
  `StairsEditScope`, Revit tạo cầu thang rỗng) rồi `RevitTransactions.EditStairs(doc, () => { … })` **bao nhiêu lần cũng
  được**; mỗi lần là một Transaction bên trong scope, nhận một hàm việc tùy ý: tạo vế thẳng, vế cung (`StairsRun.CreateSpiralRun`),
  vế theo nét (`StairsRun.CreateSketchedRun`), chiếu nghỉ (`StairsLanding.CreateAutomaticLanding`, `CreateSketchedLanding`).
  Cả scope commit thành **một** bước Ctrl+Z; lỗi ở đâu thì huỷ cả scope.
- Chỉ `RevitWriter.Nc2.cs` và `RevitWriter.M3.cs` được gọi hai hàm này (`Nc2StaticTests`).
- **Mỗi lệnh đúng một cầu thang.** `StartNewStairs` gọi lần hai trong cùng lệnh thì ném lỗi; muốn gộp nhiều cầu thang vào một
  bước Ctrl+Z phải có `TransactionGroup`, mà test tĩnh của N2 cấm (`RevitTransactions.cs` không có chữ `TransactionGroup`, đúng
  một chỗ `new Transaction(`). Vì vậy lệnh thang xoắn của M3 nhận **một** thang mỗi lần gọi (số 22 `MaxSpiralStairs` = 5 của
  kế hoạch không dùng được ở dạng "nhiều thang một lần"; Claude gọi lệnh nhiều lần, mỗi lần một bước Ctrl+Z). Ghi trong
  "Quyết định tự chọn" của `docs/ban-giao/m0.md`.

## 6. Ngân sách độ dài `tools/list`

Đo ở M0 (net10.0, cách đo như `ToolListSnapshotTests.ToolsList_StaysUnderTheLengthCeiling`: mảng JSON các định nghĩa lệnh):

| Lúc | Số lệnh | Ký tự |
| --- | --- | --- |
| Commit xuất phát (K1, `7a0b5e5`) | 28 | 50 303 |
| Sau M0 | 28 | 50 433 (+130: câu `kind` mới và hai giá trị enum của `list_types`; 27 lệnh khác giống từng ký tự) |
| Để dành cho 5 lệnh còn lại của đợt 1 (N4: 2, N5: 1, N6: 2), khoảng 1 560 mỗi lệnh | 5 | 7 800 |
| Phần của đợt 2 (15 lệnh, khoảng 1 200 mỗi lệnh) | 15 | 18 000 |
| Cộng | 48 | 76 233 / trần 80 000 (còn khoảng 3 767 dự phòng) |

Phần của từng bước (test `M0StaticTests.ToolListBudget_…` đo tổng định nghĩa các nhóm `m<k>-…` của mỗi bước):

| Bước | Lệnh mới (kế hoạch) | Ký tự tối đa |
| --- | --- | --- |
| M1 | 4 | 4 800 |
| M2 | 3 | 3 600 |
| M3 | 2 | 2 400 |
| M4 | 3 | 3 600 |
| M5 | 3 | 3 600 |

Vượt phần của mình thì rút gọn mô tả; không nâng số trong test, không nâng trần 80 000.

## 7. Kiểm trước khi báo xong (thêm vào mục 9 của `cho-cam.md`)

- Lệnh xuất: mẫu trong `WriteToolSamples.M2.cs`, test riêng chứng minh Không thì không có thư mục / file, IFC luôn hỏi, quá
  10 lệnh mỗi lượt bị từ chối, mô hình giả không đổi, `UndoSteps` không tăng.
- Chạy `M0StaticTests` (cách mở xuất, `Document.Export`, `ForExport`, không tham số đường dẫn, ngân sách).
