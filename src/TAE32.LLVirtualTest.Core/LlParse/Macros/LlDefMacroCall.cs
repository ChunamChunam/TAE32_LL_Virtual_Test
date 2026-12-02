namespace TAE32.LLVirtualTest.Core.Parse;

/// <summary>One ll_def macro invocation with parenthesis-balanced arguments.</summary>
public sealed class LlDefMacroCall
{
    public required LlDefMacroKind Kind { get; init; }
    public required string Name { get; init; }
    public required string RawSpan { get; init; }
    public required IReadOnlyList<string> Args { get; init; }
    public required int StartIndex { get; init; }
    public required int EndIndex { get; init; }

    public string Arg(int index)
        => index >= 0 && index < Args.Count ? Args[index].Trim() : string.Empty;

    public bool HasArgCount(int count) => Args.Count == count;
    public bool HasAtLeastArgs(int count) => Args.Count >= count;
}
