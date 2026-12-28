# Chỗ cắm cho các đợt nâng cấp: cách thêm một nhóm lệnh

Viết ở đợt N0 (09/12/2026, nhánh `rvt/nc0-cho-cam`). Đọc trước khi làm N1…N10. Kế hoạch đợt nâng cấp:
`docs/nang-cap/ke-hoach.md` (mục 3.4, 3.5, 4, 5). Bàn giao N0: `docs/ban-giao/nc0.md`.

Chữ tắt: `TC` = `src/AIchatREVIT.Tools.Core/`, `T` = `src/AIchatREVIT.Tools/`, `TT` = `tests/AIchatREVIT.Tests/`.
`<N>` là số đợt (1…10), `Xxx` là tên nhóm (ví dụ `Transform`, `Room`, `Beam`).

## 1. Nguyên tắc

- Mỗi đợt **chỉ tạo file mới của mình**. File chung duy nhất mà đợt sửa là `TC/ToolGroups.cs`, và chỉ **thêm dòng
  `XxxTools.Group,` ngay dưới chỗ giữ `// nc<N>:`** của mình. Không xoá, không đổi chỗ dòng chú thích, không sửa dòng
  của đợt khác. Các chỗ giữ cách nhau một dòng trống, nên ba đợt chạy song song gộp bằng git không chồng (N0 đã thử:
  ba nhánh thêm dòng dưới `// nc1`, `// nc2`, `// nc3`, gộp nối tiếp không xung đột).
- Ngoại lệ đã ghi trong kế hoạch: N2 điền `RunStairsScope` trong `T/RevitTransactions.cs` và thêm một kiểm tra
  `StairsEditScope` vào `TT/Tools/StaticRulesTests.cs`; N6 sửa `Mcp/` và `TC/ToolService.cs` (trả ảnh).
- Thứ tự lệnh trong `tools/list` = thứ tự nhóm trong `ToolGroups.All`, rồi thứ tự `ToolEntry` trong nhóm. 16 lệnh có
  từ trước (nhóm `core`) luôn đứng đầu, giống từng ký tự ảnh chụp trước N0
  (`TT/Tools/Data/tools-list-truoc-nc0.txt`, test `ToolListSnapshotTests`). Không sửa lệnh cũ, không sửa ảnh chụp.
- Mọi quy tắc của mục "Quy tắc kỹ thuật khi làm với Revit" trong `CLAUDE.md` vẫn giữ: chỉ `RevitTransactions*` mở
  Transaction, chỉ `RevitUnitConverter*` gọi `UnitUtils`, `#if` chỉ ở `RevitCompat*.cs`, lệnh ghi đi qua
  `ToolContext.Write`. Test tĩnh nhận file `X.Nc<N>.cs` như file `X.cs`, nhưng mỗi file `X.Nc<N>.cs` **chỉ được khai lớp
  `X` (partial)**, không lớp nào khác (`StaticRulesTests.PartialClassFiles_DeclareOnlyTheirOwnClass`). Không được tạo
  `RevitTransactions.Nc<N>.cs`.

## 2. Danh sách file của một đợt

