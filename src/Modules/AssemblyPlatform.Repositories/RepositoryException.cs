using System.Diagnostics.CodeAnalysis;

namespace AssemblyPlatform.Repositories;

/// <summary>Something GitHub or git did not let happen, in words for the founder.</summary>
[SuppressMessage(
    "Design",
    "S3871:Exception types should be public",
    Justification = "It never leaves this module, and only the feature class of a module is public.")]
internal sealed class RepositoryException(string message) : Exception(message);
