using CShells.Lifecycle;

namespace AssemblyPlatform.Host;

/// <summary>Gives host code access to the modules. Assembly runs them all in one CShells shell.</summary>
public sealed class PlatformShell(IShellRegistry shells)
{
    public const string Name = "Default";

    public Task ActivateAsync(CancellationToken cancellationToken) =>
        shells.GetOrActivateAsync(Name, cancellationToken);

    public async Task<IShellScope> BeginScopeAsync(CancellationToken cancellationToken) =>
        (await shells.GetOrActivateAsync(Name, cancellationToken)).BeginScope();
}
