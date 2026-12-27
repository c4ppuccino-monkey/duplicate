# Run Duplicate Finder on Windows

Already have SQL Server on your PC? Use that instance with Windows Authentication. You can skip Docker and LocalDB. **Do steps 1–3 once. After that, start at [step 4](#4-start-the-app-each-time).**

## 1. Get the app

Install [Git](https://git-scm.com/downloads), the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Node.js 24](https://nodejs.org/en/download) (24.15 or later in the 24.x series). Open PowerShell and run these commands. If you already cloned the project, just open PowerShell in the folder containing `DuplicateFinder.slnx`.

```powershell
git clone https://github.com/c4ppuccino-monkey/duplicate.git
cd duplicate
```

Install the dependencies and database tool. Keep this window open.

```powershell
dotnet build
npm.cmd --prefix frontend ci --ignore-scripts
dotnet tool install --tool-path .build\tools dotnet-ef --version 10.0.0
```

## 2. Create a development database

Open [SQL Server Management Studio (SSMS)](https://learn.microsoft.com/en-us/ssms/install/install). Connect with **Windows Authentication** and note the **Server name**. You’ll use it in PowerShell.

Click **New Query**, paste the following and click **Execute**.

```sql
CREATE DATABASE DuplicateFinderDemo;
GO
```

Use a fresh database for this app. If your Windows account lacks permission, ask the database administrator to create it and grant you permission to create tables and indexes there.

## 3. Create the folders and tables

Back in PowerShell, **replace `localhost` with the server name from SSMS** if it differs. For example, SQL Server Express often uses `localhost\SQLEXPRESS`. The certificate setting below is for local development only.

```powershell
$server = 'localhost'
$env:ConnectionStrings__ArchiveDb = "Server=$server;Database=DuplicateFinderDemo;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True"
New-Item -ItemType Directory -Force -Path "$env:LOCALAPPDATA\DuplicateFinder\Archive","$env:LOCALAPPDATA\DuplicateFinder\Scan"
.\.build\tools\dotnet-ef.exe database update --project backend\DuplicateFinder.Api
```

The app saves accepted uploads in **Archive** and reads test files from **Scan**. Keep these folders separate.

To check the migration, run this query in SSMS. Expect an empty table.

```sql
SELECT * FROM DuplicateFinderDemo.dbo.Documents;
```

## 4. Start the app each time

Open two PowerShell windows in the project folder.

**Window 1 — Backend.** Use the same server name as in step 3. For optional S3 scans, follow the [AWS sign-in, bucket and region guide](aws.md) in this window before starting the backend.

```powershell
$server = 'localhost'
$env:ConnectionStrings__ArchiveDb = "Server=$server;Database=DuplicateFinderDemo;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True"
$env:Archive__Root = "$env:LOCALAPPDATA\DuplicateFinder\Archive"
$env:Scan__AllowedRoots__0 = "$env:LOCALAPPDATA\DuplicateFinder\Scan"
Write-Output "Scan folder: $env:Scan__AllowedRoots__0"
dotnet run --project backend\DuplicateFinder.Api
```

Open the [document list](http://127.0.0.1:5080/api/documents). Before the first upload, `totalCount` should be 0. If you get a 503 error, check the server name and run the SQL query from step 3.

**Window 2 — Frontend.**

```powershell
npm.cmd --prefix frontend start
```

Open [Duplicate Finder](http://127.0.0.1:4200/duplicates). Keep both windows open while using the app. Press **Ctrl+C** in each to stop.

## 5. Try it once

1. Open the scan folder printed in window 1. Create a text file, then copy it and rename the copy.
2. In **Duplicate Finder**, click **+ Add folder**, paste the full scan folder path and scan. Expect one group with two copies.
3. Open [Documents](http://127.0.0.1:4200/documents). Add the first file, then try the renamed copy. Choose **Cancel** when the duplicate warning appears. Only one document should be listed.
