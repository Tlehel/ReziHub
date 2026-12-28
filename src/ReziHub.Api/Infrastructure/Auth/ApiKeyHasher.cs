using System.Security.Cryptography;
using System.Text;

namespace ReziHub.Api.Infrastructure.Auth;

public static class ApiKeyHasher
{
    public static string Hash(string rawKey)
    {
        var bytes = Encoding.UTF8.GetBytes(rawKey);
        var hashBytes = SHA256.HashData(bytes);
        return Convert.ToHexStringLower(hashBytes);
    }
}
