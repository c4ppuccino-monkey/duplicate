# Source adapters and scan safety

The API owns traversal and hashing. Each adapter should provide metadata first and open content only when the [matching algorithm](hashing.md) requests it. A scan never imports content into the archive.

## Local directory

- Accept an absolute path typed into Angular. The directory must exist on the API host and lie within one configured read root. Reject blank, relative, device or network paths. Reject ambiguous or unsafe inputs before traversal.
- Canonicalize the selection and compare path components using the host filesystem's case rules. A sibling named `reports-old` is outside `reports`. Check every ancestor from the trusted root and refuse links, junctions and reparse points. Validate configured roots too.
- Walk subdirectories recursively. Inspect regular files only. Skip symbolic links, special files and inaccessible entries with warnings. Keep traversal within the approved root, recheck before opening and use a read-only OS identity for source access where possible. This PoC assumes trusted, stable directories.
- Use the normalized absolute path as the location identity. Capture size and modification time during enumeration. Validate both before and after streaming. A missing file, length mismatch or observed change invalidates that item. Distinct hard-link paths count as distinct logical locations.
- Never create a marker, cache or export inside the scan root. Never execute a discovered file.

## S3

Use AWSSDK.S3 against an explicitly allowed general-purpose bucket. The backend identity needs list and object-read access for the selected scope. Do not request write or restore operations. Use a test bucket with readable objects.

1. List using ListObjectsV2, preserving the supplied prefix. An empty prefix selects the bucket. Omit a delimiter so nested keys are included. Follow continuation tokens until completion. A truncated page without a usable next token is a listing failure.
2. Treat a prefix literally. For example, `invoices/2026/` excludes `invoices/20260/`. Preserve case, spaces, Unicode, repeated slashes and punctuation in keys. Never run local path normalization on an S3 key.
3. Identity is the exact bucket and key pair. Display `s3://bucket/key` and keep both fields separately for unambiguous use. Skip zero-byte keys ending in a slash as folder markers by PoC convention. Include other zero-byte objects. Scan current objects only.
4. For candidates, stream GetObject responses directly. When available, use the listing ETag as a conditional read validator. An ETag is not the file's SHA-256. Check response metadata and bytes read. Dispose both response and stream even on cancellation.
5. Warn on access denial, unavailable storage class, failed condition or disappearing object. Never restore an archived object automatically. Listing and body reads can incur charges. Record body reads separately from listing calls during testing.

## Archive

Query the indexed rows only when the archive toggle is selected. Apply [archive consistency checks](database.md) and return the full managed path with the original display name. Prevent overlap by requiring disjoint configured local scan roots and archive storage. No scan writes to SQL.

## Coverage and errors

| Situation | Behavior |
| --- | --- |
| Invalid or unauthorized selection | Reject the request before scanning |
| Source successfully lists zero files | Successful scan, zero matches for that source |
| Individual item or subtree fails | Continue with accessible items, flag partial coverage and report the location and reason |
| A selected source fails entirely but another succeeds | Return usable groups and a source-level warning |
| Every selected source fails | Fail the request and explain that no reliable result exists |
| Inventory limit exceeded | Stop with a clear limit error and suggest a smaller selection |
| User cancels | Stop listing and reading, release resources and discard the partial snapshot |

A scan is an observation over time. It cannot guarantee an atomic snapshot across SQL Server, the filesystem and S3. Include warnings in the UI and distinguish partial exports.

Implementation references — [ListObjectsV2](https://docs.aws.amazon.com/AmazonS3/latest/API/API_ListObjectsV2.html) and [GetObject](https://docs.aws.amazon.com/AmazonS3/latest/API/API_GetObject.html).
