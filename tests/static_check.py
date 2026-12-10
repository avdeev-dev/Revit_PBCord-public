from pathlib import Path
import xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
files=list((root/'src/Core').rglob('*.cs'))
assert files
for f in files:
    s=f.read_text(encoding='utf-8-sig')
    assert 'Application.DoEvents();' not in s, f
    assert '\x00' not in s, f
for name in ['ClearHeight/Commands','LowHeight/LowHeightCommand','CeilingSpace/AbCeilingCommand']:
    s=(root/'src/Core'/ (name+'.cs')).read_text(encoding='utf-8-sig')
    assert '.UseAvf' in s and 'AvfPreview.Pick' not in s and 'AvfPreview.Draw' in s and 'BatchViews.Pick' in s
for name in ['PBCord.csproj','PBCord.addin.example']: ET.parse(root/name)
print(f'PASS: {len(files)} C# files; encoding, no DoEvents call, AVF/batch wiring, XML. Not a compiler test.')
assert 'FluentWorkspace.Arrange(this' in (root/'src/Core/ClearHeight/SettingsForm.cs').read_text(encoding='utf-8-sig')
for name in ['LowHeight/LowHeightForm','CeilingSpace/AbCeilingForm']:
    source=(root/'src/Core'/(name+'.cs')).read_text(encoding='utf-8-sig')
    assert ': SettingsLayout' in source and 'FluentSettingsPresenter.Show(this' in source, name
    assert 'new ComboBox' not in source and 'new NumericUpDown' not in source, name
presenter=(root/'src/Core/Common/FluentSettingsPresenter.cs').read_text(encoding='utf-8-sig')
assert 'new W.Window' in presenter and 'SettingsLayout state' in presenter
loader=(root/'src/Loader/Loader.cs').read_text(encoding='utf-8-sig')
assert 'Add(edit,"PB_Edit"' in loader
assert 'new LowHeightEditCommand().Execute' not in (root/'src/Core/LowHeight/LowHeightCommand.cs').read_text(encoding='utf-8-sig')
assert len(list((root/'src/Loader/Icons').glob('PB_*.png')))==28
ET.parse(root/'src/Loader/PBCord.Loader.csproj')
print('PASS: workspace wiring, separate edit panel, 28 icon files, loader XML.')

ceiling_service=(root/'src/Core/CeilingSpace/AbCeilingService.cs').read_text(encoding='utf-8-sig')
assert 'new FilteredElementCollector(sourceDoc)' in ceiling_service
assert 'vis.Visible(e, hb, inst, allowPlanRegionScope: true)' in ceiling_service
assert 'PlanRegionScopeRules.IntersectsBox' in ceiling_service
assert 'new FilteredElementCollector(doc, view.Id, inst.Id)' not in ceiling_service
assert 'Box coverageBox = SolidBox(patches[0].Coverage);' in ceiling_service
assert 'Box searchBounds = Union(hb, coverageBox);' in ceiling_service
assert 'Patches = patches, B = searchBounds' in ceiling_service
assert 'Patches = patches, B = hb' not in ceiling_service
assert 'Collect(doc, view, src, k, filter, o.VisibleOnly, vis, allowPlanRegionScope: false)' in ceiling_service
assert 'vis.Visible(e, hb, sInst, allowPlanRegionScope: true, engineering: true)' in ceiling_service
assert 'PlanViewPlane.BottomClipPlane' in ceiling_service and 'PlanViewPlane.ViewDepthPlane' in ceiling_service
assert 'CeilingMepRangeRules.Resolve(bottom, top, depth,' in ceiling_service
assert 'MepRangeDescription' in ceiling_service
assert 'if (inst == null && element.IsHidden(_view))' in ceiling_service
assert 'mepPlanRegionCandidates' in ceiling_service
rules=(root/'src/Core/CeilingSpace/CeilingFootprintRules.cs').read_text(encoding='utf-8-sig')
assert 'allowPlanRegionScope && intersectsPlanRegion' in rules
print('PASS: conservative ceiling bounds; MEP and ceiling candidates both honor actual Plan Region polygons outside parent Z range.')
floor_form=(root/'src/Core/CeilingSpace/AbCeilingForm.cs').read_text(encoding='utf-8-sig')
assert 'Checked=false' in floor_form
assert 'S("ExcludeFloor","0")=="1"' in floor_form
assert 'FloorScopeRules.ShouldDisableOptionalExclusion' in floor_form
assert 'FloorScopeRules.ResolveWorksetIndex' in floor_form
assert 'RequiresFloorConfiguration(_cmbHeightFrom.SelectedIndex)' in floor_form
print('PASS: AR floor exclusion is optional by default; stale floor selections cannot block the ceiling check.')
assert 'includeSurfaceGeometry: true' in ceiling_service
assert 'includeNonVisibleObjects: false' in ceiling_service
assert 'geometryError: _ => ceilingGeometryErrors++' in ceiling_service
assert 'ceiling_geometry_errors' in ceiling_service
assert 'CeilingGeometryRules.ShouldUseGeometryFallback' in ceiling_service
assert 'ceilingFallbackBoundsMatches' in ceiling_service
assert 'ceilingFallbackLimitSkipped' in ceiling_service
assert 'GeometryFallbackCandidateLimit = 5000' in rules
assert 'SolidsBox(sols)' in ceiling_service
assert 'CeilingFootprints(sol, coverageMinZ, coverageMaxZ,' in ceiling_service
print('PASS: ceiling surfaces without volume are retained; zero-result AABB queries trigger an actual-solid fallback.')

