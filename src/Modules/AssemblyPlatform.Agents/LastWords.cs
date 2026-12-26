namespace AssemblyPlatform.Agents;

/// <summary>Keeps the end of what a program complains about, to explain why it stopped.</summary>
internal sealed class LastWords
{
    private const int MaximumLines = 20;

    private readonly Queue<string> lines = new();

    public LastWords(TextReader reader) => _ = ReadAsync(reader);

    public override string ToString()
    {
        lock (lines)
        {
            return string.Join('\n', lines);
        }
    }

    /// <summary>Reads on for as long as the program runs, because a full pipe would block it.</summary>
    private async Task ReadAsync(TextReader reader)
    {
        try
        {
            while (await reader.ReadLineAsync() is { } line)
            {
                lock (lines)
                {
                    lines.Enqueue(line);
                    if (lines.Count > MaximumLines)
                    {
                        lines.Dequeue();
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // The program is gone, so there is nothing left to read.
        }
    }
}
