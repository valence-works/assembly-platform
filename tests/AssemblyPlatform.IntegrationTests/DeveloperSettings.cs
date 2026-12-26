namespace AssemblyPlatform.IntegrationTests;

internal static class DeveloperSettings
{
    /// <summary>
    /// Forgets what a developer's environment says about agents and GitHub, so that a test never uses their accounts.
    /// </summary>
    public static void Forget()
    {
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>()
            .Where(name => name.StartsWith("Agents__", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("GitHub__", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("SignIn__", StringComparison.OrdinalIgnoreCase)))
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }
}
