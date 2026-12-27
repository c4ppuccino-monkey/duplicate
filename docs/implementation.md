# Implementation plan for Codex

Each milestone should end with working checks and a short explanation of the decisions made. If building the entire reference version, proceed in order. If implementing a single milestone, stop at its exit criteria.

## 1. Matching engine

Read [architecture](architecture.md) and [hashing](hashing.md). Create the solution, .NET 10 API project and xUnit project. Use in-memory metadata and stream factories to exercise grouping before adding real adapters. Expose counters in the result and observe stream opens in tests.

**Exit** — The five-file example passes. The unique-size S3 stream is never opened. Identical bytes under unrelated names match. Equal-sized different bytes stay separate. Record actual build and test commands.

## 2. Document archiving

Read [database](database.md) and [API](api.md). Add EF Core SQL Server mappings, the initial migration, the managed archive store and document endpoints. Implement duplicate warning and confirmation. Add sample configuration with placeholders and setup instructions for an empty database.

**Exit** — Send the same bytes under two names. The warning leaves one row and one managed copy. Explicit confirmation creates a second. Restarting the API preserves lookup behavior. Demonstrate that failures do not overwrite an accepted file.

## 3. Local and archive scans

Read [scanning](scanning.md). Add recursive local metadata enumeration, path validation and archive inventory. Connect the scan endpoint to the matching engine. Propagate cancellation and report incomplete coverage.

**Exit** — Verify nested paths, local-only, archive-only and combined results. Match one local file with one archive entry even when each is the only file of that size in its source. Confirm the source tree remains unchanged.

## 4. S3 integration

Add AWSSDK.S3 and the bucket/prefix adapter. Exercise paginated listing and conditional streaming reads with a fake client. Add an optional read-only smoke test against a designated test bucket.

**Exit** — A match spans listing pages. A cross-source pair appears in one group. The unique-sized object never receives a body request. Local-only requests still work without AWS configuration.

## 5. Angular and CSV

Implement [both pages](frontend.md), a local proxy, typed requests, error states and export. Keep the frontend independent of AWS and SQL credentials.

**Exit** — A user can cancel or accept a duplicate upload, run a mixed-source scan, inspect all locations and export the same groups. CSV sums agree with the screen. The frontend build and relevant tests pass.

## 6. Evaluate the PoC

Run the [demo and acceptance checks](testing.md). Update the README with prerequisites, exact versions, setup, migrations, launch commands, configuration samples and known limits. Include a concise demo report with measured results and any skipped live integrations.

**Exit** — A second developer can run the demo from the README. The report identifies which tests used real services and which used fixtures. It explains the remaining work for a multi-client archive without implementing it.
