# HTTP contract

Use JSON with camelCase properties, UTC timestamps and lowercase hexadecimal SHA-256 strings. Use decimal strings for byte counts on the wire to preserve integer accuracy in Angular. Counts of items are JSON numbers. All POST requests include `X-Duplicate-Finder: 1` and originate from the local UI or a test client. Keep responses containing paths out of shared caches.

| Method | Route | Success |
| --- | --- | --- |
| GET | `/api/documents?page=1&pageSize=25` | 200 with items, page, pageSize and totalCount |
| POST | `/api/documents` | 201 with the accepted document |
| POST | `/api/scans/reference` | 200 with the byte count and SHA-256 of the raw reference file |
| POST | `/api/scans/progress?id={guid}` | 200 with active counters or 204 if inactive |
| POST | `/api/scans` | 200 with one completed or partial snapshot |

CSV is generated in Angular from the current snapshot. No additional scan, export storage or destructive endpoints are needed.

## Documents

List newest first with ID as a stable tie breaker. Accept page numbers starting at 1 and page sizes from 1 to 100. A document returned by the API has this shape.

```json
{
  "id": "e615537a-b136-412a-8ad3-283aee702505",
  "originalName": "invoice.txt",
  "fullLocation": "/srv/archive/e615537ab136412a8ad3283aee702505.bin",
  "sizeBytes": "3",
  "sha256": "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
  "createdUtc": "2026-01-01T12:00:00Z"
}
```

Upload as multipart form data with one `file` field. Omit `confirmedSha256` on the first request. A matching existing record returns 409 with Problem Details extensions. The following example shows one match.

```json
{
  "status": 409,
  "title": "This content already exists in the archive.",
  "code": "duplicate_document",
  "sha256": "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
  "sizeBytes": "3",
  "matches": [
    {
      "id": "e615537a-b136-412a-8ad3-283aee702505",
      "originalName": "invoice.txt",
      "fullLocation": "/srv/archive/e615537ab136412a8ad3283aee702505.bin"
    }
  ]
}
```

Cancel requires no further request. If the user explicitly chooses to keep another copy, resend the file with `confirmedSha256` set to the warned digest. Hash the received bytes again. A well-formed but mismatched confirmation returns 409 with code `confirmation_mismatch` and no permanent write. A matching confirmation permits another copy. Never use a client digest to populate SQL.

## Scans

POST a JSON selection. For multiple locations, use this comparison example.

```json
{
  "localRoots": ["/data/left", "/data/right"],
  "buckets": [{"bucket": "demo-archive", "prefix": "2026/"}],
  "recursive": true,
  "compare": true
}
```

The API also accepts singular `localRoot` and `s3` fields. It validates all sources before scanning and rejects overlapping selections. Recursion defaults to true. Comparison requires at least two sources and retains groups shared by at least two selections. The archive counts as one selection.

For reference search, POST the raw file as `application/octet-stream` to `/api/scans/reference` with the standard request header. The API streams up to 2 GiB without storing the file. Send the returned object as `reference` in the scan JSON with comparison disabled. For example, to search for the bytes of `abc`, send

```json
{
  "localRoots": ["/data/left"],
  "reference": {"sizeBytes":"3","sha256":"ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"}
}
```

A reference group can have one location. Totals and CSV cover only searched locations. The existing `skippedUniqueSize` counter includes all entries skipped by size or comparison scope in these modes.

For a single location per source, use the original selection fields. Omit unselected sources or set them to null. An omitted archive flag defaults to false. An omitted S3 prefix defaults to the empty string.

```json
{
  "localRoot": "/data/contracts",
  "s3": { "bucket": "demo-archive", "prefix": "2026/" },
  "includeArchive": true
}
```

Each row in `locations` counts distinct inventory entries before size filtering. `direct` counts files immediately under the location. `total` includes descendants. Sum only `direct` to reproduce `inventoryCount`. S3 starts at the requested literal prefix and splits the remaining key on slashes. A partial report counts only accepted entries, including files whose content read later failed.

Example response for the [five-file fixture](hashing.md).

```json
{
  "status": "complete",
  "inventoryBytes": "17",
  "avoidedBytes": "8",
  "matchingMilliseconds": 2.5,
  "locations": [
    { "source": "archive", "location": "Archive", "direct": 1, "total": 1 },
    { "source": "local", "location": "/data/contracts", "direct": 2, "total": 2 },
    { "source": "s3", "location": "s3://demo-archive/2026/", "direct": 2, "total": 2 }
  ],
  "summary": {
    "inventoryCount": 5,
    "skippedUniqueSize": 1,
    "freshHashes": 3,
    "reusedHashes": 1,
    "bytesStreamed": "9",
    "groupCount": 1,
    "matchingLocations": 3,
    "redundantCopies": 2,
    "totalGroupBytes": "9",
    "redundantBytes": "6"
  },
  "groups": [
    {
      "sha256": "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
      "sizeBytes": "3",
      "copyCount": 3,
      "totalGroupBytes": "9",
      "redundantBytes": "6",
      "copies": [
        { "source": "archive", "name": "invoice.txt", "fullLocation": "/srv/archive/e615537ab136412a8ad3283aee702505.bin" },
        { "source": "local", "name": "renamed.txt", "fullLocation": "/data/contracts/renamed.txt" },
        { "source": "s3", "name": "copy.dat", "fullLocation": "s3://demo-archive/2026/copy.dat", "bucket": "demo-archive", "key": "2026/copy.dat" }
      ]
    }
  ],
  "warnings": []
}
```

A partial result uses `"status": "partial"` and at least one warning with `source`, `location`, `code` and a safe human-readable `message`. A complete scan with no matches has empty groups and warnings arrays. The optional query parameter `id` on POST /api/scans accepts a fresh GUID. Reusing an active ID returns 409. Poll the progress route with the same query value and request header. Only in-flight requests keep counters. The API removes them on completion, failure or cancellation.

```json
{"discovered":5,"candidates":4,"processed":2,"bytesStreamed":"3"}
```

Discovery counts sightings before deduplication. A candidate count of -1 means listing or grouping is still in progress. A processed candidate can be read, reused or failed. The final snapshot includes the sum of accepted sizes in `inventoryBytes`, the skipped and reused byte estimate in `avoidedBytes`, and the matching phase duration in `matchingMilliseconds`.

## Other errors

Return Problem Details with a stable `code`. Use 400 for malformed input or no selection, 403 for disallowed scopes, 404 for a missing allowed local root, 413 for an oversized upload, 422 for the inventory limit and 503 for unavailable dependencies or total source failure. Do not expose stack traces, credentials or internal SDK responses. Propagate client disconnects to ongoing I/O.
