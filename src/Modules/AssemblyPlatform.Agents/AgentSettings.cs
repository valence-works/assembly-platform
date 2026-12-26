namespace AssemblyPlatform.Agents;

/// <summary>The "Agents" section of the configuration.</summary>
internal sealed class AgentSettings
{
    public const string Section = "Agents";

    /// <summary>What agents can run on. An agent that did not pick one runs on the first. Without any, no agent starts.</summary>
    public List<AgentProgram> Programs { get; init; } = [];

    /// <summary>Where agents that run on this machine reach Assembly.</summary>
    public Uri AssemblyUrl { get; init; } = new("http://localhost:5080");

    /// <summary>Holds the copies of the source code that agents work in.</summary>
    public string WorkspaceFolder { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Assembly", "workspaces");
}

/// <summary>
/// A program that speaks the Agent Client Protocol over its standard input and output. Every vendor's agent
/// that does can work for Assembly.
/// </summary>
internal sealed class AgentProgram
{
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";

    /// <summary>"{workspace}" stands for the folder of the workspace on this machine.</summary>
    public List<string> Arguments { get; init; } = [];

    /// <summary>
    /// Names of environment variables the program needs, such as one with an API key. It gets no others, because
    /// Assembly's own hold secrets that are none of its business.
    /// </summary>
    public List<string> Environment { get; init; } = [];

    /// <summary>
    /// What a minute of work counts for when the program does not tell what it costs, so that spending caps hold
    /// for every vendor. In dollars.
    /// </summary>
    public decimal DollarsPerMinute { get; init; } = 0.25m;

    /// <summary>Where the program sees its workspace, when it runs in a container. Otherwise left out.</summary>
    public string? WorkspaceInside { get; init; }

    /// <summary>Where the program reaches Assembly, when it runs in a container. Otherwise left out.</summary>
    public Uri? AssemblyUrl { get; init; }
}
