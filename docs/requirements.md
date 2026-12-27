# Scope and acceptance criteria

The PoC should answer two questions. Can the archive warn a user about identical content at upload time? Can a read-only scan find every visible copy across selected sources without reading every file?

## Required behavior

| ID | Scenario | Observable result |
| --- | --- | --- |
| R1 | Add a document | The API computes SHA-256 over the received bytes and checks the archive. An accepted upload persists its bytes, metadata and hash. Renaming the same file still triggers the warning. |
| R2 | Scan a local directory | Include files at every depth under the selected directory. Show full absolute paths on the API host. |
| R3 | Scan S3 | Accept a configured bucket with an optional literal prefix. Include all matching current objects across pages. Show the bucket and exact key. |
| R4 | Combine sources | Find matches within each selected source and across their union. Allow archive-only, local-only, S3-only and mixed scans. |
| R5 | Reduce I/O | Skip content reads for unique sizes in the combined inventory. Reuse valid archive hashes. Different bytes of equal length must stay separate. |
| R6 | Report results | Show every matching location, per-copy byte count, copy count, total group bytes and redundant bytes. Preserve partial results with visible warnings. |
| R7 | Export | Produce a CSV of the displayed scan snapshot, including full locations and coverage status. |
| R8 | Preserve originals | Reading a source must never modify its contents or application-controlled metadata. No deletion, move, replacement, tagging or automatic deduplication. |

## PoC decisions

- One trusted user runs Angular and the API on the same computer. Local means the filesystem visible to the API. SQL Server stores the index. S3 is a remote read-only source.
- Explicit uploads create fresh copies under a dedicated local archive root. The original remains untouched. A check against archived records does not require a fresh folder or bucket scan.
- A duplicate warning offers cancel or deliberately archive another copy. Each accepted copy gets a distinct location. There is no implicit overwrite.
- A scan accepts multiple separate local roots and S3 selections plus an archive toggle. Recursion defaults to on. Compare mode requires matches across at least two selections. Reference mode accepts one matching location and never archives the reference. Scan results last only for the current page session.
- Locations represent logical copies. Storage totals are estimates based on byte lengths. Hard links, compression, backing-store deduplication and cloud billing can make actual physical usage differ.
- Empty files participate. Files with matching names or visually identical documents in different formats only match when their bytes produce the same size and SHA-256.

## Deferred

Multi-device access, client identity and isolation, authentication, scheduled scans, persistent scan history, cached hashes for external sources, version history, document similarity, deletion workflows and native Excel workbooks are outside this build. Revisit isolation and authorization before exposing the API to another machine.

See the [test plan](testing.md) for the evidence needed to evaluate integration.
