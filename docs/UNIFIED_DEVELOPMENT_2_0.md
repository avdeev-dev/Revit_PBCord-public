# Unified development 2.0 — PBCord integration candidate

Status: integration candidate only. Working branch: dev/unified-development-2.0. Owner decision 2026-12-07/08: one main branch, no Alpha/Stable branches or update channels. Historical references below are source provenance or legacy Update2 packaging, not current channels.

## Source integration

The branch integrates:
- reviewed PBCord 0.7.19 source snapshot (historically labelled Alpha) at `faf3db3bed905ab4a82465355217c17e389932c5`, including ceiling fixes 0.7.16–0.7.19;
- the previously selected unified-development source, with the rectangle-scope experiment now removed.

Linked source-document collection, linked Element handles, category matching, host/linked MEP collection and Plan Region visibility behavior remain in place. The current WFAS Core source pin is d3bb31870f36d90076599ba5640df67ca7033c76; other product repositories remain independent.

Candidate product version: **0.7.28**. Bootstrap 2.1.0 and Loader 0.7.5 remain unchanged.

## Ceiling-space behavior

The 0.7.21 correction addresses two false-positive classes observed in live Revit:

1. **Plenum elements classified as crossing the ceiling.** The previous implementation used the full ceiling Solid Z envelope as the ceiling plane and classified an MEP part as crossing whenever its bounding range fell between those extrema. A family can contain unrelated geometry or vertical extents that are not the visible ceiling surface. The new implementation derives the underside from downward-facing horizontal faces; if a surface-only ceiling has no reliable face orientation, it falls back to the lowest horizontal face. The upper face is found separately from overlapping upward-facing planar faces. The element BoundingBox is not used as a substitute for either face.
2. **Elements outside the modeled ceiling footprint.** The optional rectangular XY mode and BoundingBox fallback are removed. Only actual underside face loops generate coverage masks. The exact Boolean clip is applied before classification, fills and labels.

MEP geometry is now divided vertically after the actual XY footprint clip:
- below: only the portion below the underside plane;
- crossing: the actual Boolean intersection with a volumetric ceiling, or a narrow 1 mm plane band for a surface-only ceiling / plane-touch fallback;
- above: only the actual element portion intersecting the user-configured vertical zone above the actual upper face; an element may also cross the ceiling or extend below it, but geometry outside this zone is not filled.

Elements that are merely inside a ceiling family's broad Z bounding envelope but do not physically intersect its volume are not classified as crossing. A long element crossing the ceiling no longer causes its entire above-ceiling portion to be filled as a crossing segment.

## Retained reviewed fixes

- 0.7.16: restore footprint-derived broad-phase bounds while retaining exact clipping to modeled ceiling contours.
- 0.7.17: include visible MEP elements in local Plan Regions without globally disabling parent view-range filtering.
- 0.7.18: make AR floor subtraction optional by default and recover stale optional floor selections.
- 0.7.19: retain face-bearing surface-only ceiling geometry and add a bounded actual-MEP-solid fallback when the AABB index finds no candidates.

## Build and update validation

`unified-candidate.yml` runs static checks and the DLL-only Update 2 candidate build for Revit 2024–2027. It also builds Update 2.1 Folder-source transition packages from pinned successful 0.7.17, 0.7.20, 0.7.24 and 0.7.26 baseline artifacts. Bootstrap, Loader and addin are copied byte-for-byte from the matching installed baseline.

Never install a transition package against a different seed version. These are legacy Update2 transition packages, not part of the current Update3 release stream.

## Acceptance status

CI and product smoke tests are required for all four Revit targets. Live Revit acceptance is still pending. Test:
- a basic ceiling with a nonrectangular underside contour;
- a family whose overall BoundingBox extends above/beyond its actual underside;
- MEP fully in the plenum, below the ceiling, crossing the ceiling body, and outside the footprint;
- the user-configured above-ceiling gap disabled/zero, enabled at a small value (for example 20 mm), and enabled at a larger value;
- surface-only ceilings, multiple/disjoint ceiling solids, linked/mirrored models, local Plan Regions at different elevations, selected-area mode, room filters and AR floor exclusion.

