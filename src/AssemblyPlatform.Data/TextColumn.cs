namespace AssemblyPlatform.Data;

public static class TextColumn
{
    /// <summary>Whether text a person must fill in fits its column. PostgreSQL cannot store a NUL character.</summary>
    public static bool Accepts(string text, int maximumLength) =>
        text.Length > 0 && text.Length <= maximumLength && !text.Contains('\0', StringComparison.Ordinal);
}
