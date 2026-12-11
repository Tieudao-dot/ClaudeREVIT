using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Vectơ / điểm 3 chiều (đợt LV1, luồng L3 "Nhìn 3D"). Không phụ thuộc Revit; đơn vị do người dùng của nó chọn (lệnh dùng đơn vị nội bộ).</summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }

        public double Y { get; }

        public double Z { get; }

        public double Length => Math.Sqrt((X * X) + (Y * Y) + (Z * Z));

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static Vec3 operator *(Vec3 a, double k) => new Vec3(a.X * k, a.Y * k, a.Z * k);

        public double Dot(Vec3 other) => (X * other.X) + (Y * other.Y) + (Z * other.Z);

        public Vec3 Cross(Vec3 o) => new Vec3((Y * o.Z) - (Z * o.Y), (Z * o.X) - (X * o.Z), (X * o.Y) - (Y * o.X));

        /// <summary>Vectơ đơn vị cùng hướng; vectơ không thì trả vectơ không.</summary>
        public Vec3 Normalized()
        {
            double length = Length;
            return length < 1e-12 ? default : new Vec3(X / length, Y / length, Z / length);
        }

        public bool Equals(Vec3 other) => X == other.X && Y == other.Y && Z == other.Z;

        public override bool Equals(object? obj) => obj is Vec3 other && Equals(other);

        public override int GetHashCode() => (X.GetHashCode() * 397) ^ (Y.GetHashCode() * 17) ^ Z.GetHashCode();
    }

    /// <summary>Hộp bao theo trục (đơn vị nội bộ): hộp cắt của view 3D, hộp bao mô hình hoặc phần tử.</summary>
    public sealed class ViewBox3
    {
        public ViewBox3(Vec3 min, Vec3 max)
        {
            Min = new Vec3(Math.Min(min.X, max.X), Math.Min(min.Y, max.Y), Math.Min(min.Z, max.Z));
            Max = new Vec3(Math.Max(min.X, max.X), Math.Max(min.Y, max.Y), Math.Max(min.Z, max.Z));
        }

        public Vec3 Min { get; }

        public Vec3 Max { get; }

        public Vec3 Center => (Min + Max) * 0.5;

        /// <summary>Đường chéo hộp.</summary>
        public double Diagonal => (Max - Min).Length;

        /// <summary>Hộp mới nở ra mỗi mặt phẳng đứng (X, Y) <paramref name="margin"/>; cao độ giữ nguyên.</summary>
        public ViewBox3 WithPlanMargin(double margin) =>
            new ViewBox3(new Vec3(Min.X - margin, Min.Y - margin, Min.Z), new Vec3(Max.X + margin, Max.Y + margin, Max.Z));

        /// <summary>Hộp mới nở ra mọi phía <paramref name="margin"/>.</summary>
        public ViewBox3 Grown(double margin) =>
            new ViewBox3(new Vec3(Min.X - margin, Min.Y - margin, Min.Z - margin), new Vec3(Max.X + margin, Max.Y + margin, Max.Z + margin));

        /// <summary>Hộp bao của nhiều hộp; null khi danh sách rỗng.</summary>
        public static ViewBox3? Union(IEnumerable<ViewBox3> boxes)
        {
            List<ViewBox3> list = boxes.ToList();
            if (list.Count == 0)
            {
                return null;
            }

            return new ViewBox3(
                new Vec3(list.Min(b => b.Min.X), list.Min(b => b.Min.Y), list.Min(b => b.Min.Z)),
                new Vec3(list.Max(b => b.Max.X), list.Max(b => b.Max.Y), list.Max(b => b.Max.Z)));
        }
    }

    /// <summary>Góc nhìn có sẵn của view 3D (<c>angle</c> / <c>preset</c>). Tên Claude thấy: <see cref="View3DAngles.Names"/>.</summary>
    public enum View3DAngle
    {
        /// <summary>Trục đo nhìn từ góc Đông Bắc (camera ở Đông Bắc, nhìn về Tây Nam và xuống).</summary>
        IsoNE,

        IsoSE,

        IsoSW,

        IsoNW,

        /// <summary>Nhìn thẳng từ trên xuống (Bắc ở phía trên ảnh).</summary>
        Top,

        /// <summary>Mặt trước: camera ở phía Nam nhìn về Bắc.</summary>
        Front,

        /// <summary>Mặt sau: camera ở phía Bắc nhìn về Nam.</summary>
        Back,

        /// <summary>Mặt trái: camera ở phía Tây nhìn về Đông.</summary>
        Left,

        /// <summary>Mặt phải: camera ở phía Đông nhìn về Tây.</summary>
        Right,
    }

    /// <summary>Máy ảnh của view 3D: vị trí mắt, hướng lên và hướng nhìn (ba vectơ đơn vị vuông góc, eye theo đơn vị nội bộ).</summary>
    public sealed class View3DOrientation
    {
        public View3DOrientation(Vec3 eye, Vec3 up, Vec3 forward)
        {
            Eye = eye;
            Up = up;
            Forward = forward;
        }

        public Vec3 Eye { get; }

        public Vec3 Up { get; }

        public Vec3 Forward { get; }
    }

    /// <summary>Tên góc nhìn Claude dùng và phép tính máy ảnh từ góc nhìn hoặc từ cặp mắt / đích.</summary>
    public static class View3DAngles
    {
        /// <summary>Tên góc nhìn theo thứ tự <see cref="View3DAngle"/>.</summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "iso_ne", "iso_se", "iso_sw", "iso_nw", "top", "front", "back", "left", "right",
        };

        public static View3DAngle Parse(string name)
        {
            int index = Array.IndexOf(Names.ToArray(), name);
            if (index < 0)
            {
                throw new ToolException("Unknown angle \"" + name + "\". Use one of: " + string.Join(", ", Names) + ".");
            }

            return (View3DAngle)index;
        }

        public static string NameOf(View3DAngle angle) => Names[(int)angle];

        /// <summary>
        /// Máy ảnh nhìn vào tâm <paramref name="box"/> theo <paramref name="angle"/>; mắt đặt cách tâm
        /// <see cref="ToolLimits.ViewEyeDistanceFactor"/> lần đường chéo hộp (view trục đo chỉ dùng hướng; khoảng cách để hộp cắt và
        /// tâm xoay hợp lý). Tính hoàn toàn bằng hình học, đơn vị nội bộ.
        /// </summary>
        public static View3DOrientation FromAngle(View3DAngle angle, ViewBox3 box)
        {
            Vec3 forward = ForwardOf(angle);
            double distance = Math.Max(box.Diagonal, 1) * ToolLimits.ViewEyeDistanceFactor;
            Vec3 eye = box.Center - (forward * distance);
            return new View3DOrientation(eye, UpFor(forward), forward);
        }

        /// <summary>Máy ảnh từ mắt tới đích (cùng đơn vị). Mắt trùng đích thì ném <see cref="ToolException"/> (không có hướng nhìn).</summary>
        public static View3DOrientation FromEyeAndTarget(Vec3 eye, Vec3 target)
        {
            Vec3 diff = target - eye;
            if (!IsFinite(eye) || !IsFinite(target) || !IsFinite(diff) || double.IsInfinity(diff.Length))
            {
                throw new ToolException("perspective: eye and target must be ordinary finite numbers. Give two different points.");
            }

            Vec3 forward = diff.Normalized();
            if (forward.Length < 0.5)
            {
                throw new ToolException("perspective: eye and target are the same point, so there is no direction to look in. Give two different points.");
            }

            return new View3DOrientation(eye, UpFor(forward), forward);
        }

        private static bool IsFinite(Vec3 v) => !double.IsNaN(v.X + v.Y + v.Z) && !double.IsInfinity(v.X + v.Y + v.Z);

        /// <summary>Hướng nhìn (vectơ đơn vị) của góc nhìn: trục đo nghiêng đều ba trục (như Revit "Isometric").</summary>
        public static Vec3 ForwardOf(View3DAngle angle)
        {
            double iso = 1 / Math.Sqrt(3);
            switch (angle)
            {
                case View3DAngle.IsoNE: return new Vec3(-iso, -iso, -iso);
                case View3DAngle.IsoSE: return new Vec3(-iso, iso, -iso);
                case View3DAngle.IsoSW: return new Vec3(iso, iso, -iso);
                case View3DAngle.IsoNW: return new Vec3(iso, -iso, -iso);
                case View3DAngle.Top: return new Vec3(0, 0, -1);
                case View3DAngle.Front: return new Vec3(0, 1, 0);
                case View3DAngle.Back: return new Vec3(0, -1, 0);
                case View3DAngle.Left: return new Vec3(1, 0, 0);
                default: return new Vec3(-1, 0, 0);
            }
        }

        /// <summary>Hướng lên vuông góc hướng nhìn: Z thế giới, hoặc Y khi nhìn thẳng đứng.</summary>
        public static Vec3 UpFor(Vec3 forward)
        {
            Vec3 world = Math.Abs(forward.Z) > 0.999 ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1);
            return (world - (forward * world.Dot(forward))).Normalized();
        }
    }
}
