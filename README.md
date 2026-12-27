# Duplicate File Finder

A local .NET API and Angular app for checking uploads against an archive and finding exact copies across local files, archived records and S3. Scans are read-only. Only an accepted upload adds a managed copy.

## Run from source

Clone the repository or extract the source ZIP. Open a terminal in the folder containing `DuplicateFinder.slnx`. No packaged executable is required.

| Goal | Start here |
| --- | --- |
| Windows with PowerShell | [Install SQL Server Express LocalDB, migrate and launch](docs/windows.md) |
| Linux with Bash | [Run a folder scan without SQL](#local-only-quick-start) or [set up SQL Server on Ubuntu](#linux-setup-with-sql-server) |
| Amazon S3 on either system | [Grant read-only access, sign in and set the bucket and region](docs/aws.md) |
| Publish the source | [Upload to a new GitHub repository](docs/github.md) |

Local scans need only the API and frontend. Documents and archive scans also need SQL Server and a dedicated archive folder. Only S3 scans need AWS access. Open [Duplicate Finder](http://127.0.0.1:4200/duplicates) or [Documents](http://127.0.0.1:4200/documents) after starting both services.

**Verification status** — The dashboard update passed 25 offline xUnit tests and seven frontend tests. The .NET and Angular production UI builds succeeded. Firefox exercised all three modes with isolated local files, including live progress and filtering. Live SQL and S3 were outside this run. See the [demo report](docs/demo.md) for earlier checks.

## Prerequisites

The backend was verified with .NET SDK 10.0.116 and ASP.NET Core 10.0.16 on Ubuntu x64. The .NET projects reference EF Core SQL Server 10.0.0, System.Security.Cryptography.Pkcs 10.0.16, AWSSDK.S3 3.7.400 and xUnit 2.9.3. Check the restored dependency tree with `dotnet list package --vulnerable --include-transitive`.

The Angular 22.3.4 build and tests passed with CLI 22.3.2, Node 24.19.0 and npm 12.2.3. Use the existing lockfile. Check production dependencies with `npm audit --omit=dev` and the complete tree with `npm audit` in `frontend`.

Use Linux with libc statx support or Windows with ordinary case-insensitive local volumes. Use trusted, stable directories without mounts or aliases. Run as one user with read-only access to sources. Keep the private archive, upload temp directory, workspace and browser downloads outside all scan roots. Keep both web processes on loopback.

## Linux setup with SQL Server

The helper scripts target Ubuntu x64 with the system .NET 10 SDK at `/usr/bin/dotnet` and runtime under `/usr/lib/dotnet`. Install the [.NET 10 SDK](https://learn.microsoft.com/en-us/dotnet/core/install/linux-ubuntu), [Node.js 24](https://nodejs.org/en/download) (24.15 or later in the 24.x series), [Docker Engine with Compose v2](https://docs.docker.com/engine/install/ubuntu/), curl, OpenSSL and util-linux. Run the project as your regular user.

1. Check the tools and restore the app from the project root.

   ```bash
   dotnet --version
   node --version
   docker compose version
   dotnet build -m:1
   dotnet test --no-build
   (cd frontend && npm ci --ignore-scripts && npm test && npm run build)
   ```

2. Follow the [one-time SQL Server setup](#start-an-isolated-sql-server-with-docker) through `bash scripts/demo-db.sh setup`. Skip the standalone `run` command if using the launcher below.
3. To scan local files, set `Scan__AllowedRoots__0` to an existing absolute test directory in `scripts/.env`. For S3, complete [AWS setup](docs/aws.md). Both sources are optional.
4. Start both services as shown below. If you extracted a ZIP and lost executable permissions, use `bash start.sh`.

### Start the configured demo on Ubuntu

After the [one-time Docker and database setup](#start-an-isolated-sql-server-with-docker) and `npm ci --ignore-scripts` in `frontend`, run this from the project root.

```bash
./start.sh
```

The script uses the existing `duplicate-finder-demo-sql-1` container. It starts it if stopped, waits for the SQL health check, then checks the .NET API's document list before starting Angular. Open [Duplicate Finder](http://127.0.0.1:4200/duplicates) when the script prints the link. Press **Ctrl+C** to stop the API and Angular. SQL Server stays available to DBeaver. Use `docker stop duplicate-finder-demo-sql-1` to stop it separately. If a web port is busy, stop the old instance before launching.

Optional scan settings can go in the ignored `scripts/.env` file. Use one plain `KEY=value` per line, without quotes or shell expressions. Exported variables take precedence. Omit any sources you do not need. Never put credentials here.

```dotenv
Scan__AllowedRoots__0=/absolute/path/to/test-files
Scan__AllowedBuckets__0=example-test-bucket
AWS__Region=eu-north-1
AWS_PROFILE=dups-api
```

After a scan, **Files by folder and S3 prefix** shows files directly in each location and the total including descendants. Files skipped by size still count. For a quick check, scan a test folder with one file and a subfolder with two files. The parent should show 1 direct and 3 total, and the subfolder should show 2 direct and 2 total. Partial scans can undercount inaccessible locations.

## Scan modes

Choose **+ Add folder** for each absolute directory, **+ Add S3 location** for each bucket and literal prefix, or select **Include archive**. Scans include subfolders by default. Turn off recursion to check only direct files. Use separate, non-overlapping locations. A parent already covers its children in recursive scans.

- **Find all duplicates** includes duplicates within a single location and across locations.
- **Compare folders** requires two or more locations. A group must span at least two of them. For example, compare two sibling folders under an allowed root. A renamed copy in the other folder should appear, while a pair found only in the first folder should disappear.
- **Find copies** accepts a reference file up to 2 GiB. The browser sends it to the loopback API for streaming SHA-256 without archiving it. Only matching-size candidates need hash checks. One matching location is enough. The browser hides the original path, so searching its directory can return the selected file itself. The reference adds no extra copy to storage totals. Scan timing includes hashing the reference, while scan counters cover the searched locations only.

For separate test roots or buckets, export additional indexed settings in the shell before launching, for example `export Scan__AllowedRoots__1=/absolute/path/to/second-test-folder` or `export Scan__AllowedBuckets__1=second-test-bucket`. Keep index 0 configured. Restart the API after changing settings.

## Reading a scan

During discovery the scanner counts file sightings. Once it knows the candidate count, the bar shows processed candidates, including reused hashes and failed reads. Remaining time is a rough estimate based on completed candidates. Large files and network delays can change it considerably. A quick scan may finish before the first progress update.

The dashboard covers the whole scan. Reads avoided estimates the size of files skipped by filtering plus verified archive hashes reused. Throughput divides bytes streamed by matching time. Storage percentages use logical file sizes. Only a complete **Find all duplicates** scan can label unmatched locations as unique. Comparison and reference searches show redundancy only within returned groups.

Search by filename or path, filter by extension, minimum MiB, minimum copies or groups spanning local and S3, then sort by size, redundant bytes or copy count. CSV exports all filtered groups in that order across every page. Reset filters for the complete export. Expand a group to copy its SHA-256 or paths. S3 links open the AWS Console with your current browser session and require separate permission.

S3 listing pages, object opens and individual stream reads use 30-second cancellation deadlines. The SDK can retry eligible requests up to twice within the request deadline. Interrupted bodies are skipped. Review partial results and rerun after resolving the warning. The API terminal logs scan warning categories and locations. Keep these logs private.

To check the UI, use two matching test files with different names and a third file of a unique size. Expect a single group, a skipped read and a nonzero avoided byte count for a nonempty third file. Filter by one matching name and check both copies stay together.

## Local-only quick start

If a build succeeds but the test host selects .NET 11, check `/usr/bin/dotnet --list-runtimes`. On Ubuntu with both 10.0 runtimes under `/usr/lib/dotnet/shared`, run the following from the repository root. It selects the system CLI and test host explicitly and isolates the build from previous SDK output.

```bash
/usr/bin/dotnet test -m:1 --artifacts-path .build/net10 \
  -- RunConfiguration.DotNetHostPath=/usr/lib/dotnet/dotnet
```

Run from the repository root in Bash. The following commands create a new isolated fixture. Keep the same terminal for API commands so the environment variables remain set.

```bash
dotnet build
dotnet test
demo=$(mktemp -d)
mkdir -p "$demo/source/nested" "$demo/archive" "$demo/inbox"
printf abc > "$demo/source/renamed.txt"
printf xyz > "$demo/source/nested/other.txt"
printf abc > "$demo/inbox/invoice.txt"
printf abc > "$demo/inbox/another.dat"
export Scan__AllowedRoots__0="$demo/source"
printf 'Local folder: %s\n' "$Scan__AllowedRoots__0"
dotnet run --project backend/DuplicateFinder.Api
```

The API listens on localhost port 5080. There is no landing page. In another terminal, start the UI from the repository root.

```bash
cd frontend
npm ci --ignore-scripts
npm test
npm run build
npm start
```

The CSV tests also run independently with `node csv.test.mjs`.

Open [Duplicate Finder](http://127.0.0.1:4200/duplicates), click **+ Add folder** and paste the printed path. Expect two files hashed and zero groups. A local-only scan requires neither SQL Server nor AWS. To check via HTTP instead, use a shell with the same scan variable.

```bash
curl -i http://127.0.0.1:5080/api/scans \
  -H 'Content-Type: application/json' -H 'X-Duplicate-Finder: 1' \
  -d "{\"localRoot\":\"$Scan__AllowedRoots__0\"}"
```

## Enable Documents and archive scans

### Start an isolated SQL Server with Docker

The optional [Compose file](compose.yaml) runs only SQL Server 2022 Developer. The API runs on the host. Docker publishes SQL Server on `127.0.0.1:14333` and keeps database files in the `sql-data` volume. Use this setup for development and testing only. Starting the service sets `ACCEPT_EULA=Y`. Review [Microsoft's container instructions and license terms](https://learn.microsoft.com/en-us/sql/linux/quickstart-install-connect-docker?view=sql-server-ver16) before proceeding.

From the project root, enter a new administrator password from your password manager. Use at least 16 characters with upper and lowercase letters, numbers and symbols. Keep the password for this volume. Changing the environment variable later does not reset the existing database password. The prompt hides your input. Avoid sharing Docker inspection output, which can contain the password.

```bash
read -rs -p 'Demo SQL Server admin password: ' MSSQL_SA_PASSWORD
echo
export MSSQL_SA_PASSWORD
docker compose up -d --wait sql
docker compose ps
```

Wait for `healthy`. The health check runs `SELECT 1` inside the container. To check the edition and version from the same Bash session, define this helper for the demo container.

```bash
dups_demo_sql() {
  docker compose exec -T sql sh -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d "$1"' sh "${1:-master}"
}
echo 'SELECT @@VERSION;' | dups_demo_sql
```

For the first setup only, generate the EF migration SQL, create the database and apply the schema through the administrator connection. Stop if any command fails. Use a new Docker volume and a new private settings folder outside all scan roots.

```bash
export DOTNET_ROOT=/usr/lib/dotnet
export PATH="$DOTNET_ROOT:$PWD/.build/tools:$PATH"
if [ ! -x .build/tools/dotnet-ef ]; then
  dotnet tool install --tool-path .build/tools dotnet-ef --version 10.0.0
fi
demo_dir="$HOME/.local/share/duplicate-finder-demo"
mkdir -p -m 700 "$demo_dir/archive"
.build/tools/dotnet-ef migrations script --idempotent --project backend/DuplicateFinder.Api -o "$demo_dir/migration.sql"
echo 'CREATE DATABASE [DuplicateFinderDemo];' | dups_demo_sql
dups_demo_sql DuplicateFinderDemo < "$demo_dir/migration.sql"
```

Once the migration is complete, create the application login from the repository root. If you already ran the database creation script and verified the two indexes, start here. Keep the private settings folder outside all scan roots.

```bash
bash scripts/demo-db.sh setup
bash scripts/demo-db.sh run
```

Run `setup` once. It uses the administrator account inside the demo container to create `dups_demo`, grants it only SELECT and INSERT on `dbo.Documents`, then verifies the new login with a row count. It refuses to replace existing credentials. The generated password lives in `~/.local/share/duplicate-finder-demo/sql-password`. Keep that file private. The API stores accepted documents in the adjacent `archive` directory.

Use `bash scripts/demo-db.sh run` on subsequent launches. In another terminal, `curl -fsS http://127.0.0.1:5080/api/documents` should return an empty page on first use. The local connection trusts the container's self-signed certificate. Use a trusted certificate outside this loopback demo.

For DBeaver, select SQL Server, host `127.0.0.1`, port `14333`, database `DuplicateFinderDemo`, SQL Server authentication and user `dups_demo`. Enter the generated password locally and enable **Trust Server Certificate** only for this local demo. Use SELECT queries to inspect the table. Add new documents through the API so the stored bytes and index stay consistent.

To stop SQL Server, run `docker stop duplicate-finder-demo-sql-1`. Restart the existing container with `docker start duplicate-finder-demo-sql-1` and wait for healthy status. Preserve the volume, archive directory and password file together.

### Use an existing isolated SQL Server instead

Stop the API. On an isolated SQL Server instance, have a developer with permission to create a **new** database run `CREATE DATABASE [DuplicateFinderDemo];` once. Grant the development login schema migration rights there. Use a dedicated empty database and a matching new private folder. Never point this demo at an existing business database.

Set the connection string locally, for example `Server=localhost;Database=DuplicateFinderDemo;User Id=<demo-login>;Password=<secret>;Encrypt=True`. Configure a trusted SQL Server certificate. Do not put credentials in source files. The following prompts without echoing the value.

```bash
export Archive__Root="$demo/archive"
read -rs -p 'Demo SQL Server connection string: ' ConnectionStrings__ArchiveDb
export ConnectionStrings__ArchiveDb
dotnet tool install --global dotnet-ef --version 10.0.0
export PATH="$PATH:$HOME/.dotnet/tools"
dotnet ef database update --project backend/DuplicateFinder.Api
dotnet run --project backend/DuplicateFinder.Api
```

If the matching EF tool is already installed, skip installation. No migration runs at API startup. The initial migration and snapshot are in `Data/Migrations/InitialArchive.cs`. The store must already exist. Use the same folder and database after a restart.

### Verify either setup

In [Documents](http://127.0.0.1:4200/documents), add `invoice.txt` from the fixture inbox. Restart the API and try `another.dat`. Cancel the warning. Check that only one row and managed file exist. Scan Local folder plus Include archive for two matching locations and three redundant bytes. Retry and explicitly archive a second copy to check archive-only grouping.

For a database check in that demo database, run the following after the first acceptance and again after confirmation. Expect one then two rows, distinct storage keys and one shared binary digest. Check the composite index order and unique storage key.

```sql
SELECT Id, StorageKey, SizeBytes, Sha256 FROM dbo.Documents
WHERE SizeBytes = 3 AND Sha256 = 0xba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad;
EXEC sys.sp_helpindex N'dbo.Documents';
```

On a publication or database failure, check API logs for a reconciliation ID. Compare that ID with the row and the corresponding GUID in N format plus `.bin`. Preserve uncertain copies for manual reconciliation. There is no cleanup operation.

## Optional S3

Follow the [Windows and Linux S3 guide](docs/aws.md) for IAM Identity Center, a [prefix-scoped policy](docs/s3-read-only.json), sign-in verification and the exact fields to fill in.

Set `Scan__AllowedBuckets__0` to a designated test bucket and `AWS__Region` to its region before starting the API. Supply credentials only through the backend AWS SDK chain. Limit the identity to listing and reading the test scope. An empty prefix lists the entire bucket. Requests may incur charges. S3 is never contacted for an unselected source.

The optional live xUnit test requires a **separate explicit opt-in**. Set `DUPS_TEST_BUCKET` and `DUPS_TEST_REGION` only for a designated bucket with a pre-existing `dups-test/` prefix containing two matching readable objects and at most 100 entries. Run `dotnet test --filter FullyQualifiedName~OptionalDesignatedReadOnlyBucket`. Unset both variables afterwards.

## Limits

Defaults are 104857600 upload bytes and 50000 observed scan entries, including directories and repeated observations. Override with `Limits__UploadBytes` and `Limits__ScanEntries`. Multipart requests allow another 65536 bytes for framing. ASP.NET Core may spool multipart data to local temporary storage. The app stages the file while hashing, then serializes the final lookup and publication within one process. It assumes exclusive ownership of its archive. Metadata validation cannot detect tampering that preserves length and modification time. Scans are sequential observations and storage figures are logical estimates. The frontend keeps results in memory until a new selection, scan or navigation.

## Guide

| Question | Document |
| --- | --- |
| What must the demo prove? | [Requirements](docs/requirements.md) |
| Where does each responsibility belong? | [Architecture](docs/architecture.md) |
| Which data survives a restart? | [Database and archive writes](docs/database.md) |
| Which files need to be read? | [Hashing and grouping](docs/hashing.md) |
| How are sources enumerated safely? | [Scanning](docs/scanning.md) |
| What does Angular send and receive? | [API contract](docs/api.md) |
| What should the user see and export? | [Frontend and CSV](docs/frontend.md) |
| In what order should Codex build it? | [Implementation plan](docs/implementation.md) |
| How will we verify it? | [Acceptance tests and demo](docs/testing.md) |

## Learning pass

For an independent rebuild, start with the requirements and the worked example in the hashing guide. Write your own matching tests before reading the generated code. Compare the two builds using the same fixtures, result groups, bytes read and S3 request counts.
