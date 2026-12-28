using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace AIchatREVIT.Tests.Tools.VsB2
{
    /// <summary>
    /// Đánh dấu một hàm <c>static Dictionary&lt;string, string&gt; Ten(FakeRevit revit)</c> cho mẫu (tên lệnh → tham số JSON) của lệnh ghi
    /// TRONG GÓI (A5, A7, A8, B1). Mỗi việc đặt hàm ở file riêng, không đụng file này. Lệnh ghi của gói thiếu mẫu thì <see cref="ToolPackTests"/> đỏ.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class PackWriteSampleSetAttribute : Attribute
    {
    }

    internal static class PackWriteSamples
    {
        public static Dictionary<string, string> All(FakeRevit revit)
        {
            var all = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (MethodInfo method in typeof(PackWriteSamples).Assembly.GetTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Where(m => m.GetCustomAttribute<PackWriteSampleSetAttribute>() != null))
            {
                foreach (KeyValuePair<string, string> sample in (IReadOnlyDictionary<string, string>)method.Invoke(null, new object[] { revit })!)
                {
                    all.Add(sample.Key, sample.Value);
                }
            }

            return all;
        }
    }
}