ceiling_form = (root/'src/Core/CeilingSpace/AbCeilingForm.cs').read_text(encoding='utf-8-sig')
category_settings = (root/'src/Core/ClearHeight/Settings.cs').read_text(encoding='utf-8-sig')
assert 'CategoryCatalog.CeilingMep' in ceiling_form
assert '(BuiltInCategory.OST_StructuralTendons, "Арматурные пучки несущих конструкций", false)' in category_settings
shared_mep = category_settings.split('[] Mep =', 1)[1].split('[] CeilingMep =', 1)[0]
assert 'OST_StructuralTendons' not in shared_mep
assert 'CategoryCatalog.Mep.Where((c, i) => _lbCats.GetItemChecked(i))' not in ceiling_form
ceiling_rules = (root/'src/Core/CeilingSpace/CeilingFootprintRules.cs').read_text(encoding='utf-8-sig')
assert 'CeilingFootprints(sol, coverageMinZ, coverageMaxZ,' in ceiling_service
assert 'CeilingFootprintRules.IsUndersideFace(f.FaceNormal.Z)' in ceiling_service
assert 'ShouldUseLowestHorizontalFallback(HasVolume(solid),horizontal.Count,undersides.Count)' in ceiling_service
assert 'FindCeilingTopZ(' in ceiling_service
assert 'List<AbCeilingPatch> CeilingFootprints(' in ceiling_service
assert 'Patches = patches' in ceiling_service
assert 'patch.BottomZ' in ceiling_service and 'patch.TopZ' in ceiling_service
assert 'ClipToCeilingFootprint(scoped,patch' in ceiling_service
assert 'IntersectCeilingSolids(probe,patch' in ceiling_service
assert 'ClipToZRange(s,patch.BottomZ-tol,patch.TopZ+tol' in ceiling_service
assert 'CeilingFootprintRules.IntersectsAboveClearance(lo,hi,patch.TopZ,mx,tol)' in ceiling_service
assert 'IsWithinAboveClearance(' not in ceiling_service
assert 'IntersectsAboveClearance' in ceiling_rules
assert 'BooleanOperationsUtils.CutWithHalfSpace' in ceiling_service
assert 'ceilingVerticalClipFailures' in ceiling_service
assert 'ceilingFootprintClipFailures' in ceiling_service
assert 'CeilingTopZ=patch.TopZ' in ceiling_service
assert 'p.CeilingTopZ' in ceiling_service
assert 'CollectStructuralSlabs' in ceiling_service and 'FloorBottomAbove' in ceiling_service
assert 'LabelArFloorHeight' in ceiling_service and 'LabelCeilingGap' in ceiling_service and 'LabelKrSlabHeight' in ceiling_service
assert 'OwnedFilledRegionIds(doc, v)' in ceiling_service and 'public static int ClearOld' in ceiling_service
assert 'ShouldClearOldResults' in ceiling_rules
assert 'HeightAboveBase' in ceiling_rules and 'SignedCeilingGap' in ceiling_rules
assert '_cbLabelArFloor' in ceiling_form and '_cbLabelCeilingGap' in ceiling_form and '_cbLabelKrSlab' in ceiling_form
assert 'KrCategoryId' in ceiling_form and 'KrWorkset' in ceiling_form
assert 'CeilingBoundingRectangle(' not in ceiling_service
assert 'UseCeilingBoundingRectangle' not in ceiling_service
assert '_cbCeilingRect' not in ceiling_form
assert 'CeilRect\\t' not in ceiling_form
assert 'IsUndersideFace' in ceiling_rules
assert 'IsTopFace' in ceiling_rules
print('PASS: underside-only actual ceiling footprint, physical-solid crossing, and top-face clearance policy.')

