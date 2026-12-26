using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Configuration;

namespace AssemblyPlatform.SignIn;

/// <summary>The key the founder signs in with. A new key ends every sign-in that used the one before.</summary>
internal sealed class FounderKey(IConfiguration configuration)
{
    private const string KeyClaim = "key";

    private readonly string key = configuration["SignIn:Key"] is { Length: > 0 } configured
        ? configured
        : throw new InvalidOperationException("Set 'SignIn:Key'.");

    public bool IsRight(string candidate) => IsSame(candidate, key);

    public ClaimsPrincipal CreateFounder() =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "Founder"), new Claim(KeyClaim, Fingerprint)],
            CookieAuthenticationDefaults.AuthenticationScheme));

    public bool SignedIn(ClaimsPrincipal? founder) => IsSame(founder?.FindFirst(KeyClaim)?.Value ?? "", Fingerprint);

    private string Fingerprint => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    /// <summary>Takes as long for a wrong key as for a right one, so that time gives nothing away.</summary>
    private static bool IsSame(string candidate, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), Encoding.UTF8.GetBytes(expected));
}
