using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt vẽ shop, việc A7: khối hộp và file liên kết trong Revit giả. Khối của phần tử là hộp theo trục (đơn vị nội bộ) ghi ở
    /// <see cref="FakeElement.Extra"/>; phần tử liên kết nằm trong danh sách riêng của bản đặt. Phần giao = phần chồng hai hộp (sau phép đổi của
    /// liên kết; test chỉ dùng tịnh tiến và xoay vuông góc nên hộp vẫn chính xác); lưới = 12 tam giác.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string VsA7BoxKey = "vsa7.box";
        public const string VsA7SuperKey = "vsa7.super";
        public const string VsA7DemolishedKey = "vsa7.demolished";
        public const string VsA7OptionKey = "vsa7.option";
        public const string VsA7NotWallClassKey = "vsa7.notwallclass";

        public sealed class FakeLink
        {
            public FakeLink(long instanceId, string fileName)
            {
                InstanceId = instanceId;
                FileName = fileName;
            }

            public long InstanceId { get; }

            public string FileName { get; }

            public bool Loaded { get; set; } = true;

            public VsA7Transform Transform { get; set; } = VsA7Transform.Identity;

            public bool NestedLinks { get; set; }

            public List<FakeElement> Elements { get; } = new List<FakeElement>();
        }

        public List<FakeLink> VsA7FakeLinks { get; } = new List<FakeLink>();

        /// <summary>Cặp đã nối (link, id nhỏ, id lớn).</summary>
        public HashSet<(long, long, long)> VsA7Joined { get; } = new HashSet<(long, long, long)>();

        /// <summary>Cặp đã nối mà hai khối VẪN giao nhau (Join bình thường cắt bỏ phần chồng nên phần giao rỗng).</summary>
        public HashSet<(long, long)> VsA7JoinedStillOverlapping { get; } = new HashSet<(long, long)>();

        /// <summary>Cặp mà phép giao của "Revit" ném lỗi.</summary>
        public HashSet<(long, long)> VsA7Broken { get; } = new HashSet<(long, long)>();

        /// <summary>Tài liệu có workset đang đóng (0 = mô hình đang mở, khác 0 = id bản đặt).</summary>
        public HashSet<long> VsA7ClosedWorksets { get; } = new HashSet<long>();

        /// <summary>Đồng hồ giả của lượt soát; null = đứng yên.</summary>
        public Func<TimeSpan>? VsA7Clock { get; set; }

        /// <summary>Số lần mở lượt soát chưa đóng.</summary>
        public int VsA7OpenSessions { get; private set; }

        public int VsA7Intersections { get; private set; }

        /// <summary>Thêm phần tử có khối hộp (mm). <paramref name="link"/> null = mô hình đang mở.</summary>
        public FakeElement VsA7Add(string category, string name, double x0, double y0, double z0, double x1, double y1, double z1, FakeLink? link = null,
            long? hostId = null)
        {
            FakeElement element;
            if (link == null)
            {
                element = AddElement(category, name, hostId: hostId);
            }
            else
            {
                element = new FakeElement { Id = 500000 + link.Elements.Count + (link.InstanceId * 1000), Category = category, Name = name, HostId = hostId };
                link.Elements.Add(element);
            }

            element.Extra[VsA7BoxKey] = new ViewBox3(new Vec3(Mm(x0), Mm(y0), Mm(z0)), new Vec3(Mm(x1), Mm(y1), Mm(z1)));
            return element;
        }

        public void VsA7Join(FakeElement a, FakeElement b, long link = 0) => VsA7Joined.Add((link, Math.Min(a.Id, b.Id), Math.Max(a.Id, b.Id)));

        public IReadOnlyList<VsA7Link> VsA7Links()
        {
            Touch("VsA7Links");
            return VsA7FakeLinks.Select(l => new VsA7Link(l.InstanceId, l.FileName, l.Loaded) { Transform = l.Transform, NestedLinks = l.NestedLinks }).ToList();
        }

        public IVsA7Session VsA7Open()
        {
            Touch("VsA7Open");
            VsA7OpenSessions++;
            return new Session(this);
        }

        private sealed class Session : IVsA7Session
        {
            private readonly FakeRevit _revit;

            public Session(FakeRevit revit) => _revit = revit;

            public TimeSpan Elapsed => _revit.VsA7Clock?.Invoke() ?? TimeSpan.Zero;

            public void Dispose() => _revit.VsA7OpenSessions--;

            public bool HasClosedWorksets(long linkId) => _revit.VsA7ClosedWorksets.Contains(linkId);

            private ElementFacts Facts(FakeElement element)
            {
                ElementFacts facts = _revit.Vs1Facts(element);
                if (element.Extra.ContainsKey(VsA7NotWallClassKey))
                {
                    facts.IsWall = false;
                }

                return facts;
            }

            private IEnumerable<FakeElement> In(long linkId) =>
                linkId == 0 ? _revit.Elements : _revit.VsA7FakeLinks.Single(l => l.InstanceId == linkId && l.Loaded).Elements;

            private FakeElement Get(long linkId, long id) => In(linkId).Single(e => e.Id == id);

            public IReadOnlyList<VsA7Element> Collect(long linkId, IReadOnlyList<string> ostCategories, bool allFamilies, IReadOnlyList<long>? ids)
            {
                _revit.Touch("VsA7Collect");
                return In(linkId)
                    .Where(e => ids != null ? ids.Contains(e.Id) : ostCategories.Contains(Vs1OstOf(e)) || (allFamilies && _revit.Vs1Facts(e).IsModelFamily))
                    .Select(e => new VsA7Element(linkId, e.Id, Facts(e))
                    {
                        Category = e.Category,
                        Name = e.Name,
                        Box = e.Extra.TryGetValue(VsA7BoxKey, out object? box) ? (ViewBox3?)box : null,
                        Demolished = e.Extra.ContainsKey(VsA7DemolishedKey),
                        SecondaryOption = e.Extra.ContainsKey(VsA7OptionKey),
                    })
                    .ToList();
            }

            public VsA7Relation Related(long linkId, long a, long b)
            {
                _revit.Touch("VsA7Related");
                FakeElement x = Get(linkId, a);
                FakeElement y = Get(linkId, b);
                if (x.HostId == b || y.HostId == a)
                {
                    return VsA7Relation.Hosted;
                }

                long Root(FakeElement e) => e.Extra.TryGetValue(VsA7SuperKey, out object? super) ? (long)super! : e.Id;
                if (Root(x) == Root(y))
                {
                    return VsA7Relation.PartOf;
                }

                return _revit.VsA7Joined.Contains((linkId, Math.Min(a, b), Math.Max(a, b))) ? VsA7Relation.Joined : VsA7Relation.None;
            }

            private ViewBox3? BoxOf(VsA7Element e)
            {
                if (e.Box == null)
                {
                    return null;
                }

                return e.LinkId == 0 ? e.Box : ClashGeometry.TransformBox(e.Box, _revit.VsA7FakeLinks.Single(l => l.InstanceId == e.LinkId).Transform);
            }

            public VsA7Intersection Intersect(VsA7Element a, VsA7Element b)
            {
                _revit.Touch("VsA7Intersect");
                _revit.VsA7Intersections++;
                if (_revit.VsA7Broken.Contains((a.Id, b.Id)) || _revit.VsA7Broken.Contains((b.Id, a.Id)))
                {
                    throw new InvalidOperationException("kernel failure");
                }

                if (a.LinkId == b.LinkId && _revit.VsA7Joined.Contains((a.LinkId, Math.Min(a.Id, b.Id), Math.Max(a.Id, b.Id)))
                    && !_revit.VsA7JoinedStillOverlapping.Contains((a.Id, b.Id)))
                {
                    return new VsA7Intersection(null, null);
                }

                ViewBox3? p = BoxOf(a);
                ViewBox3? q = BoxOf(b);
                if (p == null || q == null)
                {
                    return VsA7Intersection.NoGeometry;
                }

                Vec3 o = ClashGeometry.Overlap(p, q);
                if (o.X <= 0 || o.Y <= 0 || o.Z <= 0)
                {
                    return new VsA7Intersection(null, null);
                }

                var box = new ViewBox3(
                    new Vec3(Math.Max(p.Min.X, q.Min.X), Math.Max(p.Min.Y, q.Min.Y), Math.Max(p.Min.Z, q.Min.Z)),
                    new Vec3(Math.Min(p.Max.X, q.Max.X), Math.Min(p.Max.Y, q.Max.Y), Math.Min(p.Max.Z, q.Max.Z)));
                double volume = o.X * o.Y * o.Z;
                double area = 2 * ((o.X * o.Y) + (o.Y * o.Z) + (o.Z * o.X));
                return new VsA7Intersection(new[] { new VsA7Piece(volume, area, box) }, null);
            }

            public IReadOnlyList<VsA7Triangle>? Mesh(VsA7Element element)
            {
                _revit.Touch("VsA7Mesh");
                ViewBox3? box = BoxOf(element);
                return box == null ? null : VsA7BoxMesh(box);
            }
        }

        public static IReadOnlyList<VsA7Triangle> VsA7BoxMesh(ViewBox3 box)
        {
            Vec3 C(int i) => new Vec3((i & 1) == 0 ? box.Min.X : box.Max.X, (i & 2) == 0 ? box.Min.Y : box.Max.Y, (i & 4) == 0 ? box.Min.Z : box.Max.Z);
            var faces = new[] { new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 } };
            return faces.SelectMany(f => new[] { new VsA7Triangle(C(f[0]), C(f[1]), C(f[2])), new VsA7Triangle(C(f[0]), C(f[2]), C(f[3])) }).ToList();
        }
    }
}
