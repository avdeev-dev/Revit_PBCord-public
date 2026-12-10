using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using PBCord;
using WFAS.Geometry;
using WFAS.Runtime;
using WFAS.Revit;
using Autodesk.Revit.DB;
static class Program {
 static int count;
 static void Check(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine("PASS: "+name);}
 static void Reject<T>(Action action,string name) where T:Exception {
  try{action();}catch(T){Check(true,name);return;}throw new Exception("Expected "+typeof(T).Name+": "+name);
 }
 static void Main(){
  ViewStateTests.Run();
  Check(CeilingFootprintRules.IsUndersideFace(-1), "select downward-facing ceiling underside");
  Check(!CeilingFootprintRules.IsUndersideFace(1), "do not use upward top face as ceiling footprint");
  Check(CeilingFootprintRules.IsTopFace(1), "recognize upward-facing ceiling top");
  Check(!CeilingFootprintRules.IsTopFace(-1), "do not classify underside as ceiling top");
  Check(!CeilingFootprintRules.ShouldUseLowestHorizontalFallback(true,2,0), "reject volume geometry without a real underside face");
  Check(CeilingFootprintRules.ShouldUseLowestHorizontalFallback(false,2,0), "allow lowest-face fallback for surface-only ceiling geometry");
  Check(!CeilingFootprintRules.ShouldUseLowestHorizontalFallback(false,0,0), "reject fallback when no horizontal faces exist");
  Check(!CeilingFootprintRules.ShouldUseLowestHorizontalFallback(false,2,1), "do not fallback when an oriented underside already exists");
  Check(CeilingFootprintRules.IsBelowUnderside(3.79,3.82,0.001), "classify element entirely below ceiling underside");
  Check(!CeilingFootprintRules.IsBelowUnderside(3.83,3.82,0.001), "do not classify element above underside as below");
  Check(CeilingFootprintRules.TouchesUnderside(3.81,3.83,3.82,0.001), "recognize element crossing ceiling underside");
  Check(!CeilingFootprintRules.TouchesUnderside(3.84,3.86,3.82,0.001), "reject element wholly above ceiling underside");
  Check(CeilingFootprintRules.IntersectsAboveClearance(3.86,3.87,3.85,0.02,0.001), "accept element inside configured above-ceiling clearance");
  Check(!CeilingFootprintRules.IntersectsAboveClearance(3.89,3.90,3.85,0.02,0.001), "reject element outside configured above-ceiling clearance");
  Check(CeilingFootprintRules.IntersectsAboveClearance(3.84,3.86,3.85,0.02,0.001), "include only the upper portion of an element crossing the ceiling and entering clearance");
  Check(!CeilingFootprintRules.IntersectsAboveClearance(3.84,3.849,3.85,0.02,0.001), "do not include an element that does not reach the upper clearance zone");
  Check(CeilingFootprintRules.IsValidRectangle(0,0,10,5), "accept valid rectangular ceiling bounds");
  Check(!CeilingFootprintRules.IsValidRectangle(0,0,0,5), "reject zero-width ceiling bounds");
  Check(!CeilingFootprintRules.IsValidRectangle(0,0,10,0), "reject zero-height ceiling bounds");
  Check(!CeilingFootprintRules.IsValidRectangle(double.NaN,0,10,5), "reject NaN ceiling bounds");
  Check(!CeilingFootprintRules.IsValidRectangle(0,0,double.PositiveInfinity,5), "reject infinite ceiling bounds");
  Check(CeilingFootprintRules.ShouldAnalyze(true,1), "rectangle scope can be checked without a ceiling Solid");
  Check(!CeilingFootprintRules.ShouldAnalyze(false,1), "reject scope without a valid geometry or bounds source");
  var localPlanRegion = new (double X, double Y)[] { (0,0), (10,0), (10,10), (0,10) };
  Check(PlanRegionScopeRules.AllowsOutsideParentRange(true,true), "allow MEP outside parent range inside local Plan Region");
  Check(!PlanRegionScopeRules.AllowsOutsideParentRange(false,true), "reject outside parent range when Plan Region scope is disabled");
  Check(!PlanRegionScopeRules.AllowsOutsideParentRange(true,false), "reject outside parent range outside local Plan Region");
  Check(PlanRegionScopeRules.IntersectsBox(localPlanRegion,2,2,4,4), "Plan Region polygon accepts overlapping MEP bounds");
  Check(!PlanRegionScopeRules.IntersectsBox(localPlanRegion,12,12,14,14), "Plan Region polygon rejects unrelated MEP bounds");
  Check(CeilingGeometryRules.ShouldKeepSolid(true,true,false), "ceiling keeps volume solid");
  Check(CeilingGeometryRules.ShouldKeepSolid(true,false,true), "ceiling keeps surface solid without volume");
  Check(!CeilingGeometryRules.ShouldKeepSolid(false,false,true), "ceiling rejects geometry without faces");
  Check(!CeilingGeometryRules.ShouldKeepSolid(true,false,false), "MEP/floor path remains volume-only");
  const long structuralTendonCategory=901;
  const long mechanicalEquipmentCategory=902;
  var excludedNestedCategories=new long[]{structuralTendonCategory};
  Check(NestedFamilyGeometryRules.ShouldExclude(structuralTendonCategory,excludedNestedCategories), "exclude unselected nested structural tendon geometry");
  Check(!NestedFamilyGeometryRules.ShouldExclude(mechanicalEquipmentCategory,excludedNestedCategories), "retain selected parent equipment geometry");
  Check(!NestedFamilyGeometryRules.ShouldExclude(null,excludedNestedCategories), "retain geometry when nested category cannot be resolved");
  const long telephoneDevicesCategory=903;
  var excludedWorkZoneCategories=new long[]{structuralTendonCategory,telephoneDevicesCategory};
  Check(NestedFamilyGeometryRules.ShouldExclude(telephoneDevicesCategory,excludedWorkZoneCategories), "exclude nested Telephone Devices work-zone geometry");
  Check(CeilingLabelRules.AppendMetrics("ОВ — 3,824 м",new[]{"зазор: 11 мм","от пола АР: 3,824 м"})=="ОВ — 3,824 м\nзазор: 11 мм\nот пола АР: 3,824 м", "format additional label metrics on separate lines");
  Check(LabelCollisionRules.OverlapArea((0,0,10,10),(5,5,15,15))==25, "detect overlapping text rectangles");
  Check(LabelCollisionRules.OverlapArea((0,0,10,10),(10,0,20,10))==0, "allow touching text rectangle edges");
  Check(LabelCollisionRules.SegmentsProperlyIntersect(0,0,10,10,0,10,10,0), "detect crossing leader lines");
  Check(!LabelCollisionRules.SegmentsProperlyIntersect(0,0,10,0,10,0,20,0), "ignore leader lines sharing only an endpoint");
  Check(LabelCollisionRules.SegmentIntersectsRectangle(-1,5,11,5,0,0,10,10), "detect leader line crossing another text block");
  Check(!LabelCollisionRules.SegmentIntersectsRectangle(-1,-1,0,0,10,10,11,11), "allow leader line outside text block");
  var floorCandidates=new (double ElementBottomZ,double FloorTopZ)[]{(3.0,0.0),(3.0,2.85),(3.0,3.2),(double.NaN,2.9)};
  Check(CeilingLabelRules.NearestFloorCandidateIndex(floorCandidates,0.001)==1, "choose nearest actual AR floor beneath sampled element geometry");
  var noFloorCandidates=new (double ElementBottomZ,double FloorTopZ)[]{(3.0,3.2),(double.NaN,0.0)};
  Check(CeilingLabelRules.NearestFloorCandidateIndex(noFloorCandidates,0.001)==-1, "do not select floors above the element or invalid geometry");
  Check(CeilingGeometryRules.ShouldUseGeometryFallback(0,611), "geometry fallback activates when index misses all candidates");
  Check(!CeilingGeometryRules.ShouldUseGeometryFallback(1,611), "geometry fallback stays off when index found candidates");
  Check(!CeilingGeometryRules.ShouldUseGeometryFallback(0,0), "geometry fallback stays off for an empty candidate pool");
  Check(!CeilingGeometryRules.ShouldUseGeometryFallback(0,5001), "geometry fallback is bounded for large candidate pools");
  Check(CeilingGeometryRules.GeometryFallbackCandidateLimit==5000, "geometry fallback safety limit is explicit");
  Check(FloorScopeRules.IsConfigured(true,true,true), "complete AR floor selection accepted");
  Check(!FloorScopeRules.IsConfigured(false,true,true), "missing AR floor model rejected as incomplete");
  Check(FloorScopeRules.RequiresFloorConfiguration(1), "floor elevation reference requires AR floor selection");
  Check(!FloorScopeRules.RequiresFloorConfiguration(0), "level elevation reference does not require AR floor selection");
  Check(FloorScopeRules.ShouldDisableOptionalExclusion(true,0,false), "optional floor exclusion auto-disables when its source is missing");
  Check(!FloorScopeRules.ShouldDisableOptionalExclusion(true,1,false), "required floor elevation is not silently disabled");
  Check(!FloorScopeRules.ShouldDisableOptionalExclusion(true,0,true), "configured floor exclusion remains enabled");
  Check(FloorScopeRules.ResolveWorksetIndex(-1,1)==0, "missing saved floor workset falls back to all worksets");
  Check(FloorScopeRules.ResolveWorksetIndex(2,3)==2, "valid saved floor workset is preserved");
  Check(FloorScopeRules.ResolveWorksetIndex(8,3)==0, "out-of-range saved floor workset falls back to all worksets");
  var contextDoc=new Document();
  var original=new ViewPlan{Document=contextDoc,Id=1};
  var contextUi=new Autodesk.Revit.UI.UIApplication{ActiveUIDocument=new Autodesk.Revit.UI.UIDocument{Document=contextDoc,ActiveView=original}};
  Check(CheckContext.IsCurrent(contextUi,contextDoc,original),"original document and plan");
  Check(CheckContext.CanWrite(contextDoc),"writable document");
  contextUi.ActiveUIDocument.ActiveView=new ViewPlan{Document=contextDoc,Id=2};
  Check(!CheckContext.IsCurrent(contextUi,contextDoc,original),"reject changed active view");
  contextUi.ActiveUIDocument.ActiveView=new ViewPlan{Document=contextDoc,Id=1};
  Check(CheckContext.IsCurrent(contextUi,contextDoc,original),"same view identity");
  contextUi.ActiveUIDocument.Document=new Document();
  Check(!CheckContext.IsCurrent(contextUi,contextDoc,original),"reject changed active document");
  contextUi.ActiveUIDocument=null;
  Check(!CheckContext.IsCurrent(contextUi,contextDoc,original),"reject closed document context");
  Check(!CheckContext.IsUsableView(contextDoc,new ViewPlan{Document=new Document(),Id=1}),"reject foreign view");
  original.IsTemplate=true;
  Check(!CheckContext.IsUsableView(contextDoc,original),"reject view template");
  original.IsTemplate=false;
  original.IsValidObject=false;
  Check(!CheckContext.IsUsableView(contextDoc,original),"reject invalid view");
  original.IsValidObject=true;
  contextDoc.IsReadOnly=true;
  Check(!CheckContext.CanWrite(contextDoc),"reject read-only document");
  contextDoc.IsReadOnly=false;
  contextDoc.IsModifiable=true;
  Check(!CheckContext.CanWrite(contextDoc),"reject open transaction");
  contextDoc.IsModifiable=false;
  contextDoc.IsValidObject=false;
  Check(!CheckContext.CanWrite(contextDoc)&&!CheckContext.IsUsableView(contextDoc,original),"reject invalid document");
  var root=Path.Combine(Path.GetTempPath(),"pbcord-profiles-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try{
   var fixtures=new[]{
    new[]{ "Target","Category","Target\tАР\nCategory\tПерекрытия\nPrism\t1\nPrismH\t3000\nLightSet\t1\nWsOff\tАрхив\nSrc\tАР\t1\tАР\t12\t34\t56\nSrc\tВК\t0\tВК\t0\t0\t0\n"},
    new[]{ "CeilLink","CeilCat","CeilLink\tАР\r\nCeilCat\tПотолки\r\nBelow\t1\r\nAbove\t0\r\nGap\t50\r\nCeilColor\t0,128,255\r\n"},
    new[]{ "LinkedViewPattern","SetByHost","Group\tАР\tАрхитектура\nOverride\tmodel\tОВ\nCheckedGroup\tАР\nCheckedCategory\tТрубы\nLinkedViewPattern\tКоординация\nSetByHost\t1\n"}
   };
   foreach(var fixture in fixtures){
    var path=Path.Combine(root,fixture[0]+".ini");
    var keys=fixture.Take(2).ToArray();var text=fixture[2];
    File.WriteAllText(path,text);
    var old=LegacySettingsStore.Read(path,out var snapshot,keys);
    Check(snapshot==text&&old.Length>=4,"legacy read "+keys[0]);
    LegacySettingsStore.Write(path,text,ref snapshot,keys);
    Check(snapshot.StartsWith("WFASFormat\t1")&&File.ReadAllText(path).Contains(text),"migration preserves payload "+keys[0]);
    Reject<IOException>(()=>LegacySettingsStore.Export(path,Path.Combine(root,"links.ini"),keys),"protect another active profile "+keys[0]);
    Reject<IOException>(()=>LegacySettingsStore.Export(path,path+".bak",keys),"protect settings backup "+keys[0]);
    var export=path+".export";LegacySettingsStore.Export(path,export,keys);
    Check(File.ReadAllText(export)==snapshot,"export "+keys[0]);
    var copy=path+".copy";LegacySettingsStore.Import(copy,export,keys);
    Check(File.ReadAllText(copy)==snapshot,"import "+keys[0]);
    var stale=text;Reject<IOException>(()=>LegacySettingsStore.Write(path,text,ref stale,keys),"stale save "+keys[0]);
    File.WriteAllText(path,"corrupt");var recovered=LegacySettingsStore.Read(path,out var backup,keys);
    Check(backup==text&&recovered.SequenceEqual(old),"backup recovery "+keys[0]);
   }
   var invalid=Path.Combine(root,"invalid.ini");File.WriteAllText(invalid,"Target\tАР\nCategory\tПерекрытия\nPrismH\t-1");
   Reject<InvalidDataException>(()=>LegacySettingsStore.Import(Path.Combine(root,"new.ini"),invalid,"Target","Category"),"reject out of range legacy input");
   File.WriteAllText(invalid,"WFASFormat\t99\nTarget\tАР\nCategory\tПерекрытия");
   Reject<NotSupportedException>(()=>LegacySettingsStore.Read(invalid,out _,"Target","Category"),"reject future schema");
  }finally{Directory.Delete(root,true);}
  var doc=new Document();TransactionBatch.Run(doc,"batch",()=>{});
  Check(doc.Starts==1&&doc.Commits==1&&doc.Rollbacks==0&&doc.Disposals==1,"batch commit and disposal");
  doc=new Document();Reject<InvalidOperationException>(()=>TransactionBatch.Run(doc,"error",()=>throw new InvalidOperationException()),"batch work failure");
  Check(doc.Rollbacks==1&&doc.Disposals==1,"batch rollback and disposal");
  using(var cts=new CancellationTokenSource()){
   doc=new Document();Reject<OperationCanceledException>(()=>TransactionBatch.Run(doc,"cancel",()=>cts.Cancel(),cts.Token),"batch cancel");
   Check(doc.Rollbacks==1&&doc.Commits==0,"cancellation rolls back");
   doc=new Document();Reject<OperationCanceledException>(()=>TransactionBatch.Run(doc,"pre-cancel",()=>{},cts.Token),"cancel before start");Check(doc.Starts==0,"no transaction started");
  }
  doc=new Document{IsReadOnly=true};Reject<InvalidOperationException>(()=>TransactionBatch.Run(doc,"readonly",()=>{}),"read only guard");
  doc=new Document{FailCommit=true};Reject<InvalidOperationException>(()=>TransactionBatch.Run(doc,"commit fail",()=>{}),"batch failed commit");Check(doc.Rollbacks==1,"failed commit rollback");
  doc=new Document();Check(Transactions.Run(doc,"single",()=>42)==42&&doc.Commits==1&&doc.Disposals==1,"standalone transaction");
  doc=new Document();Reject<ArgumentException>(()=>Transactions.Run<int>(doc,"single fail",()=>throw new ArgumentException()),"standalone failure");Check(doc.Rollbacks==1&&doc.Disposals==1,"standalone rollback");
  var gate=new OperationGate();using(var lease=gate.TryEnter()){lease.RequestCancel();Check(lease.Token.IsCancellationRequested&&gate.IsBusy,"operation cancel");}Check(!gate.IsBusy,"operation gate released");
  var watch=Stopwatch.StartNew();var grid=new SpatialGrid2D<int>(10);
  const int n=100000;
  for(int i=0;i<n;i++){double x=(i%1000)*10,y=(i/1000)*10;grid.Add(i,new Bounds3(new Point3(x,y,0),new Point3(x+1,y+1,1)));}
  Check(grid.CellCount==n&&grid.ReferenceCount==n,"100k spatial entries");
  for(int i=0;i<n;i++){double x=(i%1000)*10,y=(i/1000)*10;if(grid.QueryPoint(x,y).Single()!=i)throw new Exception("grid stress mismatch");}
  Check(true,"100k spatial queries");
  Console.WriteLine("PERF: 100k insertions + 100k queries "+watch.ElapsedMilliseconds+" ms; managed memory "+GC.GetTotalMemory(false)+" bytes");
  Console.WriteLine("PASS: "+count+" PBCord product assertions (transaction host simulated)");
 }
}