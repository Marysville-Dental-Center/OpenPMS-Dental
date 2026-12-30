# Reports

Audits, validation runs and dated reviews. Each records the repository as it was then, with the names and paths of that time; what was
done about it is in the port notes it names.

| Report | What it covers | Follow-up |
|---|---|---|
| [third-party-binaries-audit.md](third-party-binaries-audit.md) | Every third-party file the program ships, its licence and source | Kept current with each release |
| [launch-checks-3b.md](launch-checks-3b.md) | The owner's checklist for the first releases on 64-bit .NET 10: what no automatic test could check | Done or recorded there; no release needs it now |
| [m1-validation-report.md](m1-validation-report.md) | The adoption rehearsal of milestone M1 (switch gate M1-Z), as run | The [adoption runbook](../admin/adoption-runbook.md) |
| [2026-11-01-organization-review.md](2026-11-01-organization-review.md) | Every project, its dependencies, dead projects and leftovers, and a proposed target structure | Cleanup done by ORG-CLEANUP, BIN-A and BIN-B; the after-v0.0 restructuring (section 5d) is still open |
| [2026-11-01-rename-inventory.md](2026-11-01-rename-inventory.md) | What the rename of the internal code names could break, and the proposed mapping | REN-PROOF and RENAME |
| [2026-11-01-release-readiness.md](2026-11-01-release-readiness.md) | Binaries, licences and installer needs for v0.0 | BIN-A, BIN-B, REL-FILES, RDL-SRC and the v0.0 release |
| [2026-11-29-scribe-benchmark.md](2026-11-29-scribe-benchmark.md) | The dictation models on the GPU and the CPU: speed, memory and word errors on synthetic dental dictation (SCRIBE-0) | The default model, large-v3 q5_0, for SCRIBE-1 ([scribing.md](../specs/scribing.md)) |
| [2026-11-02-dicom-codecs-research.md](2026-11-02-dicom-codecs-research.md) | Every way the 32-bit program could decode compressed DICOM, checked by a second pass | fo-dicom dropped for the in-house reader; decoders deferred (roadmap, Later) |
| [2026-12-12-performance-study.md](2026-12-12-performance-study.md) | Where the program's time goes: start-up, module switches, common windows, queries, the UI thread and the OpenPMS API calls, measured on synthetic databases, with ranked improvements | Not yet scheduled |
| [2026-12-20-gallery-pictures-without-a-desktop.md](2026-12-20-gallery-pictures-without-a-desktop.md) | Why WPF pictures for galleries need a connected desktop and the WinForms and PrintWindow ones do not, what was tried to draw WPF without a display, and the XPS route that works | Not built (owner, 2026-12-20) |
