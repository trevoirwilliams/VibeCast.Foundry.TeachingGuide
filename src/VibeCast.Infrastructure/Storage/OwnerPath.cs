using System.Security.Cryptography;
using System.Text;

namespace VibeCast.Infrastructure.Storage;

internal static class OwnerPath
{
    public static string BuildOwnerKey(string ownerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        var bytes = Encoding.UTF8.GetBytes(ownerId);
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }
}