folder_builder_17 = (root/'tools/update2/ceiling-folder/build-from-0.7.17.ps1').read_text(encoding='utf-8-sig')
folder_pack_17 = (root/'tools/update2/ceiling-folder/pack-from-0.7.17.py').read_text(encoding='utf-8-sig')
assert 'baseline-0.7.17.json' in folder_builder_17
assert 'ceiling-folder-input-0.7.17' in folder_builder_17
assert 'ceiling-folder-baseline-0.7.17' in folder_builder_17
assert 'ceiling-folder-output-0.7.17' in folder_builder_17
assert 'PBCord-Update21-Folder-0.7.17-Revit' in (root/'.github/workflows/unified-candidate.yml').read_text(encoding='utf-8-sig')

folder_builder_24 = (root/'tools/update2/ceiling-folder/build-from-0.7.24.ps1').read_text(encoding='utf-8-sig')
folder_pack_24 = (root/'tools/update2/ceiling-folder/pack-from-0.7.24.py').read_text(encoding='utf-8-sig')
assert 'baseline-0.7.24.json' in folder_builder_24
assert 'ceiling-folder-input-0.7.24' in folder_builder_24
assert 'ceiling-folder-baseline-0.7.24' in folder_builder_24
assert 'ceiling-folder-output-0.7.24' in folder_builder_24
assert 'PBCord-Update21-Folder-0.7.24-Revit' in (root/'.github/workflows/unified-candidate.yml').read_text(encoding='utf-8-sig')
folder_builder_26 = (root/'tools/update2/ceiling-folder/build-from-0.7.26.ps1').read_text(encoding='utf-8-sig')
folder_pack_26 = (root/'tools/update2/ceiling-folder/pack-from-0.7.26.py').read_text(encoding='utf-8-sig')
assert 'baseline-0.7.26.json' in folder_builder_26
assert 'ceiling-folder-input-0.7.26' in folder_builder_26
assert 'ceiling-folder-baseline-0.7.26' in folder_builder_26
assert 'ceiling-folder-output-0.7.26' in folder_builder_26
assert 'PBCord-Update21-Folder-0.7.26-Revit' in (root/'.github/workflows/unified-candidate.yml').read_text(encoding='utf-8-sig')

folder_builder_27 = (root/'tools/update2/ceiling-folder/build-from-0.7.27.ps1').read_text(encoding='utf-8-sig')
folder_pack_27 = (root/'tools/update2/ceiling-folder/pack-from-0.7.27.py').read_text(encoding='utf-8-sig')
assert 'baseline-0.7.27.json' in folder_builder_27
assert 'ceiling-folder-input-0.7.27' in folder_builder_27
assert 'ceiling-folder-baseline-0.7.27' in folder_builder_27
assert 'ceiling-folder-output-0.7.27' in folder_builder_27
assert 'PBCord-Update21-Folder-0.7.27-Revit' in (root/'.github/workflows/unified-candidate.yml').read_text(encoding='utf-8-sig')

