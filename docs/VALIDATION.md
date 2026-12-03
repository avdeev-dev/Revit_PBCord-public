# PBCord 0.7.1 — automatic acceptance

## Scope and evidence
Full acceptance builds all four supported Revit versions (manual all). A single version is a development check, not full acceptance. Test targets match their CLR families:
2024 net48, 2025–2026 net8.0, 2027 net10.0. Tests run without an installed Revit
and without any production model or user profile.
- HotUpdateSmoke: actual extracted production loader bodies with isolated root,
  clock polling and host substitutes; actual synthetic PBCord assemblies;
  policy, SHA256, active and backup pointers, activation, rejection, duplicate,
  rollback, failed persistence, command failure without replay, queue lock,
  byte and assembly limits. Assemblies cannot be unloaded during the real session.
- PlatformSmoke: pinned vendored geometry, runtime, MVVM, diagnostics and settings
  sources; PBCord legacy profile adapter, observable settings states and
  workset migration. Transaction tests use API-shaped substitutes, not Revit.
- ProductSmoke: deterministic 100k spatial entries and queries; log duration
  and managed memory, not a benchmark of full Revit geometry processing.
- verify_package.py: exact ZIP contents, CRC, add-in identity, SHA256 manifest
  and archive digest. verify_loader_pin.ps1: same loader bytes after a
  core-version-only rebuild with the same compiler/environment.

## Developer Center
Historical compatibility baseline: Developer Center 0.5.6 hot-update development candidate. Current public Core is avdeev-dev/Revit_WSAFCore-public; current compatibility requires retesting.
The producer uses GUID directories and a two-line pending.txt (GUID, Base64 SHA256).
Both producer and consumer use publish.lock. Acknowledgements are atomic:
activated, failed, rolled_back, restart_required.
The producer refuses to replace an unacknowledged request and requires an
identical installed loader binary for hot updates. Full install/restore archives
old active, backup and pending pointers; it restores them if installation fails
and the existing installation rollback succeeds.
The independently pinned loader version is in src/Loader/VERSION.txt.
Any actual loader change requires full installation with Revit closed.
A core contract change also requires a reviewed loader compatibility update.
A session limit of 12 loaded assemblies and 128 MiB of retained core bytes applies;
an individual core above 64 MiB is rejected. These are not total process-memory limits.

## Remaining real-host acceptance
- First full installation, then a different compatible core release without restarting.
- Test Developer Center and Revit together, including multiple open documents,
  loaded links, cancellation, rollback, long checks and shared product installation.
- Validate Revit geometry and model transaction semantics on control models,
  WPF layout and bindings at 100–200% DPI, keyboard and repeated dialog lifecycle.
- The active settings workflows use view state, typed commands and a WPF presenter;
  archived ClearHeight and layout metadata are retained for compatibility.
- Do not silently publish Stable. This is a development candidate.

## 0.7.1 stability candidate
- Active checks revalidate the original document and plan after modal interaction and before opening a batch, and revalidate each selected plan before processing.
- Editing shares the operation gate and revalidates the selected generated elements after confirmation. The progress window is disposed once, including cancellation.
- ProductSmoke checks changed/closed document, changed view, foreign/template/invalid view and read-only/open-transaction cases using simulated host objects. This does not substitute for real Revit tests.
- Loader and vendored WFAS source are unchanged; actual loader SHA256 compatibility must still be verified per build.

- Settings presenter uses independent, idempotent cleanup steps; detaches window/workspace/selector events and clears bindings even when one cleanup step fails. Selector snapshots reject stale selections, including a rebuilt list with identical display labels, and resynchronize the actual visual index without rebuilding unchanged options. Added pure state and cleanup regression checks; real WPF host acceptance remains required.

- Modal settings now reuse scalar category/workset data per document and category. Explicit workset refresh invalidates the cache, dialog close clears it, and numeric cache counters/collector time are written to run diagnostics. Link instances are grouped by type in one pass. Geometry and analysis collectors are unchanged. Memo tests cover reuse, isolation, failed reads, refresh and independent windows. Real-model performance is not yet measured.

- Geometry pass: cancellation checks added in grid traversal, geometry object and solid loops; cooperative cancellation propagates instead of being swallowed by extraction or zone-union fallbacks. Progress presentation is rate limited to one update per 100 ms while each checkpoint still checks cancellation. Ceiling candidate count no longer retains a redundant candidate list. Diagnostics record solid-cache hits, misses, reference count and managed-memory samples at indexing and geometry stages. No changes to geometry rules or cache identity; retained native Revit memory is not bounded by the managed samples. Native API calls remain individually non-interruptible. Real host equivalence/performance and CI remain pending.

- Batch view picker migrated from WinForms to a modal WPF window using the pinned WFAS palette and controls. View eligibility, ordering and active-view default are preserved; search filters labels without removing selected views, and empty selection is not confirmed. UI rows contain only an original list index, label and selection state. Virtualized list, explicit subscriptions/bindings cleanup and pure selection/search checks added. Real host DPI, focus and keyboard acceptance remains pending.

## Economy and local build
See [BUILD_LOCAL.md](BUILD_LOCAL.md). The common validation entry point is tools/validate-revit.ps1; the local wrapper preserves packages and per-version manifests outside the source tree. No hosted build is triggered on a development push. These workflow changes and local scripts require a real Windows acceptance run.