No release or main integration is implied.


## Ceiling Plan Region and false-positive correction — 0.7.22 candidate

- Replaced AABB-prism Boolean clipping in `ClipToZRange` with two horizontal `BooleanOperationsUtils.CutWithHalfSpace` operations. Revit 2024 API exposes this method; the positive half-space is defined by the plane normal. Each failed cut is isolated to the affected geometry portion, recorded in diagnostics, and skipped without aborting the whole check.
- Ceiling underside geometry is now retained as independent `AbCeilingPatch` records. Each patch keeps its actual source solid, underside face loop, XY bounds, underside elevation and nearest overlapping top-face elevation.
- MEP portions are clipped and classified against each patch's own local elevations. This prevents a multi-height ceiling family from applying the lowest underside / highest top face to every part of its footprint.
- A lowest-horizontal-face fallback is now permitted only for surface-only geometry. A volumetric element with no downward-facing horizontal face is rejected as a ceiling footprint source.
- Room-filter scope and above-ceiling labels use the local patch elevations.

CI/static/product-smoke evidence is not live Revit acceptance. Manually test a Plan Region with an elevated ceiling, multiple disjoint ceiling heights within one family, actual holes/voids, no-ceiling gaps between patches, a surface-only ceiling, and a complex fitting intersecting the underside. Confirm that one invalid solid no longer cancels other valid ceiling checks.


## 0.7.23 — independent label metrics and stale-result cleanup

Text notes can independently include the vertical height from the element bottom to the selected AR floor top, the signed offset from the actual local ceiling top face to the element bottom, and the height from the element bottom to the underside of the nearest selected structural slab above it.

The structural source is selected separately by linked model, category and workset. Slab solids are transformed into host coordinates; the nearest underside is resolved by a vertical ray through actual solid geometry, not an element bounding-box elevation.

Result replacement discovers PBCord-owned FilledRegions by their dedicated type prefix in the current view in addition to stored Extensible Storage IDs. If a valid check finds no ceiling targets, the existing delete-old option is honored and stale results are cleared. Room-filter mode and an explicitly disabled deletion option continue to preserve existing results. Area mode retains results outside the selected rectangle.

Static and product-smoke regression tests cover distance direction and cleanup selection. CI and live Revit acceptance are still required; no release or main integration is implied.

## 0.7.24 — user-configured above-ceiling clearance interval

The above-ceiling value defines a real control zone above each patch's actual top face; it is not a fixed tolerance. Classification detects any intersection between an MEP solid and that zone, including the upper part of an element that also crosses the ceiling. Only the portion inside the configured zone is filled. A fully above-ceiling element outside the configured gap is ignored. Below-ceiling and physical crossing classifications continue to use the actual underside plane, ceiling solid, and modeled footprint. The independent text-note gap metric is unchanged.

## Update3 first-install pilot

The separate Bootstrap adapter and channel-free pilot installer use Core source pin 0d89fa9b6e1b19473e7bea6800287feb15ca1864. The primary manifest and engineering code remain unchanged. Legacy Update2 build scripts remain available; a separate Update3 pilot workflow produces first-install artifacts while the legacy unified candidate workflow remains available for existing installations. Joint live acceptance is pending. The pilot refuses existing installations.

## 0.7.25 — finite MEP view-range correction

Respect explicit bottom/depth at the associated level and above it, instead of silently allowing 1500 mm below it. Scope the change to MEP visibility; preserve modeled ceiling discovery, geometry, labels, user clearance, Plan Region fallback and result cleanup. Actual view visibility remains subject to live Revit acceptance, including prior linked collector identity limitations.

## 0.7.26 — structural tendon category in ceiling-space check

Add `OST_StructuralTendons` ("Арматурные пучки несущих конструкций") to the ceiling-space category selector only. Default is off. Existing profiles remain opted out. The generic MEP catalog for other PBCord checks is unchanged. ProductSmoke verifies both availability and isolation from the shared category list.

A historical Update 2.1 candidate pipeline produced a 0.7.24 Folder-source transition package for users on that exact baseline. The former Alpha label is historical only; it is not a current release channel.


