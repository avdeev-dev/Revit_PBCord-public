# Scope
The extracted storage probe retains the real loader storage and lifecycle code and the runtime and PE contract policy. It excludes the separate unaccepted public candidate method and does not define REVIT2024: all test targets use the actual PE reader, including net48 with a pinned metadata reference and the WFAS_METADATA_WORKER compilation symbol. This is a synthetic PE/storage test, not a test of the Windows MetadataWorker process, installed Revit, or signed activation. The production loader is unchanged. The Windows build and fixture runtime still require execution.


The host also compiles the actual SimpleUpdateApproval implementation. Separate synthetic five-line queue tests cover missing approval, wrong baseline hash, activation, restart recovery and rollback to the installed baseline. No Revit or external PEReader execution is inferred from this fixture.
