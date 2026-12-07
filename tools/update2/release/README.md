# Update 2.1 release procedure

Commits on `dev/update-2.1` create review artifacts only. When the owner promotes a candidate commit to the existing `alpha` branch, the candidate workflow runs the four-year matrix again. Only after all four jobs pass does the Alpha publication job validate the exact run, folder-kit provenance, release descriptor, package allowlist, CRC, inner and outer SHA256, Bootstrap/Loader/Core assembly identities, and the exact 0.7.8 Update 2.1 baseline used to preserve Bootstrap and Loader bytes. It then creates or verifies the published prerelease `vM.m.p-alpha` and updates the dedicated `wfas-update-catalog` branch for Alpha/Revit2024–2027.

This Alpha path exists to make explicitly requested test builds discoverable by the WFAS Update 2.1 GitHub source. The release notes clearly mark live Revit acceptance as pending. The user must still select Alpha and explicitly approve installation in WFAS Update. It never writes the Stable branch, Stable releases or Stable catalog pointers.

Stable remains a separate release gate: live Revit acceptance, exact successful four-year CI at the Stable branch SHA, byte-identical promotion of the accepted Alpha package, explicit `REVIT_ACCEPTED` attestation, draft review and manual publication. Do not reuse a version/tag or silently rebuild a released version. No synthetic hot/full test fixtures enter release assets.
