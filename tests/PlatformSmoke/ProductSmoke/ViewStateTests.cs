using System;
using System.Collections.Generic;
using System.Linq;
using PBCord;
using WFAS.UI;
static class ViewStateTests {
 static void Check(bool value,string name){if(!value)throw new Exception(name);Console.WriteLine("PASS: view state "+name);}
 public static void Run(){
  var choice=new ChoiceState();int items=0,selections=0;
  choice.ItemsChanged+=(s,e)=>items++;choice.SelectedIndexChanged+=(s,e)=>selections++;
  choice.Items.AddRange(new object[]{"АР","ВК"});choice.SelectedIndex=1;
  Check(items==1&&selections==1&&choice.Text=="ВК","selection notification");
  choice.Text="АР";Check(choice.SelectedIndex==0&&selections==2,"editable exact selection");
  choice.Text="Свой текст";Check(choice.SelectedIndex==-1&&choice.Text=="Свой текст","free text");
  choice.SelectedIndex=1;choice.Items.Clear();Check(choice.SelectedIndex==-1&&choice.Items.Count==0&&items==2,"clear invalidates selection");
  choice.Items.AddRange(new object[]{"АР","ВК"});choice.SelectedIndex=0;
  long shown=choice.Revision;
  Check(choice.CanSelectFrom(shown,1),"current selector snapshot");
  choice.Items.Clear();choice.Items.AddRange(new object[]{"АР","ВК"});choice.SelectedIndex=0;
  Check(!choice.CanSelectFrom(shown,1),"reject stale selector with identical display labels");
  shown=choice.Revision;choice.SelectedIndex=1;
  Check(!choice.CanSelectFrom(shown,0)&&choice.CanSelectFrom(choice.Revision,0),"reject changed selection snapshot");
  Check(!choice.CanSelectFrom(choice.Revision,-1)&&!choice.CanSelectFrom(choice.Revision,2),"reject invalid selector index");
  var order=new List<int>();var cleanup=new DialogCleanup();
  cleanup.Add(()=>order.Add(1));
  cleanup.Add(()=>{order.Add(2);throw new InvalidOperationException("test cleanup");});
  cleanup.Add(()=>order.Add(3));
  cleanup.Dispose();cleanup.Dispose();
  Check(order.SequenceEqual(new[]{3,2,1}),"cleanup reverse order, exception isolation and idempotence");
  bool refused=false;try{cleanup.Add(()=>{});}catch(ObjectDisposedException){refused=true;}
  Check(refused,"reject registration after cleanup");
  var memo=new DialogMemo<(object,long),int>();var modelA=new object();var modelB=new object();int calls=0;
  Check(memo.Get((modelA,1),()=>++calls)==1&&memo.Get((modelA,1),()=>++calls)==1,"memo reuses same document/category");
  Check(memo.Get((modelB,1),()=>++calls)==2&&memo.Get((modelA,2),()=>++calls)==3,"memo isolates documents and categories");
  bool factoryFailed=false;try{memo.Get((modelB,2),()=>throw new InvalidOperationException());}catch(InvalidOperationException){factoryFailed=true;}
  Check(factoryFailed&&memo.Get((modelB,2),()=>++calls)==4,"memo does not cache failed reads");
  memo.Clear();Check(memo.Get((modelA,1),()=>++calls)==5&&memo.Hits==1&&memo.Misses==6,"memo refresh and cumulative metrics");
  var independent=new DialogMemo<(object,long),int>();Check(independent.Get((modelA,1),()=>99)==99,"no cache across dialogs");
  var cadence=new ProgressCadence();cadence.Reset(1000);
  Check(!cadence.ShouldPublish(1000)&&!cadence.ShouldPublish(1099)&&cadence.ShouldPublish(1100),"progress cadence bounds publication");
  Check(!cadence.ShouldPublish(1101)&&cadence.ShouldPublish(1200),"progress cadence repeat interval");
  cadence.Reset(1250);Check(!cadence.ShouldPublish(1300)&&cadence.ShouldPublish(1350),"progress phase resets cadence");
  var viewRows=new[]{new BatchViewChoice(0,"Этаж 1 | План ОВ",true),new BatchViewChoice(1,"Этаж 2 | План ВК",false)};
  Check(viewRows[0].Matches("  ов ")&&!viewRows[1].Matches("ов")&&viewRows[1].Matches("ЭТАЖ 2"),"batch view search");
  int viewChanges=0;viewRows[1].PropertyChanged+=(s,e)=>viewChanges++;
  viewRows[1].Selected=true;viewRows[1].Selected=true;
  Check(viewChanges==1&&viewRows.Where(r=>r.Matches("ОВ")).Single().Index==0&&viewRows.Count(r=>r.Selected)==2,"batch view selection independent of search");
  Check(viewRows.Where(r=>r.Selected).Select(r=>r.Index).SequenceEqual(new[]{0,1}),"batch view preserves source order");
  var roomGroups=RoomNameGroups.Group(new[]{" Санузел МГН ","санузел мгн","Коридор",""," "});
  Check(roomGroups.Count==2&&roomGroups.Single(g=>g.name=="Санузел МГН").count==2,"room grouping by name");
  var roomNames=new HashSet<string>(new[]{"Коридор|1","Санузел % МГН","Лифтовой холл"},StringComparer.OrdinalIgnoreCase);
  Check(RoomNameGroups.Decode(RoomNameGroups.Encode(roomNames)).SetEquals(roomNames),"room group profile roundtrip");
  Check(RoomNameGroups.ContainsAll(new[]{"АР","ВК"},new[]{"ар"})&&!RoomNameGroups.ContainsAll(new[]{"АР"},new[]{"ВК"}),"stale room group rejected");
  Check(RoomNameGroups.Decode("").Count==0,"empty group selection remains empty");
  Check(CeilingFootprintRules.IsHorizontalFace(1)&&CeilingFootprintRules.IsHorizontalFace(-1)&&
        !CeilingFootprintRules.IsHorizontalFace(0.5)&&!CeilingFootprintRules.IsHorizontalFace(double.NaN),
        "ceiling coverage accepts horizontal modeled faces only");
  Check(!CeilingFootprintRules.ShouldAnalyze(false,0)&&!CeilingFootprintRules.ShouldAnalyze(true,0)&&
        CeilingFootprintRules.ShouldAnalyze(true,1),"ceiling bounding box alone is not valid coverage");
  Check(!CeilingFootprintRules.ShouldReplaceResults(0)&&!CeilingFootprintRules.ShouldReplaceResults(-1)&&
        CeilingFootprintRules.ShouldReplaceResults(1),"zero ceiling targets do not replace analysis results");
  Check(CeilingFootprintRules.ShouldClearOldResults(true,false),"delete old results when replacement is enabled");
  Check(!CeilingFootprintRules.ShouldClearOldResults(false,false)&&!CeilingFootprintRules.ShouldClearOldResults(true,true),"preserve results when deletion is disabled or room scope is active");
  var arHeight=CeilingLabelRules.HeightAboveBase(2.0,3.2,0.001);
  Check(arHeight.HasValue&&Math.Abs(arHeight.Value-1.2)<1e-9,"AR floor height is measured upward from floor top to element bottom");
  Check(!CeilingLabelRules.HeightAboveBase(2.0,1.9,0.001).HasValue,"reject an AR floor above the element bottom");
  Check(CeilingLabelRules.HeightAboveBase(2.0,1.9995,0.001)==0,"clamp sub-millimetre floor contact to zero");
  var ceilingGap=CeilingLabelRules.SignedCeilingGap(2.8,2.9);
  Check(ceilingGap.HasValue&&Math.Abs(ceilingGap.Value-0.1)<1e-9,"ceiling gap is element bottom minus ceiling top");
  Check(Math.Abs(CeilingLabelRules.SignedCeilingGap(2.8,2.5).Value+0.3)<1e-9,"ceiling offset remains signed below the top face");
  double top=3.0,gap=0.2,tol=0.001;
  Check(CeilingFootprintRules.IntersectsAboveClearance(3.05,3.10,top,gap,tol),
        "fully above-ceiling element inside user-configured gap is included");
  Check(!CeilingFootprintRules.IntersectsAboveClearance(3.25,3.30,top,gap,tol),
        "fully above-ceiling element outside user-configured gap is excluded");
  Check(CeilingFootprintRules.IntersectsAboveClearance(2.80,3.10,top,gap,tol),
        "element crossing ceiling and extending into configured gap includes its upper portion");
  Check(!CeilingFootprintRules.IntersectsAboveClearance(2.80,2.999,top,gap,tol),
        "element that does not reach the upper clearance zone is excluded from it");
  Check(!CeilingFootprintRules.IntersectsAboveClearance(3.01,3.10,top,0,tol),
        "zero user gap disables above-ceiling fill");
  Check(!CeilingFootprintRules.IntersectsAboveClearance(3.01,3.10,top,double.NaN,tol),
        "non-finite user gap is rejected");
  Check(CategoryCatalog.CeilingMep.Any(c=>c.Cat.ToString()=="OST_StructuralTendons"&&c.Name=="Арматурные пучки несущих конструкций"&&!c.Default),
        "structural tendons are selectable but excluded by default in ceiling-space check");
  Check(!CategoryCatalog.Mep.Any(c=>c.Cat.ToString()=="OST_StructuralTendons"),
        "ceiling-only structural tendon category does not leak into other MEP checks");
  var linkedCategoryIds=new HashSet<long>{-2001001L,12345L};
  Check(CeilingFootprintRules.MatchesCategory(-2001001L,linkedCategoryIds)&&
        CeilingFootprintRules.MatchesCategory(12345L,linkedCategoryIds)&&
        !CeilingFootprintRules.MatchesCategory(67890L,linkedCategoryIds),
        "linked category matching preserves signed and custom category ids");
  Check(!CeilingFootprintRules.MatchesCategory(null,linkedCategoryIds)&&
        !CeilingFootprintRules.MatchesCategory(-2001001L,null),
        "linked category matching rejects null category or filter");
  Check(CeilingFootprintRules.MatchesCategory(-999L,"Потолки",-2000038L,"Потолки")&&
        CeilingFootprintRules.MatchesCategory(-2000038L,"Ceilings",-2000038L,"Потолки")&&
        !CeilingFootprintRules.MatchesCategory(-999L,"Обобщенные модели",-2000038L,"Потолки"),
        "ceiling category identity accepts stable ID or exact localized name");
  Check(CeilingFootprintRules.CoverageMinZ(0,4)==0&&CeilingFootprintRules.CoverageMinZ(2,-1)==-1,
        "ceiling footprint extends to real ceiling elevation below parent range");
  Check(Math.Abs(CeilingFootprintRules.CoverageMaxZ(3,4,0.05)-4.05)<1e-9&&
        CeilingFootprintRules.CoverageMaxZ(5,4,0.05)==5,
        "ceiling footprint extends above parent range by configured gap");
  var zeroDepth=CeilingMepRangeRules.Resolve(5.05,8.05,5.05,false,3.55,13.05);
  Check(zeroDepth.MinZ==5.05&&zeroDepth.MaxZ==8.05,"zero-offset view depth does not extend 1500 mm below level");
  Check(!CeilingMepRangeRules.Intersects(4.6,4.9,zeroDepth.MinZ,zeroDepth.MaxZ),"previous-storey MEP outside actual view depth rejected");
  Check(CeilingMepRangeRules.Intersects(5.05,5.2,zeroDepth.MinZ,zeroDepth.MaxZ),"MEP at actual lower boundary included");
  var negativeDepth=CeilingMepRangeRules.Resolve(5.05,8.05,4.85,false,3.55,13.05);
  Check(negativeDepth.MinZ==4.85&&CeilingMepRangeRules.Intersects(4.9,5,negativeDepth.MinZ,negativeDepth.MaxZ),"explicit negative depth retained");
  var raisedBottom=CeilingMepRangeRules.Resolve(5.35,8.05,5.35,false,3.55,13.05);
  Check(raisedBottom.MinZ==5.35&&!CeilingMepRangeRules.Intersects(5.05,5.2,raisedBottom.MinZ,raisedBottom.MaxZ),"raised lower plane retained");
  var reflected=CeilingMepRangeRules.Resolve(6.0,8.05,8.3,true,3.55,13.05);
  Check(reflected.MinZ==6.0&&reflected.MaxZ==8.3,"reflected ceiling plan extends depth upward");
  var localRegion=new List<(double X,double Y)>{(0,0),(10,0),(10,3),(3,3),(3,10),(0,10)};
  Check(PlanRegionScopeRules.IntersectsBox(localRegion,1,1,2,2),
        "Plan Region polygon contains an element box");
  Check(!PlanRegionScopeRules.IntersectsBox(localRegion,8,8,9,9),
        "Plan Region polygon rejects boxes in a concave bounding-box corner");
  Check(PlanRegionScopeRules.IntersectsBox(localRegion,2,8,4,9),
        "Plan Region polygon detects edge crossings");
  Check(!PlanRegionScopeRules.IntersectsBox(localRegion,11,1,12,2),
        "Plan Region polygon rejects distant element boxes");
  double sharedOffset=RoomBoundaryProjection.CommonVerticalOffset(10,2);
  Check(RoomBoundaryProjection.AreConnected(1,2,10.25,1,2,10.25,sharedOffset,sharedOffset),"shared room boundary offset preserves adjacent endpoints");
  double nextSegmentOffset=RoomBoundaryProjection.CommonVerticalOffset(10.25,2);
  Check(!RoomBoundaryProjection.AreConnected(1,2,10.25,1,2,10.25,sharedOffset,nextSegmentOffset),"independent segment offsets reproduce the discontinuity");
  Check(RoomNameGroups.FloorMayIncludeCeiling("AR",-2000032,"","AR",-2000032,"ceiling"),"same category and all worksets rejected");
  Check(!RoomNameGroups.FloorMayIncludeCeiling("AR",-2000032,"floor","AR",-2000032,"ceiling")&&
        !RoomNameGroups.FloorMayIncludeCeiling("AR",-2000032,"","AR2",-2000032,""),"distinct floor scopes allowed");
  var categories=new CategorySelectionState();categories.Add("Трубы",true);int changes=0;
  categories.Items[0].PropertyChanged+=(s,e)=>changes++;
  categories.SetItemChecked(0,false);categories.SetItemChecked(0,false);
  Check(!categories.GetItemChecked(0)&&changes==1,"category binding");
  var button=new SettingsButton{Action=SettingsAction.RefreshWorksets,Text="Обновить список"};
  button.Text="Refresh";Check(button.Action==SettingsAction.RefreshWorksets,"typed command independent of caption");
  var parent=new SettingsGroup();var a=new SettingsRadio();var b=new SettingsRadio();
  parent.Controls.Add(a);parent.Controls.Add(b);a.Checked=true;b.Checked=true;
  Check(!a.Checked&&b.Checked,"exclusive radio state");
  var number=new NumericSetting();changes=0;number.PropertyChanged+=(s,e)=>changes++;
  number.Enabled=false;number.Enabled=false;Check(!number.Enabled&&changes==1,"numeric enabled notification");
  var model=new WorksetSelectionState();
  var sources=new[]{("a","АР",(IEnumerable<string>)new[]{"Общий","Архив"}),("b","ВК",(IEnumerable<string>)new[]{"Общий"})};
  model.Load(sources,new HashSet<string>{"Общий"},true);
  Check(model.Excluded().SetEquals(new[]{WorksetSelectionState.Key("a","Общий"),WorksetSelectionState.Key("b","Общий")}),"legacy workset migration");
  Check(model.Models[0].Included==null&&model.Models[1].Included==false,"tri-state model");
  model.Load(sources.Take(1),null,false);model.SetAll(true);
  Check(model.Excluded().SetEquals(new[]{WorksetSelectionState.Key("b","Общий")}),"unavailable model exclusion retained");
  model.Load(sources,null,false);Check(model.Models[0].Included==true&&model.Models[1].Included==false,"unavailable model restored");
 }
}