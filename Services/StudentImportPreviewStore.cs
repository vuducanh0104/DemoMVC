using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using DemoMVC.ViewModels;
using Microsoft.Extensions.Caching.Memory;

namespace DemoMVC.Services;

public sealed record StudentImportPreview(
    string OwnerId,
    List<StudentImportRowViewModel> Rows);

public sealed class StudentImportPreviewStore(IMemoryCache cache)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private const string KeyPrefix = "student-import:";

    public string Save(string ownerId, List<StudentImportRowViewModel> rows)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cache.Set(
            KeyPrefix + token,
            new StudentImportPreview(ownerId, rows),
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = Lifetime,
                Size = Math.Max(rows.Count, 1)
            });
        return token;
    }

    public bool TryGet(
        string token,
        string ownerId,
        [NotNullWhen(true)] out StudentImportPreview? preview)
    {
        if (cache.TryGetValue(KeyPrefix + token, out StudentImportPreview? stored) &&
            stored is not null &&
            string.Equals(stored.OwnerId, ownerId, StringComparison.Ordinal))
        {
            preview = stored;
            return true;
        }

        preview = null;
        return false;
    }

    public void Remove(string token) => cache.Remove(KeyPrefix + token);
}
