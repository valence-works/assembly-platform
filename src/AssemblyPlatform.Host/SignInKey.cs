using System.Security.Cryptography;

namespace AssemblyPlatform.Host;

/// <summary>What the founder signs in with. Unless one is configured, every start has a new one.</summary>
internal static class SignInKey
{
    private const string Setting = "SignIn:Key";

    /// <summary>Returns a key that was made up, or null when one is configured, which is not to be repeated.</summary>
    public static string? MakeUpUnlessConfigured(IConfigurationManager configuration)
    {
        if (configuration[Setting] is { Length: > 0 })
        {
            return null;
        }

        var key = RandomNumberGenerator.GetHexString(32, lowercase: true);
        configuration[Setting] = key;
        return key;
    }

    /// <summary>Shows the link where the founder started Assembly.</summary>
    public static void Announce(WebApplication app, string key) =>
        app.Lifetime.ApplicationStarted.Register(
            () => Console.WriteLine($"Sign in to Assembly at {FindAddress(app)}/sign-in?key={key}"));

    /// <summary>An address that listens to everyone, such as http://0.0.0.0:5080, is not one to open.</summary>
    private static string FindAddress(WebApplication app)
    {
        var address = BindingAddress.Parse(app.Urls.First());
        var host = address.Host is "0.0.0.0" or "[::]" or "*" or "+" ? "localhost" : address.Host;
        return $"{address.Scheme}://{host}:{address.Port}";
    }
}