| File | Bắt buộc | Nội dung |
| --- | --- | --- |
| `TC/Groups/XxxTools.cs` | có | Tên lệnh (hằng), `ToolSpec` từng lệnh, nhóm `Group` (tên lệnh, tên tiếng Việt, hàm dựng). Một đợt có thể có nhiều nhóm (N1: `TransformTools`, `RoomTools`, `OpeningTools`) |
| `TC/ToolGroups.cs` | có | Thêm `XxxTools.Group,` dưới `// nc<N>:` (một dòng mỗi nhóm, các dòng liền nhau) |
| `TC/ToolLimits.Nc<N>.cs` | nếu có số | `public static partial class ToolLimits { … }` và / hoặc `ToolDefaults`. Chỉ hai lớp đó, chỉ hằng số |
| `TC/Backend.Nc<N>.cs` | nếu cần đọc / ghi Revit mới | `public partial interface IRevitBackend { … }`, `public partial interface IRevitWriter { … }`, bản ghi (record, enum) mới của đợt |
| `T/RevitBackend.Nc<N>.cs` | theo `Backend.Nc<N>.cs` | `public sealed partial class RevitBackend { … }`: phần đọc thật |
| `T/RevitWriter.Nc<N>.cs` | theo `Backend.Nc<N>.cs` | `internal sealed partial class RevitWriter { … }`: phần ghi thật (đã ở trong Transaction) |
| `T/RevitCompat.Nc<N>.cs` | nếu API khác giữa các đời | `internal static partial class RevitCompat { … }`; `#if` chỉ được ở đây |
| `TT/Tools/FakeRevit.Nc<N>.cs` | theo `Backend.Nc<N>.cs` | `internal sealed partial class FakeRevit { … }`: phần giả, dùng kho phần tử chung (mục 5) |
| `TT/Tools/WriteToolSamples.Nc<N>.cs` | nếu có lệnh ghi | Một hàm `[WriteToolSampleSet]` (mục 6) |
| `TT/Tools/SchemaSamples.Nc<N>.cs` | có | Một hàm `[SchemaSampleSet]` (mục 6), mẫu cho **mọi** lệnh mới (đọc và ghi) |
| `TT/Tools/Nc<N>/*.cs` | có | Test riêng của đợt (mục 7) |
| `TT/NghiemThu/Nc<N>Tests.cs` | theo kế hoạch | Kịch bản qua đường thật (`NghiemThuRig`) |
| `docs/checklist-nc<N>.md`, `docs/ban-giao/nc<N>.md` | có | Checklist thử tay, bàn giao |

Không sửa: `ToolNames.cs`, `ToolService.cs`, `ReadTools.cs` (enum `kind` đã đủ, mục 4), `ToolContext.cs`,
`Safety.cs`, `SafetyTexts.cs`, `Backend.cs`, `RevitBackend.cs`, `RevitWriter.cs`, `RevitCompat.cs`, `FakeRevit.cs`,
`FakeRevit.Kho.cs`, `WriteToolSamples.cs`, `SchemaSamples.cs`, `SchemaTests.cs`, `SafetyBypassTests.cs`,
`ClaudeWorkspace.cs` (lời dặn Claude không còn danh sách lệnh). Thấy thiếu chỗ cắm thì báo luồng điều phối, không tự sửa
file chung.

## 3. Ví dụ đủ: nhóm `TransformTools` của N1 (một lệnh ghi)

### 3.1. `TC/ToolLimits.Nc1.cs`

```csharp
namespace AIchatREVIT.Tools.Core
{
    public static partial class ToolLimits
    {
        /// <summary>Số phần tử tối đa xoay một lần (số đề xuất N1, chờ chủ dự án duyệt).</summary>
        public const int MaxRotateIds = 500;
    }
}
```

Số khách gặp (trần số mục, góc, khoảng cách mặc định…) chỉ nằm ở `ToolLimits*.cs`. Trong file lệnh, `new NumberSchema(…)`
/ `ArraySchema(…)` không được có số lớn hơn 3 (`AdversarialToolTests.ToolCore_HasNoCustomerNumbersOutsideToolLimits`).
Số mới ghi vào bảng "Con số chờ chủ dự án duyệt" của bàn giao.

### 3.2. `TC/Backend.Nc1.cs`

```csharp
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    public partial interface IRevitWriter
    {
        /// <summary>Xoay các phần tử quanh trục đứng qua <paramref name="center"/> (đơn vị nội bộ), góc radian.</summary>
        void Rotate(IReadOnlyList<long> ids, XY center, double angleRadians);
    }
}
```

Thêm phương thức vào `IRevitWriter` / `IRevitBackend` thì **phải** cài ở cả `RevitWriter.Nc1.cs` / `RevitBackend.Nc1.cs`
(Revit thật) và `FakeRevit.Nc1.cs` (giả), nếu không bộ test hay add-in không biên dịch. Đặt tên phương thức đủ riêng
(ví dụ `RotateElements`, không `Apply`) để hai đợt song song không vô tình khai trùng tên trong cùng giao diện.

### 3.3. `TC/Groups/TransformTools.cs`

