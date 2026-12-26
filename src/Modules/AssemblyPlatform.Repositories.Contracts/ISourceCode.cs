using AssemblyPlatform.Organizations.Contracts;

namespace AssemblyPlatform.Repositories.Contracts;

/// <summary>
/// Assembly's own copy of every repository. It holds each submitted version, so none is lost with a workspace,
/// and agents never see where it came from or how to get in.
/// </summary>
public interface ISourceCode
{
    /// <summary>Makes a new workspace.</summary>
    /// <param name="repository">What to work on.</param>
    /// <param name="commit">The submitted version to start from, or null for the newest code of the repository.</param>
    /// <param name="folder">Where to put it. Exists only once it is complete.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    Task CopyToAsync(ProjectRepository repository, string? commit, string folder, CancellationToken cancellationToken);

    /// <summary>
    /// Takes a commit out of a workspace and keeps it. Returns why it cannot be a version of this work, or null
    /// when it can.
    /// </summary>
    /// <param name="repositoryId">What the workspace is a copy of.</param>
    /// <param name="folder">The workspace.</param>
    /// <param name="commit">The commit to keep.</param>
    /// <param name="startCommit">The approved version it has to build on, or null when there is none yet.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    Task<string?> KeepAsync(
        Guid repositoryId,
        string folder,
        string commit,
        string? startCommit,
        CancellationToken cancellationToken);
}
