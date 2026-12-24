using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Một mặt phẳng của phần tử. Family instance: lấy hình của loại (<c>GetSymbolGeometry</c>) kèm phép biến đổi, vì tài liệu Revit
    /// nói tham chiếu trong bản sao <c>GetInstanceGeometry</c> không dùng được để tạo kích thước hay cao độ.
    /// </summary>
    internal sealed class VsA5Face
    {
        public VsA5Face(PlanarFace face, Transform transform)
        {
            Face = face;
            Transform = transform;
            Origin = transform.OfPoint(face.Origin);
            Normal = transform.OfVector(face.FaceNormal).Normalize();
        }

        public PlanarFace Face { get; }

        public Transform Transform { get; }

        public XYZ Origin { get; }

        public XYZ Normal { get; }

        public Reference Reference => Face.Reference;

        public bool Contains(XYZ point) => Face.Project(Transform.Inverse.OfPoint(point)) != null;

        public XYZ Middle()
        {
            BoundingBoxUV box = Face.GetBoundingBox();
            return Transform.OfPoint(Face.Evaluate((box.Min + box.Max) * 0.5));
        }
    }
}
