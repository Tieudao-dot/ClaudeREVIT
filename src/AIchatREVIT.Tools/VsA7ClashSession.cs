using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>Việc A7: một lượt soát va chạm trên tài liệu thật (xem <see cref="RevitBackend"/>, phần <c>VsA7</c>). CHỈ ĐỌC.</summary>
    internal sealed class VsA7ClashSession : IVsA7Session
    {
        private readonly Document _document;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Dictionary<long, (Document? Document, Transform Transform)> _sources = new Dictionary<long, (Document?, Transform)>();
        private readonly Dictionary<(long, long), (List<Solid> Solids, bool Incomplete)> _solids = new Dictionary<(long, long), (List<Solid>, bool)>();
        private readonly Dictionary<(long, long), IReadOnlyList<VsA7Triangle>?> _meshes = new Dictionary<(long, long), IReadOnlyList<VsA7Triangle>?>();

        public VsA7ClashSession(Document document) => _document = document;

        public TimeSpan Elapsed => _clock.Elapsed;

        public void Dispose()
        {
            _solids.Clear();
            _meshes.Clear();
        }

        private (Document? Document, Transform Transform) Source(long linkId)
        {
            if (linkId == 0)
            {
                return (_document, Transform.Identity);
            }

            if (!_sources.TryGetValue(linkId, out (Document? Document, Transform Transform) source))
            {
                var instance = _document.GetElement(RevitCompat.ToId(linkId)) as RevitLinkInstance;
                source = (instance?.GetLinkDocument(), instance?.GetTotalTransform() ?? Transform.Identity);
                _sources[linkId] = source;
            }

            return source;
        }

        public IReadOnlyList<VsA7Element> Collect(long linkId, IReadOnlyList<string> ostCategories, bool allFamilies, IReadOnlyList<long>? ids)
        {
            Document doc = Source(linkId).Document ?? throw new ToolException("A linked file is no longer loaded. Nothing was changed.");
            var found = new Dictionary<long, Element>();
            if (ids != null)
            {
                foreach (long id in ids)
                {
                    Element? element = doc.GetElement(RevitCompat.ToId(id));
                    if (element != null)
                    {
                        found[id] = element;
                    }
                }
            }
            else
            {
                List<BuiltInCategory> categories = ostCategories.Select(RevitCompat.BuiltIn).Where(c => c.HasValue).Select(c => c!.Value).ToList();
                if (categories.Count > 0)
                {
                    foreach (Element element in new FilteredElementCollector(doc).WherePasses(new ElementMulticategoryFilter(categories)).WhereElementIsNotElementType())
                    {
                        found[RevitCompat.IdValue(element.Id)] = element;
                    }
                }

                if (allFamilies)
                {
                    foreach (Element element in new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)))
                    {
                        found[RevitCompat.IdValue(element.Id)] = element;
                    }
                }
            }

            return found.Values.Select(e => Read(doc, linkId, e)).ToList();
        }

        private static VsA7Element Read(Document doc, long linkId, Element element)
        {
            BoundingBoxXYZ? box = element.get_BoundingBox(null);
            return new VsA7Element(linkId, RevitCompat.IdValue(element.Id), RevitBackend.M1FactsOf(element))
            {
                Category = element.Category?.Name ?? element.GetType().Name,
                Name = RevitBackend.M1NameOf(element, doc.GetElement(element.GetTypeId())),
                Box = box == null ? null : new ViewBox3(RevitBackend.VsA7Point(box.Min), RevitBackend.VsA7Point(box.Max)),
                Demolished = element.DemolishedPhaseId != null && element.DemolishedPhaseId != ElementId.InvalidElementId,
                SecondaryOption = element.DesignOption != null && !element.DesignOption.IsPrimary,
            };
        }

        public VsA7Relation Related(long linkId, long a, long b)
        {
            Document? doc = Source(linkId).Document;
            Element? x = doc?.GetElement(RevitCompat.ToId(a));
            Element? y = doc?.GetElement(RevitCompat.ToId(b));
            if (doc == null || x == null || y == null)
            {
                return VsA7Relation.None;
            }

            if (HostOf(x) == b || HostOf(y) == a)
            {
                return VsA7Relation.Hosted;
            }

            long rootX = Root(x);
            if (rootX == Root(y))
            {
                return VsA7Relation.PartOf;
            }

            bool joined = VsA7Try(() => JoinGeometryUtils.AreElementsJoined(doc, x, y))
                || VsA7Try(() => InstanceVoidCutUtils.GetElementsBeingCut(x).Any(i => RevitCompat.IdValue(i) == b))
                || VsA7Try(() => InstanceVoidCutUtils.GetElementsBeingCut(y).Any(i => RevitCompat.IdValue(i) == a))
                || VsA7Try(() => SolidSolidCutUtils.GetSolidsBeingCut(x).Any(i => RevitCompat.IdValue(i) == b))
                || VsA7Try(() => SolidSolidCutUtils.GetSolidsBeingCut(y).Any(i => RevitCompat.IdValue(i) == a))
                || WallEndsJoined(x, y);
            return joined ? VsA7Relation.Joined : VsA7Relation.None;
        }

        /// <summary>Hàm Revit ném lỗi cho phần tử không áp dụng được: coi là không có quan hệ.</summary>
        private static bool VsA7Try(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static long? HostOf(Element element)
        {
            Element? host = null;
            switch (element)
            {
                case Panel panel:
                    host = panel.Host;
                    break;
                case Mullion mullion:
                    host = mullion.Host;
                    break;
                case FamilyInstance instance:
                    host = instance.Host;
                    break;
                case Opening opening:
                    host = opening.Host;
                    break;
                case Railing railing:
                    return railing.HostId == ElementId.InvalidElementId ? (long?)null : RevitCompat.IdValue(railing.HostId);
            }

            return host == null ? (long?)null : RevitCompat.IdValue(host.Id);
        }

        private static long Root(Element element)
        {
            Element current = element;
            while (current is FamilyInstance instance && instance.SuperComponent != null)
            {
                current = instance.SuperComponent;
            }

            return RevitCompat.IdValue(current.Id);
        }

        private static bool WallEndsJoined(Element x, Element y)
        {
            if (!(x is Wall wall) || !(y is Wall other) || !(wall.Location is LocationCurve curve))
            {
                return false;
            }

            return VsA7Try(() => new[] { 0, 1 }.Any(end => curve.get_ElementsAtJoin(end).Cast<Element>().Any(e => e.Id == other.Id)));
        }

        private (List<Solid> Solids, bool Incomplete) Solids(long linkId, long id)
        {
            if (_solids.TryGetValue((linkId, id), out (List<Solid> Solids, bool Incomplete) cached))
            {
                return cached;
            }

            (Document? doc, Transform transform) = Source(linkId);
            var solids = new List<Solid>();
            bool incomplete = false;
            Element? element = doc?.GetElement(RevitCompat.ToId(id));
            if (doc != null && element != null)
            {
                var parts = new List<Element> { element };
                // Tường kính không có khối của riêng nó: soát theo tấm và đố.
                if (element is Wall wall && wall.CurtainGrid != null)
                {
                    parts.AddRange(wall.CurtainGrid.GetPanelIds().Concat(wall.CurtainGrid.GetMullionIds()).Select(doc.GetElement).Where(e => e != null));
                }

                var options = new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false, IncludeNonVisibleObjects = false };
                foreach (Element part in parts)
                {
                    VsA7Collect(part.get_Geometry(options), solids);
                }

                if (linkId != 0)
                {
                    var moved = new List<Solid>(solids.Count);
                    foreach (Solid solid in solids)
                    {
                        try
                        {
                            moved.Add(SolidUtils.CreateTransformed(solid, transform));
                        }
                        catch (Autodesk.Revit.Exceptions.ApplicationException)
                        {
                            incomplete = true;
                        }
                    }

                    solids = moved;
                }
            }

            _solids[(linkId, id)] = (solids, incomplete);
            return (solids, incomplete);
        }

        private static void VsA7Collect(GeometryElement? geometry, List<Solid> into)
        {
            if (geometry == null)
            {
                return;
            }

            foreach (GeometryObject item in geometry)
            {
                if (item is Solid solid && solid.Faces.Size > 0 && solid.Volume > 0)
                {
                    into.Add(solid);
                }
                else if (item is GeometryInstance instance)
                {
                    VsA7Collect(instance.GetInstanceGeometry(), into);
                }
            }
        }

        public VsA7Intersection Intersect(VsA7Element a, VsA7Element b)
        {
            (List<Solid> first, bool firstPartial) = Solids(a.LinkId, a.Id);
            (List<Solid> second, bool secondPartial) = Solids(b.LinkId, b.Id);
            if (first.Count == 0 || second.Count == 0)
            {
                return VsA7Intersection.NoGeometry;
            }

            var pieces = new List<VsA7Piece>();
            string? failure = firstPartial || secondPartial ? "part of the geometry could not be moved from the linked file" : null;
            foreach (Solid x in first)
            {
                ViewBox3 boxX = BoxOf(x);
                foreach (Solid y in second)
                {
                    Vec3 overlap = ClashGeometry.Overlap(boxX, BoxOf(y));
                    if (overlap.X <= 0 || overlap.Y <= 0 || overlap.Z <= 0)
                    {
                        continue;
                    }

                    try
                    {
                        Solid? common = BooleanOperationsUtils.ExecuteBooleanOperation(x, y, BooleanOperationsType.Intersect);
                        if (common != null && common.Faces.Size > 0 && common.Volume > 0)
                        {
                            pieces.Add(new VsA7Piece(common.Volume, common.SurfaceArea, BoxOf(common)));
                        }
                    }
                    catch (Autodesk.Revit.Exceptions.ApplicationException)
                    {
                        failure = "Revit could not intersect their solids";
                    }
                }
            }

            return new VsA7Intersection(pieces, failure);
        }

        private static ViewBox3 BoxOf(Solid solid)
        {
            BoundingBoxXYZ box = solid.GetBoundingBox();
            Transform t = box.Transform;
            var local = new ViewBox3(RevitBackend.VsA7Point(box.Min), RevitBackend.VsA7Point(box.Max));
            return ClashGeometry.TransformBox(local, new VsA7Transform(RevitBackend.VsA7Point(t.Origin), RevitBackend.VsA7Point(t.BasisX), RevitBackend.VsA7Point(t.BasisY), RevitBackend.VsA7Point(t.BasisZ)));
        }

        public IReadOnlyList<VsA7Triangle>? Mesh(VsA7Element element)
        {
            (long, long) key = (element.LinkId, element.Id);
            if (_meshes.TryGetValue(key, out IReadOnlyList<VsA7Triangle>? cached))
            {
                return cached;
            }

            (List<Solid> solids, bool partial) = Solids(element.LinkId, element.Id);
            List<VsA7Triangle>? triangles = null;
            if (solids.Count > 0 && !partial)
            {
                triangles = new List<VsA7Triangle>();
                foreach (Face face in solids.SelectMany(s => s.Faces.Cast<Face>()))
                {
                    Mesh mesh = face.Triangulate();
                    if (mesh == null)
                    {
                        triangles = null;
                        break;
                    }

                    for (int i = 0; i < mesh.NumTriangles && triangles.Count <= ToolLimits.ClashMaxMeshTriangles; i++)
                    {
                        MeshTriangle triangle = mesh.get_Triangle(i);
                        triangles.Add(new VsA7Triangle(RevitBackend.VsA7Point(triangle.get_Vertex(0)), RevitBackend.VsA7Point(triangle.get_Vertex(1)), RevitBackend.VsA7Point(triangle.get_Vertex(2))));
                    }
                }
            }

            _meshes[key] = triangles;
            return triangles;
        }
    }
}