## 0.7.27 — nested family category isolation and nearest AR floor experiment

- The ceiling-space category selector exposes `OST_StructuralTendons` as an opt-in category. The geometry collector now applies the selected-category policy inside parent family geometry: unchecked nested family categories are omitted from the parent equipment solid, while the parent `OST_MechanicalEquipment` geometry remains available. Shared nested instances are checked through subcomponent/generating-element relationships; non-shared nested instances are classified through their symbol geometry identity. Unknown geometry is retained conservatively.
- Added an opt-in checkbox for experimental AR floor measurement. The existing single center-point ray remains the default. When enabled, PBCord samples the actual downward-facing faces of the clipped element solid, ray-casts to the selected AR floor geometry at those points, and chooses the smallest valid vertical gap. It does not use element LevelId or substitute a lower floor when no floor is found under the sampled geometry.
- The option applies to both the primary floor-based mark height and the separate `от пола АР` text-note value. It is off by default and stored independently in the existing PBCord profile.
- ProductSmoke and static checks cover nested-category policy, nearest-floor selection, and profile/UI wiring. Revit 2024–2027 CI and live model acceptance are still required; no Stable promotion is implied.


## 0.7.28 — work-zone category, actual AR floor height and label collision layout

- Explicitly exclude nested `OST_TelephoneDevices` geometry from selected parent equipment solids. This covers Revit work-zone families that are not exposed as Mechanical Equipment subcomponents. Parent equipment geometry and all other selected geometry remain available; unknown categories are retained conservatively.
- Each detected ceiling part retains a reference to its pre-ceiling-clipping geometry (after the same room and optional AR-floor scope). The experimental nearest-floor measurement samples downward-facing surfaces from this source geometry but restricts samples to the XY bounds of the particular detected part. It no longer measures an artificial bottom face created by clipping at a ceiling plane.
- AR floor collection remains document-scoped, not view-scoped, and now explicitly requests non-visible family geometry. Hidden-by-view and out-of-view-range floors remain eligible when their source model/workset is loaded and selected.
- Additional text-note metrics are placed on separate lines. The drawing pass measures actual Revit TextNote bounding boxes before placement, searches a wider deterministic set of positions, and scores candidate leader segments against existing text boxes and previously placed leaders. Text collisions are avoided first; leader crossings are minimized when a collision-free route exists.
- ProductSmoke covers Telephone Devices exclusion policy, multiline metrics, rectangle collision, leader crossing and leader-through-text rules. Live Revit acceptance is still required for linked floors, family geometry and dense annotation views. Bootstrap 2.1.0 and Loader 0.7.5 are unchanged.


## Decision update — 2026-12-10

The owner has cancelled Alpha/Stable branches and channels. Use one main branch and one release stream. All older channel wording in this file is superseded. Current candidate version is 0.7.28. Update3 first-install workflow run 48580420945 passed 4/4 Revit-year jobs, and the unified Update2 candidate run 48580420960 passed 4/4. These are CI results only; live Revit acceptance remains pending.

## ToolsRegistry integration — 2026-12-10

PBCord Loader now vendors the shared WFAS.ToolsRegistry ToolRegistry.cs source from public Core commit d3bb31870f36d90076599ba5640df67ca7033c76. PB_Low, PB_Ceil and PB_Edit are Stable; PB_Update is Service; PB_Clear, PB_Back and PB_Info are Retired. The Work mode registry filters retired ribbon controls. The shared ToolsRegistry and Update3 source snapshots are pinned to public Core. PBCord Update3 first-install CI passed before the latest no-metadata cleanup; the latest run is revalidating. Live Revit acceptance remains pending.


## Simple hot update — 2026-12-10

PBCord PortRuntime now uses the same simple Update3 gate as WFAS_Calculations: Bootstrap verifies the package SHA256 and built-in AssemblyName/Version identity, then runtime validates the command set during activation. No MetadataWorker, Metadata48 or PEReader gate is used by the Update3 route. Legacy Update2 code is retained only until clean-install acceptance.