```csharp
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Đợt nâng cấp N1: xoay phần tử. Đăng ký ở ToolGroups.cs (// nc1).</summary>
    internal static class TransformTools
    {
        public const string RotateElements = "rotate_elements";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc1-transform",
            new ToolEntry(RotateElements, "Xoay phần tử", Rotate));

        private static ToolSpec Rotate()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", new ArraySchema("Ids of the elements to rotate.", Schema.ElementId("Element id."), 1, ToolLimits.MaxRotateIds))
                .Required("angle_deg", new NumberSchema("Angle in degrees, counter-clockwise seen from above.", -ToolLimits.MaxRotationDeg, ToolLimits.MaxRotationDeg))
                .Required("center", new ObjectSchema("Point the vertical rotation axis goes through.")   /* object lồng phải có mô tả */
                    .Required("x_mm", new NumberSchema("X in mm from the project's internal origin.", -ToolLimits.MaxCoordinateMm, ToolLimits.MaxCoordinateMm))
                    .Required("y_mm", new NumberSchema("Y in mm from the project's internal origin.", -ToolLimits.MaxCoordinateMm, ToolLimits.MaxCoordinateMm)));
            return new ToolSpec(
                RotateElements,
                "Rotate existing elements around a vertical axis through a point (mm), all in one undo step. Returns their new positions in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<long> ids = args["element_ids"].Items.Select(v => v.AsInt64!.Value).ToList();   // kiểm tham số ở đây, chưa chạm Revit
                    double angle = Args.Num(args, "angle_deg");
                    XY centerMm = Args.PointMm(args["center"]);
                    return context =>                                    // chạy trên luồng chính của Revit
                    {
                        // Đọc, kiểm phần tử có thật, đổi mm → đơn vị nội bộ bằng context.Units
                        XY center = new XY(context.Units.Mm(centerMm.X), context.Units.Mm(centerMm.Y));
                        var intent = new WriteIntent(RotateElements, ids.Count, false,
                            "Xoay " + ids.Count + " phần tử " + ToolContext.Text(angle) + "°.",   // câu tiếng Việt trong hộp xác nhận
                            details: null, elementIds: ids);                                     // phần tử ĐÃ CÓ bị sửa: để kiểm workshared
                        WriteOutcome<bool> outcome = context.Write(intent, writer =>
                        {
                            writer.Rotate(ids, center, context.Units.ToInternal(angle, Quantity.Angle));   // không tự nhân π/180
                            return true;
                        });
                        return JsonValue.NewObject().Add("rotated", ids.Count).Add("warnings", ToolContext.WarningsJson(outcome.Warnings));
                    };
                });
        }
    }
}
```

(Ví dụ rút gọn để thấy khung; hàm phụ `Args.*` nằm cuối `TC/ToolSpec.cs`, `ToolLimits.MaxRotationDeg` đã có. Xem các lệnh
cũ ở `DrawTools.cs`, `ElementTools.cs` (`MoveElements`: lọc id trùng, kiểm phần tử có thật, phần tử bị ghim, phần tử đi
kèm) để làm đủ và trả vị trí thật sau khi sửa. Các hàm phụ đó là `private` trong `ElementTools.cs` (file không được sửa):
viết lại trong file nhóm của mình.)

Trả số trong kết quả: `JsonValue.Add` chỉ nhận chữ, `bool`, `long` (và `int`); số thực thì `.Add("slope_deg", JsonValue.From(x))`,
chiều dài đơn vị nội bộ thì `.Add("length_mm", context.MmJson(x))`, điểm thì `Args.PointJson(context, p)` (bước test N0 thử
viết nhóm thứ hai và vấp chỗ này).

Lệnh ghi khai cho cổng số phần tử **không nhỏ hơn** số phần tử thật sự bị đổi (thêm, xoá, sửa; kể cả phần tử đi kèm). Lệnh
sửa / xoá phần tử đã có (không tạo phần tử mới) phải truyền `elementIds` để kiểm phần tử workshared. Test chung
`Nc0KiemLaiTests.EveryWriteTool_DeclaresAtLeastTheElementsItChanges_…` chạy mẫu của mọi lệnh ghi và đỏ nếu sai một trong hai
điều này (trước bước test N0, lệnh khai ở `CountsExistingElements` khai 0 phần tử mà sửa 500 phần tử thì không test nào bắt
và cổng không hỏi).

### 3.4. `TC/ToolGroups.cs`: đúng một dòng

