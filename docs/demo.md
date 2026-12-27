# Demo evidence

## Checks performed

- The developer applied the initial migration SQL in the local SQL Server 2022 container. The Documents table had zero rows. The storage key index was unique and the size and hash index was non-unique.

- On 2026-12-24 the Angular 22.3.4 production build passed with CLI 22.3.2, Node 24.19.0 and npm 12.2.3. Both the full npm audit and the production-only audit reported zero known vulnerabilities.
- A fresh NuGet restore succeeded with an empty package directory, the HTTP cache disabled and online certificate revocation checking enabled. The .NET 10 build completed with zero errors and warnings. The live NuGet audit including transitive dependencies reported no known vulnerable packages for either project. The audited dependency versions matched the fresh restore.
- VSTest on .NET 10.0.16 ran 17 passing tests using disposable local directories, EF Core InMemory and a fake S3 client. The offline run skipped the optional live bucket test.
- The developer reported that `OptionalDesignatedReadOnlyBucket` passed in a separate run against a designated S3 bucket. The test listed the `dups-test/` prefix, read candidates and found at least one duplicate group without warnings. Live request counts and timings were not recorded.
- A loopback HTTP scan over three disposable files found two nested and top-level copies, skipped the five-byte singleton and reported three redundant bytes. Requests without the required header or without a source returned 403 and 400 respectively.
- `npm test` in the frontend succeeded. Running `node csv.test.mjs` directly reported two passing tests. They cover partial status, first-row totals, integer precision above the safe JavaScript range, quoting, Unicode and formula triggers.
- An independent Node reference calculation hashed each of the five UTF-8 strings in the [fixture](hashing.md) once with SHA-256 and passed the three matching copies to the application's CSV exporter. The CSV contained three data rows, with nine total and six redundant bytes only in the first row. This exercise used in-memory strings and synthetic locations.
- After workspace writes became available, a temporary .NET 10 project compiled the repository's matching engine, scope checks, local adapter, inventory and byte-count converter without third-party packages. The build produced zero warnings and zero errors. Eight checks passed covering nested files with different bytes, the mixed fixture, source preservation, truncated reads with repeated observations, changed files, link cycles, the entry cap and stream disposal on cancellation.
- The mixed run used two local files in a disposable directory, an in-memory verified archive entry and two synthetic S3 stream factories. The actual frontend exporter processed the serialized .NET snapshot and produced three rows with group totals only on the first row.

| Measure | Node reference, measured | .NET fixture, measured |
| --- | ---: | ---: |
| Archive / local / S3 entries | 1 / 2 / 2 | 1 / 2 / 2 |
| Inventory | 5 | 5 |
| Singletons skipped | 0 | 1 |
| Fresh / reused hashes | 5 / 0 | 3 / 1 |
| Bytes hashed | 17 | 9 |
| S3 list / body requests | No network | No listing in matcher test, one synthetic S3 open |
| Groups / matching locations | 1 / 3 | 1 / 3 |
| Warnings | 0 | 0 |
| Elapsed | 2.81 ms including CSV | 8.657 ms for inventory and matching |
| Peak process RSS | 49548 KiB | 44884 KiB |

These single runs exercise different operations. Compare the byte counts only. Neither timing represents live S3. The separate fake S3 pagination test expects two list calls and two body reads for a different fixture.

## Pending verification

- Verify the API login, translated binary lookup and persistence across restarts using the demo database.
- Browser uploads, cancellation and scans remain unverified.
- The combined local, archive and live S3 demo remains pending. Follow the [setup](../README.md) and [acceptance matrix](testing.md). Run the mixed scan before accepting a second archive copy to keep the five-entry fixture intact. For the S3 portion use pre-existing objects with the bytes shown in the fixture.
- Before multi-client use, add authentication, per-client authorization and storage isolation, replace the process gate with cross-process coordination, and plan recovery for interrupted writes. Reassess filesystem isolation, resource budgets and access to reported paths before considering a network deployment.
