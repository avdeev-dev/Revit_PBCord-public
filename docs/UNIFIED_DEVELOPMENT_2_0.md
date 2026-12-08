# Unified development 2.0 — PBCord integration candidate

Status: integration candidate only. Working branch: `dev/unified-development-2.0`.

## Source integration

The branch now contains a merge of:
- the reviewed PBCord 0.7.19 Alpha source at `faf3db3bed905ab4a82465355217c17e389932c5`, including the 0.7.16–0.7.19 ceiling fixes;
- the previously selected unified-development source at `c2e644952660d8f17bd4fae1fcbce0578c11702b`, including the optional rectangular ceiling-scope work.

The merge preserves the 0.7.19 linked-document collection, linked Element handles, category matching, host/linked MEP collection and Plan Region visibility behavior. It does not replace the source-document logic. The vendored WFAS source pin remains unchanged; no other WFAS repository is modified.

Candidate product version: **0.7.20**. Bootstrap 2.1.0 and Loader 0.7.5 remain unchanged.

## Ceiling-space behavior

The following reviewed fixes are retained:
- 0.7.16: restore the 0.7.8 footprint-derived broad-phase bounds while retaining exact clipping to actual horizontal face loops;
- 0.7.17: include visible MEP elements in local Plan Regions without globally disabling parent view-range filtering;
- 0.7.18: make AR floor subtraction optional by default and recover stale optional floor selections;
- 0.7.19: retain face-bearing surface-only ceiling geometry and add a bounded actual-MEP-solid fallback when the AABB index finds no candidates.

The additional rectangular scope is opt-in and defaults off. In the default mode, the actual ceiling face-loop contours remain the clipping masks. In rectangle mode, transformed Solid bounds define the XY rectangle; only when usable Solid bounds are unavailable does the code fall back to the transformed Revit element BoundingBox. MEP solids are still Boolean-clipped to the selected scope before classification, fills and labels. A bbox-only ceiling can participate in rectangle-mode checking, but no artificial ceiling fill is generated for it.

## Build and update validation

`unified-candidate.yml` runs static checks and the DLL-only Update 2 candidate build for Revit 2024–2027. It also builds the Update 2.1 Folder-source transition package from a pinned, successful 0.7.19 baseline artifact for each Revit year. Bootstrap, Loader and addin are copied byte-for-byte from that pinned baseline.

The Update 2.1 Folder-source path under `PBCord/Alpha` is retained only as a transition bridge for already installed 0.7.17 and 0.7.19 Alpha versions. Separate baseline files pin the exact successful per-year artifacts for each installed version; never install a package against a different seed version. These packages do not promote or publish the Alpha branch. The existing `alpha`, `stable` and `main` refs are not changed by this integration.

## Acceptance status

CI and product smoke tests are required for all four Revit targets. Live Revit acceptance is still pending. Test both the default actual-contour mode and the optional rectangle mode on the user's model, including Plan Regions at different elevations, bbox-only ceilings, room filters and floor exclusion. No Stable publication or main promotion is implied.