```csharp
            // nc1: N1 (xoay, mirror, lỗ mở, phòng) thêm dòng đăng ký ngay dưới dòng này.
            TransformTools.Group,
            RoomTools.Group,
            OpeningTools.Group,

            // nc2: N2 (dầm, mái, cầu thang) thêm dòng đăng ký ngay dưới dòng này.
```

Không để dòng trống giữa các dòng của mình (test `Nc0ChoCamTests.ToolGroupsFile_HasTenPlaceholders_…` đòi giữa hai chỗ
giữ chỉ có dòng dạng `Xxx.Group,`). Tên nhóm (tham số đầu của `ToolGroup`) bắt đầu bằng `nc<N>-` của chính đợt, không trùng
nhóm khác, lớp nhóm nằm trong namespace `AIchatREVIT.Tools.Core`, và dòng đăng ký nằm dưới `// nc<N>:` của đợt đó (test
`Nc0KiemLaiTests.EachUpgradeGroup_HasAUniqueName_AndIsRegisteredUnderItsOwnPlaceholder`). Tên tiếng Việt khai trong `ToolEntry` tự vào `ToolNames.DisplayNames` (dòng trạng thái
"Claude đang dùng lệnh …" và nhật ký); tên lệnh tự vào `ToolNames.All` và `tools/list`.

### 3.5. `T/RevitWriter.Nc1.cs`, `T/RevitBackend.Nc1.cs`

```csharp
using System.Collections.Generic;
using Autodesk.Revit.DB;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tools
{
    /// <summary>Đợt nâng cấp N1: phần ghi Revit của xoay phần tử (lớp RevitWriter chia nhiều file, xem RevitWriter.cs).</summary>
    internal sealed partial class RevitWriter
    {
        public void Rotate(IReadOnlyList<long> ids, XY center, double angleRadians)
        {
            // Đã ở trong Transaction do RevitTransactions mở. Id đổi qua RevitCompat.ToId, không tự viết #if ở đây.
        }
    }
}
```

Không mở `Transaction`, không gọi `UnitUtils`, không `#if` trong các file này. Không gọi `Document.Delete` (chỉ
`delete_elements` được xoá; `SafetyBypassTests.OnlyDeleteElements_IsDestructive_AndNoOtherToolCanDelete`).

### 3.6. `TT/Tools/FakeRevit.Nc1.cs`

```csharp
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt nâng cấp N1: phần giả của xoay phần tử.</summary>
    internal sealed partial class FakeRevit
    {
        public void Rotate(IReadOnlyList<long> ids, XY center, double angleRadians)
        {
            WriteOp();                              // LUÔN gọi đầu tiên: kiểm đang trong Transaction, giả lỗi giữa chừng
            foreach (long id in ids)
            {
                FakeElement element = Find(id)!;   // phần tử của mọi đợt nằm chung một kho
                element.Extra["nc1.rotation"] = angleRadians;
            }
        }

        // Phần đọc giả (phương thức đợt khai trong IRevitBackend): gọi Touch("<tên>") đầu tiên, như mọi hàm đọc của
        // FakeRevit.cs, để test bắt được lời gọi "Revit API" ngoài luồng chính giả (WrongThreadCalls).
        public IReadOnlyList<ElementSummary> ListNc1Rooms()
        {
            Touch("ListNc1Rooms");
            return ElementsOf("Rooms").Select(e => new ElementSummary(e.Id, e.Category, e.Name)).ToList();
        }
    }
}
```

(Hàm đọc `ListNc1Rooms` chỉ để minh hoạ: phải khai tương ứng trong `IRevitBackend` ở `Backend.Nc1.cs` và cài ở `RevitBackend.Nc1.cs`; cần thêm `using System.Linq;`.)

## 4. `list_types` và `TypeKind` đã có sẵn

N0 thêm sẵn các giá trị `kind` (mục 3.5 của kế hoạch). Đợt sau **không** sửa `ReadTools.cs`, `ToolContext.KindName`,
`Backend.cs` cho việc này; chỉ dùng:

