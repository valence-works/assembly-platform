namespace AssemblyPlatform.Agents;

/// <summary>The "Agents" section of the configuration.</summary>
internal sealed class AgentSettings
{
    public const string Section = "Agents";

    /// <summary>What agents can run on. An agent that did not pick one runs on the first. Without any, no agent starts.</summary>
    public List<AgentProgram> Programs { get; init; } = [];

    /// <summary>Where agents reach Assembly. In a container, this machine gets another name by itself.</summary>
    public Uri AssemblyUrl { get; init; } = new("http://localhost:5080");

    /// <summary>
    /// Holds the copies of the source code that agents work in. Always the full path, because Docker takes a
    /// relative one for a name, and the containers of this Assembly are found again by it.
    /// </summary>
    public string WorkspaceFolder { get => Path.GetFullPath(field); init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Assembly", "workspaces");
}

/// <summary>
/// A program that speaks the Agent Client Protocol over its standard input and output. Every vendor's agent
/// that does can work for Assembly.
/// </summary>
internal sealed class AgentProgram
{
    public string Name { get; init; } = "";

    /// <summary>The image of the container it runs in. It has to be on this machine already.</summary>
    public string? Image { get; init; }

    /// <summary>
    /// Runs it directly on this machine instead, where it can read and do everything Assembly can, including the
    /// token for GitHub. Somebody has to choose that on purpose.
    /// </summary>
    public bool WithoutContainer { get; init; }

    /// <summary>What to run. May be left out when the image says so itself.</summary>
    public string Command { get; init; } = "";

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
}
