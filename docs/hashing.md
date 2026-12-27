# Matching by content

## The rule

A duplicate group contains at least two distinct locations with the same exact byte count and the same full SHA-256 digest. This is the PoC's practical test for identical content. It does not compare extracted text or visual appearance. Use the built-in .NET implementation and represent digests as 32 bytes in SQL and 64 lowercase hexadecimal characters in JSON.

## Worked example

Assume all three sources are selected. Each string below is stored as UTF-8 without a BOM or a trailing newline.

| Source | Location | Content | Bytes | Scan action |
| --- | --- | --- | ---: | --- |
| Archive | `/srv/archive/e615537ab136412a8ad3283aee702505.bin` | abc | 3 | Reuse verified index entry |
| Local | `/data/contracts/renamed.txt` | abc | 3 | Hash |
| S3 | `s3://demo-archive/2026/copy.dat` | abc | 3 | Hash |
| Local | `/data/contracts/other.txt` | xyz | 3 | Hash and keep separate |
| S3 | `s3://demo-archive/2026/unique.dat` | hello | 5 | Skip content read |

The result is one group with three copies, nine total bytes and six redundant bytes. The scan freshly hashes three files, reuses one digest and skips one unique size. Only one S3 object body is fetched. A local-only scan over the same fixture returns no groups.

## Processing order

1. Collect metadata across **all** selected sources. Each item carries a source, location identity, display name, full location, exact byte count, change indicators and an optional trusted digest.
2. Collapse repeated sightings of one location before grouping. If observations of one location conflict, mark it unstable and exclude it.
3. Partition by exact byte count using 64-bit integers. Discard singleton partitions. Filtering within each source separately would miss a lone local file paired with a lone S3 object.
4. For each remaining item, reuse an eligible archived digest or stream its bytes through SHA-256. Compare bytes actually read with the inventory size. Discard a partial digest on error or change.
5. Partition successful items by size and digest value. Keep groups with at least two distinct locations. Sort by redundant bytes descending, then digest. Sort copies by source and full location for repeatable exports.
6. Return the snapshot and warnings. Discard the inventory after the request. A unique-sized external file skipped today can become a candidate when the next scan rebuilds the inventory.

Use [SHA256.HashDataAsync](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.sha256.hashdataasync?view=net-10.0) on a readable stream when suitable. A counted streaming loop with IncrementalHash is useful when writing uploads or checking lengths. Avoid loading a whole file into a byte array. Never compare C# byte arrays by reference.

## Metrics

For a group with size S and N locations, total bytes are `S × N` and redundant bytes are `S × (N − 1)`. No file is designated as the original. Sum once per group using checked arithmetic. Two empty files form a valid group with zero redundant bytes.

Keep these counts distinct. Inventory count covers distinct accepted locations before size filtering. Fresh hashes and reused digests count successful comparisons, including equal-size nonmatches. Singleton skips count unpaired sizes. Warnings may refer to entire subtrees and cannot be used as a count of missing files.