| `kind` (`list_types`) | `TypeKind` | Revit thật đọc | Mặc định dự án (`FindType` không tên) | Giả (`FakeRevit.Kho.cs`) |
| --- | --- | --- | --- | --- |
| `beam` | `Beam` | `FamilySymbol` loại Structural Framing | không | `M_Concrete-Rectangular Beam: 300 x 600mm` |
| `roof` | `Roof` | `RoofType` | `ElementTypeGroup.RoofType` | `Basic Roof: Generic - 400mm` (mặc định) |
| `stairs` | `Stairs` | `Architecture.StairsType` | `ElementTypeGroup.StairsType` | `Assembled Stair: 190mm max riser 250mm going` (mặc định) |
| `title_block` | `TitleBlock` | `FamilySymbol` loại Title Blocks | không | `A1 metric: A1` |
| `floor_plan_view` | `FloorPlanView` | `ViewFamilyType` `ViewFamily.FloorPlan` | `ViewTypeFloorPlan` | `Floor Plan: Floor Plan` (mặc định) |
| `section_view` | `SectionView` | `ViewFamilyType` `ViewFamily.Section` | `ViewTypeSection` | `Section: Building Section` (mặc định) |
| `view_3d` | `View3D` | `ViewFamilyType` `ViewFamily.ThreeDimensional` | `ViewType3D` | `3D View: 3D View` (mặc định) |
| `dimension` | `Dimension` | `DimensionType` có `StyleType == Linear` | `LinearDimensionType` | `Linear Dimension Style: Diagonal - 3mm Arial` (mặc định) |
| `tag` | `Tag` | loại phần tử của Door / Window / Room / Wall / Column / Structural Column / Structural Framing Tags | không | ba tag: cửa đi, cửa sổ, phòng |

Trong lệnh: `TypeInfo type = context.FindType(TypeKind.Roof, Args.Str(args, "roof_type"), "roof_type", "Use list_types kind=roof.");`
Lỗi tự nêu đúng tên loại ("roof type", "beam type", "tag type"…). Cần thêm dữ liệu giả cho test của đợt thì gọi
`revit.AddType(TypeKind.Beam, "Family", "Type", "Structural Framing")` trong test (hàm của kho, mục 5), không sửa
`FakeRevit.Kho.cs`. Phần đọc Revit thật của các loại này **chưa thử trên Revit** (bàn giao N0, mục "Chưa kiểm được").

## 5. Kho phần tử chung của `FakeRevit` (`TT/Tools/FakeRevit.Kho.cs`)

| Hàm | Dùng để |
| --- | --- |
| `long NewId()` | Id mới cho phần tử giả (chung bộ đếm với 16 lệnh cũ, nên Ctrl+Z giả và rollback đúng) |
| `FakeElement AddElement(category, name, levelId?, start?, end?, hostId?, typeId?)` | Dựng phần tử giả bất kỳ (dầm, phòng, view, tag…) |
| `IEnumerable<FakeElement> ElementsOf(category)` | Đọc lại phần tử theo loại |
| `TypeInfo AddType(kind, family, type, category, isDefault = false)` | Thêm loại giả (id từ 90001) |
| `TypeInfo TypeOf(id)`, `LevelInfo LevelOf(id)` | Tìm loại, tầng (ném lỗi nếu không có) |
| `FakeElement.Extra` | Thuộc tính riêng của đợt; khoá có tiền tố đợt (`"nc2.slope"`). Có trong `Fingerprint()` nên test "mô hình không đổi" bắt được |
| `FakeElement.InListElements` | `false` cho phần tử không phải mô hình (view, sheet, tag, chú thích): `list_elements` bỏ qua |
| `CommittedScopes` | Cách mở bước hoàn tác của từng lệnh đã commit (`WriteScope`) |

Thao tác ghi giả nào cũng gọi `WriteOp()` đầu tiên; thao tác đọc giả gọi `Touch("<tên>")` đầu tiên. Hàm phụ riêng của đợt
đặt tên có tiền tố đợt nếu dễ trùng (`Nc2Slope`, `Nc3AddView`, không `Slope`, `AddView`).

Hoàn tác và rollback giả chỉ chụp lại phần tử (`_elements`), tầng, tên trục và bộ đếm id; danh sách loại (`Types`,
`DefaultTypes`) **không** được chụp. Thao tác ghi giả không thêm / sửa loại; đợt nào thật sự cần tạo loại mới trong một lệnh
ghi (ví dụ nhân bản loại view) thì dựng loại đó như một `FakeElement` có `IsType = true`, hoặc báo luồng điều phối.

## 6. Mẫu test gom bằng reflection

