namespace TAE32.LLVirtualTest.Core.Parse;

/// <summary>
/// Drop-in stand-in for <see cref="System.Text.RegularExpressions.Match"/> group access
/// used by LlTestCaseGenerator helpers (<c>Groups["path"].Value</c> etc.).
/// </summary>
public sealed class MacroCapture
{
    public static MacroCapture Empty { get; } = new(false, -1, string.Empty, new Dictionary<string, MacroGroup>(StringComparer.Ordinal));

    private readonly Dictionary<string, MacroGroup> _groups;

    public MacroCapture(bool success, int index, string value, Dictionary<string, MacroGroup> groups)
    {
        Success = success;
        Index = index;
        Value = value ?? string.Empty;
        _groups = groups;
        Groups = new MacroGroupCollection(_groups);
    }

    public bool Success { get; }
    public int Index { get; }
    public string Value { get; }
    public MacroGroupCollection Groups { get; }

    public static MacroCapture Fail() => Empty;

    public static MacroCapture From(
        LlDefMacroCall call,
        IEnumerable<KeyValuePair<string, string?>> namedGroups)
    {
        var map = new Dictionary<string, MacroGroup>(StringComparer.Ordinal);
        foreach (var kv in namedGroups)
        {
            if (kv.Value is null) continue;
            map[kv.Key] = new MacroGroup(true, kv.Value);
        }

        return new MacroCapture(true, call.StartIndex, call.RawSpan, map);
    }
}

public readonly struct MacroGroup
{
    public static MacroGroup Empty { get; } = new(false, string.Empty);

    public MacroGroup(bool success, string value)
    {
        Success = success;
        Value = value ?? string.Empty;
    }

    public bool Success { get; }
    public string Value { get; }
}

public sealed class MacroGroupCollection
{
    private readonly Dictionary<string, MacroGroup> _map;

    public MacroGroupCollection(Dictionary<string, MacroGroup> map) => _map = map;

    public MacroGroup this[string name]
        => _map.TryGetValue(name, out var g) ? g : MacroGroup.Empty;
}
