# Architecture

Keep one deployable .NET 10 API and one Angular project. Separate responsibilities with folders and small types. A single .NET process is enough for this PoC.

## Proposed layout

| Path | Responsibility |
| --- | --- |
| `backend/DuplicateFinder.Api/Endpoints/` | HTTP input validation, response mapping and cancellation |
| `backend/DuplicateFinder.Api/Documents/` | Upload checking, explicit acceptance and listing |
| `backend/DuplicateFinder.Api/Scanning/` | Inventory orchestration, source adapters and warnings |
| `backend/DuplicateFinder.Api/Matching/` | Stream hashing, size filtering, grouping and totals |
| `backend/DuplicateFinder.Api/Data/` | EF Core context, entity configuration and migrations |
| `frontend/` | Angular app with Documents and Duplicate Finder routes |
| `tests/DuplicateFinder.Tests/` | xUnit unit and integration tests |

Angular calls relative `/api` routes through a local development proxy. The API holds all access to SQL Server, the managed archive, local roots and S3. The matching code deals only with metadata, content digests and a way to open a readable stream. Keep AWS response ownership in the S3 adapter.

## Two flows

**Archive an upload.** Receive one file, measure and hash it, look for matching rows, then either warn or create a new managed copy and its row. Follow the [write sequence](database.md). A subsequent scan can reuse that digest.

**Run a scan.** Validate the selection, build one inventory, filter by size, resolve candidate hashes and return a snapshot. Angular renders and exports the same response. Each request is independent. No scan jobs or SQL scan tables are required.

## Configuration

Use normal .NET configuration binding. The names below form the proposed configuration contract. Keep local values out of source control.

| Key | Meaning |
| --- | --- |
| `ConnectionStrings:ArchiveDb` | Dedicated SQL Server development database |
| `Archive:Root` | Absolute path for app-owned files, outside the web root and every allowed scan root |
| `Scan:AllowedRoots` | Explicit local directories the API may read, default empty |
| `Scan:AllowedBuckets` | Explicit S3 bucket names, default empty |
| `AWS:Region` | Region for the PoC test bucket |
| `Limits:UploadBytes` | Proposed default 104857600 bytes per upload |
| `Limits:ScanEntries` | Proposed maximum 50000 inventory entries per request |

Keep the defaults configurable. Validate root separation in both directions. Reject unsafe configurations and never fall back to the current directory or a whole drive. Local-only development should work without AWS credentials. Use the backend SDK credential chain and a read-only identity for selected test buckets. Do not attempt a network call to S3 when S3 is unselected.

## Deployment boundary

Run the API directly on the host for this demo. A containerized API would see its mounted paths. SQL Server may run separately. Bind both web processes to loopback, restrict permitted hosts and browser origins, and use the same-origin development proxy. Reject cross-origin mutations and require a custom request header for upload and scan POSTs. Keep full results out of request logs and shared caches. This trust model is limited to a local development machine.

## Scale boundary

Use a single request per scan and a bounded metadata inventory. Start with sequential content reads. Check cancellation while enumerating and hashing. If the entry cap is exceeded, fail clearly and suggest a narrower selection. Measure duration, bytes hashed and S3 reads before adding concurrency or a background worker.
