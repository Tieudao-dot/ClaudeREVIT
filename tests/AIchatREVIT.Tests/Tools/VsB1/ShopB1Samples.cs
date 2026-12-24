using System;
using System.Collections.Generic;
using AIchatREVIT.Tests.Tools.VsB2;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.VsB1
{
    /// <summary>Kho dữ liệu shop trong bộ nhớ (đi qua đúng đường JSON như file), có sẵn một tờ để lệnh xuất có gì mà xuất.</summary>
    internal sealed class MemoryShopBook : IShopBook
    {
        private string _json;

        public MemoryShopBook()
        {
            var data = new ShopData();
            data.Sheets.Add(new ShopRow { Number = "A-101", Name = "Mặt bằng" });
            _json = data.ToJson();
        }

        public int Writes { get; private set; }

        public string Key => "bo-nho";

        public ShopData Read() => ShopData.Parse(_json, ToolLimits.MaxShopDataBytes)!;

        public ShopData Update(Action<ShopData> change)
        {
            ShopData data = Read();
            change(data);
            _json = data.ToJson();
            Writes++;
            return data;
        }
    }

    internal static class ShopB1Samples
    {
        [PackWriteSampleSet]
        public static Dictionary<string, string> Samples(FakeRevit revit)
        {
            revit.Nc3AddSheet("A-101", "Mặt bằng");
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["shop_sheet_list"] = "{\"sheets\":[{\"number\":\"A-102\",\"name\":\"Mặt cắt\",\"scale\":50}]}",
                ["shop_register"] = "{\"submit\":{\"sheets\":[\"A-101\"],\"date\":\"2026-12-24\"}}",
                ["export_shop_register"] = "{}",
            };
        }
    }
}
