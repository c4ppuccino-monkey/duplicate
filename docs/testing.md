# Verification and demo

Use synthetic documents, a disposable test directory and an isolated SQL Server database. Generate source fixtures before starting the scan. Use a fake S3 adapter by default. An optional live test should only list and read a designated bucket containing pre-existing fixtures.

## Acceptance matrix

| Check | Input or action | Expected result |
| --- | --- | --- |
| T01 · R1 | Archive `abc`, restart, upload the same bytes with another name | One persistent row and managed file, then 409 with the first location |
| T02 · R1 | Cancel, confirm the same bytes, then try stale confirmation with changed bytes | Cancel creates nothing. Confirmation creates a second distinct copy. Changed content returns 409 and creates nothing. |
| T03 · R1 | Two simultaneous first uploads of identical bytes without confirmation | One 201 and one 409 under the single-process gate |
| T04 · R2 | Nested directories, same name with different bytes, renamed copies | Only matching content groups together. Every location is absolute. |
| T05 · R3 | Two listing pages, a nested key, a nearby prefix and a folder marker | Both pages are included. Prefix boundaries work. Marker is skipped. |
| T06 · R4–R6 | [Five-file fixture](hashing.md), including one archived copy | One group, three locations, two extra copies, nine group bytes, six redundant bytes. Three fresh hashes, one reuse and one skipped size. |
| T07 · R4–R5 | One local and one S3 file of a size unique within each individual source | One combined group. Filtering one source at a time would fail this test. |
| T08 · R5 | Unique sizes only, then rescan after adding a matching location | First scan opens zero content streams. Second scan finds the new pair. |
| T09 · R5–R6 | Empty files, same-size nonmatches and one location listed twice | Empty files can form a zero-byte group. No false positives or inflated counts. |
| T10 · R6 | Change or remove a candidate during reading, deny access to another subtree | Discard unstable items, show partial coverage and retain valid groups |
| T11 · R6 | Missing archived file, stale modification time, failed S3 condition | No invalid digest reuse. Warnings identify affected locations. |
| T12 · R7 | Export three copies plus another group, Unicode, commas, quotes, newlines and formula-like names | One row per copy. Group totals sum once. Risky cells are escaped. Partial status survives export. |
| T13 · R8 | Compare directory manifests before and after a scan and record fake S3 calls | Same paths, byte hashes and last-write times. No write-capable cloud operation. |
| T14 · R8 | Try a sibling path with matching text prefix, traversal outside an allowed root, a link cycle and an unapproved bucket | Out-of-scope requests fail. Traversal cannot escape or loop. |
| T15 · R6 | Cancel while reading, exceed the entry cap, or fail all sources | Resources released. No misleading successful empty result. |
| T16 · R1 | Simulate staging failure and SQL failure after publication | No false success or overwritten document. Any uncertain published copy is reported for reconciliation. |
| T17 · R4 | Run archive-only after a confirmed duplicate, S3-only with two equal objects and local-only without AWS credentials | Each source works independently with no calls to unselected sources |
| T18 · R5 | Count opens for a large synthetic stream, inject a short read and retry with correct length | Bounded streaming, no accepted truncated digest, correct result on retry |

## Repeatable demonstration

1. Prepare the [example fixture](hashing.md) in a trusted test area. Use the exact three or five bytes shown. A text editor may add a newline. Archive one copy of `abc` through Documents. The generated managed path will differ from the illustrative path.
2. Try uploading it under another name. Show the existing archive path and cancel to keep the five-file inventory intact.
3. Scan the local directory alone. Both files have the same byte count but there are no duplicates.
4. Add the archive and scan again. Expect two matching locations and three redundant bytes.
5. Include the S3 prefix. Expect three matching locations and six redundant bytes. Confirm that the five-byte object had no body read. Export three rows and sum the redundant-bytes column.
6. Compare the original source manifests and check the SQL row count. No scanned document should change or become a new archive record.

## Build and evidence

Run `dotnet build` and `dotnet test` at the solution root after scaffolding. In the Angular project use the checked-in package manager lockfile, run the production build and the noninteractive test script recorded in the README. For database integration, apply migrations to a new test database and verify the actual binary lookup and indexes with SQL Server.

For the demo report, record the source mix, inventory count, singleton skips, fresh hashes, reused hashes, bytes streamed, S3 list and body requests, elapsed time, group counts, warnings and peak memory where available. Compare against a controlled fixture where every file is read once. Do not report synthetic timings as live S3 measurements. Describe any missing integration evidence explicitly.

## Scan modes

Use isolated sibling folders with one shared file under two names, a pair confined to one folder and a nested file. Compare mode should return only the shared group. Disable recursion and verify the nested file leaves the inventory. Select a reference outside both folders with the same bytes as exactly one file. Expect one matching location, then none with unrelated bytes. Check overlapping selection rejection, partial coverage and cancellation. Use the fake S3 client for prefix checks.

## Progress and dashboard checks

Run a scan of two large equal-size synthetic files in an isolated folder. Poll progress using a fresh scan ID and verify increasing byte counts. Cancel and verify the progress endpoint returns 204. Repeat to completion. Check the total streamed bytes against the fixture. Confirm failed reads do not contribute to avoided bytes or count as unique files. Exercise denied S3 access, timeout and cancellation using a fake client. Run `npm test` in frontend for filtering, CSV, URL encoding, byte precision, charts and duration checks.
