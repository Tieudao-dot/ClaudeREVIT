using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N6: phần giả của chụp ảnh view và file CAD đã link / nhập. File CAD không phải phần tử mô hình (không vào
    /// kho chung, không có trong <c>Fingerprint</c>): giữ ở danh sách riêng, chỉ dựng bằng <see cref="Nc6AddCad"/>.
    /// Chụp ảnh giả ghi một file PNG (chữ ký + khối IHDR đúng cỡ) vào thư mục được giao, đặt tên kiểu Revit
    /// ("view - Floor Plan - Level 1.png").
    /// </summary>
    internal sealed partial class FakeRevit
    {
        private readonly List<Nc6FakeCad> _nc6Cads = new List<Nc6FakeCad>();

        /// <summary>Các lần chụp (id view, cỡ, thư mục).</summary>
        public List<(long ViewId, int PixelSize, string Folder)> Nc6Exports { get; } = new List<(long, int, string)>();

        /// <summary>Có thì lần chụp ghi file rồi ném lỗi này (giả "mất thiết bị DirectX" sau khi đã ghi dở file).</summary>
        public string? Nc6ExportError { get; set; }

        /// <summary>Có thì lần chụp ghi đúng các byte này (giả file không phải PNG, file quá lớn).</summary>
        public byte[]? Nc6ExportBytes { get; set; }

        /// <summary>Chụp mà không ghi file nào.</summary>
        public bool Nc6ExportWritesNothing { get; set; }

        /// <summary>
        /// Gọi sau khi chụp giả đã ghi file, trước khi trả về (bước test N6: tráo thư mục chụp thành lối tắt, cấy lối tắt vào thư
        /// mục chụp, cho một Revit khác chụp cùng lúc).
        /// </summary>
        public Action<string>? Nc6OnExport { get; set; }

        /// <summary>Tỉ lệ cao / rộng của ảnh giả.</summary>
        public double Nc6AspectRatio { get; set; } = 0.75;

        /// <summary>Lần đọc hình CAD cuối: số nét tối đa được xin.</summary>
        public int? Nc6LastMaxCurves { get; private set; }

        /// <summary>Thêm một file CAD (dựng mô hình ban đầu cho test).</summary>
        public Nc6FakeCad Nc6AddCad(string name, bool linked = true, long? levelId = null, Nc6Transform? transform = null, string? onlyInView = null)
        {
            var cad = new Nc6FakeCad(NewId(), name, linked, levelId, transform ?? Nc6Transform.Identity, onlyInView);
            _nc6Cads.Add(cad);
            return cad;
        }

        public void ExportNc6ViewImage(long viewId, int pixelSize, string folder)
        {
            Touch("ExportNc6ViewImage");
            Nc6Exports.Add((viewId, pixelSize, folder));
            FakeElement view = Find(viewId) ?? throw new ToolException("No view has the id " + viewId + ".");
            if (Nc6ExportWritesNothing)
            {
                return;
            }

            // Revit ghép tên view vào tên file; ký tự không hợp lệ trong tên file thay bằng "_" (bước test N6: tên view có ký tự lạ).
            string fileName = "view - " + view.Category + " - " + view.Name + ".png";
            fileName = new string(fileName.Select(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 ? '_' : c).ToArray());
            string file = Path.Combine(folder, fileName);
            int height = Math.Max(1, (int)Math.Round(pixelSize * Nc6AspectRatio));
            File.WriteAllBytes(file, Nc6ExportBytes ?? Nc6Png(pixelSize, height));
            Nc6OnExport?.Invoke(folder);
            if (Nc6ExportError != null)
            {
                throw new ToolException(Nc6ExportError);
            }
        }

        public IReadOnlyList<Nc6CadImport> GetNc6CadImports()
        {
            Touch("GetNc6CadImports");
            return _nc6Cads.Select(c => new Nc6CadImport(c.Id, c.Name, c.Linked)
            {
                LevelId = c.LevelId,
                OwnerViewName = c.OnlyInView,
                Elevation = c.Transform.Origin.Z,
                Layers = c.Curves.Select(x => x.Layer).Concat(c.ExtraLayers).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(),
            }).ToList();
        }

        public Nc6CadGeometry ReadNc6CadGeometry(long importId, int maxCurves)
        {
            Touch("ReadNc6CadGeometry");
            Nc6LastMaxCurves = maxCurves;
            Nc6FakeCad cad = _nc6Cads.FirstOrDefault(c => c.Id == importId) ?? throw new ToolException("No CAD file is placed with the id " + importId + ".");
            List<Nc6CadCurve> curves = cad.Curves.Take(maxCurves).ToList();
            return new Nc6CadGeometry(new[] { new Nc6CadPart(cad.Transform, curves) }, cad.Curves.Count > maxCurves || cad.ForceTruncated);
        }

        /// <summary>Byte của một file PNG giả: chữ ký, khối IHDR (rộng × cao, CRC đúng), khối IEND.</summary>
        public static byte[] Nc6Png(int width, int height)
        {
            var bytes = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            var ihdr = new List<byte>();
            ihdr.AddRange(BigEndian(width));
            ihdr.AddRange(BigEndian(height));
            ihdr.AddRange(new byte[] { 8, 6, 0, 0, 0 });
            Chunk(bytes, "IHDR", ihdr.ToArray());
            Chunk(bytes, "IEND", new byte[0]);
            return bytes.ToArray();
        }

        private static void Chunk(List<byte> output, string type, byte[] data)
        {
            output.AddRange(BigEndian(data.Length));
            byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
            output.AddRange(typeBytes);
            output.AddRange(data);
            output.AddRange(BigEndian((int)Crc(typeBytes.Concat(data).ToArray())));
        }

        private static byte[] BigEndian(int value) => new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };

        private static uint Crc(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            foreach (byte b in data)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++)
                {
                    crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
                }
            }

            return crc ^ 0xFFFFFFFF;
        }
    }

    /// <summary>Một file CAD giả: nét theo toạ độ riêng của file (đơn vị nội bộ giả) và phép đặt vào dự án.</summary>
    internal sealed class Nc6FakeCad
    {
        public Nc6FakeCad(long id, string name, bool linked, long? levelId, Nc6Transform transform, string? onlyInView)
        {
            Id = id;
            Name = name;
            Linked = linked;
            LevelId = levelId;
            Transform = transform;
            OnlyInView = onlyInView;
        }

        public long Id { get; }

        public string Name { get; }

        public bool Linked { get; }

        public long? LevelId { get; }

        public Nc6Transform Transform { get; }

        public string? OnlyInView { get; }

        public List<Nc6CadCurve> Curves { get; } = new List<Nc6CadCurve>();

        /// <summary>Lớp có trong file nhưng không có nét đọc được (vd chỉ có chữ).</summary>
        public List<string> ExtraLayers { get; } = new List<string>();

        public bool ForceTruncated { get; set; }

        /// <summary>Thêm đoạn thẳng theo mm của file (đổi sang đơn vị nội bộ giả).</summary>
        public Nc6FakeCad Line(string layer, double x1, double y1, double x2, double y2) =>
            Add(new Nc6CadCurve(layer, Nc6CurveKind.Line, new[] { P(x1, y1), P(x2, y2) }));

        public Nc6FakeCad Arc(string layer, double x1, double y1, double xm, double ym, double x2, double y2) =>
            Add(new Nc6CadCurve(layer, Nc6CurveKind.Arc, new[] { P(x1, y1), P(xm, ym), P(x2, y2) }));

        public Nc6FakeCad Circle(string layer, double cx, double cy, double radiusMm) =>
            Add(new Nc6CadCurve(layer, Nc6CurveKind.Circle, new[] { P(cx, cy) }, radiusMm * FakeUnits.Length));

        public Nc6FakeCad Polyline(string layer, bool approximated, params double[] xy)
        {
            var points = new List<Nc6Point>();
            for (int i = 0; i + 1 < xy.Length; i += 2)
            {
                points.Add(P(xy[i], xy[i + 1]));
            }

            return Add(new Nc6CadCurve(layer, Nc6CurveKind.Polyline, points, approximated: approximated));
        }

        private Nc6FakeCad Add(Nc6CadCurve curve)
        {
            Curves.Add(curve);
            return this;
        }

        private static Nc6Point P(double xMm, double yMm) => new Nc6Point(xMm * FakeUnits.Length, yMm * FakeUnits.Length, 0);
    }
}
