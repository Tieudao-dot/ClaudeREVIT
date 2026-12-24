using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt vẽ shop, việc A7 "Dò va chạm" (gói shop): <c>check_3d</c>, CHỈ ĐỌC. Hai pha: hộp bao (<see cref="ClashGeometry.CandidatePairs"/>)
    /// rồi khối đặc (<see cref="IVsA7Session"/>). Bỏ cặp hiển nhiên đúng (cùng phần tử, đã nối, chủ và phần tử trên nó, thành phần cùng
    /// family) và nói rõ đã bỏ bao nhiêu. Không tìm thấy gì mà chưa soát hết (hết giờ, nhiều cặp, khối lỗi, liên kết chưa nạp) thì kết quả
    /// là "incomplete", không bao giờ "sạch". <c>show</c>: chỉ chọn và phóng tới phần tử của mô hình đang mở (<see cref="IElementViewer"/>).
    /// </summary>
    internal static class ClashTools
    {
        public const string Check3d = "check_3d";

        private const string HostSource = "host";
        private const string LinksSource = "links";
        private const string AllSource = "all";

        public static readonly IToolGroup Group = new ToolGroup("shop-a7-clash", new ToolEntry(Check3d, "Dò va chạm", Create));

        public static ToolSpec Create()
        {
            ObjectSchema Side(string description) => new ObjectSchema(description)
                .Optional("categories", new ArraySchema("Element categories as in list_elements (not room, grid or level).", Schema.Name("Category."), 1,
                    ToolLimits.ClashMaxCategories))
                .Optional("ids", new ArraySchema("Or element ids.", Schema.ElementId("Id."), 1, ToolLimits.ClashMaxIds))
                .Optional("source", Schema.Name("\"host\" (default), \"links\" (all loaded linked files), \"all\", or part of a linked file's name."));

            ArraySchema Corner(string description) => new ArraySchema(description, Schema.Coordinate("mm."), 3, 3);

            var schema = new ObjectSchema()
                .Optional("a", Side("First set."))
                .Optional("b", Side("Second set (may equal the first to check a set against itself)."))
                .Optional("level", Schema.Name("Only elements in the space from this host level up to the next one."))
                .Optional("box", new ObjectSchema("Only elements touching this box [x, y, z] mm.").Required("min", Corner("Lower corner."))
                    .Required("max", Corner("Upper corner.")))
                .Optional("clearance_mm", new NumberSchema("Also report pairs closer than this gap.", 0, ToolLimits.ClashMaxClearanceMm))
                .Optional("tolerance_mm", new NumberSchema("Overlap up to this depth counts as touching.", 0, ToolLimits.ClashMaxToleranceMm,
                    defaultValue: ToolLimits.ClashToleranceMm))
                .Optional("limit", new NumberSchema("Clashes per page.", 1, ToolLimits.ClashMaxPageSize, integer: true,
                    defaultValue: ToolLimits.ClashDefaultPageSize))
                .Optional("offset", new NumberSchema("Skip this many clashes (next page).", 0, ToolLimits.ClashMaxCandidatePairs, integer: true))
                .Optional("continue_from", Schema.Name("Cursor from a previous incomplete run; checks the remaining pairs."))
                .Optional("show", new ObjectSchema("Instead of checking: select and zoom to these elements of the open model (not linked files).")
                    .Required("ids", new ArraySchema("Host element ids.", Schema.ElementId("Id."), 1, ToolLimits.ShowElementsMax)));

            return new ToolSpec(
                Check3d,
                "Find 3D clashes between two sets of elements of the open model and/or linked Revit files. Read-only, never changes the model. "
                + "Give a and b (categories or ids, plus source) and optionally level, box, clearance_mm. Returns clashes sorted by severity with "
                + "point, level, nearest grids, both element ids, linked file name and overlap depth (mm), plus counts of skipped pairs (joined, "
                + "hosted, same element) and anything that could not be checked. verdict \"incomplete\" or a warning means NOT everything was checked: "
                + "never tell the user the model is clean then; call again with continue_from, or narrow by level/box. Use show to zoom the user to "
                + "a clash when they ask.",
                schema,
                writes: false,
                destructive: false,
                prepare: Prepare);
        }

        private static Func<ToolContext, JsonValue> Prepare(JsonValue args)
        {
            if (Args.Has(args, "show"))
            {
                if (args.Properties.Any(p => p.Key != "show"))
                {
                    throw new ToolException("Invalid arguments: show cannot be combined with other arguments. Nothing was changed.");
                }

                List<long> ids = args["show"]["ids"].Items.Select(i => i.AsInt64 ?? 0).Distinct().ToList();
                return context => Show(context, ids);
            }

            if (!Args.Has(args, "a") || !Args.Has(args, "b"))
            {
                throw new ToolException("Invalid arguments: give both a and b (the two sets to compare), or show. Nothing was changed.");
            }

            var request = new Request
            {
                A = ReadSide(args["a"], "a"),
                B = ReadSide(args["b"], "b"),
                Level = Args.Str(args, "level"),
                ClearanceMm = Args.Num(args, "clearance_mm", 0),
                ToleranceMm = Args.Num(args, "tolerance_mm", ToolLimits.ClashToleranceMm),
                Limit = Args.Int(args, "limit", ToolLimits.ClashDefaultPageSize),
                Offset = Args.Int(args, "offset", 0),
                Continue = Args.Str(args, "continue_from"),
            };
            if (Args.Has(args, "box"))
            {
                JsonValue min = args["box"]["min"];
                JsonValue max = args["box"]["max"];
                if (Enumerable.Range(0, 3).Any(i => (min[i].AsDouble ?? 0) > (max[i].AsDouble ?? 0)))
                {
                    throw new ToolException("Invalid arguments: box: min must be the lower corner and max the upper corner. Nothing was changed.");
                }

                request.BoxMin = new[] { min[0].AsDouble ?? 0, min[1].AsDouble ?? 0, min[2].AsDouble ?? 0 };
                request.BoxMax = new[] { max[0].AsDouble ?? 0, max[1].AsDouble ?? 0, max[2].AsDouble ?? 0 };
            }

            return context => Run(context, request);
        }

        private static Side ReadSide(JsonValue value, string path)
        {
            bool categories = Args.Has(value, "categories");
            bool ids = Args.Has(value, "ids");
            if (categories == ids)
            {
                throw new ToolException("Invalid arguments: " + path + ": give exactly one of categories or ids. Nothing was changed.");
            }

            return new Side
            {
                Path = path,
                Categories = value["categories"].Items.Select(i => (i.AsString ?? string.Empty).Trim()).Distinct().ToList(),
                Ids = ids ? value["ids"].Items.Select(i => i.AsInt64 ?? 0).Distinct().ToList() : null,
                Source = Args.Str(value, "source") ?? HostSource,
            };
        }

        private static JsonValue Show(ToolContext context, List<long> ids)
        {
            IElementViewer viewer = context.ElementViewer
                ?? throw new ToolException("This Revit session cannot select elements for the user. Tell them the element ids instead.");
            string? wanted = context.ArrivalDocumentKey ?? context.Backend.DocumentKey;
            if (!string.Equals(context.Backend.DocumentKey, wanted, StringComparison.Ordinal)
                || !string.Equals(context.Backend.ActiveDocumentKey, wanted, StringComparison.Ordinal))
            {
                throw new ToolException("The user switched to another Revit file, so nothing was selected. Ask them which file to work on, then retry.");
            }

            ElementViewResult shown = viewer.Show(ids);
            if (shown.Failed)
            {
                throw new ToolException("Revit could not select those elements (linked-file elements cannot be selected this way). Tell the user the ids and the location instead.");
            }

            return JsonValue.NewObject().Add("shown", shown.Shown).Add("requested", shown.Requested).Add("missing", shown.Missing);
        }

        private static JsonValue Run(ToolContext context, Request request)
        {
            IReadOnlyList<VsA7Link> links = context.Backend.VsA7Links();
            var run = new Outcome();
            List<Source> sourcesA = Sources(links, request.A, run);
            List<Source> sourcesB = Sources(links, request.B, run);
            double tolerance = context.Units.Mm(request.ToleranceMm);
            double clearance = context.Units.Mm(request.ClearanceMm);

            // File liên kết không thuộc nhóm nào: nói ra, để "không va chạm" không bị hiểu là đã soát cả liên kết.
            var included = new HashSet<long>(sourcesA.Concat(sourcesB).Where(s => s.Link != null).Select(s => s.Link!.InstanceId));
            run.LeftOut.AddRange(links.Where(l => l.Loaded && !included.Contains(l.InstanceId)).Select(l => Label(links, l)));
            run.Nested.AddRange(links.Where(l => l.NestedLinks && included.Contains(l.InstanceId)).Select(l => Label(links, l)));

            using (IVsA7Session session = context.Backend.VsA7Open())
            {
                foreach (Source source in sourcesA.Concat(sourcesB).GroupBy(s => s.Link?.InstanceId ?? 0).Select(g => g.First()))
                {
                    if (session.HasClosedWorksets(source.Link?.InstanceId ?? 0))
                    {
                        run.ClosedWorksets.Add(source.Label ?? "the open model");
                    }
                }

                List<Item> a = Gather(context, session, request, request.A, sourcesA, run);
                List<Item> b = Gather(context, session, request, request.B, sourcesB, run);
                run.CountA = a.Count;
                run.CountB = b.Count;

                var pairs = new List<KeyValuePair<int, int>>();
                if (ClashGeometry.CandidatePairs(a.Select(i => i.Box).ToList(), b.Select(i => i.Box).ToList(), tolerance, clearance,
                        ToolLimits.ClashMaxCandidatePairs, pairs, out int shallow))
                {
                    throw new ToolException("Too many element pairs to check (over " + Text(ToolLimits.ClashMaxCandidatePairs)
                        + "). Narrow it with level, box or fewer categories. Nothing was changed.");
                }

                run.Touching = shallow;
                List<KeyValuePair<Item, Item>> ordered = Distinct(a, b, pairs, run);
                int start = StartIndex(request, ordered, out string hash);
                int index = start;
                TimeSpan began = session.Elapsed;
                context.Progress.Begin(ordered.Count - start);
                for (; index < ordered.Count; index++)
                {
                    // Luôn soát được ít nhất một cặp và một khoảng tối thiểu, nếu không continue_from không tiến được.
                    TimeSpan now = session.Elapsed;
                    if (index - start >= ToolLimits.ClashMaxPairsPerCall
                        || (index > start && now > ToolLimits.ClashTimeBudget && now - began > ToolLimits.ClashMinPairTime))
                    {
                        break;
                    }

                    context.Progress.Checkpoint(index - start);
                    Check(context, session, ordered[index].Key, ordered[index].Value, tolerance, clearance, run);
                }

                run.Total = ordered.Count;
                run.Start = start;
                run.End = index;
                run.Cursor = index < ordered.Count ? Text(index) + "-" + hash : null;
            }

            return Report(context, request, run);
        }

        // ----- nguồn và phần tử -----

        private static List<Source> Sources(IReadOnlyList<VsA7Link> links, Side side, Outcome run)
        {
            var result = new List<Source>();
            string source = side.Source.Trim();
            bool host = source.Equals(HostSource, StringComparison.OrdinalIgnoreCase);
            bool all = source.Equals(AllSource, StringComparison.OrdinalIgnoreCase);
            bool allLinks = all || source.Equals(LinksSource, StringComparison.OrdinalIgnoreCase);
            if (host || all)
            {
                result.Add(new Source(null));
            }

            if (host)
            {
                return result;
            }

            List<VsA7Link> chosen = links.ToList();
            if (!allLinks)
            {
                chosen = links.Where(l => l.FileName.IndexOf(source, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                List<string> files = chosen.Select(l => l.FileName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (files.Count != 1)
                {
                    string known = links.Count == 0 ? "none" : string.Join(", ", links.Select(l => OneLine(l.FileName)).Distinct());
                    throw new ToolException("Invalid arguments: " + side.Path + ".source: " + (files.Count == 0 ? "no linked file matches \"" : "several linked files match \"")
                        + OneLine(source) + "\". Linked files: " + known + ". Use \"host\", \"links\", \"all\" or a file name. Nothing was changed.");
                }

                if (chosen.All(l => !l.Loaded))
                {
                    throw new ToolException("The linked file \"" + OneLine(files[0]) + "\" is not loaded in Revit. Ask the user to reload it (Manage Links), then retry. Nothing was changed.");
                }
            }
            else if (links.Count == 0 && !all)
            {
                throw new ToolException(side.Path + ".source: the model has no linked Revit file. Nothing was changed.");
            }

            foreach (VsA7Link link in chosen)
            {
                if (!link.Loaded)
                {
                    run.Unloaded.Add(Label(links, link));
                    continue;
                }

                result.Add(new Source(link) { Label = Label(links, link) });
            }

            return result;
        }

        /// <summary>Tên file, thêm "#n" khi cùng file đặt nhiều bản.</summary>
        private static string Label(IReadOnlyList<VsA7Link> links, VsA7Link link)
        {
            List<VsA7Link> same = links.Where(l => l.FileName == link.FileName).OrderBy(l => l.InstanceId).ToList();
            string name = OneLine(link.FileName);
            return same.Count > 1 ? name + " #" + Text(same.IndexOf(link) + 1) : name;
        }

        private static List<Item> Gather(ToolContext context, IVsA7Session session, Request request, Side side, List<Source> sources, Outcome run)
        {
            List<ElementCategoryDef> kinds = side.Categories
                .Select((c, i) => context.Catalog.Parse(c, context.Catalog.Findable, path: Args.Path(side.Path + ".categories", i))).ToList();
            if (kinds.Any(k => k.Name == "room"))
            {
                throw new ToolException("Invalid arguments: " + side.Path + ".categories: rooms have no solid body and cannot clash. Nothing was changed.");
            }

            List<string> ost = kinds.SelectMany(k => k.RevitCategories).Distinct().ToList();
            bool families = kinds.Any(k => k.Match == CategoryMatch.OtherFamily);
            var items = new List<Item>();
            var found = new HashSet<long>();
            double levelLow = double.NegativeInfinity;
            double levelHigh = double.PositiveInfinity;
            if (request.Level != null)
            {
                LevelInfo level = context.Levels.FirstOrDefault(l => string.Equals(l.Name, request.Level, StringComparison.OrdinalIgnoreCase))
                    ?? throw new ToolException("level: there is no level named \"" + OneLine(request.Level) + "\". Call list_levels. Nothing was changed.");
                levelLow = level.ProjectElevation;
                LevelInfo? next = context.Levels.FirstOrDefault(l => l.ProjectElevation > levelLow + context.Units.Mm(1));
                if (next != null)
                {
                    levelHigh = next.ProjectElevation;
                }
            }

            ViewBox3? wanted = request.BoxMin == null ? null : new ViewBox3(
                new Vec3(context.Units.Mm(request.BoxMin[0]), context.Units.Mm(request.BoxMin[1]), context.Units.Mm(request.BoxMin[2])),
                new Vec3(context.Units.Mm(request.BoxMax![0]), context.Units.Mm(request.BoxMax[1]), context.Units.Mm(request.BoxMax[2])));
            double eps = context.Units.Mm(1);

            foreach (Source source in sources)
            {
                long linkId = source.Link?.InstanceId ?? 0;
                foreach (VsA7Element element in session.Collect(linkId, ost, families, side.Ids))
                {
                    found.Add(element.Id);
                    if (element.Facts.IsType || (side.Ids == null && !kinds.Any(k => Wanted(context.Catalog, k, element.Facts))))
                    {
                        continue;
                    }

                    if (element.Demolished)
                    {
                        run.Demolished.Add((linkId, element.Id));
                        continue;
                    }

                    if (element.SecondaryOption)
                    {
                        run.SecondaryOption.Add((linkId, element.Id));
                        continue;
                    }

                    var item = new Item(element, source.Label)
                    {
                        Kind = context.Catalog.PrimaryOf(element.Facts)?.Name ?? OneLine(element.Category),
                    };
                    if (element.Box == null)
                    {
                        run.NoGeometry[item.Key] = item;
                        continue;
                    }

                    item.Box = source.Link == null ? element.Box : ClashGeometry.TransformBox(element.Box, source.Link.Transform);
                    if ((wanted != null && (ClashGeometry.Overlap(item.Box, wanted) is Vec3 o && (o.X < 0 || o.Y < 0 || o.Z < 0)))
                        || (request.Level != null && !(item.Box.Max.Z > levelLow + eps && item.Box.Min.Z < levelHigh - eps)))
                    {
                        continue;
                    }

                    items.Add(item);
                    if (items.Count > ToolLimits.ClashMaxElementsPerGroup)
                    {
                        throw new ToolException(side.Path + ": more than " + Text(ToolLimits.ClashMaxElementsPerGroup)
                            + " elements. Narrow it with level, box or fewer categories. Nothing was changed.");
                    }
                }
            }

            if (side.Ids != null)
            {
                List<long> missing = side.Ids.Where(id => !found.Contains(id)).ToList();
                if (missing.Count > 0)
                {
                    throw new ToolException(side.Path + ".ids: no model element with id " + string.Join(", ", missing.Take(10).Select(i => Text(i)))
                        + " in " + (side.Source == HostSource ? "the open model" : "source \"" + OneLine(side.Source) + "\"") + ". Nothing was changed.");
                }
            }

            return items;
        }

        /// <summary>
        /// Như danh mục, thêm: khi hỏi "wall" thì tường dựng tại chỗ hay DirectShape (file từ IFC) thuộc category Walls cũng được soát,
        /// vì chúng chắn chỗ thật; bỏ chúng là bỏ sót va chạm.
        /// </summary>
        private static bool Wanted(ElementCatalog catalog, ElementCategoryDef kind, ElementFacts facts) =>
            catalog.Matches(kind, facts)
            || (kind.Match == CategoryMatch.BasicWall && !facts.IsType && !facts.IsWall && kind.Has(facts.RevitCategory));

        /// <summary>Bỏ cặp cùng một phần tử và cặp lặp (A-B với B-A); thứ tự cố định để đọc tiếp được.</summary>
        private static List<KeyValuePair<Item, Item>> Distinct(List<Item> a, List<Item> b, List<KeyValuePair<int, int>> pairs, Outcome run)
        {
            var seen = new HashSet<((long, long), (long, long))>();
            var same = new HashSet<(long, long)>();
            var result = new List<KeyValuePair<Item, Item>>();
            // Cặp có ở cả hai chiều (phần tử nằm trong cả hai nhóm): giữ chiều có id nhỏ đứng trước, để kết quả không phụ thuộc thứ tự quét.
            foreach (KeyValuePair<int, int> pair in pairs.OrderBy(p => a[p.Key].Key).ThenBy(p => b[p.Value].Key))
            {
                Item x = a[pair.Key];
                Item y = b[pair.Value];
                if (x.Key.Equals(y.Key))
                {
                    same.Add(x.Key);
                    continue;
                }

                var key = x.Key.CompareTo(y.Key) < 0 ? (x.Key, y.Key) : (y.Key, x.Key);
                if (seen.Add(key))
                {
                    result.Add(new KeyValuePair<Item, Item>(x, y));
                }
            }

            run.Same = same.Count;
            result.Sort((p, q) =>
            {
                int first = p.Key.Key.CompareTo(q.Key.Key);
                return first != 0 ? first : p.Value.Key.CompareTo(q.Value.Key);
            });
            return result;
        }

        /// <summary>
        /// Cursor "vị trí-dấu vân tay": danh sách cặp, hộp bao từng phần tử, dung sai hay khoảng hở đổi giữa hai lần gọi thì dấu
        /// lệch, phải soát lại từ đầu. (Đổi hình mà hộp bao giữ nguyên thì dấu không thấy.)
        /// </summary>
        private static int StartIndex(Request request, List<KeyValuePair<Item, Item>> pairs, out string hash)
        {
            string? cursor = request.Continue;
            unchecked
            {
                ulong h = 14695981039346656037UL;
                void Mix(long v) => h = (h ^ (ulong)v) * 1099511628211UL;
                void Value(double v) => Mix(BitConverter.DoubleToInt64Bits(Math.Round(v, 6)));
                void One(Item item)
                {
                    Mix(item.Element.LinkId);
                    Mix(item.Element.Id);
                    foreach (Vec3 corner in new[] { item.Box.Min, item.Box.Max })
                    {
                        Value(corner.X);
                        Value(corner.Y);
                        Value(corner.Z);
                    }
                }

                Value(request.ToleranceMm);
                Value(request.ClearanceMm);
                foreach (KeyValuePair<Item, Item> pair in pairs)
                {
                    One(pair.Key);
                    One(pair.Value);
                }

                hash = h.ToString("x16", CultureInfo.InvariantCulture);
            }

            if (cursor == null)
            {
                return 0;
            }

            int dash = cursor.IndexOf('-');
            if (dash > 0 && int.TryParse(cursor.Substring(0, dash), NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                && cursor.Substring(dash + 1) == hash && index >= 0 && index <= pairs.Count)
            {
                return index;
            }

            throw new ToolException("continue_from does not match: the sets or the model changed since that run. Run check_3d again without continue_from. Nothing was changed.");
        }

        // ----- soát một cặp -----

        private static void Check(ToolContext context, IVsA7Session session, Item a, Item b, double tolerance, double clearance, Outcome run)
        {
            try
            {
                bool joined = false;
                if (a.Element.LinkId == b.Element.LinkId)
                {
                    VsA7Relation relation = session.Related(a.Element.LinkId, a.Element.Id, b.Element.Id);
                    switch (relation)
                    {
                        case VsA7Relation.Joined:
                            // Join của Revit cắt bỏ phần chồng; còn giao sâu thì vẫn là lỗi, nên vẫn soát khối.
                            joined = true;
                            break;
                        case VsA7Relation.Hosted:
                            run.Hosted++;
                            return;
                        case VsA7Relation.PartOf:
                            run.PartOf++;
                            return;
                    }
                }

                VsA7Intersection hit = session.Intersect(a.Element, b.Element);
                VsA7Piece? worst = null;
                double depth = 0;
                double volume = 0;
                foreach (VsA7Piece piece in hit.Pieces)
                {
                    double d = ClashGeometry.Depth(piece);
                    volume += piece.Volume;
                    if (worst == null || d > depth)
                    {
                        worst = piece;
                        depth = d;
                    }
                }

                if (worst != null && depth > tolerance)
                {
                    Vec3 center = worst.Box.Center;
                    run.Findings.Add(new Finding(a, b, center) { Depth = depth, Volume = volume, Joined = joined });
                    return;
                }

                if (joined)
                {
                    run.Joined++;
                    return;
                }

                if (hit.Failure != null)
                {
                    run.Unchecked.Add(new KeyValuePair<string, KeyValuePair<Item, Item>>(hit.Failure, new KeyValuePair<Item, Item>(a, b)));
                    return;
                }

                if (clearance <= 0)
                {
                    run.Touching++;
                    return;
                }

                double gap = 0;
                if (worst == null)
                {
                    IReadOnlyList<VsA7Triangle>? ma = session.Mesh(a.Element);
                    IReadOnlyList<VsA7Triangle>? mb = session.Mesh(b.Element);
                    if (ma == null || mb == null || ma.Count > ToolLimits.ClashMaxMeshTriangles || mb.Count > ToolLimits.ClashMaxMeshTriangles)
                    {
                        run.Unchecked.Add(new KeyValuePair<string, KeyValuePair<Item, Item>>("clearance not measurable", new KeyValuePair<Item, Item>(a, b)));
                        return;
                    }

                    gap = ClashGeometry.MeshDistance(ma, mb, clearance);
                }

                if (gap < clearance)
                {
                    // Điểm báo: giữa phần chung (hay khoảng giữa) của hai hộp bao.
                    ViewBox3 p = a.Box;
                    ViewBox3 q = b.Box;
                    var at = new Vec3(
                        (Math.Max(p.Min.X, q.Min.X) + Math.Min(p.Max.X, q.Max.X)) / 2,
                        (Math.Max(p.Min.Y, q.Min.Y) + Math.Min(p.Max.Y, q.Max.Y)) / 2,
                        (Math.Max(p.Min.Z, q.Min.Z) + Math.Min(p.Max.Z, q.Max.Z)) / 2);
                    run.Findings.Add(new Finding(a, b, at) { TooClose = true, Gap = gap });
                }
            }
            catch (ToolException)
            {
                throw;
            }
            catch (Exception ex)
            {
                run.Unchecked.Add(new KeyValuePair<string, KeyValuePair<Item, Item>>("Revit could not compare them: " + OneLine(ex.Message),
                    new KeyValuePair<Item, Item>(a, b)));
            }
        }

        // ----- kết quả -----

        private static JsonValue Report(ToolContext context, Request request, Outcome run)
        {
            List<Finding> sorted = run.Findings
                .OrderBy(f => f.TooClose ? 1 : 0)
                .ThenByDescending(f => f.Depth)
                .ThenByDescending(f => f.Volume)
                .ThenBy(f => f.Gap)
                .ThenBy(f => f.A.Key).ThenBy(f => f.B.Key)
                .ToList();
            IReadOnlyList<Nc4Grid> grids = sorted.Count == 0 ? new Nc4Grid[0] : context.Backend.Nc4ListGrids();

            bool complete = run.End >= run.Total;
            bool allChecked = complete && run.Unchecked.Count == 0 && run.NoGeometry.Count == 0 && run.Unloaded.Count == 0
                && run.ClosedWorksets.Count == 0 && run.Nested.Count == 0;
            string verdict = sorted.Count > 0 ? "clashes_found"
                : !allChecked ? "incomplete"
                : run.CountA == 0 || run.CountB == 0 ? "nothing_to_check"
                : run.Start > 0 ? "no_clash_in_this_part"
                : "no_clash_found";

            int clashes = sorted.Count(f => !f.TooClose);
            JsonValue result = JsonValue.NewObject()
                .Add("verdict", verdict)
                .Add("complete", allChecked)
                .Add("elements_a", run.CountA)
                .Add("elements_b", run.CountB)
                .Add("pairs_total", run.Total)
                .Add("pairs_checked", run.End - run.Start)
                .Add("clashes", clashes)
                .Add("too_close", sorted.Count - clashes)
                .Add("skipped", JsonValue.NewObject()
                    .Add("same_element", run.Same)
                    .Add("joined", run.Joined)
                    .Add("host_and_hosted", run.Hosted)
                    .Add("parts_of_one_family", run.PartOf)
                    .Add("touching_within_tolerance", run.Touching)
                    .Add("demolished_elements", run.Demolished.Count)
                    .Add("secondary_design_option_elements", run.SecondaryOption.Count));
            var warnings = new List<string>();
            if (run.Start > 0)
            {
                result.Add("pairs_done_before", run.Start);
                warnings.Add("Only pairs from " + Text(run.Start) + " on were checked here; combine with the earlier runs.");
            }

            if (!complete)
            {
                result.Add("pairs_not_checked_yet", run.Total - run.End).Add("continue_from", run.Cursor!);
                warnings.Add("NOT FULLY CHECKED: " + Text(run.Total - run.End) + " pairs are still unchecked (time or size limit). "
                    + "Call check_3d again with the same arguments plus continue_from before saying anything about the whole set.");
            }

            if (run.Unchecked.Count > 0)
            {
                JsonValue list = JsonValue.NewArray();
                foreach (var entry in run.Unchecked.Take(ToolLimits.ClashMaxNotCheckedListed))
                {
                    list.Append(JsonValue.NewObject().Add("a", Ref(entry.Value.Key)).Add("b", Ref(entry.Value.Value)).Add("reason", Cut(entry.Key)));
                }

                result.Add("unchecked_pairs", run.Unchecked.Count).Add("unchecked", list);
                warnings.Add(Text(run.Unchecked.Count) + " pairs could not be checked; the user must look at them in Revit.");
            }

            if (run.NoGeometry.Count > 0)
            {
                JsonValue list = JsonValue.NewArray();
                foreach (Item item in run.NoGeometry.Values.Take(ToolLimits.ClashMaxNotCheckedListed))
                {
                    list.Append(Ref(item));
                }

                result.Add("elements_without_geometry", run.NoGeometry.Count).Add("without_geometry", list);
                warnings.Add(Text(run.NoGeometry.Count) + " elements have no 3D geometry and were not checked.");
            }

            if (run.Unloaded.Count > 0)
            {
                JsonValue list = JsonValue.NewArray();
                foreach (string name in run.Unloaded.Distinct())
                {
                    list.Append(JsonValue.From(name));
                }

                result.Add("unloaded_links", list);
                warnings.Add("Some linked files are not loaded and were not checked.");
            }

            if (run.ClosedWorksets.Count > 0)
            {
                warnings.Add("Closed worksets (elements in them were not read) in: " + string.Join(", ", run.ClosedWorksets.Distinct())
                    + ". Ask the user to open all worksets, then check again.");
            }

            if (run.Nested.Count > 0)
            {
                warnings.Add("Links nested inside " + string.Join(", ", run.Nested.Distinct()) + " were not checked.");
            }

            if (run.LeftOut.Count > 0)
            {
                JsonValue list = JsonValue.NewArray();
                foreach (string name in run.LeftOut.Distinct().Take(ToolLimits.ClashMaxNotCheckedListed))
                {
                    list.Append(JsonValue.From(name));
                }

                result.Add("linked_files_not_checked", list);
                warnings.Add("The linked files listed in linked_files_not_checked were not part of a or b; say so, and use source \"all\" or \"links\" to include them.");
            }

            if (warnings.Count > 0)
            {
                result.Add("warning", string.Join(" ", warnings));
            }

            if (sorted.Count > 0)
            {
                JsonValue groups = JsonValue.NewArray();
                foreach (var group in sorted.GroupBy(f => (Kind: f.TooClose ? "too_close" : "clash", A: f.A.Kind, B: f.B.Kind, Link: f.A.LinkName ?? f.B.LinkName))
                    .OrderBy(g => g.Key.Kind, StringComparer.Ordinal).ThenByDescending(g => g.Count()).Take(ToolLimits.ClashMaxNotCheckedListed))
                {
                    JsonValue entry = JsonValue.NewObject().Add("kind", group.Key.Kind).Add("a", group.Key.A).Add("b", group.Key.B).Add("count", group.Count());
                    if (group.Key.Link != null)
                    {
                        entry.Add("link", group.Key.Link);
                    }

                    groups.Append(entry);
                }

                result.Add("groups", groups);
            }

            // Trang: bớt dần số mục nếu kết quả sẽ quá trần của lệnh đọc.
            int limit = request.Limit;
            while (true)
            {
                List<Finding> page = sorted.Skip(request.Offset).Take(limit).ToList();
                JsonValue items = JsonValue.NewArray();
                foreach (Finding finding in page)
                {
                    items.Append(ToJson(context, finding, grids));
                }

                JsonValue withItems = Copy(result).Add("items", items);
                if (request.Offset + page.Count < sorted.Count)
                {
                    withItems.Add("next_offset", request.Offset + page.Count);
                }

                if (limit <= 1 || withItems.ToJson().Length <= ToolLimits.MaxResultChars)
                {
                    return withItems;
                }

                limit /= 2;
            }
        }

        private static JsonValue Copy(JsonValue source)
        {
            JsonValue copy = JsonValue.NewObject();
            foreach (KeyValuePair<string, JsonValue> pair in source.Properties)
            {
                copy.Add(pair.Key, pair.Value);
            }

            return copy;
        }

        private static JsonValue ToJson(ToolContext context, Finding finding, IReadOnlyList<Nc4Grid> grids)
        {
            JsonValue item = JsonValue.NewObject().Add("kind", finding.TooClose ? "too_close" : "clash");
            if (finding.TooClose)
            {
                item.Add("gap_mm", context.MmJson(finding.Gap));
            }
            else
            {
                item.Add("depth_mm", context.MmJson(finding.Depth))
                    .Add("overlap_dm3", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(finding.Volume, Quantity.Volume) * 1000, 2)));
            }

            item.Add("at_mm", JsonValue.NewArray().Append(context.MmJson(finding.At.X)).Append(context.MmJson(finding.At.Y)).Append(context.MmJson(finding.At.Z)));
            LevelInfo? level = ClashGeometry.LevelAt(context.Levels, finding.At.Z, context.Units.Mm(1));
            if (level != null)
            {
                item.Add("level", level.Name);
            }

            IReadOnlyList<KeyValuePair<string, double>> near = ClashGeometry.NearestGrids(grids, finding.At.X, finding.At.Y);
            if (near.Count > 0)
            {
                JsonValue list = JsonValue.NewArray();
                foreach (KeyValuePair<string, double> grid in near)
                {
                    list.Append(JsonValue.NewObject().Add("grid", OneLine(grid.Key)).Add("distance_mm", context.MmJson(grid.Value)));
                }

                item.Add("near_grids", list);
            }

            if (finding.Joined)
            {
                item.Add("joined_in_revit", true);
            }

            return item.Add("a", Ref(finding.A)).Add("b", Ref(finding.B));
        }

        private static JsonValue Ref(Item item)
        {
            JsonValue value = JsonValue.NewObject().Add("id", item.Element.Id).Add("category", item.Kind).Add("name", Cut(OneLine(item.Element.Name)));
            if (item.LinkName != null)
            {
                value.Add("link", item.LinkName);
            }

            return value;
        }

        private static string Cut(string text) => text.Length <= ToolLimits.ClashMaxShownName ? text
            : text.Substring(0, char.IsHighSurrogate(text[ToolLimits.ClashMaxShownName - 1]) ? ToolLimits.ClashMaxShownName - 1 : ToolLimits.ClashMaxShownName) + "…";

        private static string OneLine(string text) => OneLineText.Flatten(text);

        private static string Text(long number) => number.ToString(CultureInfo.InvariantCulture);

        private sealed class Request
        {
            public Side A = null!;
            public Side B = null!;
            public string? Level;
            public double[]? BoxMin;
            public double[]? BoxMax;
            public double ClearanceMm;
            public double ToleranceMm;
            public int Limit;
            public int Offset;
            public string? Continue;
        }

        private sealed class Side
        {
            public string Path = string.Empty;
            public List<string> Categories = new List<string>();
            public List<long>? Ids;
            public string Source = HostSource;
        }

        private sealed class Source
        {
            public Source(VsA7Link? link) => Link = link;

            public VsA7Link? Link { get; }

            public string? Label { get; set; }
        }

        private sealed class Item
        {
            public Item(VsA7Element element, string? linkName)
            {
                Element = element;
                LinkName = linkName;
            }

            public VsA7Element Element { get; }

            public string? LinkName { get; }

            public string Kind { get; set; } = string.Empty;

            public ViewBox3 Box { get; set; } = null!;

            public (long, long) Key => (Element.LinkId, Element.Id);
        }

        private sealed class Finding
        {
            public Finding(Item a, Item b, Vec3 at)
            {
                A = a;
                B = b;
                At = at;
            }

            public Item A { get; }

            public Item B { get; }

            public Vec3 At { get; }

            public bool TooClose { get; set; }

            public bool Joined { get; set; }

            public double Depth { get; set; }

            public double Volume { get; set; }

            public double Gap { get; set; }
        }

        private sealed class Outcome
        {
            public int CountA;
            public int CountB;
            public int Total;
            public int Start;
            public int End;
            public string? Cursor;
            public int Same;
            public int Joined;
            public int Hosted;
            public int PartOf;
            public int Touching;
            public readonly HashSet<(long, long)> Demolished = new HashSet<(long, long)>();
            public readonly HashSet<(long, long)> SecondaryOption = new HashSet<(long, long)>();
            public readonly Dictionary<(long, long), Item> NoGeometry = new Dictionary<(long, long), Item>();
            public readonly List<string> Unloaded = new List<string>();
            public readonly List<string> LeftOut = new List<string>();
            public readonly List<string> Nested = new List<string>();
            public readonly List<string> ClosedWorksets = new List<string>();
            public readonly List<Finding> Findings = new List<Finding>();
            public readonly List<KeyValuePair<string, KeyValuePair<Item, Item>>> Unchecked = new List<KeyValuePair<string, KeyValuePair<Item, Item>>>();
        }
    }
}
