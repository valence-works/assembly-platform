using System.Diagnostics;

namespace AssemblyPlatform.Agents;

/// <summary>Writes the command that starts a program for one session.</summary>
internal static class AgentCommand
{
    /// <summary>What most programs cannot run without, on any operating system.</summary>
    private static readonly string[] BasicEnvironment =
    [
        "PATH", "HOME", "USER", "LANG", "TMPDIR", "SHELL",
        "SystemRoot", "ComSpec", "PATHEXT", "TEMP", "USERPROFILE", "APPDATA", "LOCALAPPDATA",
    ];

    /// <param name="program">What to start.</param>
    /// <param name="workspace">The folder of the workspace on this machine.</param>
    public static ProcessStartInfo Write(AgentProgram program, string workspace)
    {
        var start = program.Image is null
            ? WriteUncontained(program)
            : AgentContainer.WriteCommand(program, workspace);
        start.WorkingDirectory = workspace;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        return start;
    }

    private static ProcessStartInfo WriteUncontained(AgentProgram program)
    {
        var start = new ProcessStartInfo(program.Command, program.Arguments);
        start.Environment.Clear();
        foreach (var name in BasicEnvironment.Concat(program.Environment))
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
            {
                start.Environment[name] = value;
            }
        }

        return start;
    }
}
