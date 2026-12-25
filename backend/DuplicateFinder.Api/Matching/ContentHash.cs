using System.Security.Cryptography;

namespace DuplicateFinder.Api.Matching;

public static class ContentHash
{
    public static async Task<(long Size, string Hash)> ReadAsync(Stream input, long limit,
        CancellationToken token, Stream? destination = null, Action<int>? onRead = null)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[65536];
        long size = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            int count = await input.ReadAsync(buffer.AsMemory(), token);
            if (count == 0) break;
            onRead?.Invoke(count);
            if (count > limit - size) throw new ContentTooLongException();
            size += count;
            hash.AppendData(buffer, 0, count);
            if (destination != null)
                await destination.WriteAsync(buffer.AsMemory(0, count), token);
        }
        return (size, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }
}

public sealed class ContentTooLongException : IOException { }
