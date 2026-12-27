# Duplicate File Finder

Build a single-machine proof of concept for an archiving system. Follow the current user request and keep each change small enough for a developer learning .NET to review. This repository starts as a specification. A request to review or edit documentation does not authorize building the app.

## Start here

Read [requirements](docs/requirements.md) and the relevant [implementation milestone](docs/implementation.md). Inspect the current tree and existing changes before editing. Preserve unrelated work. For a request to build the entire PoC, work through the milestones in order. For a named milestone, stay within its scope.

| Work | Read before editing |
| --- | --- |
| Project layout, configuration or dependencies | [Architecture](docs/architecture.md) |
| Upload, SQL Server or migrations | [Database](docs/database.md) and [API](docs/api.md) |
| Matching, streaming or storage totals | [Hashing](docs/hashing.md) |
| Local traversal, archive lookup or S3 | [Scanning](docs/scanning.md) and [hashing](docs/hashing.md) |
| HTTP, Angular or CSV | [API](docs/api.md) and [frontend](docs/frontend.md) |
| Any behavior change | [Acceptance tests](docs/testing.md) |

## Rules that apply across the project

- Use .NET 10 Web API, EF Core with SQL Server, Angular with TypeScript, AWSSDK.S3 and xUnit. Start with one API project and one Angular app. Use the platform SHA-256 implementation.
- Keep the API and UI on loopback. The API owns filesystem, SQL and AWS access. Never accept cloud credentials from Angular or commit secrets, private paths, real documents or exports.
- Scan sources are read-only. Never create, overwrite, rename, move, delete, tag or restore anything in a scanned folder or bucket. Do not implement cleanup actions for duplicates. Only explicit archiving may create a new permanent document in the separate managed store.
- Hash every accepted upload on the server. Persist its full digest and byte count. Check duplicates before committing. A warning must leave the user free to cancel.
- For scans, deduplicate locations and combine metadata from all selected sources before filtering by byte count. Stream only candidates needing a hash. Compare the full digest. A filename, extension, ETag or file size alone cannot establish a match.
- Keep scan data temporary. Show full locations, count redundant bytes once per group and surface incomplete coverage. Never report a failed scan as a clean result.
- Keep matching independent of HTTP, filesystem paths, Angular and the AWS SDK. Pass cancellation through I/O, dispose streams and avoid unbounded parallelism. Prefer straightforward services over extra frameworks.
- Use isolated test fixtures. Do not scan the developer's home, work archives, real buckets or production databases to test changes. Live integration checks require an explicitly designated test resource.

## Before finishing

1. Run the relevant builds and tests in [the verification guide](docs/testing.md). Test the failure path as well as the success path. Never claim an unrun check passed.
2. Keep API examples, schema, setup steps and tests consistent with the change. Record actual tool versions and runnable commands in the README as the implementation lands.
3. Summarize changed files, design choices, checks run and any blocked checks. Include a short manual verification step. Leave unrelated refactors and later milestones alone.