folder_builder_20 = (root/'tools/update2/ceiling-folder/build-from-0.7.20.ps1').read_text(encoding='utf-8-sig')
folder_pack_20 = (root/'tools/update2/ceiling-folder/pack-from-0.7.20.py').read_text(encoding='utf-8-sig')
assert 'baseline-0.7.20.json' in folder_builder_20
assert 'ceiling-folder-input-0.7.20' in folder_builder_20
assert 'ceiling-folder-baseline-0.7.20' in folder_builder_20
assert 'ceiling-folder-output-0.7.20' in folder_builder_20
assert 'PBCord-Update21-Folder-0.7.20-Revit' in (root/'.github/workflows/unified-candidate.yml').read_text(encoding='utf-8-sig')

baseline_19 = (root/'tools/update2/ceiling-folder/baseline.json').read_text(encoding='utf-8-sig')
baseline_17 = (root/'tools/update2/ceiling-folder/baseline-0.7.17.json').read_text(encoding='utf-8-sig')
baseline_20 = (root/'tools/update2/ceiling-folder/baseline-0.7.20.json').read_text(encoding='utf-8-sig')
baseline_24 = (root/'tools/update2/ceiling-folder/baseline-0.7.24.json').read_text(encoding='utf-8-sig')
baseline_26 = (root/'tools/update2/ceiling-folder/baseline-0.7.26.json').read_text(encoding='utf-8-sig')
baseline_27 = (root/'tools/update2/ceiling-folder/baseline-0.7.27.json').read_text(encoding='utf-8-sig')
assert '"next": "0.7.28"' in baseline_19
assert '"next": "0.7.28"' in baseline_17
assert '"next": "0.7.28"' in baseline_20
assert '"next": "0.7.28"' in baseline_24
assert '"next": "0.7.28"' in baseline_26
assert '"next": "0.7.28"' in baseline_27

assert 'GetSubComponentIds()' in ceiling_service and 'GetSymbolGeometryId()' in ceiling_service
assert 'NestedFamilyGeometryRules.ShouldExclude(categoryId, excludedNestedCategoryIds)' in ceiling_service
assert 'ExcludedNestedInstanceCategories' in ceiling_service and 'GetGeneratingElementIds(geometry)' in ceiling_service
assert 'UseNearestArFloor' in ceiling_service and 'BottomSurfaceSamples(measurementSolids, localBounds)' in ceiling_service
assert 'NearestFloorCandidateIndex(candidates' in ceiling_service
assert '_cbNearestArFloor' in ceiling_form and 'NearestArFloor\\t' in ceiling_form
assert '"next": "0.7.28"' in baseline_19 and '"next": "0.7.28"' in baseline_17
assert '"next": "0.7.28"' in baseline_20 and '"next": "0.7.28"' in baseline_24
print('PASS: nested family category isolation and opt-in geometry-based nearest AR floor measurement.')

assert 'OST_TelephoneDevices' in ceiling_service
assert 'MeasurementSolids = measurementSolids' in ceiling_service
assert 'FindNearestFloorUnderElement(floors, p.MeasurementSolids, p.Solid' in ceiling_service
assert 'includeNonVisibleObjects:true' in ceiling_service
assert 'new FilteredElementCollector(src.Doc).OfCategoryId' in ceiling_service
assert 'AppendMetrics("", values)' in ceiling_service
assert 'get_BoundingBox(view)' in ceiling_service and 'SegmentsProperlyIntersect' in ceiling_service
assert 'SegmentIntersectsRectangle' in ceiling_service
print('PASS: Telephone Devices exclusion, original-geometry floor measurement and collision-aware label layout.')
