# Angular pages and CSV

Build two routes with a shared navigation bar. Use typed API models, accessible labels, keyboard-operable controls and plain text rendering for untrusted filenames. Use the [HTTP contract](api.md). Keep paths and results in page memory only.

## Documents — `/documents`

1. Show a file picker, selected filename and size, and an **Add document** button. Disable repeated submissions while uploading.
2. On 201, clear the selection, refresh the newest page and announce success. Show original name, byte count, full managed location, creation time and a copyable SHA-256 value.
3. On a duplicate warning, retain the selected file and show the matching archive names and locations. Offer **Cancel** as the default and **Archive another copy** as the explicit alternative. Announce that another copy consumes storage.
4. Send the confirmation only for the selected file that triggered the warning. Clear confirmation on reselection. Handle stale confirmations and errors without claiming that a document was saved.

## Duplicate Finder — `/duplicates`

Choose all duplicates, cross-location comparison or reference-file search. Allow adding and removing local folders and S3 prefixes. Each selection counts as one location for comparison. Default to recursive traversal. Reference mode sends the selected file to the fingerprint endpoint first.

Show elapsed time for complete and partial scans, measured in the browser from sending the first request to receiving the report. Clear the previous duration on a new scan or selection change. Failed and cancelled scans show their own status.

| Control | Behavior |
| --- | --- |
| Local folder | Enable an absolute path input with a platform-appropriate example. This is the path on the API machine. |
| Amazon S3 | Enable a bucket name and optional exact prefix. Show that an empty prefix covers the bucket. |
| Include archive | Include indexed documents, even when no other source is selected. |
| Scan | Require at least one valid selection. Lock inputs and clear previous results while running. |
| Cancel | Abort the HTTP request and show a cancelled state. Do not display a completed report. |
| Export CSV | Enable for a finished snapshot with groups. Export every group matching the filters, including collapsed groups and later pages, in display order. |

Changing the selection invalidates the previous report. Poll active counters every 500 ms. Show indeterminate progress during discovery and completed candidate count over total during matching. The remaining time is an estimate. Present a partial-coverage banner and warning list before any results. For empty partial scans say “No matches found in the files checked. Some locations could not be checked.”

Show direct and recursive file counts by local directory and S3 prefix, with one archive row when selected. Page through 15 rows at a time, including scans without matches.

Show **duplicate groups**, **matching locations**, **extra copies** and **redundant bytes** separately. Group rows expand to show source, display name and selectable full location for every copy. Allow copying long locations and the full hash. If sizes are formatted in KiB or MiB, keep exact bytes available. Use BigInt for exact byte arithmetic. Label the totals as logical storage estimates.

Dashboards describe the full snapshot. Group filters use a matching copy’s path or name and extension, minimum size, minimum copies and optional mixed local/S3 membership. Retain every copy in qualifying groups. Present 25 groups per page and allow copying the digest or an exact location. Encode S3 keys in Console links.

## CSV contract

Generate UTF-8 CSV in the browser from the snapshot. Use a header and one row per matching location. This example corresponds to the [scan response](api.md). Quote fields, double embedded quotes and use CRLF record endings. The export filename should identify partial reports, for example `duplicates-partial.csv`.

```csv
Status,WarningCount,Group,Sha256,Source,Name,FullLocation,SizeBytes,CopyCount,GroupTotalBytes,GroupRedundantBytes
"complete","0","1","ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad","archive","invoice.txt","/srv/archive/e615537ab136412a8ad3283aee702505.bin","3","3","9","6"
"complete","0","1","ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad","local","renamed.txt","/data/contracts/renamed.txt","3","","",""
"complete","0","1","ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad","s3","copy.dat","s3://demo-archive/2026/copy.dat","3","","",""
```

Number groups in their displayed order starting at 1. Write group totals and copy count only on the first row of each group. Leave those three cells blank on subsequent rows so a spreadsheet sum cannot double count them. Write the per-copy byte count on every row. Repeat coverage status and warning count on every row.

Treat all user-controlled cells as spreadsheet input. Before CSV quoting, prefix suspicious text with an apostrophe if it starts with a formula trigger such as `=`, `+`, `-` or `@`, including after leading whitespace, or begins with a tab, carriage return or newline. Test relevant full-width forms as well. Keep the original unmodified value in the UI. Explain that spreadsheet programs can reinterpret saved data and advise importing text columns as text. Do not write exports to the scanned directory from the API.

Reference — [OWASP CSV injection guidance](https://owasp.org/www-community/attacks/CSV_Injection).
