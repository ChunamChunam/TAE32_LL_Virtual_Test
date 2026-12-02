using System.Text.RegularExpressions;

namespace TAE32.LLVirtualTest.Core.Parse;

/// <summary>
/// Locate taexxx_ll_def.h register macros and split arguments with balanced parentheses.
/// </summary>
public static class LlDefMacroCallParser
{
    private static readonly (string Name, LlDefMacroKind Kind)[] MacroNames =
    [
        // Longer names first so READ_BIT_SHIFT wins over READ_BIT.
        ("READ_BIT_SHIFT", LlDefMacroKind.ReadBitShift),
        ("READ_BIT", LlDefMacroKind.ReadBit),
        ("SET_BIT", LlDefMacroKind.SetBit),
        ("CLEAR_BIT", LlDefMacroKind.ClearBit),
        ("CLEAR_REG", LlDefMacroKind.ClearReg),
        ("WRITE_REG", LlDefMacroKind.WriteReg),
        ("READ_REG", LlDefMacroKind.ReadReg),
        ("MODIFY_REG", LlDefMacroKind.ModifyReg),
    ];

    private static readonly Regex MacroNameRegex = new(
        @"\b(?<name>READ_BIT_SHIFT|READ_BIT|SET_BIT|CLEAR_BIT|CLEAR_REG|WRITE_REG|READ_REG|MODIFY_REG)\s*\(",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static IEnumerable<LlDefMacroCall> EnumerateCalls(string? text)
    {
        if (string.IsNullOrEmpty(text))
            yield break;

        foreach (Match m in MacroNameRegex.Matches(text))
        {
            var name = m.Groups["name"].Value;
            if (!TryMapKind(name, out var kind))
                continue;

            var openParen = m.Index + m.Length - 1; // points at '('
            if (!TryFindMatchingClose(text, openParen, out var closeParen))
                continue;

            var inside = text[(openParen + 1)..closeParen];
            var args = SplitCommaSeparatedArgs(inside);
            yield return new LlDefMacroCall
            {
                Kind = kind,
                Name = name.ToUpperInvariant() switch
                {
                    "READ_BIT_SHIFT" => "READ_BIT_SHIFT",
                    "READ_BIT" => "READ_BIT",
                    "SET_BIT" => "SET_BIT",
                    "CLEAR_BIT" => "CLEAR_BIT",
                    "CLEAR_REG" => "CLEAR_REG",
                    "WRITE_REG" => "WRITE_REG",
                    "READ_REG" => "READ_REG",
                    "MODIFY_REG" => "MODIFY_REG",
                    _ => name
                },
                RawSpan = text[m.Index..(closeParen + 1)],
                Args = args,
                StartIndex = m.Index,
                EndIndex = closeParen + 1
            };
        }
    }

    public static IEnumerable<LlDefMacroCall> EnumerateCalls(string? text, params LlDefMacroKind[] kinds)
    {
        if (kinds is null || kinds.Length == 0)
            return EnumerateCalls(text);

        var set = new HashSet<LlDefMacroKind>(kinds);
        return EnumerateCalls(text).Where(c => set.Contains(c.Kind));
    }

    public static bool HasAny(string? text, params LlDefMacroKind[] kinds)
        => EnumerateCalls(text, kinds).Any();

    /// <summary>
    /// Split a comma-separated argument list respecting () and [] nesting.
    /// Does not treat &lt;&gt; as nesting — C uses <c>-&gt;</c> for member access.
    /// </summary>
    public static IReadOnlyList<string> SplitCommaSeparatedArgs(string inside)
    {
        if (string.IsNullOrEmpty(inside))
            return Array.Empty<string>();

        var list = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < inside.Length; i++)
        {
            var ch = inside[i];
            if (ch is '(' or '[') depth++;
            else if (ch is ')' or ']') depth = Math.Max(0, depth - 1);
            else if (ch == ',' && depth == 0)
            {
                list.Add(inside[start..i].Trim());
                start = i + 1;
            }
        }

        list.Add(inside[start..].Trim());
        return list;
    }

    public static bool TryFindMatchingClose(string text, int openParenIndex, out int closeParenIndex)
    {
        closeParenIndex = -1;
        if (openParenIndex < 0 || openParenIndex >= text.Length || text[openParenIndex] != '(')
            return false;

        var depth = 0;
        for (var i = openParenIndex; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '(') depth++;
            else if (ch == ')')
            {
                depth--;
                if (depth == 0)
                {
                    closeParenIndex = i;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Text after a call (for postfix like <c>) &gt;&gt; Pos</c> or <c>) == 0) ? 1</c>).</summary>
    public static string TrailingText(string text, LlDefMacroCall call, int maxChars = 120)
    {
        if (call.EndIndex >= text.Length) return string.Empty;
        var len = Math.Min(maxChars, text.Length - call.EndIndex);
        return text.Substring(call.EndIndex, len);
    }

    private static bool TryMapKind(string name, out LlDefMacroKind kind)
    {
        foreach (var (n, k) in MacroNames)
        {
            if (name.Equals(n, StringComparison.OrdinalIgnoreCase))
            {
                kind = k;
                return true;
            }
        }

        kind = default;
        return false;
    }
}
