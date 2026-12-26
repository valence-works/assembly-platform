using System.Diagnostics.CodeAnalysis;

namespace AssemblyPlatform.Repositories;

/// <summary>Something GitHub or git did not let happen, in words for the founder.</summary>
[SuppressMessage(
    "Design",
    "S3871:Exception types should be public",
    Justification = "Only the feature class of a module is public. Others only show its message.")]
internal sealed class RepositoryException(string message, bool mayPass = false) : Exception(message)
{
    /// <summary>Whether it may go away by itself, such as a network that is down.</summary>
    public bool MayPass => mayPass;
}
