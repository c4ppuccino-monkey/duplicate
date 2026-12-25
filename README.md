# Duplicate Finder for Windows

Find identical files across local folders, S3 prefixes and an optional SQL Server archive. Scans compare file sizes and SHA-256 hashes without changing the originals.

## Run on Windows x64

1. Extract the entire ZIP outside the folders you plan to scan. The package includes .NET and the web interface.
2. Double-click **Start.cmd**. Enter an existing local test folder such as `C:\Demo` without quotes. Leave the prompt blank for S3 or archive-only scans.
3. Open [Duplicate Finder](http://127.0.0.1:5080/duplicates). Select **+ Add folder** and enter the approved folder or a subfolder.
4. Choose a mode and start scanning. Press **Ctrl+C** in the terminal to stop the app.

| Mode | What it finds |
| --- | --- |
| Find all duplicates | Identical copies anywhere in the selection |
| Compare folders | Matches shared by at least two separate locations |
| Find copies | Matches for a selected file up to 2 GiB, including itself if in scope |

For a quick check, use two identical test files with different names. Expect one group with two copies. Check warnings before relying on results. Export CSV outside the scan folders.

## Optional sources

Set variables in PowerShell before running `.\Start.cmd` in the same window. Replace the examples with your test settings. Use separate local folders on fixed drives. Network drives, drive roots and links are unsupported.

```powershell
$env:Scan__AllowedRoots__0 = 'C:\Demo'
$env:Scan__AllowedRoots__1 = 'D:\OtherDemo'
$env:Scan__AllowedBuckets__0 = 'example-test-bucket'
$env:AWS__Region = 'eu-north-1'
$env:AWS_PROFILE = 'demo-readonly'
```

**S3** needs an existing AWS profile with `s3:ListBucket` and `s3:GetObject` for the selected prefix. Reads may incur charges. Keep keys outside the project.

**Documents** needs a dedicated SQL Server database and an existing archive folder outside all scan roots. Set `Archive__Root` and `ConnectionStrings__ArchiveDb` privately. From the source repository, apply the schema once with `dotnet ef database update --project backend/DuplicateFinder.Api` using EF tools 10.0.0. Only explicit uploads create archive copies.

## Build from source

Use the .NET 10 SDK and Node.js 24. Verified tool versions were .NET SDK 10.0.116, Node 24.19.0 and npm 12.2.3. Run in PowerShell from the repository root.

```powershell
.\Build.cmd
dotnet test
npm.cmd --prefix frontend test
.\release\Start.cmd
```

Distribute the complete `release` folder. Local scans need neither SQL Server nor AWS.
