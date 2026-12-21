using System.Security.Cryptography;
using System.Text;

namespace Application.Common.Helpers;

/// <summary>Sign-in refresh tokens are random and long, so a plain hash is enough to store them.</summary>
public static class SecretTokenHash
{
    public static string Of(string token) =>
        StoredSecret.Prefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
