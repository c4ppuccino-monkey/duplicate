# Run Duplicate File Finder on Windows

Use Windows x64 and PowerShell. Clone or extract the source to a regular local folder. Open that folder in File Explorer, type `powershell` in the address bar and press Enter. You should see `DuplicateFinder.slnx` when you run `Get-ChildItem`. Start both terminals here under the same Windows account.

## 1. Install the tools

- Install the [x64 .NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Node.js 24](https://nodejs.org/en/download) (24.15 or newer in the 24.x series, with npm).
- For Documents and archive scans, download [SQL Server Express](https://www.microsoft.com/en-us/sql-server/sql-server-downloads). Choose **Download Media** and select **LocalDB** if offered. Run `SqlLocalDB.msi`. Alternatively use the custom SQL Server Express setup wizard and select **LocalDB** under **Shared Features**. See [Microsoft's LocalDB instructions](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/sql-server-express-localdb).
- This guide uses a private SQL Server Express LocalDB instance with Windows authentication. Docker, a SQL password and SQL Server Management Studio are optional. For a folder-only or S3-only run, skip SQL installation and step 3.

Reopen PowerShell after installing. Run each block in order and stop if a command fails.

```powershell
dotnet --version
node --version
npm.cmd --version
dotnet build -m:1
dotnet test --no-build
npm.cmd --prefix frontend ci --ignore-scripts
```

## 2. Prepare a local test

Run once in a new demo location. Use ordinary local directories without junctions or links. Keep the archive, source and project separate. These commands create synthetic files before scanning.

```powershell
$demo = Join-Path $env:LOCALAPPDATA 'DuplicateFinderDemo'
if (Test-Path $demo) { throw 'Demo folder already exists. Check it before continuing.' }
New-Item -ItemType Directory -Path $demo | Out-Null
New-Item -ItemType Directory -Path "$demo\archive","$demo\source" | Out-Null
[IO.File]::WriteAllBytes("$demo\source\first.txt", [byte[]](97,98,99))
Copy-Item "$demo\source\first.txt" "$demo\source\renamed.dat"
```

## 3. Set up SQL Server once

Use a new instance name reserved for this demo. Check `SqlLocalDB info` first. If you already set up this demo, go to step 4. Do not reuse an unrelated database.

```powershell
SqlLocalDB info
SqlLocalDB create DupsDemo -s
SqlLocalDB info DupsDemo
dotnet tool install --tool-path .build\tools dotnet-ef --version 10.0.0
$env:ConnectionStrings__ArchiveDb = 'Server=(localdb)\DupsDemo;Database=DuplicateFinderDemo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
.\.build\tools\dotnet-ef.exe database update --project backend\DuplicateFinder.Api
```

Check for a running instance and a successful migration. EF creates the database and the Documents table. Use certificate trust only for this private local demo. The API does not run migrations at startup. To inspect the database in SSMS, connect to `(localdb)\DupsDemo` with Windows Authentication, select `DuplicateFinderDemo` and run `SELECT COUNT(*) FROM dbo.Documents;`. Expect zero on a fresh setup.

## 4. Start the app each time

**Terminal 1** runs the API. For a run without SQL, omit the two lines setting the connection and archive. For S3, first follow [AWS sign-in and S3 permissions](aws.md) and set the three AWS variables in this terminal.

```powershell
$demo = Join-Path $env:LOCALAPPDATA 'DuplicateFinderDemo'
$env:Scan__AllowedRoots__0 = "$demo\source"
$env:Archive__Root = "$demo\archive"
$env:ConnectionStrings__ArchiveDb = 'Server=(localdb)\DupsDemo;Database=DuplicateFinderDemo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
Write-Output $env:Scan__AllowedRoots__0
dotnet run --project backend\DuplicateFinder.Api
```

**Terminal 2** runs the UI. With SQL enabled, first check `Invoke-RestMethod http://127.0.0.1:5080/api/documents`. Expect `totalCount` of 0 before the first upload.

```powershell
npm.cmd --prefix frontend start
```

- Open [Duplicate Finder](http://127.0.0.1:4200/duplicates). Choose **+ Add folder**, paste the absolute source path printed in terminal 1 and scan. Expect one group, two copies and three redundant bytes.
- With SQL enabled, open [Documents](http://127.0.0.1:4200/documents). Add `first.txt` from that folder, then try `renamed.dat`. Choose **Cancel** at the warning. One record should remain. Scan the folder again with **Include archive** checked. Expect three copies and six redundant bytes.

Press Ctrl+C in both terminals to stop. Repeat step 4 after reopening PowerShell. Keep the same database and archive together. To allow a different folder, change `Scan__AllowedRoots__0` to its full path before starting the API.

## If something fails

- **SqlLocalDB not recognized** — Check that the LocalDB feature is installed and reopen PowerShell. A regular `SQLEXPRESS` service is a different instance.
- **503 on Documents** — Run `SqlLocalDB start DupsDemo`, verify the database update completed and check that terminal 1 has both archive settings.
- **403 on a folder** — Paste the full allowed path. Try the parent of the test folder to verify that the app rejects a location outside the allowed source.
- **Port already in use** — Stop older copies of the app. The UI expects the API on 5080 and the API permits browser requests from port 4200.
