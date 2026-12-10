using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace PBCord
{
    /// <summary>Модель-источник (основная или связь) для проверки запотолочного пространства.</summary>
    public class AbSource
    {
        public string Key = "", Name = "", Group = "";
        public bool IsHost, Use = true;
        public byte R = 255, G = 0, B = 0;
        public Document Doc;
        public List<Transform> Transforms = new List<Transform>();   // по экземплярам связи
        public List<ElementId> InstanceIds = new List<ElementId>();
    }

    public class AbOptions
    {
        // потолки
        public string CeilingLink = "";
        public long CeilingCategoryId;
        public string CeilingCategoryName = "";
        public string CeilingWorkset = "";                              // пусто — любые рабочие наборы
        public HashSet<string> CeilingLevels = new HashSet<string>();   // пусто — все уровни
        // что считается нарушением
        public bool ShowBelow = true;      // элементы ниже нижней грани потолка (под потолком)
        public bool ShowAbove;             // элементы над потолком с зазором меньше заданного
        public double GapMm = 50;
        // проверяемые элементы
        public List<BuiltInCategory> Categories = new List<BuiltInCategory>();
        public HashSet<string> ExcludedWorksets = new HashSet<string>();
        public bool SkipVertical;
        public double VerticalDeg = 45;
        public bool VisibleOnly = true;
        // отображение
        public string LabelMask = "{models} — {h} м";
        public ElementId TextTypeId = ElementId.InvalidElementId;
        public bool PaintElements = true, PaintCeiling = true, DeleteOld = true;
        public byte CeilR = 150, CeilG = 150, CeilB = 150;
        public string CeilPattern = "";
        public bool HatchElements;
        public int LabelMode;                  // 0 — общая на группу; 1 — по разделам; 2 — по элементам
        public double ClusterMm = 2000;
        public double DedupeMm = 5000;
        public bool SpreadLabels = true;
        public bool LightGraphics = true;
        public int HeightFrom;                 // 0 — от уровня; 1 — от перекрытия АР (нет — от уровня); 2 — только от перекрытия
        public bool LabelArFloorHeight;
        public bool UseNearestArFloor;
        public bool LabelCeilingGap = true;
        public bool LabelKrSlabHeight;
        public string FloorWorkset = "";
        public string FloorLink = "", RoomLink = "";
        public string KrLink = "", KrWorkset = "";
        public long FloorCategoryId, KrCategoryId;
        public bool ExcludeFloorGeometry, UseRoomFilter;
        public HashSet<string> RoomNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool AreaMode;
        public Box? Area;
    }

    /// <summary>Один фактический участок нижней поверхности потолка.</summary>
    public class AbCeilingPatch
    {
        public Solid SourceSolid;
        public Solid Coverage;
        public Box B;
        public double BottomZ, TopZ;
    }

    /// <summary>Участок элемента над или под одним локальным участком потолка.</summary>
    public class AbPart
    {
        public AbSource Src;
        public ElementId Id;
        public string Category = "";
        public Solid Solid;
        // Full geometry before ceiling/vertical clipping, scoped to the same room and AR-floor exclusion.
        public List<Solid> MeasurementSolids;
        public XYZ Axis;
        public XYZ Point;
        public double MinZ, MaxZ;
        public double CeilingBottomZ, CeilingTopZ;
        public string Rel = "below";
        public AbCeil ByCeiling;
    }

    /// <summary>Потолок (или перекрытие в роли потолка) из связи.</summary>
    public class AbCeil
    {
        public Element Target;
        public List<Solid> Solids = new List<Solid>();
        public List<Box> SolidBounds = new List<Box>();
        public List<AbCeilingPatch> Patches = new List<AbCeilingPatch>();
        public Box B;              // габарит в координатах основной модели
        public double LevelZ;
        public double BottomZ, TopZ; // actual underside and nearest overlapping upper face
        public HashSet<string> Models = new HashSet<string>();
        public List<AbPart> Parts = new List<AbPart>();
        public bool Hit => Parts.Count > 0;
    }

    /// <summary>Готовая марка: текст и точка выноски. Одинаковая логика с блоком «Занижение высот».</summary>
    public class AbLabel
    {
        public string Text = "", Key = "", Kind = "below";
        public XYZ End;
        public double MinZ, Value;   // Value — мм до потолка (для «над потолком»)
    }

    public static class AbCeilingService
    {
        sealed class ArFloorMeasurement
        {
            public double ElementBottomZ;
            public double FloorTopZ;
        }

        public const string Prefix = "PBCord_Запотол_";
        const string SchemaGuidStr = "e449224d-89be-517f-9df6-1d85d61aa652";

        // ============================================================ сбор данных

        /// <summary>Категории моделей связи с числом элементов — для выбора «что считать потолком».</summary>
        public static List<(long id, string name, int count)> CeilingCategories(Document d)
        {
            var map = new Dictionary<long, (string name, int count)>();
            if (d == null) return new List<(long, string, int)>();
            foreach (Element e in new FilteredElementCollector(d).WhereElementIsNotElementType())
            {
                var c = e.Category;
                if (c == null || c.CategoryType != CategoryType.Model || c.Parent != null) continue;
                long k = c.Id.Value;
                if (map.TryGetValue(k, out var v)) map[k] = (v.name, v.count + 1);
                else map[k] = (c.Name, 1);
            }
            return map.OrderBy(kv => kv.Value.name, StringComparer.CurrentCultureIgnoreCase)
                      .Select(kv => (kv.Key, kv.Value.name, kv.Value.count)).ToList();
        }

        /// <summary>Имена уровней связи — для отбора потолков по этажам.</summary>
        public static List<(string name, double mm)> LevelList(Document d) =>
            d == null ? new List<(string, double)>() :
            new FilteredElementCollector(d).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.ProjectElevation)
                .Select(l => (l.Name, U.ToMm(l.ProjectElevation))).ToList();

        public static List<string> WorksetNames(IEnumerable<Document> docs) =>
            docs.Where(d => d != null && d.IsWorkshared)
                .SelectMany(d => new FilteredWorksetCollector(d).OfKind(WorksetKind.UserWorkset).Select(w => w.Name))
                .Distinct().OrderBy(n => n, NaturalComparer.Instance).ToList();

        /// <summary>Рабочие наборы связи и сколько в каждом потолков выбранной категории.</summary>
        public static List<(string name, int count)> TargetWorksets(Document d, long catId)
        {
            var map = new Dictionary<string, int>();
            if (d == null || !d.IsWorkshared) return new List<(string, int)>();
            foreach (Element e in new FilteredElementCollector(d).OfCategoryId(new ElementId(catId)).WhereElementIsNotElementType())
            {
                string n = WorksetName(e) ?? "";
                map[n] = map.TryGetValue(n, out int c) ? c + 1 : 1;
            }
            return map.OrderBy(kv => kv.Key, NaturalComparer.Instance).Select(kv => (kv.Key, kv.Value)).ToList();
        }

        // ============================================================ геометрия и служебное

        static long? GeometryInstanceCategoryId(GeometryInstance instance)
        {
            try
            {
                using (var symbolGeometryId = instance.GetSymbolGeometryId())
                {
                    var symbolDocument = instance.GetDocument();
                    var symbol = symbolDocument?.GetElement(symbolGeometryId.SymbolId);
                    var category = symbol?.Category;
                    if (category == null && symbol is FamilySymbol familySymbol)
                        category = familySymbol.Family?.FamilyCategory;
                    return category?.Id.Value;
                }
            }
            catch { return null; }
        }

        static Dictionary<long, long> ExcludedNestedInstanceCategories(Element root, ICollection<long> excludedCategoryIds)
        {
            var result = new Dictionary<long, long>();
            if (!(root is FamilyInstance rootInstance) || excludedCategoryIds == null || excludedCategoryIds.Count == 0)
                return result;

            var pending = new Stack<FamilyInstance>();
            var visited = new HashSet<long>();
            pending.Push(rootInstance);
            visited.Add(rootInstance.Id.Value);
            while (pending.Count > 0)
            {
                var parent = pending.Pop();
                ICollection<ElementId> children;
                try { children = parent.GetSubComponentIds(); }
                catch { continue; }
                if (children == null) continue;
                foreach (var childId in children)
                {
                    if (childId == null || !visited.Add(childId.Value)) continue;
                    FamilyInstance child;
                    try { child = parent.Document.GetElement(childId) as FamilyInstance; }
                    catch { child = null; }
                    if (child == null) continue;
                    long categoryId = child.Category?.Id.Value ?? 0;
                    if (categoryId != 0 && excludedCategoryIds.Contains(categoryId))
                        result[child.Id.Value] = categoryId;
                    pending.Push(child);
                }
            }
            return result;
        }

        static bool GeneratedOnlyByExcludedNested(Element root, GeometryObject geometry,
                                                   Dictionary<long, long> excludedInstances, out List<long> categoryIds)
        {
            categoryIds = new List<long>();
            if (excludedInstances == null || excludedInstances.Count == 0) return false;
            try
            {
                var generators = root.GetGeneratingElementIds(geometry);
                if (generators == null || generators.Count == 0) return false;
                foreach (var id in generators)
                {
                    if (id == null || !excludedInstances.TryGetValue(id.Value, out long categoryId))
                    {
                        categoryIds.Clear();
                        return false;
                    }
                    if (!categoryIds.Contains(categoryId)) categoryIds.Add(categoryId);
                }
                return categoryIds.Count > 0;
            }
            catch
            {
                categoryIds.Clear();
                return false;
            }
        }

        static List<Solid> Solids(Element e, Transform tr, Action checkpoint = null, bool strict = false,
                                  bool includeSurfaceGeometry = false, bool includeNonVisibleObjects = false,
                                  Action<Exception> geometryError = null, ICollection<long> excludedNestedCategoryIds = null,
                                  Action<long> nestedGeometryExcluded = null)
        {
            var list = new List<Solid>();
            var excludedNestedInstances = ExcludedNestedInstanceCategories(e, excludedNestedCategoryIds);
            void RecordExcluded(IEnumerable<long> categoryIds)
            {
                if (nestedGeometryExcluded == null) return;
                foreach (long categoryId in categoryIds) nestedGeometryExcluded(categoryId);
            }
            void Walk(GeometryElement ge)
            {
                if (ge == null) return;
                foreach (GeometryObject g in ge)
                {
                    checkpoint?.Invoke();
                    if (g is Solid s && s.Faces.Size > 0)
                    {
                        if (GeneratedOnlyByExcludedNested(e, s, excludedNestedInstances, out var generatedCategories))
                        {
                            RecordExcluded(generatedCategories);
                            continue;
                        }
                        bool hasVolume = !includeSurfaceGeometry && s.Volume > 1e-9;
                        if (CeilingGeometryRules.ShouldKeepSolid(s.Faces.Size > 0, hasVolume, includeSurfaceGeometry))
                            list.Add(tr.IsIdentity ? s : SolidUtils.CreateTransformed(s, tr));
                    }
                    else if (g is GeometryInstance gi)
                    {
                        long? categoryId = GeometryInstanceCategoryId(gi);
                        if (NestedFamilyGeometryRules.ShouldExclude(categoryId, excludedNestedCategoryIds))
                        {
                            nestedGeometryExcluded?.Invoke(categoryId.Value);
                            continue;
                        }
                        if (!categoryId.HasValue &&
                            GeneratedOnlyByExcludedNested(e, gi, excludedNestedInstances, out var generatedCategories))
                        {
                            RecordExcluded(generatedCategories);
                            continue;
                        }
                        Walk(gi.GetInstanceGeometry());
                    }
                }
            }
            try
            {
                Walk(e.get_Geometry(new Options
                {
                    DetailLevel = ViewDetailLevel.Fine,
                    IncludeNonVisibleObjects = includeNonVisibleObjects
                }));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) when (!strict) { geometryError?.Invoke(ex); }
            return list;
        }

        static bool TryLoopsBounds(IList<CurveLoop> loops,double z,Action checkpoint,out Box bounds)
        {
            bounds=new Box();
            if(loops==null||loops.Count==0)return false;
            double minX=double.MaxValue,minY=double.MaxValue,maxX=double.MinValue,maxY=double.MinValue;
            foreach(var loop in loops)
                foreach(Curve curve in loop)
                {
                    checkpoint?.Invoke();
                    foreach(XYZ point in curve.Tessellate())
                    {
                        checkpoint?.Invoke();
                        minX=Math.Min(minX,point.X);minY=Math.Min(minY,point.Y);
                        maxX=Math.Max(maxX,point.X);maxY=Math.Max(maxY,point.Y);
                    }
                }
            if(!CeilingFootprintRules.IsValidRectangle(minX,minY,maxX,maxY))return false;
            bounds=new Box{MinX=minX,MinY=minY,MinZ=z,MaxX=maxX,MaxY=maxY,MaxZ=z};
            return true;
        }

        /// <summary>
        /// Finds the nearest upward-facing horizontal face above this underside whose XY projection
        /// overlaps it. A ceiling's element AABB and unrelated vertical faces are never used as its top.
        /// </summary>
        static double FindCeilingTopZ(Solid solid,Box undersideBounds,double undersideZ,Action checkpoint)
        {
            double best=double.MaxValue;
            foreach(Face face in solid.Faces)
            {
                checkpoint?.Invoke();
                if(!(face is PlanarFace top)||!CeilingFootprintRules.IsTopFace(top.FaceNormal.Z))continue;
                if(top.Origin.Z<=undersideZ+U.Mm(0.1))continue;
                var loops=top.GetEdgesAsCurveLoops();
                if(!TryLoopsBounds(loops,top.Origin.Z,checkpoint,out var topBounds))continue;
                if(!OverlapXY(undersideBounds,topBounds))continue;
                best=Math.Min(best,top.Origin.Z);
            }
            return best==double.MaxValue?undersideZ:best;
        }

        /// <summary>
        /// Builds vertical masks only from actual downward-facing ceiling surfaces.
        /// If a surface-only ceiling has no oriented underside, the lowest horizontal face is used.
        /// The upper face is measured separately; the full element BoundingBox is never a ceiling surface.
        /// </summary>
        static List<AbCeilingPatch> CeilingFootprints(List<Solid> solids,double minZ,double maxZ,
                                               out double undersideZ,out double ceilingTopZ,
                                               out int horizontalFaces,out int rejectedFaces,Action checkpoint)
        {
            var result=new List<AbCeilingPatch>();
            undersideZ=double.MaxValue;ceilingTopZ=double.MinValue;
            horizontalFaces=0;rejectedFaces=0;
            double margin=U.Mm(1),baseZ=minZ-margin,height=maxZ-minZ+2*margin;
            if(height<=0)return result;
            foreach(var solid in solids)
            {
                checkpoint?.Invoke();
                var horizontal=new List<PlanarFace>();
                foreach(Face face in solid.Faces)
                {
                    checkpoint?.Invoke();
                    if(face is PlanarFace planar&&CeilingFootprintRules.IsHorizontalFace(planar.FaceNormal.Z))
                    { horizontal.Add(planar);horizontalFaces++; }
                }
                var undersides=horizontal.Where(f=>CeilingFootprintRules.IsUndersideFace(f.FaceNormal.Z)).ToList();
                // Reversed normals are tolerated only for surface-only ceiling geometry.
                // A volumetric model element without a downward face is not a ceiling underside.
                if(CeilingFootprintRules.ShouldUseLowestHorizontalFallback(HasVolume(solid),horizontal.Count,undersides.Count))
                {
                    double lowest=horizontal.Min(f=>f.Origin.Z);
                    undersides=horizontal.Where(f=>Math.Abs(f.Origin.Z-lowest)<=U.Mm(1)).ToList();
                }
                if(undersides.Count==0){rejectedFaces+=horizontal.Count;continue;}
                foreach(var planar in undersides)
                {
                    checkpoint?.Invoke();
                    try
                    {
                        var sourceLoops=planar.GetEdgesAsCurveLoops();
                        if(sourceLoops==null||sourceLoops.Count==0){rejectedFaces++;continue;}
                        if(!TryLoopsBounds(sourceLoops,planar.Origin.Z,checkpoint,out var faceBounds))
                        { rejectedFaces++;continue; }
                        var move=Transform.CreateTranslation(new XYZ(0,0,baseZ-planar.Origin.Z));
                        var loops=new List<CurveLoop>();
                        foreach(var sourceLoop in sourceLoops)
                        {
                            checkpoint?.Invoke();
                            var loop=new CurveLoop();
                            foreach(Curve curve in sourceLoop)
                            {
                                checkpoint?.Invoke();
                                loop.Append(curve.CreateTransformed(move));
                            }
                            if(loop.Count()>0)loops.Add(loop);
                        }
                        if(loops.Count==0){rejectedFaces++;continue;}
                        var mask=GeometryCreationUtilities.CreateExtrusionGeometry(loops,XYZ.BasisZ,height);
                        if(!HasVolume(mask)){rejectedFaces++;continue;}
                        double localTopZ=FindCeilingTopZ(solid,faceBounds,planar.Origin.Z,checkpoint);
                        result.Add(new AbCeilingPatch
                        {
                            SourceSolid=solid, Coverage=mask, B=faceBounds,
                            BottomZ=planar.Origin.Z, TopZ=localTopZ
                        });
                        undersideZ=Math.Min(undersideZ,planar.Origin.Z);
                        ceilingTopZ=Math.Max(ceilingTopZ,localTopZ);
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception){rejectedFaces++;}
                }
            }
            if(result.Count==0){undersideZ=double.NaN;ceilingTopZ=double.NaN;}
            else if(ceilingTopZ<undersideZ)ceilingTopZ=undersideZ;
            return result;
        }

        static Box SolidBox(Solid s)
        {
            var bb = s.GetBoundingBox();
            return Box.FromBoundingBox(bb, Transform.Identity);
        }

        static Box SolidsBox(IList<Solid> solids)
        {
            if(solids==null||solids.Count==0)throw new ArgumentException("Solid collection is empty.",nameof(solids));
            Box bounds=SolidBox(solids[0]);
            foreach(var solid in solids.Skip(1))bounds=Union(bounds,SolidBox(solid));
            return bounds;
        }

        static XYZ Axis(Element e, Transform tr)
        {
            Element owner = e;
            try { if (e is InsulationLiningBase ins) owner = e.Document.GetElement(ins.HostElementId) ?? e; } catch { }
            if (owner.Location is LocationCurve lc && lc.Curve is Line l && l.Length > 1e-6)
                return tr.OfVector(l.Direction).Normalize();
            return null;
        }

        static string WorksetName(Element e)
        {
            try
            {
                var d = e.Document;
                if (!d.IsWorkshared) return null;
                return d.GetWorksetTable().GetWorkset(e.WorksetId)?.Name;
            }
            catch { return null; }
        }

        static bool Excluded(Element e)
        {
            try { var d = e.DesignOption; if (d != null && !d.IsPrimary) return true; } catch { }
            try
            {
                var ph = e.get_Parameter(BuiltInParameter.PHASE_DEMOLISHED);
                if (ph != null && ph.AsElementId() != ElementId.InvalidElementId) return true;
            }
            catch { }
            return false;
        }

        static bool OverlapXY(Box a, Box b) => a.MaxX >= b.MinX && a.MinX <= b.MaxX && a.MaxY >= b.MinY && a.MinY <= b.MaxY;

        static RevitLinkInstance Inst(Document doc, AbSource src, int k) =>
            !src.IsHost && k < src.InstanceIds.Count ? doc.GetElement(src.InstanceIds[k]) as RevitLinkInstance : null;

        static ICollection<Element> Collect(Document doc, View view, AbSource src, int k, ElementFilter filter,
                                           bool visibleOnly, AbViewVisibility vis, bool allowPlanRegionScope)
        {
            Document sourceDoc = src.IsHost ? doc : src.Doc;
            RevitLinkInstance inst = Inst(doc, src, k);

            if (!visibleOnly)
            {
                if (sourceDoc == null) return new List<Element>();
                using (var collector = new FilteredElementCollector(sourceDoc))
                    return collector.WherePasses(filter).WhereElementIsNotElementType().ToElements();
            }

            // Host MEP elements remain scoped by Revit's native view collector. Ceiling
            // candidates switch to the owning document only when local Plan Regions must be
            // evaluated independently of the parent view Z range.
            if (src.IsHost && !(allowPlanRegionScope && vis.HasPlanRegions))
            {
                using (var collector = new FilteredElementCollector(doc, view.Id))
                    return collector.WherePasses(filter).WhereElementIsNotElementType().ToElements();
            }

            if (!src.IsHost)
            {
                if (inst == null || !vis.InstanceVisible(inst)) return new List<Element>();
                Document instanceDoc = inst.GetLinkDocument();
                if (instanceDoc != null) sourceDoc = instanceDoc;
            }

            if (sourceDoc == null) return new List<Element>();
            // 0.7.8 collection path: query the owning model document, then apply the
            // explicit host-view visibility policy to the actual linked Element objects.
            using (var collector = new FilteredElementCollector(sourceDoc))
                return collector.WherePasses(filter).WhereElementIsNotElementType().ToElements();
        }

        /// <summary>
        /// Visibility for linked elements using their owning document's real Element objects.
        /// Parent crop/view range, host-linked category/filter overrides and PBCord exclusions
        /// are evaluated here. Ceiling and MEP candidates may additionally pass through an actual
        /// Plan Region boundary when its local range lies outside the parent Z range.
        /// </summary>
        class AbViewVisibility
        {
            readonly View _view;
            readonly Region _region;
            readonly Region _mepRegion;
            readonly List<View> _views = new List<View>();
            readonly List<(HashSet<long> cats, ElementFilter ef)> _hiddenFilters = new List<(HashSet<long>, ElementFilter)>();
            readonly HashSet<string> _hiddenByPlugin;
            readonly Dictionary<long, bool> _followsHost = new Dictionary<long, bool>();
            readonly Dictionary<long, bool> _catHidden = new Dictionary<long, bool>();
            readonly List<IList<(double X, double Y)>> _planRegions = new List<IList<(double X, double Y)>>();

            public bool HasPlanRegions => _planRegions.Count > 0;
            public int PlanRegionCount => _planRegions.Count;
            public string MepRangeDescription { get; } = "";
            static string Describe(double? z) => z.HasValue ? $"{U.ToMm(z.Value):0} мм" : "без конечной отметки (резервный диапазон при необходимости)";

            public AbViewVisibility(Document doc, View view)
            {
                _view = view;
                _region = view is ViewPlan vp ? Region.FromView(doc, vp) : null;
                _mepRegion = _region != null ? new Region { B = _region.B, LevelZ = _region.LevelZ } : null;
                if (view is ViewPlan plan && _mepRegion != null)
                {
                    using (var range = plan.GetViewRange())
                    {
                        double? ReadPlane(PlanViewPlane plane)
                        {
                            var id = range.GetLevelId(plane);
                            if (id == PlanViewRange.Unlimited) return null;
                            var level = id == PlanViewRange.Current ? plan.GenLevel : doc.GetElement(id) as Level;
                            if (level == null) return null;
                            return level.ProjectElevation + range.GetOffset(plane);
                        }
                        var bottom = ReadPlane(PlanViewPlane.BottomClipPlane);
                        var top = ReadPlane(PlanViewPlane.TopClipPlane);
                        var depth = ReadPlane(PlanViewPlane.ViewDepthPlane);
                        var exact = CeilingMepRangeRules.Resolve(bottom, top, depth,
                            plan.ViewType == ViewType.CeilingPlan, _region.MinZ, _region.MaxZ);
                        _mepRegion.MinZ = exact.MinZ;
                        _mepRegion.MaxZ = exact.MaxZ;
                        MepRangeDescription = $"Инженерные элементы: диапазон Z {U.ToMm(exact.MinZ):0}…{U.ToMm(exact.MaxZ):0} мм (координаты модели); " +
                            $"нижняя плоскость: {Describe(bottom)}, верхняя: {Describe(top)}, глубина: {Describe(depth)}.";
                    }
                }
                _views.Add(view);
                if (view.ViewTemplateId != ElementId.InvalidElementId && doc.GetElement(view.ViewTemplateId) is View template)
                    _views.Add(template);

                if (view is ViewPlan)
                {
                    try
                    {
                        foreach (Element planRegion in PlanRegionUtil.RegionsInView(doc, view))
                        {
                            try
                            {
                                Sketch sketch = PlanRegionUtil.FindSketch(doc, planRegion);
                                if (sketch == null) continue;
                                foreach (CurveArray curveArray in sketch.Profile)
                                {
                                    var polygon = new List<(double X, double Y)>();
                                    foreach (Curve curve in curveArray)
                                    {
                                        foreach (XYZ point in curve.Tessellate())
                                        {
                                            if (polygon.Count == 0 ||
                                                Math.Abs(polygon[polygon.Count - 1].X - point.X) > 1e-8 ||
                                                Math.Abs(polygon[polygon.Count - 1].Y - point.Y) > 1e-8)
                                                polygon.Add((point.X, point.Y));
                                        }
                                    }
                                    if (polygon.Count > 1 &&
                                        Math.Abs(polygon[0].X - polygon[polygon.Count - 1].X) <= 1e-8 &&
                                        Math.Abs(polygon[0].Y - polygon[polygon.Count - 1].Y) <= 1e-8)
                                        polygon.RemoveAt(polygon.Count - 1);
                                    if (polygon.Count >= 3) _planRegions.Add(polygon);
                                }
                            }
                            catch { }
                        }
                    }
                    catch { _planRegions.Clear(); }
                }

                foreach (var currentView in _views)
                {
                    ICollection<ElementId> ids;
                    try { ids = currentView.GetFilters(); } catch { continue; }
                    foreach (ElementId filterId in ids)
                    {
                        try
                        {
                            if (currentView.GetFilterVisibility(filterId)) continue;
                            try { if (!currentView.GetIsFilterEnabled(filterId)) continue; } catch { }
                            if (!(doc.GetElement(filterId) is FilterElement filterElement)) continue;

                            HashSet<long> categories = null;
                            ElementFilter elementFilter = null;
                            if (filterElement is ParameterFilterElement parameterFilter)
                            {
                                categories = new HashSet<long>(parameterFilter.GetCategories().Select(id => id.Value));
                                elementFilter = parameterFilter.GetElementFilter();
                            }
                            else if (filterElement is SelectionFilterElement) continue;
                            _hiddenFilters.Add((categories, elementFilter));
                        }
                        catch { }
                    }
                }
                _hiddenByPlugin = new HashSet<string>(LinkHiddenStore.Load(view).Select(record => record.Key));
            }

            public long PrimeViewCollector()
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                using (var collector = new FilteredElementCollector(_view.Document, _view.Id))
                    collector.WhereElementIsNotElementType().GetElementCount();
                return timer.ElapsedMilliseconds;
            }

            public bool InstanceVisible(RevitLinkInstance inst)
            {
                try { return !inst.IsHidden(_view); } catch { return true; }
            }

            bool FollowsHost(RevitLinkInstance inst)
            {
                long key = inst.Id.Value;
                if (_followsHost.TryGetValue(key, out bool follows)) return follows;

                LinkVisibility Mode(ElementId id)
                {
                    try { return _view.GetLinkOverrides(id)?.LinkVisibilityType ?? LinkVisibility.ByHostView; }
                    catch { return LinkVisibility.ByHostView; }
                }

                var mode = Mode(inst.Id);
                if (mode == LinkVisibility.ByHostView) mode = Mode(inst.GetTypeId());
                return _followsHost[key] = mode == LinkVisibility.ByHostView;
            }

            bool CategoryHidden(Category category)
            {
                if (category == null) return false;
                long key = category.Id.Value;
                if (_catHidden.TryGetValue(key, out bool hidden)) return hidden;

                hidden = false;
                foreach (var currentView in _views)
                {
                    try { if (currentView.GetCategoryHidden(category.Id)) { hidden = true; break; } }
                    catch { }
                }
                return _catHidden[key] = hidden;
            }

            bool InPlanRegion(Box bounds) =>
                _planRegions.Any(polygon => PlanRegionScopeRules.IntersectsBox(
                    polygon, bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY));

            public bool InLocalPlanRegionOutsideParentRange(Box bounds, bool engineering = false)
            {
                var region = engineering ? _mepRegion : _region;
                if (region == null || !region.IntersectsXY(bounds)) return false;
                bool inParentRange = CeilingMepRangeRules.Intersects(bounds.MinZ, bounds.MaxZ, region.MinZ, region.MaxZ);
                return !inParentRange && PlanRegionScopeRules.AllowsOutsideParentRange(true, InPlanRegion(bounds));
            }

            public bool Visible(Element element, Box hostBounds, RevitLinkInstance inst, bool allowPlanRegionScope, bool engineering = false)
            {
                var region = engineering ? _mepRegion : _region;
                if (region != null)
                {
                    if (!region.IntersectsXY(hostBounds)) return false;
                    bool inParentRange = CeilingMepRangeRules.Intersects(hostBounds.MinZ, hostBounds.MaxZ, region.MinZ, region.MaxZ);
                    if (!inParentRange && !PlanRegionScopeRules.AllowsOutsideParentRange(allowPlanRegionScope, InPlanRegion(hostBounds))) return false;
                }

                // IsHidden accepts a view from the element's own document only.
                try { if (inst == null && element.IsHidden(_view)) return false; } catch { }
                if (inst != null && _hiddenByPlugin.Contains(inst.Id.Value + "|" + element.UniqueId)) return false;

                if (inst == null || FollowsHost(inst))
                {
                    if (CategoryHidden(element.Category)) return false;
                    long categoryId = element.Category?.Id.Value ?? 0;
                    foreach (var (categories, elementFilter) in _hiddenFilters)
                    {
                        if (categories != null && !categories.Contains(categoryId)) continue;
                        try { if (elementFilter == null || elementFilter.PassesFilter(element)) return false; }
                        catch { }
                    }
                }
                return true;
            }
        }

        // ============================================================ проверка

        static List<Solid> IntersectCeilingSolids(Solid body,AbCeilingPatch patch,Action checkpoint,out int failures)
        {
            var result=new List<Solid>();
            failures=0;
            if(patch?.SourceSolid==null||!HasVolume(patch.SourceSolid))return result;
            var bodyBounds=SolidBox(body);
            if(!OverlapXYZ(bodyBounds,SolidBox(patch.SourceSolid)))return result;
            try
            {
                checkpoint?.Invoke();
                var intersection=BooleanOperationsUtils.ExecuteBooleanOperation(
                    body,patch.SourceSolid,BooleanOperationsType.Intersect);
                if(HasVolume(intersection))result.AddRange(Pieces(intersection));
            }
            catch(OperationCanceledException){throw;}
            catch(Exception){failures++;}
            return result;
        }

        /// <summary>
        /// Clips by two infinite horizontal half-spaces. This avoids constructing an AABB prism
        /// and intersecting it with complex Revit family solids, which is prone to Boolean failures.
        /// A failed cut is isolated to the affected part; the caller records it and continues the check.
        /// </summary>
        static List<Solid> ClipToZRange(Solid body,double minZ,double maxZ,Action checkpoint,Action<Exception> geometryError)
        {
            var result=new List<Solid>();
            var bodyBounds=SolidBox(body);
            double margin=U.Mm(1);
            double low=Math.Max(minZ,bodyBounds.MinZ-margin);
            double high=Math.Min(maxZ,bodyBounds.MaxZ+margin);
            if(double.IsNaN(low)||double.IsNaN(high)||double.IsInfinity(low)||double.IsInfinity(high)||high-low<=1e-9)
                return result;

            try
            {
                Solid clipped=body;
                if(low>bodyBounds.MinZ+1e-9)
                {
                    checkpoint?.Invoke();
                    var lowerPlane=Plane.CreateByNormalAndOrigin(XYZ.BasisZ,new XYZ(0,0,low));
                    clipped=BooleanOperationsUtils.CutWithHalfSpace(clipped,lowerPlane);
                }
                if(!HasVolume(clipped))return result;

                var clippedBounds=SolidBox(clipped);
                if(high<clippedBounds.MaxZ-1e-9)
                {
                    checkpoint?.Invoke();
                    var upperPlane=Plane.CreateByNormalAndOrigin(new XYZ(0,0,-1),new XYZ(0,0,high));
                    clipped=BooleanOperationsUtils.CutWithHalfSpace(clipped,upperPlane);
                }
                if(HasVolume(clipped))result.AddRange(Pieces(clipped));
            }
            catch(OperationCanceledException){throw;}
            catch(Exception ex){geometryError?.Invoke(ex);}
            return result;
        }


        /// <summary>
        /// Проверяет инженерную геометрию только внутри фактической проекции нижней поверхности потолка.
        /// Для заливок возвращает отдельные части ниже, внутри тела потолка и в допустимом зазоре сверху.
        /// </summary>
        public static List<AbCeil> Analyze(Document doc, ViewPlan view, AbOptions o, List<AbSource> sources, AbSource ceilSrc,
                                           List<string> log, IProgressSink pr, WFAS.Diagnostics.RunDiagnostics diagnostics = null)
        {
            pr = pr ?? NullProgress.Instance;
            var res = new List<AbCeil>();
            if (ceilSrc?.Doc == null)
            {
                log.Add("Связь с потолками не выбрана — проверять нечего.");
                return res;
            }
            var region = Region.FromView(doc, view);
            var vis = new AbViewVisibility(doc, view);
            if (o.VisibleOnly && !string.IsNullOrEmpty(vis.MepRangeDescription)) log.Add(vis.MepRangeDescription);
            if (o.VisibleOnly && (!ceilSrc.IsHost || sources.Any(s => s.Use && !s.IsHost)))
            {
                long primeMs = vis.PrimeViewCollector();
                diagnostics?.Metric("view_visibility_prime_ms", primeMs);
            }
            string cws = (o.CeilingWorkset ?? "").Trim();

            // 1. потолки
            pr.Phase("Чтение потолков…", 1);
            var catId = new ElementId(o.CeilingCategoryId);
            var catFilter = new ElementCategoryFilter(catId);
            int noSolid = 0, noFootprint = 0, noBoundingBox = 0;
            int ceilingDocumentCandidates = 0, ceilingVisibleCandidates = 0;
            int ceilingHiddenCandidates = 0, ceilingPlanRegionCandidates = 0;
            int afterWorkset = 0, afterSpatialFilters = 0, withSolidGeometry = 0;
            int volumeGeometryElements = 0, surfaceOnlyGeometryElements = 0, ceilingGeometryErrors = 0;
            int horizontalFaceCount = 0, footprintFaceFailures = 0, footprintMaskCount = 0;
            for (int k = 0; k < ceilSrc.Transforms.Count; k++)
            {
                var tr = ceilSrc.Transforms[k];
                var inst = Inst(doc, ceilSrc, k);
                var collected = Collect(doc, view, ceilSrc, k, catFilter,
                    o.VisibleOnly, vis, allowPlanRegionScope: true);
                ceilingDocumentCandidates += collected.Count;

                foreach (Element e in collected)
                {
                    pr.Report(0);
                    if (Excluded(e)) continue;
                    if (cws.Length > 0 && !string.Equals((WorksetName(e) ?? "").Trim(), cws, StringComparison.CurrentCultureIgnoreCase)) continue;
                    afterWorkset++;

                    var bb = e.get_BoundingBox(null);
                    if (bb == null) { noBoundingBox++; continue; }
                    var hb = Box.FromBoundingBox(bb, tr);
                    if (!region.IntersectsXY(hb)) continue;
                    if (o.VisibleOnly)
                    {
                        if (!vis.Visible(e, hb, inst, allowPlanRegionScope: true))
                        {
                            ceilingHiddenCandidates++;
                            continue;
                        }
                        ceilingVisibleCandidates++;
                        if (vis.InLocalPlanRegionOutsideParentRange(hb)) ceilingPlanRegionCandidates++;
                    }
                    else if (hb.MaxZ < region.MinZ || hb.MinZ > region.MaxZ) continue;
                    if (o.Area.HasValue && !OverlapXY(hb, o.Area.Value)) continue;
                    if (o.CeilingLevels.Count > 0)
                    {
                        var lv = e.LevelId != ElementId.InvalidElementId ? e.Document.GetElement(e.LevelId) as Level : null;
                        if (lv == null || !o.CeilingLevels.Contains(lv.Name)) continue;
                    }
                    afterSpatialFilters++;

                    // A ceiling can be represented by an open/surface Solid with valid face loops
                    // but zero volume. Keep those faces for footprint extraction; MEP/floor solids
                    // remain volume-only.
                    var sol = Solids(e, tr, () => pr.Report(0), strict: false,
                        includeSurfaceGeometry: true, includeNonVisibleObjects: false, geometryError: _ => ceilingGeometryErrors++);
                    if (sol.Count == 0)
                    {
                        noSolid++;
                        continue;
                    }
                    withSolidGeometry++;
                    if(sol.Any(HasVolume))volumeGeometryElements++;
                    else surfaceOnlyGeometryElements++;

                    double lo=double.MaxValue,hi=double.MinValue;
                    var solidBounds=new List<Box>();
                    foreach(var solid in sol)
                    {
                        pr.Report(0);
                        var b=SolidBox(solid);
                        solidBounds.Add(b);
                        lo=Math.Min(lo,b.MinZ);
                        hi=Math.Max(hi,b.MaxZ);
                    }

                    // Plan Region ceilings can sit outside the parent view range. The mask remains
                    // a real underside projection, but its vertical extent must still reach the ceiling.
                    double coverageMinZ=o.VisibleOnly
                        ? CeilingFootprintRules.CoverageMinZ(region.MinZ,lo)
                        : region.MinZ;
                    double coverageMaxZ=o.VisibleOnly
                        ? CeilingFootprintRules.CoverageMaxZ(region.MaxZ,hi,U.Mm(Math.Max(0,o.GapMm)+1))
                        : region.MaxZ;
                    var patches=CeilingFootprints(sol, coverageMinZ, coverageMaxZ,
                        out double undersideZ,out double ceilingTopZ,
                        out int localHorizontalFaces,out int localFootprintFailures,()=>pr.Report(0));
                    horizontalFaceCount+=localHorizontalFaces;
                    footprintFaceFailures+=localFootprintFailures;
                    footprintMaskCount+=patches.Count;
                    if(!CeilingFootprintRules.ShouldAnalyze(sol.Count>0,patches.Count))
                    { noFootprint++;continue; }

                    // Keep the broad phase conservative, but retain each actual face and its own
                    // vertical interval for the exact phase below.
                    Box coverageBox = SolidBox(patches[0].Coverage);
                    foreach (var patch in patches.Skip(1))
                        coverageBox = Union(coverageBox, SolidBox(patch.Coverage));
                    Box searchBounds = Union(hb, coverageBox);
                    res.Add(new AbCeil
                    {
                        Target = e, Solids = sol, SolidBounds = solidBounds, Patches = patches, B = searchBounds,
                        LevelZ = hb.MaxZ, BottomZ = undersideZ, TopZ = ceilingTopZ
                    });
                }
            }

            int noCoverage = noSolid + noFootprint + noBoundingBox;
            diagnostics?.Metric("ceiling_category_elements", ceilingDocumentCandidates);
            diagnostics?.Metric("ceiling_document_candidates", ceilingDocumentCandidates);
            diagnostics?.Metric("ceiling_visible_candidates", ceilingVisibleCandidates);
            diagnostics?.Metric("ceiling_hidden_candidates", ceilingHiddenCandidates);
            diagnostics?.Metric("ceiling_plan_region_candidates", ceilingPlanRegionCandidates);
            diagnostics?.Metric("ceiling_plan_region_count", vis.PlanRegionCount);
            diagnostics?.Metric("ceiling_category_id", o.CeilingCategoryId);
            if (o.VisibleOnly)
                log.Add($"Отбор потолков: кандидатов в документе источника — {ceilingDocumentCandidates}; прошли проверку видимости — {ceilingVisibleCandidates}; находятся во фрагментах плана вне основного секущего диапазона — {ceilingPlanRegionCandidates}; исключено по видимости — {ceilingHiddenCandidates}; фрагментов плана — {vis.PlanRegionCount}.");
            diagnostics?.Metric("ceiling_after_workset", afterWorkset);
            diagnostics?.Metric("ceiling_after_spatial_filters", afterSpatialFilters);
            diagnostics?.Metric("ceiling_solid_geometry", volumeGeometryElements);
            diagnostics?.Metric("ceiling_geometry_with_faces", withSolidGeometry);
            diagnostics?.Metric("ceiling_surface_only_elements", surfaceOnlyGeometryElements);
            diagnostics?.Metric("ceiling_geometry_errors", ceilingGeometryErrors);
            diagnostics?.Metric("ceiling_horizontal_faces", horizontalFaceCount);
            diagnostics?.Metric("ceiling_footprint_masks", footprintMaskCount);
            diagnostics?.Metric("ceiling_footprint_failures", footprintFaceFailures);
            diagnostics?.Metric("ceiling_no_solid", noSolid);
            diagnostics?.Metric("ceiling_no_bounding_box", noBoundingBox);
            diagnostics?.Metric("ceiling_no_footprint", noFootprint);
            diagnostics?.Metric("ceiling_targets", res.Count);
            log.Add($"Геометрия потолков: с гранями — {withSolidGeometry} (объёмная — {volumeGeometryElements}; поверхности без объёма — {surfaceOnlyGeometryElements}); без геометрии — {noSolid}; ошибок чтения геометрии — {ceilingGeometryErrors}; горизонтальных граней — {horizontalFaceCount}; фактических проекций нижней поверхности — {footprintMaskCount}; непригодных граней — {footprintFaceFailures}.");
            log.Add("Область проверки потолков: фактическая проекция нижней поверхности; BoundingBox элемента не заменяет контур.");

            string catName = !string.IsNullOrWhiteSpace(o.CeilingCategoryName)
                ? o.CeilingCategoryName
                : Category.GetCategory(ceilSrc.Doc, catId)?.Name ?? "потолки";
            log.Add($"Потолков «{catName}» ({ceilSrc.Name}" + (cws.Length > 0 ? $", «{cws}»" : "") +
                    $"{(o.Area.HasValue ? ", в выделенной области" : ", на виде")}: {res.Count}" +
                    (noCoverage > 0 ? $" (без пригодной области проверки — пропущено: {noCoverage})." : "."));
            if (res.Count == 0) return res;

            // 2. габарит всех потолков в плане — грубый отсев элементов, до которых проверка не достанет
            pr.Phase("Отбор элементов…", 1);
            var geometryTimer = System.Diagnostics.Stopwatch.StartNew();
            double cell = U.Mm(3000);

            Box hotB = res[0].B;
            foreach (var c in res.Skip(1)) hotB = Union(hotB, c.B);

            // Architecture geometry is read on the command thread, scoped to this view.
            if(o.ExcludeFloorGeometry&&global::PBCord.RoomNameGroups.FloorMayIncludeCeiling(o.FloorLink,o.FloorCategoryId,o.FloorWorkset,o.CeilingLink,o.CeilingCategoryId,o.CeilingWorkset))
                throw new InvalidOperationException("Настройки пола включают категорию и рабочий набор потолка. Выберите отдельную геометрию пола.");
            var floors=o.ExcludeFloorGeometry?CollectFloors(o,sources,log,pr):new List<AbFloor>();
            if(o.ExcludeFloorGeometry&&floors.Count==0)throw new InvalidOperationException("Не найдена объёмная геометрия выбранного пола АР.");
            var floorGrid=new WFAS.Geometry.SpatialGrid2D<AbFloor>(cell);
            foreach(var f in floors){pr.Report(0);if(OverlapXY(f.B,hotB))floorGrid.Add(f,f.B.ToBounds());}
            var rooms=o.UseRoomFilter?CollectRoomMasks(o,sources,res,pr):new List<AbRoomMask>();
            if(o.UseRoomFilter)log.Add($"Групп помещений: {o.RoomNames.Count}; масок на проверяемом виде: {rooms.Count}.");

            // 3. элементы-источники рядом (индекс по сетке)
            double sinMax = Math.Sin(o.VerticalDeg * Math.PI / 180);
            var filter = new ElementMulticategoryFilter(o.Categories);
            int candidateCount=0;
            var grid = new WFAS.Geometry.SpatialGrid2D<(Element e, AbSource src, Transform tr, Box hb, XYZ axis, string kind, (int source, int instance) slot)>(cell);
            var candidatePool = new List<(Element e, AbSource src, Transform tr, Box hb, XYZ axis, string kind, (int source, int instance) slot)>();
            var selectedCategoryIds = new HashSet<long>(o.Categories.Select(category => (long)category));
            var excludedNestedCategoryIds = new HashSet<long>(CategoryCatalog.CeilingMep
                .Select(category => (long)category.Cat).Where(categoryId => !selectedCategoryIds.Contains(categoryId)));
            // Revit work-zone families are commonly modelled as nested Telephone Devices,
            // not as a Mechanical Equipment subcomponent.
            excludedNestedCategoryIds.Add((long)BuiltInCategory.OST_TelephoneDevices);
            var excludedNestedGeometryCounts = new Dictionary<long, int>();
            int hiddenCnt = 0, vertical = 0, mepPlanRegionCandidates = 0;
            foreach (var src in sources.Where(s => s.Use))
                for (int k = 0; k < src.Transforms.Count; k++)
                {
                    var tr = src.Transforms[k];
                    var sInst = Inst(doc, src, k);
                    foreach (Element e in Collect(doc, view, src, k, filter, o.VisibleOnly, vis, allowPlanRegionScope: false))
                    {
                    pr.Report(0);
                        if (Excluded(e)) continue;
                        if (o.ExcludedWorksets.Contains(WFAS.UI.WorksetSelectionState.Key(src.Key, WorksetName(e) ?? "\u0001"))) continue;
                        var bb = e.get_BoundingBox(null);
                        if (bb == null) continue;
                        var hb = Box.FromBoundingBox(bb, tr);
                        if (!OverlapXY(hb, hotB)) continue;
                        if (o.VisibleOnly && !vis.Visible(e, hb, sInst, allowPlanRegionScope: true, engineering: true)) { hiddenCnt++; continue; }
                        if (o.VisibleOnly && vis.InLocalPlanRegionOutsideParentRange(hb, engineering: true)) mepPlanRegionCandidates++;
                        XYZ axis = Axis(e, tr);
                        if (o.SkipVertical && axis != null && Math.Abs(axis.Z) > sinMax) { vertical++; continue; }
                        string kind = src.Group.Length > 0 ? src.Group : src.Name;
                        var item = (e, src, tr, hb, axis, kind, (sources.IndexOf(src), k));
                        candidateCount++;
                        grid.Add(item, hb.ToBounds());
                        candidatePool.Add(item);
                    }
                }
            log.Add($"Элементов рядом с потолками: {candidateCount}" + (o.VisibleOnly ? " (только видимые на виде)." : ".") +
                    (hiddenCnt > 0 ? $" Не видны на виде (пропущено): {hiddenCnt}." : "") +
                    (vertical > 0 ? $" Вертикальных пропущено: {vertical}." : ""));
            log.Add($"Инженерных элементов во фрагментах плана вне основного диапазона: {mepPlanRegionCandidates}.");

            log.Add($"Пространственный индекс: {grid.CellCount} ячеек, {grid.ReferenceCount} ссылок; отбор {geometryTimer.ElapsedMilliseconds} мс.");
            diagnostics?.Metric("grid_cells", grid.CellCount);
            diagnostics?.Metric("grid_references", grid.ReferenceCount);
            diagnostics?.Metric("candidate_count", candidateCount);
            diagnostics?.Metric("hidden_skipped", hiddenCnt);
            diagnostics?.Metric("mep_plan_region_candidates", mepPlanRegionCandidates);
            diagnostics?.Metric("vertical_skipped", vertical);
            diagnostics?.Metric("index_ms", geometryTimer.ElapsedMilliseconds);
            diagnostics?.Metric("index_managed_bytes", GC.GetTotalMemory(false));
            geometryTimer.Restart();
            // 4. зазоры
            double tol = U.Mm(1);
            double gapMax = U.Mm(Math.Max(0, o.GapMm));
            double mx = gapMax;
            log.Add(o.ShowAbove
                ? $"Зона контроля над потолком: {Math.Max(0,o.GapMm):0.##} мм вверх от фактической верхней грани каждого участка."
                : "Зона контроля над потолком отключена.");
            var solCache = new Dictionary<(ElementId, (int, int)), List<Solid>>();
            long cacheHits=0, cacheMisses=0, cacheRefs=0;
            pr.Phase("Проверка зазоров у потолков…", res.Count);
            int n = 0, below = 0, above = 0, cross = 0, noBody = 0, floorExcluded=0, floorTrimmed=0, roomSkipped=0, ceilingScopeSkipped=0;
            int ceilingBroadPhaseCandidates = 0, ceilingFootprintParts = 0, ceilingIntersectionFailures = 0;
            int ceilingFallbackTargets = 0, ceilingFallbackCandidates = 0;
            int ceilingFallbackBoundsMatches = 0, ceilingFallbackBoundsRejected = 0, ceilingFallbackLimitSkipped = 0;
            int ceilingVerticalClipFailures=0, ceilingFootprintClipFailures=0;
            string clipFailureType="";
            Action<Exception> onVerticalClipFailure=ex=>
            {
                ceilingVerticalClipFailures++;
                if(string.IsNullOrEmpty(clipFailureType))clipFailureType=ex.GetType().Name;
            };
            foreach (var c in res)
            {
                pr.Report(++n);
                var selectedRooms=o.UseRoomFilter?rooms.Where(r=>c.Patches.Any(p=>OverlapXY(r.B,p.B)&&r.B.MinZ<=p.BottomZ+tol&&r.B.MaxZ>=p.BottomZ-tol)).ToList():null;
                if(o.UseRoomFilter&&selectedRooms.Count==0)continue;
                var seen = new HashSet<(ElementId, (int, int))>();
                var ceilingCandidates = new List<(Element e, AbSource src, Transform tr, Box hb, XYZ axis, string kind, (int source, int instance) slot)>();
                foreach (var cellKey in grid.Keys(c.B.ToBounds()))
                {
                    pr.Report(n);
                    if (!grid.TryGetValue(cellKey, out var l)) continue;
                    foreach (var cand in l)
                    {
                        pr.Report(n);
                        if (!OverlapXY(cand.hb, c.B)) continue;
                        var key = (cand.e.Id, cand.slot);
                        if (seen.Add(key)) ceilingCandidates.Add(cand);
                    }
                }

                // Element AABBs from linked/family geometry are not always a conservative proxy
                // for the actual transformed solids. If the normal index finds no candidates,
                // inspect the already view-filtered pool using real solid bounds and exact masks.
                bool geometryFallback = CeilingGeometryRules.ShouldUseGeometryFallback(ceilingCandidates.Count,candidatePool.Count);
                if(!geometryFallback&&ceilingCandidates.Count==0&&candidatePool.Count>CeilingGeometryRules.GeometryFallbackCandidateLimit)
                    ceilingFallbackLimitSkipped++;
                if(geometryFallback)
                {
                    ceilingFallbackTargets++;
                    foreach(var cand in candidatePool)
                    {
                        var key=(cand.e.Id,cand.slot);
                        if(seen.Add(key))ceilingCandidates.Add(cand);
                    }
                }

                foreach(var cand in ceilingCandidates)
                {
                    pr.Report(n);
                    var key=(cand.e.Id,cand.slot);
                    // In fallback mode the element's own bounding box is deliberately not used
                    // to reject by XY or Z; actual solid bounds and ceiling Boolean masks decide.
                    if(!geometryFallback && cand.hb.MinZ>c.TopZ+mx)continue;
                    if(geometryFallback)ceilingFallbackCandidates++;
                    else ceilingBroadPhaseCandidates++;

                    if(!solCache.TryGetValue(key,out var sols))
                    {
                        cacheMisses++;
                        sols=Solids(cand.e,cand.tr,()=>pr.Report(n),strict:!geometryFallback&&(o.ExcludeFloorGeometry||o.UseRoomFilter),
                            excludedNestedCategoryIds: excludedNestedCategoryIds,
                            nestedGeometryExcluded: categoryId =>
                            {
                                excludedNestedGeometryCounts[categoryId] =
                                    excludedNestedGeometryCounts.TryGetValue(categoryId, out int count) ? count + 1 : 1;
                            });
                        if(sols.Count==0)noBody++;
                        else if(o.ExcludeFloorGeometry)
                        {
                            // Use the actual transformed solid bounds for the floor broad phase too.
                            Box bodyBounds=SolidsBox(sols);
                            var floorCandidates=new List<AbFloor>();var uniqueFloors=new HashSet<AbFloor>();
                            foreach(var cellId in floorGrid.Keys(bodyBounds.ToBounds()))
                            {
                                pr.Report(n);
                                if(floorGrid.TryGetValue(cellId,out var fs))
                                    foreach(var floor in fs)if(uniqueFloors.Add(floor))floorCandidates.Add(floor);
                            }
                            bool changed;
                            try{sols=SubtractFloors(sols,floorCandidates,()=>pr.Report(n),out changed);}
                            catch(OperationCanceledException){throw;}
                            catch(Exception ex){throw new InvalidOperationException($"Не удалось исключить геометрию пола для элемента {cand.e.Id.Value}. Проверка отменена, прежние результаты сохранены.",ex);}
                            if(sols.Count==0)floorExcluded++;else if(changed)floorTrimmed++;
                        }
                        solCache[key]=sols;cacheRefs+=sols.Count;
                    }
                    else cacheHits++;
                    if(sols.Count==0)continue;
                    if(geometryFallback)
                    {
                        if(!OverlapXY(SolidsBox(sols),c.B)){ceilingFallbackBoundsRejected++;continue;}
                        ceilingFallbackBoundsMatches++;
                    }
                    List<Solid> scoped;
                    try{scoped=o.UseRoomFilter?ClipToRooms(sols,selectedRooms,()=>pr.Report(n)):sols;}
                    catch(OperationCanceledException){throw;}
                    catch(Exception ex){throw new InvalidOperationException($"Не удалось ограничить геометрию элемента {cand.e.Id.Value} помещениями. Проверка отменена, прежние результаты сохранены.",ex);}
                    if(scoped.Count==0){roomSkipped++;continue;}
                    bool anyPatchParts=false;
                    foreach(var patch in c.Patches)
                    {
                        pr.Report(n);
                        if(!OverlapXY(SolidsBox(scoped),patch.B))continue;
                        List<Solid> ceilingScoped;
                        try
                        {
                            ceilingScoped=ClipToCeilingFootprint(scoped,patch,()=>pr.Report(n),ex=>
                            {
                                ceilingFootprintClipFailures++;
                                if(string.IsNullOrEmpty(clipFailureType))clipFailureType=ex.GetType().Name;
                            });
                        }
                        catch(OperationCanceledException){throw;}
                        if(ceilingScoped.Count==0)continue;
                        anyPatchParts=true;
                        ceilingFootprintParts+=ceilingScoped.Count;
                        foreach(var s in ceilingScoped)
                        {
                            pr.Report(n);
                            var sb=SolidBox(s);
                            if(!OverlapXY(sb,c.B))continue;
                            double lo=sb.MinZ,hi=sb.MaxZ;
                            if(o.ShowBelow&&lo<patch.BottomZ-tol)
                            {
                                var belowParts=CeilingFootprintRules.IsBelowUnderside(hi,patch.BottomZ,tol)
                                    ? new List<Solid>{s}
                                    : ClipToZRange(s,lo-U.Mm(1),patch.BottomZ-tol,()=>pr.Report(n),onVerticalClipFailure);
                                foreach(var part in belowParts)
                                {
                                    var partBounds=SolidBox(part);
                                    AddPart(c,cand,patch,part,partBounds,"below",scoped);
                                    below++;
                                }
                            }

                            bool touchesUnderside=CeilingFootprintRules.TouchesUnderside(lo,hi,patch.BottomZ,tol);
                            var crossParts=new List<Solid>();
                            if(lo<=patch.TopZ+tol&&hi>=patch.BottomZ-tol)
                            {
                                // Test only the owning solid and the local vertical interval of this face.
                                var crossProbe=ClipToZRange(s,patch.BottomZ-tol,patch.TopZ+tol,()=>pr.Report(n),onVerticalClipFailure);
                                foreach(var probe in crossProbe)
                                {
                                    int intersectionFailures=0;
                                    crossParts.AddRange(IntersectCeilingSolids(probe,patch,()=>pr.Report(n),out intersectionFailures));
                                    ceilingIntersectionFailures+=intersectionFailures;
                                }
                            }
                            if(crossParts.Count==0&&touchesUnderside)
                                crossParts=ClipToZRange(s,patch.BottomZ-tol,patch.BottomZ+tol,()=>pr.Report(n),onVerticalClipFailure);
                            foreach(var part in crossParts)
                            {
                                var partBounds=SolidBox(part);
                                AddPart(c,cand,patch,part,partBounds,"cross",scoped);
                                cross++;
                            }

                            if(o.ShowAbove&&CeilingFootprintRules.IntersectsAboveClearance(lo,hi,patch.TopZ,mx,tol))
                            {
                                var aboveParts=ClipToZRange(s,patch.TopZ+tol,patch.TopZ+mx,()=>pr.Report(n),onVerticalClipFailure);
                                foreach(var part in aboveParts)
                                {
                                    var partBounds=SolidBox(part);
                                    AddPart(c,cand,patch,part,partBounds,"above",scoped);
                                    above++;
                                }
                            }
                        }
                    }
                    if(!anyPatchParts)ceilingScopeSkipped++;
                }
            }
            int nestedExcludedCount = excludedNestedGeometryCounts.Values.Sum();
            diagnostics?.Metric("nested_family_geometry_excluded", nestedExcludedCount);
            if (nestedExcludedCount > 0)
            {
                var nestedSummary = excludedNestedGeometryCounts.OrderBy(kv => kv.Key).Select(kv =>
                {
                    string name = kv.Key == (long)BuiltInCategory.OST_TelephoneDevices
                        ? "Телефонные устройства"
                        : CategoryCatalog.CeilingMep.FirstOrDefault(category => (long)category.Cat == kv.Key).Name;
                    return $"{(string.IsNullOrWhiteSpace(name) ? kv.Key.ToString(CultureInfo.InvariantCulture) : name)} — {kv.Value}";
                });
                log.Add("Геометрия вложенных семейств невыбранных категорий исключена: " + string.Join("; ", nestedSummary) + ".");
            }
            diagnostics?.Metric("geometry_ms", geometryTimer.ElapsedMilliseconds);
            diagnostics?.Metric("geometry_managed_bytes", GC.GetTotalMemory(false));
            diagnostics?.Metric("solid_cache_hits", cacheHits);
            diagnostics?.Metric("solid_cache_misses", cacheMisses);
            diagnostics?.Metric("solid_cache_refs", cacheRefs);
            diagnostics?.Metric("cached_elements", solCache.Count);
            diagnostics?.Metric("missing_solid_candidates", noBody);
            diagnostics?.Metric("floor_excluded",floorExcluded);
            diagnostics?.Metric("floor_trimmed",floorTrimmed);
            diagnostics?.Metric("room_skipped",roomSkipped);
            diagnostics?.Metric("ceiling_scope_skipped",ceilingScopeSkipped);
            diagnostics?.Metric("ceiling_broadphase_candidates",ceilingBroadPhaseCandidates);
            diagnostics?.Metric("ceiling_fallback_targets",ceilingFallbackTargets);
            diagnostics?.Metric("ceiling_fallback_candidates",ceilingFallbackCandidates);
            diagnostics?.Metric("ceiling_fallback_bounds_matches",ceilingFallbackBoundsMatches);
            diagnostics?.Metric("ceiling_fallback_bounds_rejected",ceilingFallbackBoundsRejected);
            diagnostics?.Metric("ceiling_fallback_limit_skipped",ceilingFallbackLimitSkipped);
            diagnostics?.Metric("ceiling_footprint_parts",ceilingFootprintParts);
            diagnostics?.Metric("ceiling_intersection_failures",ceilingIntersectionFailures);
            diagnostics?.Metric("ceiling_vertical_clip_failures",ceilingVerticalClipFailures);
            diagnostics?.Metric("ceiling_footprint_clip_failures",ceilingFootprintClipFailures);
            log.Add($"Отбор по габаритам потолков: обычных кандидатов — {ceilingBroadPhaseCandidates}; резервная геометрическая проверка для потолков — {ceilingFallbackTargets}, просмотрено элементов — {ceilingFallbackCandidates}, геометрически пересекают габариты — {ceilingFallbackBoundsMatches}, не пересекают — {ceilingFallbackBoundsRejected}; пропущено из-за лимита кандидатов — {ceilingFallbackLimitSkipped}; частей после фактического контура — {ceilingFootprintParts}.");
            if(o.ExcludeFloorGeometry)log.Add($"Пол АР: полностью исключено {floorExcluded}, частично обрезано {floorTrimmed} элементов.");
            if(o.UseRoomFilter)log.Add($"Вне выбранных помещений пропущено сопоставлений: {roomSkipped}.");
            log.Add($"За фактической проекцией нижней поверхности потолка пропущено сопоставлений: {ceilingScopeSkipped}.");
            if(ceilingIntersectionFailures>0)log.Add($"Не удалось точно проверить пересечение с телом потолка: {ceilingIntersectionFailures}; такие элементы не классифицированы как пересекающие потолок.");
            if(ceilingVerticalClipFailures>0||ceilingFootprintClipFailures>0)
                log.Add($"Геометрические операции не удались для отдельных участков: вертикальная обрезка — {ceilingVerticalClipFailures}, контур потолка — {ceilingFootprintClipFailures} (тип первой ошибки: {clipFailureType}). Эти участки пропущены, проверка продолжена.");
            log.Add($"Геометрическая проверка: {geometryTimer.ElapsedMilliseconds} мс; кэш тел: {solCache.Count} элементов.");
            void AddPart(AbCeil cz, (Element e, AbSource src, Transform tr, Box hb, XYZ axis, string kind, (int source, int instance) slot) cand,
                         AbCeilingPatch patch, Solid s, Box sb, string rel, List<Solid> measurementSolids)
            {
                cz.Parts.Add(new AbPart
                {
                    Src = cand.src, Id = cand.e.Id, Category = cand.e.Category?.Name ?? "", Solid = s,
                    MeasurementSolids = measurementSolids, Axis = cand.axis,
                    MinZ = sb.MinZ, MaxZ = sb.MaxZ, CeilingBottomZ=patch.BottomZ, CeilingTopZ=patch.TopZ,
                    Rel = rel, ByCeiling = cz,
                    Point = new XYZ((sb.MinX + sb.MaxX) / 2, (sb.MinY + sb.MaxY) / 2, sb.MinZ)
                });
                if (rel != "above") cz.Models.Add(cand.kind);
            }
            log.Add($"Участки: под нижней поверхностью — {below}, над потолком в пределах зазора — {above}, физически пересекают потолок — {cross}." +
                    (noBody > 0 ? $" Без объёма (не проверено): {noBody}." : ""));
            log.Add($"Потолков с элементами: {res.Count(z => z.Hit)} из {res.Count}.");
            return res;
        }

        static Box Union(Box a, Box b)
        {
            return new Box
            {
                MinX = Math.Min(a.MinX, b.MinX), MinY = Math.Min(a.MinY, b.MinY), MinZ = Math.Min(a.MinZ, b.MinZ),
                MaxX = Math.Max(a.MaxX, b.MaxX), MaxY = Math.Max(a.MaxY, b.MaxY), MaxZ = Math.Max(a.MaxZ, b.MaxZ)
            };
        }

        // ============================================================ марки

        /// <summary>
        /// Марки — как в блоке «Занижение высот»: группа участков рядом подписывается вместе,
        /// одинаковые марки ближе DedupeMm убираются, отметка — от уровня или от перекрытия АР.
        /// </summary>
        public static List<AbLabel> MakeLabels(Document doc, List<AbCeil> ceils, AbOptions o, List<string> log, List<AbSource> sources, IProgressSink progress)
        {
            var res = new List<AbLabel>();
            var ru = CultureInfo.GetCultureInfo("ru-RU");
            var levels = Levels(doc, o);
            var floors = o.HeightFrom > 0 || o.LabelArFloorHeight ? CollectFloors(o, sources, log, progress) : new List<AbFloor>();
            var krSlabs = o.LabelKrSlabHeight ? CollectStructuralSlabs(o, sources, log, progress) : new List<AbFloor>();
            int fromFloor = 0, fromLevel = 0, noBase = 0;
            int nearestFloorSampleCount = 0, nearestFloorHits = 0, nearestFloorMisses = 0;
            var arFloorMeasurements = new Dictionary<AbPart, ArFloorMeasurement>();
            var krSlabBottoms = new Dictionary<AbPart, double?>();

            ArFloorMeasurement ArFloor(AbPart p)
            {
                if (!arFloorMeasurements.TryGetValue(p, out var value))
                {
                    if (floors.Count > 0)
                    {
                        if (o.UseNearestArFloor)
                        {
                            value = FindNearestFloorUnderElement(floors, p.MeasurementSolids, p.Solid, p.Point, p.MinZ, out int samples);
                            nearestFloorSampleCount += samples;
                        }
                        else
                        {
                            double? floorTop = FloorTopBelow(floors, p.Point.X, p.Point.Y, p.MinZ);
                            if (floorTop.HasValue)
                                value = new ArFloorMeasurement { ElementBottomZ = p.MinZ, FloorTopZ = floorTop.Value };
                        }
                    }
                    arFloorMeasurements[p] = value;
                    if (o.UseNearestArFloor)
                    {
                        if (value != null) nearestFloorHits++;
                        else nearestFloorMisses++;
                    }
                }
                return value;
            }
            double? KrSlabBottom(AbPart p)
            {
                if (!krSlabBottoms.TryGetValue(p, out var value))
                {
                    value = krSlabs.Count > 0 ? FloorBottomAbove(krSlabs, p.Point.X, p.Point.Y, p.MinZ) : (double?)null;
                    krSlabBottoms[p] = value;
                }
                return value;
            }
            string H(AbPart p)
            {
                double? height = null;
                if (o.HeightFrom > 0 && floors.Count > 0)
                {
                    var floor = ArFloor(p);
                    if (floor != null)
                        height = CeilingLabelRules.HeightAboveBase(floor.FloorTopZ, floor.ElementBottomZ, U.Mm(1));
                }
                if (height.HasValue)
                {
                    fromFloor++;
                    return (U.ToMm(height.Value) / 1000.0).ToString("0.000", ru);
                }
                if (o.HeightFrom == 2) { noBase++; return "?"; }

                double? levelZ = levels.Where(l => l.z <= p.MinZ + U.Mm(1)).Select(l => (double?)l.z).LastOrDefault();
                if (levelZ.HasValue)
                {
                    height = CeilingLabelRules.HeightAboveBase(levelZ.Value, p.MinZ, U.Mm(1));
                    if (height.HasValue)
                    {
                        fromLevel++;
                        return (U.ToMm(height.Value) / 1000.0).ToString("0.000", ru);
                    }
                }
                noBase++;
                return "?";
            }
            string Suffix(AbPart p)
            {
                var values = new List<string>();
                if (o.LabelCeilingGap && p.ByCeiling != null)
                {
                    var gap = CeilingLabelRules.SignedCeilingGap(p.CeilingTopZ, p.MinZ);
                    if (gap.HasValue)
                    {
                        double mm = U.ToMm(gap.Value);
                        values.Add(mm >= -0.5
                            ? $"зазор над потолком: {Math.Max(0, mm):0} мм"
                            : $"ниже верхней грани потолка на {Math.Abs(mm):0} мм");
                    }
                }
                if (o.LabelArFloorHeight)
                {
                    var floor = ArFloor(p);
                    var height = floor != null
                        ? CeilingLabelRules.HeightAboveBase(floor.FloorTopZ, floor.ElementBottomZ, U.Mm(1))
                        : (double?)null;
                    if (height.HasValue) values.Add($"от пола АР: {(U.ToMm(height.Value) / 1000.0).ToString("0.000", ru)} м");
                }
                if (o.LabelKrSlabHeight)
                {
                    var slabBottom = KrSlabBottom(p);
                    var height = slabBottom.HasValue ? CeilingLabelRules.HeightAboveBase(p.MinZ, slabBottom.Value, U.Mm(1)) : (double?)null;
                    if (height.HasValue) values.Add($"до низа плиты КР: {(U.ToMm(height.Value) / 1000.0).ToString("0.000", ru)} м");
                }
                if (p.Rel == "cross") values.Add("проходит сквозь потолок");
                return CeilingLabelRules.AppendMetrics("", values);
            }
            string Fill(string models, AbPart p) => (o.LabelMask ?? "{models} — {h} м")
                .Replace("{models}", models).Replace("{h}", H(p))
                .Replace("{cat}", p.Category).Replace("{id}", p.Id.Value.ToString(CultureInfo.InvariantCulture))
                + Suffix(p);
            var pending = new List<AbLabel>();
            foreach (var c in ceils.Where(c => c.Hit))
            {
                var clusters = Cluster(c.Parts, U.Mm(o.ClusterMm));
                foreach (var cl in clusters)
                {
                    if (o.LabelMode == 1)
                        foreach (var g in cl.GroupBy(p => p.Src.Group.Length > 0 ? p.Src.Group : p.Src.Name)
                                                  .OrderBy(g => g.Key, NaturalComparer.Instance))
                        {
                            var low = g.OrderBy(p => p.MinZ).First();
                            pending.Add(Lbl(g.Key, low, Fill(g.Key, low)));
                        }
                    else if (o.LabelMode == 2)
                        foreach (var g in cl.GroupBy(p => (p.Src, p.Id)).Select(g => g.OrderBy(p => p.MinZ).First()))
                        {
                            string m = g.Src.Group.Length > 0 ? g.Src.Group : g.Src.Name;
                            pending.Add(Lbl(m, g, Fill(m, g)));
                        }
                    else
                    {
                        var low = cl.OrderBy(p => p.MinZ).First();
                        var models = cl.Select(p => p.Src.Group.Length > 0 ? p.Src.Group : p.Src.Name)
                                       .Distinct().OrderBy(m => m, NaturalComparer.Instance);
                        string ms = string.Join(", ", models);
                        pending.Add(Lbl(ms, low, Fill(ms, low)));
                    }
                }
            }
            AbLabel Lbl(string models, AbPart p, string text) => new AbLabel
            {
                Text = text, End = p.Point, MinZ = p.MinZ, Kind = p.Rel,
                Key = models + "#" + p.Id.Value.ToString(CultureInfo.InvariantCulture),
                Value = p.Rel == "above" ? U.ToMm(p.MinZ - p.CeilingTopZ) : 0
            };
            var chosen = new List<AbLabel>();
            foreach (var g in pending.GroupBy(x => x.Key))
            {
                var pick = g.Where(x => x.Kind != "above").OrderBy(x => x.MinZ).FirstOrDefault()
                           ?? g.OrderBy(x => x.Value).First();
                chosen.Add(pick);
            }
            double dd = U.Mm(Math.Max(0, o.DedupeMm));
            var result = new List<AbLabel>();
            foreach (var it in chosen.OrderBy(x => x.MinZ))
            {
                if (dd > 0 && result.Any(c => c.Text == it.Text &&
                        new XYZ(c.End.X - it.End.X, c.End.Y - it.End.Y, 0).GetLength() < dd)) continue;
                result.Add(it);
            }
            if (o.HeightFrom > 0)
                log.Add($"Отметки: от перекрытий АР — {fromFloor}" +
                        (fromLevel > 0 ? $", от уровней (перекрытия под элементом нет) — {fromLevel}" : "") +
                        (noBase > 0 ? $", не определено («?») — {noBase}" : "") + ".");
            if (o.UseNearestArFloor)
                log.Add($"Экспериментальный поиск ближайшего пола АР по нижней геометрии: совпадений — {nearestFloorHits}; без пола под геометрией — {nearestFloorMisses}; проверено точек — {nearestFloorSampleCount}.");
            log.Add($"Марок: {result.Count}" + (pending.Count > result.Count ? $" (повторов убрано {pending.Count - result.Count})." : "."));
            return result;
        }

        /// <summary>Уровни (в координатах основной модели) — для отметки низа элемента.</summary>
        public static List<(double z, string name)> Levels(Document doc, AbOptions o)
        {
            // уровни берём из основной модели: потолки — в потолке связи, отметки нужны в координатах основной модели
            return new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>()
                .Select(l => (l.ProjectElevation, l.Name)).OrderBy(x => x.Item1).ToList();
        }

        /// <summary>Группы участков: ближе distance друг к другу (в плане) — в одной группе; distance ≤ 0 — одна группа.</summary>
        static List<List<AbPart>> Cluster(List<AbPart> parts, double distance)
        {
            return SpatialClusters.Group(parts, p => p.Point, distance);
        }

        // ============================================================ отображение

        public static int Draw(Document doc, ViewPlan view, List<AbCeil> ceils, List<AbLabel> labels, AbOptions o,
                               List<AbSource> sources, List<string> log)
        {
            double z0 = view.GenLevel?.ProjectElevation ?? 0;
            var created = new List<ElementId>();
            int regions = 0, vertices = 0;

            using (var t = new Transaction(doc, "Потолки и запотолочное пространство"))
            {
                t.Start();
                var cleaner = FailureCleaner.Attach(t);
                double minEdge = doc.Application.ShortCurveTolerance * 2;
                _simplifyTol = o.LightGraphics ? U.Mm(0.5) * Math.Max(1, view.Scale) : 0;
                ElementId invisible = o.LightGraphics ? InvisibleLineStyle(doc) : null;

                void Make(ElementId type, IList<CurveLoop> loops)
                {
                    try
                    {
                        var fr = FilledRegion.Create(doc, type, view.Id, loops);
                        created.Add(fr.Id);
                        regions++;
                        vertices += loops.Sum(l => l.Count());
                        if (invisible != null)
                            try { if (FilledRegion.IsValidLineStyleIdForFilledRegion(doc, invisible)) fr.SetLineStyleId(invisible); } catch { }
                    }
                    catch { }
                }

                var keep = o.DeleteOld && !o.UseRoomFilter ? DeleteOld(doc, view, o.Area) : StoredIds(doc, view);
                var patterns = HighlightService.Patterns(doc);
                ElementId solid = patterns.FirstOrDefault(p => p.Solid)?.Id ?? ElementId.InvalidElementId;
                ElementId ceilPat = patterns.FirstOrDefault(p => !p.Solid && p.Name == o.CeilPattern)?.Id ?? solid;
                ElementId ceilType = RegionType(doc, Prefix + "Потолок", ceilPat, new Color(o.CeilR, o.CeilG, o.CeilB));
                ElementId aboveType = RegionType(doc, Prefix + "Над потолком", solid, new Color(220, 0, 0));
                ElementId crossType = RegionType(doc, Prefix + "Сквозь потолок", solid, new Color(160, 0, 200));
                var srcTypes = new Dictionary<AbSource, ElementId>();
                if (o.PaintElements)
                    foreach (var s in sources.Where(s => s.Use))
                        srcTypes[s] = RegionType(doc, Prefix + (s.Group.Length > 0 ? s.Group : s.Name) + (o.HatchElements ? "_штрих_" + o.CeilPattern : ""), o.HatchElements ? ceilPat : solid, new Color(s.R, s.G, s.B));
                ElementId textBelow = o.TextTypeId, textAbove = o.TextTypeId;
                if (o.TextTypeId != ElementId.InvalidElementId)
                {
                    textBelow = ColoredTextType(doc, o.TextTypeId, TextTypeName(doc, o.TextTypeId, "Под потолком"), new Color(220, 0, 0), Prefix + "Текст_под");
                    textAbove = ColoredTextType(doc, o.TextTypeId, TextTypeName(doc, o.TextTypeId, "Над потолком"), new Color(0, 90, 220), Prefix + "Текст_над");
                }

                foreach (var c in ceils.Where(c => c.Hit))
                {
                    if (o.PaintCeiling && !o.UseRoomFilter)
                        foreach (var s in c.Solids)
                            foreach (var loops in Footprint(s, z0, minEdge))
                                Make(ceilType, loops);
                    if (o.PaintElements)
                        foreach (var bySrc in c.Parts.GroupBy(p => (p.Src, p.Rel)))
                        {
                            var type = bySrc.Key.Rel == "above" ? aboveType
                                     : bySrc.Key.Rel == "cross" ? crossType
                                     : srcTypes.TryGetValue(bySrc.Key.Src, out var st) ? st : aboveType;
                            foreach (var p in bySrc)
                                foreach (var loops in PartFootprint(p, z0, minEdge))
                                    Make(type, loops);
                        }
                }

                // ---- подписи: фактические габариты TextNote + поиск без пересечения текста и с минимизацией пересечений выносок
                double textMm = 2.5;
                try { textMm = U.ToMm((doc.GetElement(o.TextTypeId) as TextNoteType)?.get_Parameter(BuiltInParameter.TEXT_SIZE)?.AsDouble() ?? U.Mm(2.5)); } catch { }
                double sc = Math.Max(1, view.Scale);
                double hTxt = U.Mm(textMm * 1.45) * sc, charW = U.Mm(textMm * 0.62) * sc, pad = U.Mm(0.8) * sc;
                var measurements = new List<(AbLabel Label, ElementId TypeId, ElementId TempId, double Width, double Height)>();
                var temporaryIds = new List<ElementId>();
                int labelsMade = 0, stillOverlap = 0, leaderCrossings = 0, leaderThroughText = 0, actualTextOverlaps = 0;

                // Measure the real Revit text bounds first. A character-count estimate is unreliable
                // for Cyrillic, punctuation, multi-line suffixes and different text-note types.
                if (o.TextTypeId != ElementId.InvalidElementId)
                {
                    foreach (var it in labels)
                    {
                        var tt = it.Kind == "above" ? textAbove : textBelow;
                        var lines = (it.Text ?? "").Split('\n');
                        double fallbackWidth = Math.Max(charW, lines.Select(line => line.Length).DefaultIfEmpty(1).Max() * charW);
                        double fallbackHeight = Math.Max(hTxt, lines.Length * hTxt);
                        ElementId tempId = ElementId.InvalidElementId;
                        try
                        {
                            var temp = TextNote.Create(doc, view.Id, new XYZ(it.End.X, it.End.Y, z0), it.Text,
                                new TextNoteOptions(tt) { HorizontalAlignment = HorizontalTextAlignment.Left });
                            tempId = temp.Id;
                            temporaryIds.Add(temp.Id);
                        }
                        catch { }
                        measurements.Add((it, tt, tempId, fallbackWidth, fallbackHeight));
                    }

                    if (temporaryIds.Count > 0)
                    {
                        doc.Regenerate();
                        for (int i = 0; i < measurements.Count; i++)
                        {
                            var item = measurements[i];
                            var temp = item.TempId != ElementId.InvalidElementId ? doc.GetElement(item.TempId) as TextNote : null;
                            var bb = temp?.get_BoundingBox(view);
                            if (bb != null)
                            {
                                double width = Math.Max(U.Mm(0.1), bb.Max.X - bb.Min.X);
                                double height = Math.Max(U.Mm(0.1), bb.Max.Y - bb.Min.Y);
                                measurements[i] = (item.Label, item.TypeId, item.TempId, width, height);
                            }
                        }
                        doc.Delete(temporaryIds);
                        doc.Regenerate();
                    }
                }

                var placed = new List<(double x0, double y0, double x1, double y1)>();
                var placedText = new List<(double x0, double y0, double x1, double y1)>();
                var existingTextRects = new List<(double x0, double y0, double x1, double y1)>();
                foreach (var note in new FilteredElementCollector(doc, view.Id).OfClass(typeof(TextNote)).Cast<TextNote>())
                {
                    var bb = note.get_BoundingBox(view);
                    if (bb == null) continue;
                    var bounds = Box.FromBoundingBox(bb, Transform.Identity);
                    var rect = (bounds.MinX - pad, bounds.MinY - pad, bounds.MaxX + pad, bounds.MaxY + pad);
                    placed.Add(rect);
                    placedText.Add(rect);
                    existingTextRects.Add(rect);
                }
                // Do not place a text block over another label's element anchor.
                foreach (var it in labels)
                    placed.Add((it.End.X - pad, it.End.Y - pad, it.End.X + pad, it.End.Y + pad));

                var directions = Enumerable.Range(0, 16)
                    .Select(i => (x: Math.Cos(i * Math.PI / 8.0), y: Math.Sin(i * Math.PI / 8.0))).ToArray();
                var placedLeaders = new List<(double x0, double y0, double x1, double y1)>();
                var finalTextNotes = new List<ElementId>();

                if (o.TextTypeId != ElementId.InvalidElementId)
                    foreach (var item in measurements.OrderByDescending(x => x.Width).ThenBy(x => x.Label.MinZ))
                    {
                        var it = item.Label;
                        XYZ end = new XYZ(it.End.X, it.End.Y, z0);
                        double width = Math.Max(U.Mm(0.1), item.Width);
                        double height = Math.Max(U.Mm(0.1), item.Height);
                        double gap = Math.Max(U.Mm(3) * sc, pad * 2);
                        double step = Math.Max(U.Mm(10) * sc, height * 1.15);
                        int rings = o.SpreadLabels ? 24 : 1;
                        double bestScore = double.PositiveInfinity, bestOverlap = double.PositiveInfinity;
                        int bestTextHits = int.MaxValue, bestCrossings = int.MaxValue;
                        XYZ bestPos = null, bestLeaderStart = null;
                        bool bestLeft = true;
                        (double x0, double y0, double x1, double y1) bestRect = default;
                        bool clearInRing = false;

                        for (int ring = 1; ring <= rings && !clearInRing; ring++)
                        {
                            clearInRing = false;
                            foreach (var dir in directions)
                            {
                                double distance = gap + step * ring;
                                XYZ anchor = end + new XYZ(dir.x * distance, dir.y * distance, 0);
                                bool leftAligned = dir.x >= 0;
                                double x0 = leftAligned ? anchor.X + gap : anchor.X - gap - width;
                                double x1 = x0 + width;
                                double y0 = anchor.Y - height / 2.0;
                                double y1 = anchor.Y + height / 2.0;
                                var rect = (x0 - pad, y0 - pad, x1 + pad, y1 + pad);
                                double overlap = placed.Sum(q => LabelCollisionRules.OverlapArea(rect, q));
                                double leaderX = leftAligned ? x0 : x1;
                                double leaderY = Math.Max(y0, Math.Min(y1, end.Y));
                                int textHits = placedText.Count(q => LabelCollisionRules.SegmentIntersectsRectangle(
                                    end.X, end.Y, leaderX, leaderY, q.x0, q.y0, q.x1, q.y1));
                                int crossings = placedLeaders.Count(q => LabelCollisionRules.SegmentsProperlyIntersect(
                                    end.X, end.Y, leaderX, leaderY, q.x0, q.y0, q.x1, q.y1));
                                double leaderLength = Math.Sqrt((leaderX - end.X) * (leaderX - end.X) +
                                                                (leaderY - end.Y) * (leaderY - end.Y));
                                double score = overlap * 1e9 + textHits * 1e7 + crossings * 1e6 + leaderLength;
                                if (score < bestScore)
                                {
                                    bestScore = score;
                                    bestOverlap = overlap;
                                    bestTextHits = textHits;
                                    bestCrossings = crossings;
                                    bestLeft = leftAligned;
                                    bestPos = new XYZ(leftAligned ? x0 : x1, y1, z0);
                                    bestLeaderStart = new XYZ(leaderX, leaderY, z0);
                                    bestRect = rect;
                                }
                                if (overlap <= 1e-10 && textHits == 0 && crossings == 0) clearInRing = true;
                            }
                        }

                        if (bestPos == null) continue;
                        try
                        {
                            var tn = TextNote.Create(doc, view.Id, bestPos, it.Text, new TextNoteOptions(item.TypeId)
                            {
                                HorizontalAlignment = bestLeft ? HorizontalTextAlignment.Left : HorizontalTextAlignment.Right
                            });
                            created.Add(tn.Id);
                            finalTextNotes.Add(tn.Id);
                            labelsMade++;
                            try
                            {
                                var leader = tn.AddLeader(bestLeft ? TextNoteLeaderTypes.TNLT_STRAIGHT_L : TextNoteLeaderTypes.TNLT_STRAIGHT_R);
                                leader.End = end;
                            }
                            catch { }
                            placed.Add(bestRect);
                            placedText.Add(bestRect);
                            placedLeaders.Add((end.X, end.Y, bestLeaderStart.X, bestLeaderStart.Y));
                            if (bestOverlap > 1e-10) stillOverlap++;
                            leaderThroughText += bestTextHits;
                            leaderCrossings += bestCrossings;
                        }
                        catch { }
                    }

                if (finalTextNotes.Count > 0)
                {
                    doc.Regenerate();
                    var actualPlaced = new List<(double x0, double y0, double x1, double y1)>(existingTextRects);
                    foreach (var id in finalTextNotes)
                    {
                        var note = doc.GetElement(id) as TextNote;
                        var bb = note?.get_BoundingBox(view);
                        if (bb == null) continue;
                        var bounds = Box.FromBoundingBox(bb, Transform.Identity);
                        var rect = (bounds.MinX - pad, bounds.MinY - pad, bounds.MaxX + pad, bounds.MaxY + pad);
                        if (actualPlaced.Any(q => LabelCollisionRules.OverlapArea(rect, q) > 1e-10)) actualTextOverlaps++;
                        actualPlaced.Add(rect);
                    }
                }

                Save(view, keep.Concat(created).ToList());
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("Оформление не зафиксировано.");
                _simplifyTol = 0;
                log.Add($"Графика: областей {regions}, вершин контуров {vertices}" + (o.LightGraphics ? " (облегчённый режим)." : "."));
                log.Add($"На плане: подписей {labelsMade}" +
                        (stillOverlap > 0 ? $", текстовых блоков с неизбежным наложением — {stillOverlap}" : "") +
                        (leaderThroughText > 0 ? $", выносных линий через текст — {leaderThroughText}" : "") +
                        (leaderCrossings > 0 ? $", пересечений выносок — {leaderCrossings}" : "") +
                        (actualTextOverlaps > 0 ? $", фактических пересечений габаритов текста после регенерации — {actualTextOverlaps}" : "") +
                        (cleaner.Deleted > 0 ? $". Revit отклонил и плагин убрал областей: {cleaner.Deleted}" : "") + ".");
                return created.Count;
            }
        }

        // ============================================================ контуры в плане

        static List<IList<CurveLoop>> PartFootprint(AbPart part, double z, double minEdge)
        {
            if (part.Axis != null)
            {
                var u = new XYZ(part.Axis.X, part.Axis.Y, 0);
                if (u.GetLength() > 0.3)
                {
                    u = u.Normalize();
                    var v = new XYZ(-u.Y, u.X, 0);
                    double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
                    try
                    {
                        foreach (Edge e in part.Solid.Edges)
                            foreach (XYZ p in e.Tessellate())
                            {
                                double a = p.X * u.X + p.Y * u.Y, b = p.X * v.X + p.Y * v.Y;
                                a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); b0 = Math.Min(b0, b); b1 = Math.Max(b1, b);
                            }
                    }
                    catch { a0 = double.MaxValue; }
                    if (a0 < a1 && a1 - a0 > minEdge && b1 - b0 > minEdge)
                    {
                        XYZ P(double a, double b) => new XYZ(u.X * a + v.X * b, u.Y * a + v.Y * b, z);
                        try
                        {
                            var loop = new CurveLoop();
                            var pts = new[] { P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1) };
                            for (int i = 0; i < 4; i++) loop.Append(Line.CreateBound(pts[i], pts[(i + 1) % 4]));
                            var loops = new List<CurveLoop> { loop };
                            if (BoundaryValidation.IsValidHorizontalBoundary(loops)) return new List<IList<CurveLoop>> { loops };
                        }
                        catch { }
                    }
                }
            }
            return Footprint(part.Solid, z, minEdge);
        }

        static List<IList<CurveLoop>> Footprint(Solid s, double z, double minEdge)
        {
            var res = new List<IList<CurveLoop>>();
            var pts = new List<XYZ>();
            try
            {
                foreach (Edge e in s.Edges)
                    foreach (XYZ p in e.Tessellate()) pts.Add(new XYZ(p.X, p.Y, z));
            }
            catch { }
            if (pts.Count < 3) return res;
            var hull = ConvexHull(pts);
            var clean = new List<XYZ>();
            foreach (var p in hull)
                if (clean.Count == 0 || clean[clean.Count - 1].DistanceTo(p) > minEdge) clean.Add(p);
            while (clean.Count > 2 && clean[0].DistanceTo(clean[clean.Count - 1]) <= minEdge) clean.RemoveAt(clean.Count - 1);
            if (_simplifyTol > 0) clean = Simplify(clean, _simplifyTol, 24);
            if (clean.Count < 3 || PolyArea(clean) < minEdge * minEdge * 4) return res;
            try
            {
                var loop = new CurveLoop();
                for (int i = 0; i < clean.Count; i++) loop.Append(Line.CreateBound(clean[i], clean[(i + 1) % clean.Count]));
                var loops = new List<CurveLoop> { loop };
                if (BoundaryValidation.IsValidHorizontalBoundary(loops)) res.Add(loops);
            }
            catch { }
            return res;
        }

        [ThreadStatic] static double _simplifyTol;

        static List<XYZ> Simplify(List<XYZ> poly, double tol, int maxVertices)
        {
            var p = poly.ToList();
            while (p.Count > 3)
            {
                int best = -1; double bestDev = double.MaxValue;
                for (int i = 0; i < p.Count; i++)
                {
                    XYZ a = p[(i - 1 + p.Count) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                    double len = Math.Sqrt((c.X - a.X) * (c.X - a.X) + (c.Y - a.Y) * (c.Y - a.Y));
                    double dev = len < 1e-9 ? 0 : Math.Abs((c.X - a.X) * (a.Y - b.Y) - (a.X - b.X) * (c.Y - a.Y)) / len;
                    if (dev < bestDev) { bestDev = dev; best = i; }
                }
                if (bestDev >= tol && p.Count <= maxVertices) break;
                p.RemoveAt(best);
            }
            return p;
        }

        static List<XYZ> ConvexHull(List<XYZ> pts)
        {
            var p = pts.OrderBy(a => a.X).ThenBy(a => a.Y).ToList();
            double Cross(XYZ o, XYZ a, XYZ b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
            var lower = new List<XYZ>();
            foreach (var q in p)
            {
                while (lower.Count >= 2 && Cross(lower[lower.Count - 2], lower[lower.Count - 1], q) <= 1e-12) lower.RemoveAt(lower.Count - 1);
                lower.Add(q);
            }
            var upper = new List<XYZ>();
            for (int i = p.Count - 1; i >= 0; i--)
            {
                var q = p[i];
                while (upper.Count >= 2 && Cross(upper[upper.Count - 2], upper[upper.Count - 1], q) <= 1e-12) upper.RemoveAt(upper.Count - 1);
                upper.Add(q);
            }
            lower.RemoveAt(lower.Count - 1);
            upper.RemoveAt(upper.Count - 1);
            lower.AddRange(upper);
            return lower;
        }

        static double PolyArea(List<XYZ> poly)
        {
            double a = 0;
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i]; var q = poly[(i + 1) % poly.Count];
                a += p.X * q.Y - q.X * p.Y;
            }
            return Math.Abs(a) / 2;
        }

        static ElementId InvisibleLineStyle(Document doc)
        {
            try
            {
                var c = Category.GetCategory(doc, BuiltInCategory.OST_InvisibleLines);
                return c?.GetGraphicsStyle(GraphicsStyleType.Projection)?.Id;
            }
            catch { return null; }
        }

        // ============================================================ перекрытия АР для отметок

        sealed class AbFloor { public List<Solid> Solids; public Box B; }
        sealed class AbRoomMask { public Solid Solid; public Box B; }
        static bool OverlapXYZ(Box a,Box b)=>OverlapXY(a,b)&&a.MinZ<=b.MaxZ&&a.MaxZ>=b.MinZ;
        static bool HasVolume(Solid s)=>s!=null&&s.Faces.Size>0&&s.Volume>1e-9;

        static List<AbFloor> CollectFloors(AbOptions o,List<AbSource> sources,List<string> log,IProgressSink pr)
        {
            var result=new List<AbFloor>();int missing=0;
            var src=sources.FirstOrDefault(s=>!s.IsHost&&s.Key==o.FloorLink);
            if(src?.Doc==null||o.FloorCategoryId==0||o.FloorCategoryId==ElementId.InvalidElementId.Value)
                throw new InvalidOperationException("Модель или категория пола АР недоступна.");
            string ws=(o.FloorWorkset??"").Trim();
            // Document-scoped, not view-scoped: floors hidden in the active plan or outside its view range still count.
            foreach(var tr in src.Transforms)
                foreach(Element e in new FilteredElementCollector(src.Doc).OfCategoryId(new ElementId(o.FloorCategoryId)).WhereElementIsNotElementType())
                {
                    pr.Report(0);
                    if(Excluded(e)||ws.Length>0&&!string.Equals((WorksetName(e)??"").Trim(),ws,StringComparison.OrdinalIgnoreCase))continue;
                    var solids=Solids(e,tr,()=>pr.Report(0),o.ExcludeFloorGeometry,includeNonVisibleObjects:true);
                    if(solids.Count==0){missing++;continue;}
                    var box=SolidBox(solids[0]);
                    foreach(var solid in solids.Skip(1))box=Union(box,SolidBox(solid));
                    result.Add(new AbFloor{Solids=solids,B=box});
                }
            log.Add($"Пол АР: элементов с объёмом {result.Count}; без объёма {missing}. Геометрия получена из выбранной модели без фильтра видимости текущего плана.");
            return result;
        }
        static List<AbFloor> CollectStructuralSlabs(AbOptions o,List<AbSource> sources,List<string> log,IProgressSink pr)
        {
            var result=new List<AbFloor>();int missing=0;
            var src=sources.FirstOrDefault(s=>!s.IsHost&&s.Key==o.KrLink);
            if(src?.Doc==null||o.KrCategoryId==0||o.KrCategoryId==ElementId.InvalidElementId.Value)
                throw new InvalidOperationException("Модель или категория плит КР недоступна.");
            string ws=(o.KrWorkset??"").Trim();
            foreach(var tr in src.Transforms)
                foreach(Element e in new FilteredElementCollector(src.Doc).OfCategoryId(new ElementId(o.KrCategoryId)).WhereElementIsNotElementType())
                {
                    pr.Report(0);
                    if(Excluded(e)||ws.Length>0&&!string.Equals((WorksetName(e)??"").Trim(),ws,StringComparison.OrdinalIgnoreCase))continue;
                    var solids=Solids(e,tr,()=>pr.Report(0));
                    if(solids.Count==0){missing++;continue;}
                    var box=SolidBox(solids[0]);
                    foreach(var solid in solids.Skip(1))box=Union(box,SolidBox(solid));
                    result.Add(new AbFloor{Solids=solids,B=box});
                }
            log.Add($"Плиты КР: элементов с объёмной геометрией {result.Count}; без объёма {missing}.");
            return result;
        }

        static List<Solid> Pieces(Solid solid)
        {
            if(!HasVolume(solid))return new List<Solid>();
            var pieces=SolidUtils.SplitVolumes(solid).Where(HasVolume).ToList();
            if(pieces.Count==0)throw new InvalidOperationException("Не удалось разделить объём.");
            return pieces;
        }
        static List<Solid> SubtractFloors(List<Solid> source,IEnumerable<AbFloor> floors,Action checkpoint,out bool changed)
        {
            changed=false;var current=source;
            foreach(var floor in floors)
                foreach(var mask in floor.Solids)
                {
                    checkpoint();var next=new List<Solid>();var mb=SolidBox(mask);
                    foreach(var body in current)
                    {
                        checkpoint();
                        if(!OverlapXYZ(SolidBox(body),mb)){next.Add(body);continue;}
                        var difference=BooleanOperationsUtils.ExecuteBooleanOperation(body,mask,BooleanOperationsType.Difference);
                        if(!HasVolume(difference)){changed=true;continue;}
                        if(difference.Volume<body.Volume-1e-9){changed=true;next.AddRange(Pieces(difference));}
                        else next.Add(body);
                    }
                    current=next;
                    if(current.Count==0)return current;
                }
            return current;
        }

        static IEnumerable<Room> PlacedRooms(Document doc)=>
            new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType()
                .OfType<Room>().Where(r=>r.Location!=null&&r.Area>1e-9);
        static string RoomName(Room room)=>global::PBCord.RoomNameGroups.Normalize(room.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString());
        internal static List<(string name,int count)> RoomNameGroups(Document doc)=>global::PBCord.RoomNameGroups.Group(PlacedRooms(doc).Select(RoomName));

        static List<AbRoomMask> CollectRoomMasks(AbOptions o,List<AbSource> sources,List<AbCeil> ceilings,IProgressSink pr)
        {
            var src=sources.FirstOrDefault(s=>!s.IsHost&&s.Key==o.RoomLink);
            if(src?.Doc==null||o.RoomNames.Count==0)throw new InvalidOperationException("Не выбраны группы помещений АР.");
            var result=new List<AbRoomMask>();
            double tol=U.Mm(1);
            foreach(var room in PlacedRooms(src.Doc))
            {
                pr.Report(0);
                if(!o.RoomNames.Contains(RoomName(room)))continue;
                var bb=room.get_BoundingBox(null);
                if(bb==null)throw new InvalidOperationException("Не удалось определить границы выбранного помещения.");
                foreach(var tr in src.Transforms)
                {
                    pr.Report(0);var box=Box.FromBoundingBox(bb,tr);
                    var matching=ceilings.SelectMany(c=>c.Patches)
                        .Where(p=>OverlapXY(p.B,box)&&box.MinZ<=p.BottomZ+tol&&box.MaxZ>=p.BottomZ-tol).ToList();
                    if(matching.Count==0)continue;
                    double maxTop=matching.Max(p=>p.TopZ)+U.Mm(Math.Max(0,o.GapMm))+tol;
                    // The room footprint is projected upwards only to the relevant ceiling/gap range.
                    // Geometry stays in host coordinates; no room-name or centre-point heuristic.
                    var segments=room.GetBoundarySegments(new SpatialElementBoundaryOptions());
                    if(segments==null||segments.Count==0)throw new InvalidOperationException("Не удалось получить контур выбранного помещения.");
                    var loops=new List<CurveLoop>();
                    double bottom=box.MinZ;
                    int boundaryIndex=0;
                    foreach(var boundary in segments)
                    {
                        boundaryIndex++;
                        if(boundary==null||boundary.Count==0)
                            throw new InvalidOperationException($"Контур помещения «{RoomName(room)}» (ID {room.Id.Value}), граница {boundaryIndex}: нет сегментов.");
                        // One common projection is essential: moving every curve independently changes
                        // the Z of shared endpoints and makes CurveLoop.Append see a discontinuity.
                        var firstSourceCurve=boundary[0].GetCurve().CreateTransformed(tr);
                        double offset=RoomBoundaryProjection.CommonVerticalOffset(firstSourceCurve.GetEndPoint(0).Z,bottom);
                        var move=Transform.CreateTranslation(new XYZ(0,0,offset));
                        var loop=new CurveLoop();
                        XYZ firstStart=null,previousEnd=null;
                        for(int segmentIndex=0;segmentIndex<boundary.Count;segmentIndex++)
                        {
                            pr.Report(0);
                            var sourceCurve=boundary[segmentIndex].GetCurve().CreateTransformed(tr);
                            var start=sourceCurve.GetEndPoint(0);
                            var end=sourceCurve.GetEndPoint(1);
                            if(previousEnd!=null)
                            {
                                if(!RoomBoundaryProjection.AreConnected(previousEnd.X,previousEnd.Y,previousEnd.Z,
                                    start.X,start.Y,start.Z,offset,offset))
                                {
                                    if(RoomBoundaryProjection.AreConnected(previousEnd.X,previousEnd.Y,previousEnd.Z,
                                        end.X,end.Y,end.Z,offset,offset))
                                        sourceCurve=sourceCurve.CreateReversed();
                                    else
                                    {
                                        double gap=previousEnd.DistanceTo(start);
                                        throw new InvalidOperationException($"Контур помещения «{RoomName(room)}» (ID {room.Id.Value}), граница {boundaryIndex}, сегмент {segmentIndex+1}: разрыв {U.ToMm(gap):0.###} мм.");
                                    }
                                }
                            }
                            if(firstStart==null)firstStart=sourceCurve.GetEndPoint(0);
                            var curve=sourceCurve.CreateTransformed(move);
                            try{loop.Append(curve);}
                            catch(Exception ex)
                            {
                                throw new InvalidOperationException($"Не удалось добавить сегмент {segmentIndex+1} в контур помещения «{RoomName(room)}» (ID {room.Id.Value}), граница {boundaryIndex}. Проверена общая вертикальная проекция контура.",ex);
                            }
                            previousEnd=sourceCurve.GetEndPoint(1);
                        }
                        if(previousEnd==null||firstStart==null||!RoomBoundaryProjection.AreConnected(
                            previousEnd.X,previousEnd.Y,previousEnd.Z,firstStart.X,firstStart.Y,firstStart.Z,offset,offset))
                            throw new InvalidOperationException($"Контур помещения «{RoomName(room)}» (ID {room.Id.Value}), граница {boundaryIndex}: контур не замкнут после общей вертикальной проекции.");
                        loops.Add(loop);
                    }
                    if(maxTop<=bottom)throw new InvalidOperationException($"Для помещения «{RoomName(room)}» (ID {room.Id.Value}) высота маски помещений не положительна.");
                    Solid solid;
                    try{solid=GeometryCreationUtilities.CreateExtrusionGeometry(loops,XYZ.BasisZ,maxTop-bottom);}
                    catch(Exception ex){throw new InvalidOperationException($"Не удалось построить объём маски помещения «{RoomName(room)}» (ID {room.Id.Value}). Проверьте плоские замкнутые границы помещения в модели АР.",ex);}
                    result.Add(new AbRoomMask{Solid=solid,B=box});
                }
            }
            return result;
        }

        /// <summary>Retains only body portions inside one actual underside-face footprint.</summary>
        static List<Solid> ClipToCeilingFootprint(List<Solid> bodies,AbCeilingPatch patch,Action checkpoint,Action<Exception> geometryError)
        {
            var result=new List<Solid>();
            if(patch?.Coverage==null)return result;
            var mask=patch.Coverage;
            var maskBox=SolidBox(mask);
            foreach(var body in bodies)
            {
                checkpoint();
                var bodyBox=SolidBox(body);
                if(!OverlapXY(bodyBox,patch.B)||!OverlapXYZ(bodyBox,maskBox))continue;
                try
                {
                    var intersection=BooleanOperationsUtils.ExecuteBooleanOperation(body,mask,BooleanOperationsType.Intersect);
                    if(HasVolume(intersection))result.AddRange(Pieces(intersection));
                }
                catch(OperationCanceledException){throw;}
                catch(Exception ex){geometryError?.Invoke(ex);}
            }
            return result;
        }

        static List<Solid> ClipToRooms(List<Solid> bodies,List<AbRoomMask> rooms,Action checkpoint)
        {
            var result=new List<Solid>();
            foreach(var body in bodies)
            {
                var box=SolidBox(body);
                // Subtract each accepted intersection from the remaining body to avoid duplicate
                // pieces when rooms from different phases/instances overlap.
                var remaining=new List<Solid>{body};
                foreach(var room in rooms)
                {
                    checkpoint();if(!OverlapXY(box,room.B))continue;
                    var next=new List<Solid>();
                    foreach(var piece in remaining)
                    {
                        checkpoint();
                        if(!OverlapXYZ(SolidBox(piece),SolidBox(room.Solid))){next.Add(piece);continue;}
                        var intersection=BooleanOperationsUtils.ExecuteBooleanOperation(piece,room.Solid,BooleanOperationsType.Intersect);
                        if(!HasVolume(intersection)){next.Add(piece);continue;}
                        result.AddRange(Pieces(intersection));
                        if(intersection.Volume<piece.Volume-1e-9)
                            next.AddRange(Pieces(BooleanOperationsUtils.ExecuteBooleanOperation(piece,room.Solid,BooleanOperationsType.Difference)));
                    }
                    remaining=next;if(remaining.Count==0)break;
                }
            }
            return result;
        }

        static double? FloorTopBelow(List<AbFloor> floors, double x, double y, double z)
        {
            double? best = null;
            Line ray = null;
            foreach (var f in floors)
            {
                if (x < f.B.MinX || x > f.B.MaxX || y < f.B.MinY || y > f.B.MaxY || f.B.MinZ > z + U.Mm(1)) continue;
                if (best.HasValue && f.B.MaxZ <= best.Value) continue;
                if (ray == null) ray = Line.CreateBound(new XYZ(x, y, z + U.Mm(1)), new XYZ(x, y, z - U.Mm(60000)));
                foreach (var sol in f.Solids)
                    try
                    {
                        var r = sol.IntersectWithCurve(ray, new SolidCurveIntersectionOptions { ResultType = SolidCurveIntersectionMode.CurveSegmentsInside });
                        for (int i = 0; i < r.SegmentCount; i++)
                        {
                            var c = r.GetCurveSegment(i);
                            double top = Math.Max(c.GetEndPoint(0).Z, c.GetEndPoint(1).Z);
                            if (top <= z + U.Mm(1) && (!best.HasValue || top > best.Value)) best = top;
                        }
                    }
                    catch { }
            }
            return best;
        }
        static List<XYZ> BottomSurfaceSamples(IEnumerable<Solid> bodies, Box? sampleBounds)
        {
            const int maximumSamples = 256;
            const int maximumTrianglesPerFace = 32;
            var samples = new List<XYZ>();
            var seen = new HashSet<(long X, long Y, long Z)>();
            double xyTolerance = U.Mm(25);

            void AddSample(Face face, XYZ candidate)
            {
                if (candidate == null || samples.Count >= maximumSamples) return;
                IntersectionResult projection;
                XYZ normal;
                try
                {
                    projection = face.Project(candidate);
                    if (projection == null || projection.Distance > U.Mm(10)) return;
                    normal = face.ComputeNormal(projection.UVPoint);
                }
                catch { return; }
                if (normal == null || normal.Z >= -0.10) return;

                XYZ point = projection.XYZPoint ?? candidate;
                if (sampleBounds.HasValue)
                {
                    var bounds = sampleBounds.Value;
                    if (point.X < bounds.MinX - xyTolerance || point.X > bounds.MaxX + xyTolerance ||
                        point.Y < bounds.MinY - xyTolerance || point.Y > bounds.MaxY + xyTolerance) return;
                }
                var key = ((long)Math.Round(point.X / U.Mm(25)),
                           (long)Math.Round(point.Y / U.Mm(25)),
                           (long)Math.Round(point.Z / U.Mm(25)));
                if (seen.Add(key)) samples.Add(point);
            }

            foreach (Solid body in bodies ?? Enumerable.Empty<Solid>())
            {
                if (body == null) continue;
                foreach (Face face in body.Faces)
                {
                    if (samples.Count >= maximumSamples) break;
                    Mesh mesh;
                    try { mesh = face.Triangulate(0.5); }
                    catch { continue; }
                    int triangleCount = mesh?.NumTriangles ?? 0;
                    if (triangleCount == 0) continue;

                    int budget = Math.Min(maximumTrianglesPerFace, maximumSamples - samples.Count);
                    int stride = Math.Max(1, (int)Math.Ceiling((double)triangleCount / budget));
                    for (int i = 0; i < triangleCount && samples.Count < maximumSamples; i += stride)
                    {
                        var triangle = mesh.get_Triangle(i);
                        XYZ a = triangle.get_Vertex(0), b = triangle.get_Vertex(1), c = triangle.get_Vertex(2);
                        XYZ centroid = new XYZ((a.X + b.X + c.X) / 3.0, (a.Y + b.Y + c.Y) / 3.0, (a.Z + b.Z + c.Z) / 3.0);
                        AddSample(face, centroid);
                        AddSample(face, new XYZ((a.X + b.X) / 2.0, (a.Y + b.Y) / 2.0, (a.Z + b.Z) / 2.0));
                        AddSample(face, new XYZ((b.X + c.X) / 2.0, (b.Y + c.Y) / 2.0, (b.Z + c.Z) / 2.0));
                        AddSample(face, new XYZ((c.X + a.X) / 2.0, (c.Y + a.Y) / 2.0, (c.Z + a.Z) / 2.0));
                    }
                }
            }
            return samples;
        }

        static ArFloorMeasurement FindNearestFloorUnderElement(List<AbFloor> floors,
                                                                 IList<Solid> measurementSolids, Solid partSolid,
                                                                 XYZ fallbackPoint, double fallbackBottomZ,
                                                                 out int sampleCount)
        {
            // Use the uncut element geometry, but only where it overlaps this particular ceiling part in XY.
            Box? localBounds = partSolid != null ? (Box?)SolidBox(partSolid) : null;
            var samples = BottomSurfaceSamples(measurementSolids, localBounds);
            if (samples.Count == 0 && (measurementSolids == null || measurementSolids.Count == 0) && partSolid != null)
                samples = BottomSurfaceSamples(new[] { partSolid }, localBounds);
            if (samples.Count == 0 && fallbackPoint != null)
                samples.Add(new XYZ(fallbackPoint.X, fallbackPoint.Y, fallbackBottomZ));
            sampleCount = samples.Count;

            var candidates = new List<(double ElementBottomZ, double FloorTopZ)>();
            foreach (var point in samples)
            {
                double? floorTop = FloorTopBelow(floors, point.X, point.Y, point.Z);
                if (floorTop.HasValue) candidates.Add((point.Z, floorTop.Value));
            }
            int best = CeilingLabelRules.NearestFloorCandidateIndex(candidates, U.Mm(1));
            if (best < 0) return null;
            return new ArFloorMeasurement
            {
                ElementBottomZ = candidates[best].ElementBottomZ,
                FloorTopZ = candidates[best].FloorTopZ
            };
        }

        static double? FloorBottomAbove(List<AbFloor> floors, double x, double y, double z)
        {
            double? best = null;
            Line ray = null;
            double tolerance = U.Mm(1);
            foreach (var f in floors)
            {
                if (x < f.B.MinX || x > f.B.MaxX || y < f.B.MinY || y > f.B.MaxY || f.B.MaxZ < z - tolerance) continue;
                if (best.HasValue && f.B.MinZ >= best.Value) continue;
                if (ray == null) ray = Line.CreateBound(new XYZ(x, y, z - tolerance), new XYZ(x, y, z + U.Mm(60000)));
                foreach (var sol in f.Solids)
                    try
                    {
                        var r = sol.IntersectWithCurve(ray, new SolidCurveIntersectionOptions { ResultType = SolidCurveIntersectionMode.CurveSegmentsInside });
                        for (int i = 0; i < r.SegmentCount; i++)
                        {
                            var c = r.GetCurveSegment(i);
                            double bottom = Math.Min(c.GetEndPoint(0).Z, c.GetEndPoint(1).Z);
                            if (bottom >= z - tolerance && (!best.HasValue || bottom < best.Value)) best = bottom;
                        }
                    }
                    catch { }
            }
            return best;
        }

        // ============================================================ типы графики и текста

        static string TextTypeName(Document doc, ElementId baseId, string where)
        {
            string size = "2.5";
            try
            {
                var p = (doc.GetElement(baseId) as TextNoteType)?.get_Parameter(BuiltInParameter.TEXT_SIZE);
                if (p != null && p.HasValue) size = Math.Round(U.ToMm(p.AsDouble()), 1).ToString("0.#", CultureInfo.InvariantCulture);
            }
            catch { }
            return "SMNX_" + size + "_Запотол_" + where;
        }

        static ElementId ColoredTextType(Document doc, ElementId baseId, string name, Color c, string oldName = null)
        {
            try
            {
                var baseType = doc.GetElement(baseId) as TextNoteType;
                if (baseType == null) return baseId;
                var all = new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).Cast<TextNoteType>().ToList();
                var tt = all.FirstOrDefault(t => t.Name == name);
                if (tt == null && !string.IsNullOrEmpty(oldName))
                {
                    tt = all.FirstOrDefault(t => t.Name == oldName);
                    if (tt != null) try { tt.Name = name; } catch { tt = null; }
                }
                if (tt == null) tt = baseType.Duplicate(name) as TextNoteType;
                if (tt == null) return baseId;
                foreach (var bip in new[] { BuiltInParameter.TEXT_SIZE, BuiltInParameter.TEXT_FONT, BuiltInParameter.TEXT_WIDTH_SCALE,
                                            BuiltInParameter.TEXT_BACKGROUND, BuiltInParameter.TEXT_STYLE_BOLD, BuiltInParameter.TEXT_STYLE_ITALIC,
                                            BuiltInParameter.TEXT_STYLE_UNDERLINE, BuiltInParameter.LEADER_OFFSET_SHEET, BuiltInParameter.LEADER_ARROWHEAD,
                                            BuiltInParameter.LINE_PEN })
                    try
                    {
                        Parameter src = baseType.get_Parameter(bip), dst = tt.get_Parameter(bip);
                        if (src == null || dst == null || dst.IsReadOnly || !src.HasValue) continue;
                        switch (src.StorageType)
                        {
                            case StorageType.Double: dst.Set(src.AsDouble()); break;
                            case StorageType.Integer: dst.Set(src.AsInteger()); break;
                            case StorageType.String: dst.Set(src.AsString() ?? ""); break;
                            case StorageType.ElementId: dst.Set(src.AsElementId()); break;
                        }
                    }
                    catch { }
                tt.get_Parameter(BuiltInParameter.LINE_COLOR)?.Set(c.Red + c.Green * 256 + c.Blue * 65536);
                return tt.Id;
            }
            catch { return baseId; }
        }

        static ElementId RegionType(Document doc, string name, ElementId pattern, Color color)
        {
            foreach (char ch in "\\:{}[]|;<>?`~") name = name.Replace(ch, '_');
            var types = new FilteredElementCollector(doc).OfClass(typeof(FilledRegionType)).Cast<FilledRegionType>().ToList();
            var frt = types.FirstOrDefault(x => x.Name == name) ?? (FilledRegionType)types.First().Duplicate(name);
            frt.ForegroundPatternId = pattern;
            frt.ForegroundPatternColor = color;
            frt.BackgroundPatternId = ElementId.InvalidElementId;
            frt.IsMasking = false;
            return frt.Id;
        }

        // ============================================================ метки плагина на виде

        static Guid SchemaGuid => new Guid(SchemaGuidStr);

        static Schema GetSchema()
        {
            var s = Schema.Lookup(SchemaGuid);
            if (s != null) return s;
            var b = new SchemaBuilder(SchemaGuid);
            b.SetSchemaName("PBCord_AboveCeilingMarks");
            b.SetReadAccessLevel(AccessLevel.Public);
            b.SetWriteAccessLevel(AccessLevel.Public);
            b.AddArrayField("Ids", typeof(string));
            return b.Finish();
        }

        static void Save(View v, List<ElementId> ids)
        {
            var e = new Entity(GetSchema());
            e.Set<IList<string>>("Ids", ids.Select(i => i.Value.ToString(CultureInfo.InvariantCulture)).ToList());
            v.SetEntity(e);
        }

        internal static List<ElementId> StoredIds(Document doc, View v)
        {
            var sch = Schema.Lookup(SchemaGuid);
            if (sch == null) return new List<ElementId>();
            try
            {
                var e = v.GetEntity(sch);
                if (!e.IsValid()) return new List<ElementId>();
                return e.Get<IList<string>>("Ids").Select(x => long.TryParse(x, out long l) ? new ElementId(l) : null)
                    .Where(id => id != null && doc.GetElement(id) != null).ToList();
            }
            catch { return new List<ElementId>(); }
        }

        static List<ElementId> OwnedFilledRegionIds(Document doc, View v) =>
            new FilteredElementCollector(doc).OfClass(typeof(FilledRegion)).Cast<FilledRegion>()
                .Where(fr => fr.OwnerViewId == v.Id)
                .Where(fr => (doc.GetElement(fr.GetTypeId()) as FilledRegionType)?.Name.StartsWith(Prefix, StringComparison.Ordinal) == true)
                .Select(fr => fr.Id).ToList();

        public static List<ElementId> DeleteOld(Document doc, View v, Box? area = null) =>
            DeleteOld(doc, v, area, out _);

        static List<ElementId> DeleteOld(Document doc, View v, Box? area, out int deletedCount)
        {
            var ids = new HashSet<ElementId>(StoredIds(doc, v));
            ids.UnionWith(OwnedFilledRegionIds(doc, v));
            var del = new List<ElementId>();
            var keep = new List<ElementId>();
            foreach (var id in ids)
            {
                var element = doc.GetElement(id);
                if (element == null) continue;
                bool inside = !area.HasValue;
                if (area.HasValue)
                {
                    BoundingBoxXYZ bb = null;
                    try { bb = element.get_BoundingBox(v); } catch { }
                    inside = bb != null &&
                        (bb.Min.X + bb.Max.X) / 2 >= area.Value.MinX &&
                        (bb.Min.X + bb.Max.X) / 2 <= area.Value.MaxX &&
                        (bb.Min.Y + bb.Max.Y) / 2 >= area.Value.MinY &&
                        (bb.Min.Y + bb.Max.Y) / 2 <= area.Value.MaxY;
                }
                (inside ? del : keep).Add(id);
            }
            if (del.Count > 0) doc.Delete(del);
            deletedCount = del.Count;
            return keep;
        }

        public static int ClearOld(Document doc, View v, Box? area = null)
        {
            using (var t = new Transaction(doc, "Очистка прежних результатов PBCord"))
            {
                t.Start();
                var cleaner = FailureCleaner.Attach(t);
                var keep = DeleteOld(doc, v, area, out int removed);
                Save(v, keep);
                if (t.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException("Не удалось удалить прежние результаты проверки.");
                return removed;
            }
        }
    }
}
