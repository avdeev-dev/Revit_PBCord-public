# WFAS Platform source snapshot

Repository: avdeev-dev/Revit_WSAFCore
Commit: fbb0eb54e6cce73c2a20cae58c30e8443bcf262e
Experimental source import. Existing PBCord controls remain active until migrated and tested. First installation requires restart; no hot-update compatibility claim.

Applied upstream namespace fix: a71532d008e42e73ca7ca6e329f81818b1910532.

Active pilot: workspace, inline selector, color/level dialogs, model rows, workset state/view and numeric state used by LowHeight and AbCeiling. Legacy types retained pending reference audit. No geometry algorithm changes.

Geometry grid upstream: c8d155026f146795ee7601d3d76d87d6556eec1f. All three height checks now use shared XY grid and host bounds transform. Exact Revit solid operations remain local. Candidate order and duplicate filtering retained; no performance or runtime equivalence claim before testing.

Geometry additions: clustering upstream 6ee33d0ab34e5580156b025616f286b315825df4; grid safety upstream 7e2707683df78f84b5efb31a3a58644acbaf903a. Explicit source/instance cache keys; timing and counts. Grid rejects ranges over 1,000,000 cells or 10,000,000 total references, rather than silently dropping candidates. Limits require real-model validation. Exact solid algorithms unchanged.

Runtime/Revit: checked synchronous batch (4af4668b4d700117a66b75b8101496ccb3b433d8) active in both height commands. Deferred signal rejection (59ff30f92164092a502d261fec406966b282a4c8), dispatcher adapter (0c7956ae22128d3337df80627de5aa0c5a698922) vendored but not activated. No async Revit API, no group spanning callbacks, cancellation UI remains disabled pending runtime tests.

OperationGate upstream 958308ff1eeadb2ab84b4ae3f175bdb4f36b0d01; active checks use exclusive leases and batch token checkpoints. Cancellation UI not enabled; queue not active. Hot contract 2 requires paired loader/core installation and one restart; old loader rejects new core. CI staging cleanup retries transient failures.

Progress pilot: shared STA presentation window a7e0938f1f84d6ba58d6e9f86b3cf0b9f33a210b, cooperative lease cancellation fe1bf23245bad0c0cf44d43e72e09dcab9caf152. Two ribbon checks use scalar progress and polling checkpoints; no Revit API on UI thread. Legacy ClearHeight retains old progress. Runtime tests required for window lifetime, focus, cancellation and rollback. ExternalEvent queue remains inactive.

Diagnostics pilot: RunDiagnostics upstream d0a30b0d8334829898132a032976cc45fa188a32. Both active checks record fixed codes and numeric metrics to local TSV, 30-day retention, best-effort writes. Memory samples are process-wide. No raw model names, paths or exception messages in new reports. Legacy ClearHeight and crash logging unchanged. No diagnostics viewer yet.

Diagnostics follow-up: fixed-format code validation and report location upstream e8de005b905b150c23483364fdfb59042864f67f; lifecycle smoke tests bba83c3e5448008be6b6d631b313a610ea5fcda0. Result dialogs open local report folder. ClearHeight Execute is disabled; archived implementation intentionally untouched. Legacy CrashLog remains separate; no integrated report viewer or runtime performance validation.

MVVM pilot: SettingsNode observable properties and toggle notifications; presenter binds availability/hint and routes confirm/cancel via RelayCommand. NumericValidation upstream 650fdbb87a32b60411b915ab455cf9c064e11bd5, tests bf713ca508c391eb8025a7b0959d9af57dfa1f7b. Existing refresh/event logic retained for dependent settings. Not a complete ViewModel migration.

MVVM second pass: NumericInput upstream 4e63bdd04b6fe670908d8f4c531fe75cf6ea4333, smoke tests 91de75e64a09e6b4d30b4b7563ead50348c81574. Shared presenter binds category, numeric and text inputs, labels and choice availability. Existing cascading choice and radio event handling retained; full domain ViewModel separation not yet complete.

MVVM selector follow-up: d46a04c6f4494f7d86a4fb0e94039b5ca5168b97, 51b4d65c00cb1e5d0e3573e90cbfefbdb81f9b1f and 62bfc58a834540c5aec227c5d00190b2efd9e58d. Coalesced choice notifications, stale selection guard and dialog subscription cleanup. Remaining manual refresh for numeric availability, radio buttons, worksets and custom buttons; separate domain ViewModels not yet implemented. Revit UI acceptance required.

MVVM completion pass: LowHeightViewModel and AbCeilingViewModel own settings state and acceptance; compatibility forms delegate rendering through SettingsDialogDefinition. ISettingsInteraction isolates window operations. Numeric availability notifications upstream 0ea88164b7cb456a60bbb49e4b3038aeb7d2791c. Global presenter Refresh removed; targeted workset refresh and custom selector adapters remain. Revit API collection remains synchronous in ViewModels. Runtime UI acceptance and final CI required.

Settings: AtomicSettings upstream 8625a056889e73a90237a822d5c27e4de59d5775 and 909d214fd465bd43cef2afc6ae33694bc3778db7; smoke tests 2dcf4aec43c3334057a55395ddfe92bff1f34df8. Legacy paths retained; WFASFormat 1 marker, unversioned files accepted, unsupported versions rejected by adapter. Structural validation only; invalid primary quarantined on validated write, existing backup retained. Single writer, legacy exception handling and unloaded-link retention remain limitations.

Settings follow-up: WorksetSelectionState upstream 941ce2702199fe90e5684d7228b0cca0697d8ef2 retains unavailable model-qualified exclusions. AtomicSettings upstream 30e5bd972a5135b4a24b4364e6a9602a6fa0af11 adds cooperative exclusive writer lock and best-effort retention of three corrupt copies; tests d4db5463cc3b952ecdadd13ebcc86c6a8bff4610. Check ViewModels retain unloaded Src records and warn on save errors; link settings trace save errors. Structural plus Src/SetByHost validation. Remaining: full semantic validation, legacy name-only unloaded exclusions, stale concurrent snapshots, import/export UI and Revit acceptance. No claim of full settings completion until verified.

Optimistic settings persistence: AtomicSettings upstream d63972c757a3c5cc38e14cd13982c08078346663; conflict smoke tests 76421e51fd95a678281df561e207254cf10ca7cc. Per-instance snapshots in both check ViewModels and LinkSettings; failed reads prevent saving. Added flag, numeric, mode and RGB validation. Import/export and exact model-dependent validation remain pending.
