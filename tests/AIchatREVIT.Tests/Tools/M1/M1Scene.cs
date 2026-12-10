using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.M1
{
    /// <summary>Đợt nâng cấp 2, bước M1: dựng mô hình giả cho test (cửa, cửa sổ, phòng, loại cửa thứ hai) và đọc kết quả.</summary>
    internal static class M1Scene
    {
        public const long DoorType = 4001;
        public const long WindowType = 5001;
        public const string DoorTypeName = "M_Single-Flush: 0915 x 2134mm";
        public const string D2 = "M_Single-Flush: D2";

        /// <summary>Loại cửa thứ hai "M_Single-Flush: D2" (thêm một lần).</summary>
        public static TypeInfo AddD2(FakeRevit revit) =>
            revit.Types.FirstOrDefault(t => t.FullName == D2) ?? revit.AddType(TypeKind.Door, "M_Single-Flush", "D2", "Doors");

        /// <summary><paramref name="count"/> cửa đi trên một tầng, cách nhau 1 m theo X, bắt đầu ở <paramref name="x0"/> mm.</summary>
        public static List<FakeElement> Doors(FakeRevit revit, int count, long level = 1, double x0 = 0, double y = 0) =>
            Enumerable.Range(0, count).Select(i => revit.M1AddInstance("Doors", DoorType, level, new XY(x0 + (i * 1000), y))).ToList();

        public static List<FakeElement> Windows(FakeRevit revit, int count, long level = 1, double x0 = 0, double y = 0) =>
            Enumerable.Range(0, count).Select(i => revit.M1AddInstance("Windows", WindowType, level, new XY(x0 + (i * 1000), y))).ToList();

        public static string Ids(IEnumerable<FakeElement> elements) => "[" + string.Join(",", elements.Select(e => e.Id)) + "]";

        public static List<long> IdsOf(JsonValue result) => result["ids"].Items.Select(v => v.AsInt64!.Value).ToList();

        /// <summary>Gắn cửa vào phòng (To Room) như Revit tính theo giai đoạn cuối.</summary>
        public static void InRoom(FakeElement door, FakeElement room, bool from = false) =>
            door.Extra[from ? FakeRevit.M1FromRoomKey : FakeRevit.M1ToRoomKey] = room.Id;

        public static string Mark(FakeElement element) => (element.Params.TryGetValue("Mark", out FakeParam? mark) ? mark.Value as string : null) ?? string.Empty;

        public static string Number(FakeElement room) => room.Extra.TryGetValue("nc1.number", out object? n) ? (string)n! : string.Empty;
    }
}
