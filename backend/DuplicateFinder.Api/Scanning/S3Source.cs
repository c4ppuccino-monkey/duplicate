using Amazon;
using DuplicateFinder.Api.Matching;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace DuplicateFinder.Api.Scanning;

public record BucketSelection(string Bucket, string? Prefix = null);

public sealed class S3Source(IConfiguration config) : IDisposable
{
    IAmazonS3? client;
    static readonly TimeSpan IdleLimit = TimeSpan.FromSeconds(30);

    static CancellationTokenSource Deadline(CancellationToken token)
    {
        var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(IdleLimit);
        return timeout;
    }

    static ScanFailure Failure(Exception ex) => ex switch
    {
        AmazonServiceException { StatusCode: System.Net.HttpStatusCode.Forbidden } or
            AmazonServiceException { ErrorCode: "AccessDenied" } =>
            new("access_denied", "S3 denied access. Check the profile and permissions for this bucket and prefix.", ex),
        AmazonServiceException { StatusCode: System.Net.HttpStatusCode.PreconditionFailed } =>
            new("changed", "The S3 object changed during the scan.", ex),
        AmazonServiceException { StatusCode: System.Net.HttpStatusCode.NotFound } =>
            new("missing", "S3 could not find the bucket or object.", ex),
        TimeoutException or OperationCanceledException or AmazonServiceException { ErrorCode: "RequestTimeout" } =>
            new("timeout", "S3 request timed out. Check connectivity and retry.", ex),
        HttpRequestException or IOException => new("connection", "S3 transfer interrupted. Check your connection.", ex),
        AmazonClientException => new("aws_client", "AWS client failed. Check the profile, credentials and region.", ex),
        _ => new("s3_error", "S3 request failed. Check the bucket, region and connection.", ex)
    };

    public async Task CollectAsync(BucketSelection selection, Inventory inventory, CancellationToken token, bool recursive = true)
    {
        var region = config["AWS:Region"];
        if (string.IsNullOrWhiteSpace(region)) throw new ScanFailure("region", "Configure the AWS region before scanning S3.");
        try
        {
            client ??= new AmazonS3Client(new AmazonS3Config
            {
                RegionEndpoint = RegionEndpoint.GetBySystemName(region), MaxErrorRetry = 2
            });
            await ListAsync(client, selection, inventory, token, recursive);
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            token.ThrowIfCancellationRequested();
            throw Failure(ex);
        }
    }

    public static async Task ListAsync(IAmazonS3 client, BucketSelection selection,
        Inventory inventory, CancellationToken token, bool recursive = true)
    {
        var request = new ListObjectsV2Request { BucketName = selection.Bucket, Prefix = selection.Prefix ?? "" };
        if (!recursive) request.Delimiter = "/";
        var seen = new HashSet<string>();
        while (true)
        {
            token.ThrowIfCancellationRequested();
            ListObjectsV2Response page;
            using (var timeout = Deadline(token))
            {
                try { page = await client.ListObjectsV2Async(request, timeout.Token); }
                catch (Exception ex) when (IsFailure(ex) || ex is IOException)
                {
                    token.ThrowIfCancellationRequested();
                    throw Failure(ex);
                }
            }
            foreach (var obj in page.S3Objects)
            {
                token.ThrowIfCancellationRequested();
                inventory.Observe();
                if (!obj.Key.StartsWith(request.Prefix, StringComparison.Ordinal)) continue;
                if (!recursive && obj.Key.AsSpan(request.Prefix.Length).Contains('/')) continue;
                if (obj.Size == 0 && obj.Key.EndsWith('/')) continue;
                var uri = $"s3://{selection.Bucket}/{obj.Key}";
                var copy = new Matching.Copy("s3", obj.Key.Split('/').Last(), uri, selection.Bucket, obj.Key);
                inventory.Add(new(copy, uri, obj.Size, obj.ETag ?? "",
                    ct => OpenAsync(client, selection.Bucket, obj, ct)));
            }
            if (!page.IsTruncated) return;
            if (string.IsNullOrWhiteSpace(page.NextContinuationToken) || !seen.Add(page.NextContinuationToken))
                throw new IOException("Invalid S3 pagination.");
            request.ContinuationToken = page.NextContinuationToken;
        }
    }

    static async Task<Stream> OpenAsync(IAmazonS3 client, string bucket, S3Object obj, CancellationToken token)
    {
        try
        {
            using var timeout = Deadline(token);
            var response = await client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = bucket, Key = obj.Key, EtagToMatch = obj.ETag
            }, timeout.Token);
            if (response.ContentLength != obj.Size || response.ResponseStream == null
                || (!string.IsNullOrEmpty(obj.ETag) && obj.ETag != response.ETag))
            {
                response.Dispose();
                throw new ScanFailure("changed", "The S3 object changed during the scan.");
            }
            return new Body(response);
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            token.ThrowIfCancellationRequested();
            throw Failure(ex);
        }
    }

    static bool IsFailure(Exception ex) => ex is AmazonServiceException or AmazonClientException
        or HttpRequestException or OperationCanceledException or TimeoutException;

    public void Dispose() => client?.Dispose();

    // Disposing the response also closes its body stream.
    sealed class Body(GetObjectResponse response) : Stream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            using var timeout = Deadline(token);
            try { return await response.ResponseStream.ReadAsync(buffer, timeout.Token); }
            catch (Exception ex) when (IsFailure(ex) || ex is IOException)
            {
                token.ThrowIfCancellationRequested();
                throw Failure(ex);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) response.Dispose();
            base.Dispose(disposing);
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => response.ContentLength;
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => response.ResponseStream.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
