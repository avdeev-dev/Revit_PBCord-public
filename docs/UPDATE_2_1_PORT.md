# Update 2.1

Bootstrap 2.1.0 uses a separate %LOCALAPPDATA%/WFAS/Update21 product/year store. Install or migrate the paired Bootstrap/Loader with Revit closed; retain the Update2 store and never mix Bootstrap hashes. The GitHub source reads the canonical descriptor from `wfas-update-catalog/catalog/Alpha/Revit{year}/latest.txt`, then verifies the matching published GitHub Release, tag commit, asset digest and package identity before installation. Folder remains an explicitly configured, trusted read-only source.

The `dev/update-2.1` branch builds review candidates only. Promotion to `alpha` triggers the four-year build; only after all four jobs pass does the publish job validate and publish the exact core-only Update 2.1 package and update Alpha catalog pointers for Revit 2024–2027. Stable branch and Stable catalog are not modified. Alpha installation still requires the user's explicit approval in WFAS Update. CI and package verification do not replace live Revit acceptance. Real SMB and live Revit acceptance remain pending.


## Unified-development 0.7.20 transition baseline
The unified candidate uses the successful 0.7.19 Alpha Folder-source artifacts pinned in `tools/update2/ceiling-folder/baseline.json` as the exact previous package for building the 0.7.20 Folder-source candidate. This is a migration bridge for an already installed 0.7.19 Alpha updater, not a branch promotion or a Stable release. The baseline commit, workflow run, per-year artifact IDs and SHA-256 digests are pinned; the build verifies each value before producing the next package.


## Direct 0.7.17-to-0.7.20 compatibility package
The unified candidate can generate a second Folder-source package directly from the pinned 0.7.17 Alpha seed. This avoids forcing a user on 0.7.17 through separate 0.7.18 and 0.7.19 installations. The baseline uses the successful 0.7.17 workflow run 48026324428 and exact artifact IDs/digests in `baseline-0.7.17.json`. The existing default baseline remains 0.7.19. Both routes preserve Bootstrap 2.1.0, Loader 0.7.5 and addin byte-for-byte; only the Core DLL changes. Select the package that matches the exact installed Alpha version.


## Direct 0.7.20-to-0.7.21 compatibility package
The unified candidate can generate a Folder-source package directly from the pinned successful 0.7.20 Update 2.1 Alpha seed. The exact commit, run, per-year artifact IDs and SHA-256 digests are recorded in `tools/update2/ceiling-folder/baseline-0.7.20.json`. This is a transition bridge for an already installed 0.7.20 Alpha updater, not a branch promotion or Stable release. Bootstrap 2.1.0, Loader 0.7.5 and addin are copied byte-for-byte; only the Core DLL changes. Select the package only when the installed seed is exactly 0.7.20.


## Direct 0.7.27-to-0.7.28 compatibility package

The unified candidate pipeline pins the successful 0.7.27 Update 2.1 Folder-source artifacts from workflow run 48395340490 (commit 6c92332f33642ef47851bb78e213e5bed81066e0) in `baseline-0.7.27.json`. It can build a direct 0.7.27-to-0.7.28 Folder-source package for each Revit year. Bootstrap 2.1.0, Loader 0.7.5 and addin must remain byte-identical; only the Core DLL changes. Select it only for an exact 0.7.27 installation.
