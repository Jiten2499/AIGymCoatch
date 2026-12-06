using System.Security.Cryptography;
using System.Text;
using LifeFitAI.Application.Billing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Infrastructure.Billing;

public sealed class GooglePlayPurchaseTokenProtector : IGooglePlayPurchaseTokenProtector
{
    private readonly IDataProtector _protector;
    private readonly IReadOnlyList<(int Version, byte[] Key)> _keys;

    public GooglePlayPurchaseTokenProtector(IDataProtectionProvider provider, IOptions<GooglePlayOptions> options)
    {
        _protector = provider.CreateProtector("LifeFitAI.Billing.GooglePlayPurchaseToken.v1");
        var configured = options.Value;
        var keys = new List<(int Version, byte[] Key)>();

        foreach (var entry in configured.TokenHashKeys
                     .Where(item => item.Version > 0 && !string.IsNullOrWhiteSpace(item.Key))
                     .OrderByDescending(item => item.Version))
        {
            keys.Add((entry.Version, Convert.FromBase64String(entry.Key.Trim())));
        }

        if (keys.Count == 0)
        {
            var legacy = string.IsNullOrWhiteSpace(configured.TokenHashKey)
                ? SHA256.HashData(Encoding.UTF8.GetBytes("LifeFitAI.GooglePlay.TokenHash.LocalOnly"))
                : Convert.FromBase64String(configured.TokenHashKey.Trim());
            var version = configured.TokenHashKeyVersion > 0 ? configured.TokenHashKeyVersion : 1;
            keys.Add((version, legacy));
        }

        _keys = keys;
    }

    public string Protect(string purchaseToken) => _protector.Protect(purchaseToken);

    public string? Unprotect(string protectedPurchaseToken)
    {
        try
        {
            return _protector.Unprotect(protectedPurchaseToken);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public GooglePlayTokenHash Hash(string purchaseToken)
    {
        var (version, key) = _keys[0];
        return new GooglePlayTokenHash(Compute(key, purchaseToken), version);
    }

    public IReadOnlyList<GooglePlayTokenHash> HashCandidates(string purchaseToken) =>
        _keys.Select(item => new GooglePlayTokenHash(Compute(item.Key, purchaseToken), item.Version)).ToArray();

    private static string Compute(byte[] key, string purchaseToken)
    {
        using var hmac = new HMACSHA256(key);
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(purchaseToken)));
    }
}