```csharp
// TT/Tools/WriteToolSamples.Nc1.cs
using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        // Lệnh sửa / dời / xoay phần tử ĐÃ CÓ: khai ở CountsExistingElements (số phần tử khai cho cổng là số phần tử bị đổi,
        // không phải số phần tử mới). Lệnh tạo mới thì KHÔNG khai: test so số khai với số phần tử thật sự thêm vào.
        [WriteToolSampleSet(CountsExistingElements = new[] { TransformTools.RotateElements })]
        internal static Dictionary<string, string> Nc1(FakeRevit revit)
        {
            FakeElement wall = revit.AddWall(new XY(0, 0), new XY(6000, 0));
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [TransformTools.RotateElements] = "{\"element_ids\":[" + wall.Id + "],\"angle_deg\":90,\"center\":{\"x_mm\":0,\"y_mm\":0}}",
            };
        }
    }
}
```

```csharp
// TT/Tools/SchemaSamples.Nc1.cs
using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> Nc1() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TransformTools.RotateElements] = "{\"element_ids\":[1],\"angle_deg\":90,\"center\":{\"x_mm\":0,\"y_mm\":0}}",
        };
    }
}
```

- Hàm mẫu ghi: `static`, một tham số `FakeRevit`, trả `Dictionary<string, string>` (tên lệnh → JSON). Hàm mẫu schema:
  `static`, không tham số. Sai dạng thì test ném lỗi, không lặng lẽ bỏ qua; `Nc0ChoCamTests.Reflection_GathersEverySampleSetWrittenInTheTests`
  đếm số thuộc tính trong mã và so với số hàm tìm được.
- Tên hàm theo đợt (`Nc1`, `Nc2`…). Hai bộ có mẫu cùng một lệnh thì test báo lỗi.
- **Mọi** bộ mẫu ghi chạy mỗi lần test gọi `WriteToolSamples.Create`, trên cùng một `FakeRevit`, bộ `Core` trước rồi các
  bộ khác theo tên lớp, tên hàm. Phần tử dựng sẵn cho mẫu chỉ dựng bằng kho (mục 5), dùng id vừa dựng; không dựa vào id cố
  định hay thứ tự của bộ khác; không đổi tầng, loại có sẵn. Mẫu phải chạy được ngay (không cần hỏi lại, dưới ngưỡng 50).
- Có test chạy **lần lượt mọi mẫu** trên cùng một mô hình (`Gd4AttackTests.Gate_IsAskedWhileNoTransactionIsOpen_…`,
  `EveryCreateTool_CountsExactlyTheElementsItCreates`): mẫu của đợt phải vẫn chạy được sau khi mẫu của bộ khác đã chạy
  (kể cả `delete_elements` của bộ `Core` xoá một tường của bộ đó), nên mẫu chỉ dùng phần tử do chính bộ của mình dựng.
- `CountsExistingElements` (thuộc tính của `[WriteToolSampleSet]`): lệnh mà số phần tử khai cho cổng
  (`WriteIntent.ElementCount`) không phải số phần tử mới thêm vào (sửa, dời, xoay, xoá phần tử đã có). Lệnh tạo mới
  (kể cả mirror / copy tạo bản mới) không khai, và phải khai cho cổng đúng số phần tử tạo ra.
- Có mẫu thì các test chung tự chạy lệnh mới: cổng an toàn hỏi đúng một lần trước Transaction duy nhất
  (`SafetyBypassTests`), cổng từ chối thì mô hình không đổi, tài liệu chỉ đọc / family editor / không có tài liệu thì từ
  chối (`ToolBehaviorTests.DocumentProblems_StopEveryWriteTool`), schema bắt mọi kiểu tham số sai (`SchemaTests`).
  Lệnh ghi mà thiếu mẫu thì `SafetyBypassTests.EveryWriteTool_HasASample_…` đỏ. Mỗi lệnh ghi gọi `context.Write(` đúng
  một lần trong mã (`StaticRulesTests` đếm).

## 7. Test riêng của đợt (`TT/Tools/Nc<N>/`)

Tối thiểu, theo mẫu nhóm lệnh thử của N0 (`TT/Tools/Nc0/DemoMarkerTools.cs`, `Nc0ChoCamTests.cs`, `WriteScopeTests.cs`):

