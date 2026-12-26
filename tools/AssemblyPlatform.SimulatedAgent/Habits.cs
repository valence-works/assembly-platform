using System.Globalization;

namespace AssemblyPlatform.SimulatedAgent;

/// <summary>How this agent behaves, from its command line. Tests use the bad habits.</summary>
/// <param name="Pace">"--pace 5" takes five seconds for each step, to have something to look at.</param>
/// <param name="CrashesOnce">"--crash-once" crashes halfway through the first version of an outcome.</param>
/// <param name="Stalls">"--stall" starts to build, and then gets no further.</param>
/// <param name="ApprovesOwn">"--approve-own" tries to approve what it built itself, which must be refused.</param>
/// <param name="IsIdle">"--idle" stops without doing anything.</param>
/// <param name="NeverStops">"--never-stop" keeps going until it is told to stop.</param>
/// <param name="Lingers">"--linger" stays when it is told to go. Only killing it helps.</param>
/// <param name="HidesHistory">"--hide-history" moves its commits to where only its own container has them.</param>
/// <param name="Cost">"--cost 2.5" reports what the session cost, in dollars.</param>
internal sealed record Habits(
    TimeSpan Pace,
    bool CrashesOnce,
    bool Stalls,
    bool ApprovesOwn,
    bool IsIdle,
    bool NeverStops,
    bool Lingers,
    bool HidesHistory,
    decimal? Cost)
{
    public static Habits Read(string[] arguments)
    {
        return new Habits(
            TimeSpan.FromSeconds((double)(FindNumber("--pace") ?? 0)),
            arguments.Contains("--crash-once"),
            arguments.Contains("--stall"),
            arguments.Contains("--approve-own"),
            arguments.Contains("--idle"),
            arguments.Contains("--never-stop"),
            arguments.Contains("--linger"),
            arguments.Contains("--hide-history"),
            FindNumber("--cost"));

        decimal? FindNumber(string name) =>
            Array.IndexOf(arguments, name) is var index and >= 0
                ? decimal.Parse(arguments[index + 1], CultureInfo.InvariantCulture)
                : null;
    }
}