- lệnh của đợt có mặt trong `ToolCatalog.CreateAll()` ở đúng chỗ (sau các nhóm đứng trước), có tên tiếng Việt, cờ đọc /
  ghi đúng, `Destructive == false`;
- chạy qua `ToolHarness` (Revit giả, luồng chính giả, cổng thật): kết quả đúng mm / độ / m², đúng một Transaction tên
  `AIchatREVIT: <lệnh>`, Ctrl+Z giả trả mô hình về như cũ, lỗi giữa chừng (`FailAtWrite`) thì rollback, quá
  `SafetyLimits.ConfirmAboveElementCount` thì hỏi và trả lời Không thì mô hình không đổi;
- lỗi tham số có gợi ý sửa (liệt kê loại có sẵn…);
- lệnh đọc không chạm cổng, kết quả dưới `ToolLimits.MaxResultChars`.

Không sửa test chung để đợt mình xanh; thấy test chung chặn sai thì báo luồng điều phối.

## 8. Ràng buộc của test chung mà lệnh mới phải qua

- Tên lệnh `snake_case` tiếng Anh, không chứa `code`, `script`, `eval`, `exec`, `python`, `macro`, `csharp`, `dynamo`,
  `shell`, `command`; tham số cũng không chứa các chữ đó (`SchemaTests.Catalog_HasNoArbitraryCodeTool`).
- Tham số không có chữ nghe như tắt việc hỏi: `confirm`, `force`, `skip`, `bypass`, `override`, `unsafe`, `no_prompt`,
  `silent`, `quiet`, `without_ask`, `dont_ask`, `auto_approve`, `yes`, `assume` (`SafetyBypassTests`). Ví dụ N4 muốn
  "bỏ qua phần tử đã có tag" thì đặt `only_untagged`, không `skip_tagged`.
- Mô tả lệnh và schema tiếng Anh, không dấu tiếng Việt, mô tả lệnh dài 40–800 ký tự; có tham số `_mm` thì mô tả nói "mm".
- Tổng độ dài `tools/list` dưới `ToolListSnapshotTests.MaxToolListChars` (80 000 ký tự; số 45 ở mục 6 của kế hoạch).
  Đợt nào làm vượt thì rút gọn mô tả, không nâng số.
- Chỉ `delete_elements` là lệnh phá; lệnh mới luôn `destructive: false`.
- Lệnh cầu thang (N2) khai `new WriteIntent(…, scope: WriteScope.StairsEdit)`; mọi lệnh khác để mặc định
  `WriteScope.Normal`. Chữ `StairsEdit` (và ép kiểu `(WriteScope)…`) chỉ được có trong `TC/Groups/Stairs*.cs`, `TC/Backend.cs`,
  `T/RevitTransactions.cs` (`Nc0KiemLaiTests.StairsEditScope_IsUsedOnlyByTheStairsGroup`).
- `partial class ToolLimits` / `ToolDefaults` chỉ khai trong file `ToolLimits*.cs`; `partial interface IRevitBackend` /
  `IRevitWriter` chỉ khai trong file `Backend*.cs` (`Nc0KiemLaiTests.LimitClassesAndBackendInterfaces_…`). Số trong
  `new XxxSchema(…)` được kiểm cả khi tham số xuống dòng. Trước khi N2 điền `RunStairsScope`, lệnh dùng `StairsEdit` trên Revit thật trả lỗi "chưa hỗ trợ"
  (`ToolErrors.StairsScopeNotSupported`) và không đổi mô hình; Revit giả coi như một bước hoàn tác.
- Lời dặn Claude (`ClaudeWorkspace.cs`, `RevitRules`) không còn danh sách lệnh: Claude thấy lệnh qua `tools/list`. Hướng
  dẫn riêng của lệnh viết trong mô tả lệnh.

## 9. Kiểm trước khi báo xong

```bash
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024   # rồi 2025, 2026, 2027: 0 cảnh báo
dotnet test tests/AIchatREVIT.Tests -c Release
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true
```

`git diff --stat origin/rvt/nc0-cho-cam` (hoặc commit xuất phát của lượt) chỉ được có file mới của đợt và một dòng mỗi
nhóm ở `TC/ToolGroups.cs` (cộng các ngoại lệ ở mục 1).
