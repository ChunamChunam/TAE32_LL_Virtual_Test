using System.Text.RegularExpressions;

namespace TAE32.LLVirtualTest.Core.Parse;

/// <summary>
/// Classify parenthesis-split ll_def macro calls into the same named captures
/// previously produced by whole-call regexes in LlTestCaseGenerator.
/// </summary>
public static class LlDefMacroShapes
{
    private static readonly Regex InstArrowPath = new(
        @"^\(?\s*(?<inst>[A-Za-z0-9_]+)\s*\)?\s*->\s*(?<path>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex RegOffsetMember = new(
        @"^LL_[A-Za-z0-9_]*REG_OFFSET\s*\(\s*\(?\s*(?<inst>[A-Za-z0-9_]+)\s*\)?\s*->\s*(?<base>[A-Za-z0-9_]+)\s*,\s*(?<regidx>.+?)\)\s*\.\s*(?<mem>[A-Za-z0-9_]+)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex RegOffsetFlatBase = new(
        @"^LL_[A-Za-z0-9_]*REG_OFFSET\s*\(\s*\(?\s*(?<inst>[A-Za-z0-9_]+)\s*\)?\s*->\s*(?<base>[A-Za-z0-9_]+)\s*,\s*(?<regidx>.+?)\)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex RegOffsetFlatPath = new(
        @"^LL_[A-Za-z0-9_]*REG_OFFSET\s*\(\s*\(?\s*(?<inst>[A-Za-z0-9_]+)\s*\)?\s*->\s*(?<path>[A-Za-z0-9_.]+)\s*,\s*(?<regidx>.+?)\)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex RegOffsetNestedPath = new(
        @"^LL_[A-Za-z0-9_]*REG_OFFSET\s*\(\s*\(?\s*(?<inst>[A-Za-z0-9_]+)\s*\)?\s*->\s*(?<path>.+)\s*,\s*(?<regidx>.+)\)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex SimpleIdent = new(
        @"^[A-Za-z_][A-Za-z0-9_]*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex NamedMsk = new(
        @"^[A-Za-z0-9_]+_(?:Msk|MSK)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex NamedMskOrVal = new(
        @"^[A-Za-z0-9_]+_(?:Msk|MSK|Val)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex NamedMskMskValMask = new(
        @"^[A-Za-z0-9_]+_(?:Msk|MSK|MASK|Val)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex NamedPos = new(
        @"^[A-Za-z0-9_]+_Pos$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex HexOrDecLit = new(
        @"^(?:0x[0-9A-Fa-f]+|\d+)(?:UL|U)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex BitCall = new(
        @"^BIT\s*\(\s*(?<bitexpr>.+)\s*\)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex OneShiftPosAndMask = new(
        @"^\(\s*0x1(?:UL|U)?\s*<<\s*\(\s*(?<param>[A-Za-z_][A-Za-z0-9_]*)\s*&\s*0x1[fF](?:UL|U)?\s*\)\s*\)\s*&\s*(?<msk>[A-Za-z0-9_]+_(?:Msk|MSK))\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex MskAndParamShift = new(
        @"^(?<msk>[A-Za-z0-9_]+_(?:Msk|MSK))\s*&\s*\(\s*(?<param>[A-Za-z_][A-Za-z0-9_]*)\s*<<\s*(?<pos>[A-Za-z0-9_]+_Pos)\s*\)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex ChannelShiftedMask = new(
        @"^\(?\s*(?<msk>[A-Za-z0-9_]+_(?:Msk|MSK))\s*\)?\s*<<\s*\(",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex RuntimeAndComposite = new(
        @"^\(?\s*\(?\s*(?<param>[A-Za-z_][A-Za-z0-9_]*)\s*\)?\s*&\s*(?<msk>[A-Za-z0-9_]+_(?:Msk|MSK|MASK|Val))\s*\)?(?:\s*(?:<<\s*(?<shl>[A-Za-z0-9_]+_Pos|\d+)|>>\s*(?<shr>\d+)))?\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex RuntimeMaskAndVal = new(
        @"^\(\s*(?<mskparam>[A-Za-z_][A-Za-z0-9_]*)\s*&\s*(?<val>[A-Za-z0-9_]+_Val)\s*\)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex ChannelShiftedReadShift = new(
        @"^\(?\s*(?<msk>[A-Za-z0-9_]+_Msk)\s*\)?\s*<<\s*\(",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex PosPlusChannel = new(
        @"^\(\s*(?<pos>[A-Za-z0-9_]+_Pos)\s*\+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex LiteralClearFieldRhs = new(
        @"^\(+?\s*(?<param>[A-Za-z_][A-Za-z0-9_]*)\s*(?:\)*\s*(?<minus>-\s*1(?:UL|U)?))?\s*\)*\s*&\s*(?<clamp>0x[0-9A-Fa-f]+(?:UL|U)?|\d+(?:UL|U)?)\s*\)*\s*<<\s*\(?(?<pos>0x[0-9A-Fa-f]+(?:UL|U)?|\d+(?:UL|U)?)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex LiteralPosChannelClear = new(
        @"^\(\s*0x1(?:UL)?\s*<<\s*(?<pos>[A-Za-z0-9_]+_Pos)\s*\)\s*<<\s*\(",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex ArrayPath = new(
        @"^(?<arr>[A-Za-z_][A-Za-z0-9_]*)\s*\[\s*(?<idx>.+)\]\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex TrailingShiftPos = new(
        @"^\s*>>\s*(?<pos>[A-Za-z0-9_]+_Pos)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex TrailingEqZeroTernary = new(
        @"^\s*==\s*0(?:UL)?\s*\)\s*\?\s*1",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex TrailingEqSelf = new(
        @"^\s*==\s*\(\s*(?<msk>[A-Za-z_][A-Za-z0-9_]*)\s*\)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex PositionValOfMsk = new(
        @"^POSITION_VAL\s*\(\s*(?<msk>[A-Za-z0-9_]+_(?:Msk|MSK))\s*\)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    // ---------- presence helpers (replace Pattern.IsMatch) ----------

    public static bool HasSetClearOrWrite(string? text)
        => EnumerateSetClearStandard(text).Any()
           || MatchSetClearChannelShiftedMask(text).Success
           || MatchSetClearMskAndParamShift(text).Success
           || MatchSetClearRuntimeAndComposite(text).Success
           || MatchSetClearChannelBit(text).Success
           || MatchSetClearRegOffsetChannelBit(text).Success
           || MatchSetClearRegOffsetMemberMask(text).Success
           || MatchWriteRegOffsetMember(text).Success
           || MatchWriteRegOffsetFlat(text).Success
           || MatchWriteReg(text).Success;

    public static bool HasModifyReg(string? text)
        => LlDefMacroCallParser.HasAny(text, LlDefMacroKind.ModifyReg);

    public static bool HasStandardSetClear(string? text)
        => EnumerateSetClearStandard(text).Any();

    // ---------- SET/CLEAR ----------

    public static IReadOnlyList<MacroCapture> MatchesSetClearStandard(string? text)
        => EnumerateSetClearStandard(text).ToList();

    public static MacroCapture MatchSetClearStandard(string? text)
        => EnumerateSetClearStandard(text).FirstOrDefault() ?? MacroCapture.Fail();

    private static IEnumerable<MacroCapture> EnumerateSetClearStandard(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var msk = call.Arg(1);
            if (!SimpleIdent.IsMatch(msk)) continue;
            // Exclude shapes claimed by more specific matchers.
            if (BitCall.IsMatch(msk)) continue;
            yield return Capture(call,
                ("op", call.Name),
                ("inst", inst),
                ("path", path),
                ("msk", msk));
        }
    }

    public static MacroCapture MatchSetClearRegOffsetMemberMask(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            var off = RegOffsetMember.Match(call.Arg(0));
            if (!off.Success) continue;
            var msk = call.Arg(1);
            if (!NamedMsk.IsMatch(msk)) continue;
            return Capture(call,
                ("op", call.Name),
                ("inst", off.Groups["inst"].Value),
                ("base", off.Groups["base"].Value),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("mem", off.Groups["mem"].Value),
                ("msk", msk));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchSetClearRegOffsetRuntimeMask(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            var off = RegOffsetFlatBase.Match(call.Arg(0));
            if (!off.Success) continue;
            var rt = RuntimeMaskAndVal.Match(call.Arg(1));
            if (!rt.Success) continue;
            return Capture(call,
                ("op", call.Name),
                ("inst", off.Groups["inst"].Value),
                ("base", off.Groups["base"].Value),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("mskparam", rt.Groups["mskparam"].Value),
                ("val", rt.Groups["val"].Value));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchSetClearRegOffsetChannelBit(string? text)
        => MatchesSetClearRegOffsetChannelBit(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesSetClearRegOffsetChannelBit(string? text)
    {
        var list = new List<MacroCapture>();
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            var a0 = call.Arg(0);
            var off = RegOffsetNestedPath.Match(a0);
            if (!off.Success) continue;
            if (RegOffsetMember.IsMatch(a0))
                continue; // member+mask shape handled elsewhere
            var bit = BitCall.Match(call.Arg(1));
            if (!bit.Success) continue;
            list.Add(Capture(call,
                ("op", call.Name),
                ("inst", off.Groups["inst"].Value),
                ("path", off.Groups["path"].Value.Trim()),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("bitexpr", bit.Groups["bitexpr"].Value.Trim())));
        }

        return list;
    }

    public static MacroCapture MatchSetClearChannelBit(string? text)
        => MatchesSetClearChannelBit(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesSetClearChannelBit(string? text)
    {
        var list = new List<MacroCapture>();
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var bit = BitCall.Match(call.Arg(1));
            if (!bit.Success) continue;
            list.Add(Capture(call,
                ("op", call.Name),
                ("inst", inst),
                ("path", path),
                ("bitexpr", bit.Groups["bitexpr"].Value.Trim())));
        }

        return list;
    }

    public static MacroCapture MatchSetClearMskAndParamShift(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var m = MskAndParamShift.Match(call.Arg(1));
            if (!m.Success) continue;
            return Capture(call,
                ("op", call.Name),
                ("inst", inst),
                ("path", path),
                ("msk", m.Groups["msk"].Value),
                ("param", m.Groups["param"].Value),
                ("pos", m.Groups["pos"].Value));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchSetClearOneShiftPosAndMask(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var m = OneShiftPosAndMask.Match(call.Arg(1));
            if (!m.Success) continue;
            return Capture(call,
                ("op", call.Name),
                ("inst", inst),
                ("path", path),
                ("param", m.Groups["param"].Value),
                ("msk", m.Groups["msk"].Value));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchSetClearRuntimeAndComposite(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var m = RuntimeAndComposite.Match(call.Arg(1));
            if (!m.Success) continue;
            return Capture(call,
                ("op", call.Name),
                ("inst", inst),
                ("path", path),
                ("param", m.Groups["param"].Value),
                ("msk", m.Groups["msk"].Value),
                ("shl", m.Groups["shl"].Success ? m.Groups["shl"].Value : null),
                ("shr", m.Groups["shr"].Success ? m.Groups["shr"].Value : null));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchSetClearChannelShiftedMask(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.SetBit, LlDefMacroKind.ClearBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var m = ChannelShiftedMask.Match(call.Arg(1));
            if (!m.Success) continue;
            return Capture(call,
                ("op", call.Name),
                ("inst", inst),
                ("path", path),
                ("msk", m.Groups["msk"].Value));
        }

        return MacroCapture.Fail();
    }

    // ---------- WRITE_REG ----------

    public static MacroCapture MatchWriteReg(string? text)
        => EnumerateWriteReg(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesWriteReg(string? text)
        => EnumerateWriteReg(text).ToList();

    private static IEnumerable<MacroCapture> EnumerateWriteReg(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.WriteReg))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            yield return Capture(call,
                ("inst", inst),
                ("path", path),
                ("val", call.Arg(1)));
        }
    }

    public static MacroCapture MatchWriteRegOffsetMember(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.WriteReg))
        {
            if (!call.HasArgCount(2)) continue;
            var off = RegOffsetMember.Match(call.Arg(0));
            if (!off.Success) continue;
            return Capture(call,
                ("inst", off.Groups["inst"].Value),
                ("base", off.Groups["base"].Value),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("mem", off.Groups["mem"].Value),
                ("val", call.Arg(1)));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchWriteRegOffsetFlat(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.WriteReg))
        {
            if (!call.HasArgCount(2)) continue;
            var off = RegOffsetFlatPath.Match(call.Arg(0));
            if (!off.Success)
            {
                // Nested path without .MEM (Common.BDUPR0)
                off = RegOffsetNestedPath.Match(call.Arg(0));
                if (!off.Success || call.Arg(0).Contains(").")) continue;
                return Capture(call,
                    ("inst", off.Groups["inst"].Value),
                    ("path", off.Groups["path"].Value.Trim()),
                    ("regidx", off.Groups["regidx"].Value.Trim()),
                    ("val", call.Arg(1)));
            }

            return Capture(call,
                ("inst", off.Groups["inst"].Value),
                ("path", off.Groups["path"].Value),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("val", call.Arg(1)));
        }

        return MacroCapture.Fail();
    }

    // ---------- MODIFY_REG ----------

    public static MacroCapture MatchModifyReg(string? text)
        => MatchesModifyReg(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesModifyReg(string? text)
    {
        var list = new List<MacroCapture>();
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ModifyReg))
        {
            if (!call.HasAtLeastArgs(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var clear = call.Arg(1).TrimStart('(').Trim();
            var mskTok = Regex.Match(clear, @"^(?<msk>[A-Za-z0-9_]+_(?:Msk|MSK|Val))\b",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            if (!mskTok.Success) continue;
            list.Add(Capture(call,
                ("inst", inst),
                ("path", path),
                ("msk", mskTok.Groups["msk"].Value)));
        }

        return list;
    }

    public static MacroCapture MatchModifyRegFull(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ModifyReg))
        {
            if (!call.HasArgCount(3)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var clear = call.Arg(1);
            var mskTok = Regex.Match(clear, @"\b(?<msk>[A-Za-z0-9_]+_(?:Msk|MSK|Val))\b",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            if (!mskTok.Success) continue;
            return Capture(call,
                ("inst", inst),
                ("path", path),
                ("msk", mskTok.Groups["msk"].Value),
                ("rhs", call.Arg(2)));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchModifyRegOffsetMember(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ModifyReg))
        {
            if (!call.HasArgCount(3)) continue;
            var off = RegOffsetMember.Match(call.Arg(0));
            if (!off.Success) continue;
            var msk = call.Arg(1);
            if (!NamedMsk.IsMatch(msk)) continue;
            return Capture(call,
                ("inst", off.Groups["inst"].Value),
                ("base", off.Groups["base"].Value),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("mem", off.Groups["mem"].Value),
                ("msk", msk),
                ("rhs", call.Arg(2)));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchModifyRegOffsetFlat(string? text)
        => MatchesModifyRegOffsetFlat(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesModifyRegOffsetFlat(string? text)
    {
        var list = new List<MacroCapture>();
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ModifyReg))
        {
            if (!call.HasArgCount(3)) continue;
            var a0 = call.Arg(0);
            if (RegOffsetMember.IsMatch(a0)) continue;
            var off = RegOffsetNestedPath.Match(a0);
            if (!off.Success) continue;
            list.Add(Capture(call,
                ("inst", off.Groups["inst"].Value),
                ("path", off.Groups["path"].Value.Trim()),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("clear", call.Arg(1)),
                ("rhs", call.Arg(2))));
        }

        return list;
    }

    /// <summary>
    /// Nested/flat path MODIFY with literal-width shifted clear:
    /// <c>MODIFY_REG(inst-&gt;Common.EECER, 0x3UL &lt;&lt; (Evt%10)*2, ((Src&amp;0xc)&gt;&gt;2)&lt;&lt;...)</c>.
    /// </summary>
    public static MacroCapture MatchModifyRegLiteralWidthShift(string? text)
        => MatchesModifyRegLiteralWidthShift(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesModifyRegLiteralWidthShift(string? text)
    {
        var list = new List<MacroCapture>();
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ModifyReg))
        {
            if (!call.HasArgCount(3)) continue;
            var a0 = call.Arg(0);
            // REG_OFFSET forms are handled by OffsetFlat/OffsetMember.
            if (a0.Contains("REG_OFFSET", StringComparison.OrdinalIgnoreCase)) continue;
            if (!TryParseInstPath(a0, out var inst, out var path)) continue;
            var clear = call.Arg(1);
            if (!Regex.IsMatch(clear, @"0x[0-9A-Fa-f]+(?:UL|U)?\s*<<",
                    RegexOptions.CultureInvariant | RegexOptions.IgnoreCase))
                continue;
            list.Add(Capture(call,
                ("inst", inst),
                ("path", path),
                ("clear", clear),
                ("rhs", call.Arg(2))));
        }

        return list;
    }

    public static MacroCapture MatchModifyRegBitChannel(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ModifyReg))
        {
            if (!call.HasArgCount(3)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var bit = BitCall.Match(call.Arg(1));
            if (!bit.Success) continue;
            return Capture(call,
                ("inst", inst),
                ("path", path),
                ("bitexpr", bit.Groups["bitexpr"].Value.Trim()),
                ("rhs", call.Arg(2)));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchModifyRegLiteralPosChannelShift(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ModifyReg))
        {
            if (!call.HasArgCount(3)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var m = LiteralPosChannelClear.Match(call.Arg(1));
            if (!m.Success) continue;
            return Capture(call,
                ("inst", inst),
                ("path", path),
                ("pos", m.Groups["pos"].Value));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchModifyRegLiteralClearField(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ModifyReg))
        {
            if (!call.HasArgCount(3)) continue;
            if (!TryParseInstPath(call.Arg(0), out var inst, out var path)) continue;
            var clear = call.Arg(1);
            if (!HexOrDecLit.IsMatch(clear)) continue;
            var rhs = LiteralClearFieldRhs.Match(call.Arg(2));
            if (!rhs.Success) continue;
            return Capture(call,
                ("inst", inst),
                ("path", path),
                ("clear", clear),
                ("param", rhs.Groups["param"].Value),
                ("minus", rhs.Groups["minus"].Success ? rhs.Groups["minus"].Value : null),
                ("clamp", rhs.Groups["clamp"].Value),
                ("pos", rhs.Groups["pos"].Value));
        }

        return MacroCapture.Fail();
    }

    // ---------- READ_BIT_SHIFT ----------

    public static MacroCapture MatchReadBitShift(string? text)
        => EnumerateReadBitShift(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesReadBitShift(string? text)
        => EnumerateReadBitShift(text).ToList();

    private static IEnumerable<MacroCapture> EnumerateReadBitShift(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBitShift))
        {
            if (!call.HasArgCount(3)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var msk = call.Arg(1);
            var pos = call.Arg(2);
            var mskOk = NamedMsk.IsMatch(msk) || HexOrDecLit.IsMatch(msk)
                        || msk.EndsWith("_MSK", StringComparison.OrdinalIgnoreCase);
            var posOk = NamedPos.IsMatch(pos) || HexOrDecLit.IsMatch(pos);
            if (!mskOk || !posOk) continue;
            yield return Capture(call, ("path", path), ("msk", msk), ("pos", pos));
        }
    }

    public static MacroCapture MatchReadBitShiftScalar(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBitShift))
        {
            if (!call.HasArgCount(3)) continue;
            var src = call.Arg(0);
            if (!SimpleIdent.IsMatch(src) || src.Contains("->", StringComparison.Ordinal)) continue;
            var msk = call.Arg(1);
            if (!NamedMsk.IsMatch(msk) && !msk.EndsWith("_MSK", StringComparison.OrdinalIgnoreCase)) continue;
            var pos = call.Arg(2);
            string? posVal = null;
            if (NamedPos.IsMatch(pos))
                posVal = pos;
            else
            {
                var pv = PositionValOfMsk.Match(pos);
                if (!pv.Success) continue;
            }

            return Capture(call,
                ("src", src),
                ("msk", msk),
                ("pos", posVal));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitShiftRegOffsetMember(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBitShift))
        {
            if (!call.HasArgCount(3)) continue;
            var off = RegOffsetMember.Match(call.Arg(0));
            if (!off.Success) continue;
            var msk = call.Arg(1);
            var pos = call.Arg(2);
            if (!msk.EndsWith("_Msk", StringComparison.OrdinalIgnoreCase)) continue;
            if (!NamedPos.IsMatch(pos)) continue;
            return Capture(call,
                ("inst", off.Groups["inst"].Value),
                ("base", off.Groups["base"].Value),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("mem", off.Groups["mem"].Value),
                ("msk", msk),
                ("pos", pos));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitShiftRegOffsetFlat(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBitShift))
        {
            if (!call.HasArgCount(3)) continue;
            var off = RegOffsetFlatBase.Match(call.Arg(0));
            if (!off.Success) continue;
            var msk = call.Arg(1);
            var pos = call.Arg(2);
            if (!msk.EndsWith("_Msk", StringComparison.OrdinalIgnoreCase)) continue;
            if (!NamedPos.IsMatch(pos)) continue;
            return Capture(call,
                ("inst", off.Groups["inst"].Value),
                ("base", off.Groups["base"].Value),
                ("regidx", off.Groups["regidx"].Value.Trim()),
                ("msk", msk),
                ("pos", pos));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitShiftChannelShiftedMask(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBitShift))
        {
            if (!call.HasArgCount(3)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var m = ChannelShiftedReadShift.Match(call.Arg(1));
            if (!m.Success) continue;
            var posPart = PosPlusChannel.Match(call.Arg(2));
            if (!posPart.Success) continue;
            return Capture(call,
                ("path", path),
                ("msk", m.Groups["msk"].Value),
                ("pos", posPart.Groups["pos"].Value));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitShiftRuntimeAndComposite(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBitShift))
        {
            if (!call.HasArgCount(3)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var m = RuntimeAndComposite.Match(call.Arg(1));
            if (!m.Success) continue;
            var pos = call.Arg(2);
            if (!NamedPos.IsMatch(pos)) continue;
            return Capture(call,
                ("path", path),
                ("param", m.Groups["param"].Value),
                ("msk", m.Groups["msk"].Value),
                ("shl", m.Groups["shl"].Success ? m.Groups["shl"].Value : null),
                ("shr", m.Groups["shr"].Success ? m.Groups["shr"].Value : null),
                ("pos", pos));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitShiftChannelBit(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBitShift))
        {
            if (!call.HasAtLeastArgs(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            if (!BitCall.IsMatch(call.Arg(1))) continue;
            return Capture(call, ("path", path));
        }

        return MacroCapture.Fail();
    }

    // ---------- READ_BIT ----------

    public static MacroCapture MatchReadBitMask(string? text)
        => EnumerateReadBitMask(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesReadBitMask(string? text)
        => EnumerateReadBitMask(text).ToList();

    private static IEnumerable<MacroCapture> EnumerateReadBitMask(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var msk = call.Arg(1);
            if (!NamedMsk.IsMatch(msk) && !msk.EndsWith("_MSK", StringComparison.OrdinalIgnoreCase)) continue;
            yield return Capture(call, ("path", path), ("msk", msk));
        }
    }

    public static MacroCapture MatchReadBitThenShift(string? text)
        => MatchesReadBitThenShift(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesReadBitThenShift(string? text)
    {
        var list = new List<MacroCapture>();
        if (string.IsNullOrEmpty(text)) return list;
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var msk = call.Arg(1);
            if (!msk.EndsWith("_Msk", StringComparison.OrdinalIgnoreCase)) continue;
            var trail = LlDefMacroCallParser.TrailingText(text, call);
            var sh = TrailingShiftPos.Match(trail);
            if (!sh.Success) continue;
            list.Add(Capture(call, ("path", path), ("msk", msk), ("pos", sh.Groups["pos"].Value)));
        }

        return list;
    }

    public static MacroCapture MatchReadBitEqZeroBool(string? text)
    {
        if (string.IsNullOrEmpty(text)) return MacroCapture.Fail();
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var msk = call.Arg(1);
            if (!NamedMsk.IsMatch(msk) && !msk.EndsWith("_MSK", StringComparison.OrdinalIgnoreCase)) continue;
            var trail = LlDefMacroCallParser.TrailingText(text, call);
            if (!TrailingEqZeroTernary.IsMatch(trail)) continue;
            return Capture(call, ("path", path), ("msk", msk));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitParamEqBool(string? text)
    {
        if (string.IsNullOrEmpty(text)) return MacroCapture.Fail();
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var msk = call.Arg(1);
            if (!SimpleIdent.IsMatch(msk)) continue;
            var trail = LlDefMacroCallParser.TrailingText(text, call);
            var eq = TrailingEqSelf.Match(trail);
            if (!eq.Success) continue;
            if (!eq.Groups["msk"].Value.Equals(msk, StringComparison.Ordinal)) continue;
            return Capture(call, ("path", path), ("msk", msk));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitScalarMask(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBit))
        {
            if (!call.HasArgCount(2)) continue;
            var src = call.Arg(0);
            if (!SimpleIdent.IsMatch(src) || src.Contains("->", StringComparison.Ordinal)) continue;
            var msk = call.Arg(1);
            if (!NamedMsk.IsMatch(msk) && !msk.EndsWith("_MSK", StringComparison.OrdinalIgnoreCase)) continue;
            return Capture(call, ("src", src), ("msk", msk));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitChannelShiftedMask(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var m = ChannelShiftedMask.Match(call.Arg(1));
            if (!m.Success) continue;
            return Capture(call, ("path", path), ("msk", m.Groups["msk"].Value));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitRuntimeAndComposite(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var m = RuntimeAndComposite.Match(call.Arg(1));
            if (!m.Success) continue;
            return Capture(call,
                ("path", path),
                ("param", m.Groups["param"].Value),
                ("msk", m.Groups["msk"].Value),
                ("shl", m.Groups["shl"].Success ? m.Groups["shl"].Value : null),
                ("shr", m.Groups["shr"].Success ? m.Groups["shr"].Value : null));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadBitOrMaskBool(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadBit))
        {
            if (!call.HasArgCount(2)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var mskexpr = call.Arg(1);
            if (!mskexpr.Contains('|', StringComparison.Ordinal)) continue;
            return Capture(call, ("path", path), ("mskexpr", mskexpr));
        }

        return MacroCapture.Fail();
    }

    // ---------- READ_REG ----------

    public static MacroCapture MatchReadReg(string? text)
        => EnumerateReadReg(text).FirstOrDefault() ?? MacroCapture.Fail();

    public static IReadOnlyList<MacroCapture> MatchesReadReg(string? text)
        => EnumerateReadReg(text).ToList();

    private static IEnumerable<MacroCapture> EnumerateReadReg(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadReg))
        {
            if (!call.HasArgCount(1)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            yield return Capture(call, ("path", path));
        }
    }

    public static MacroCapture MatchReadRegBareArray(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadReg))
        {
            if (!call.HasArgCount(1)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            var arr = ArrayPath.Match(path);
            if (!arr.Success) continue;
            return Capture(call,
                ("arr", arr.Groups["arr"].Value),
                ("idx", arr.Groups["idx"].Value.Trim()),
                ("path", path));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchReadRegOffsetFlat(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadReg))
        {
            if (!call.HasArgCount(1)) continue;
            var off = RegOffsetFlatBase.Match(call.Arg(0));
            if (!off.Success) continue;
            return Capture(call,
                ("inst", off.Groups["inst"].Value),
                ("base", off.Groups["base"].Value),
                ("regidx", off.Groups["regidx"].Value.Trim()));
        }

        return MacroCapture.Fail();
    }

    public static MacroCapture MatchRefreshReadReg(string? text)
    {
        foreach (var call in LlDefMacroCallParser.EnumerateCalls(text, LlDefMacroKind.ReadReg))
        {
            if (!call.HasArgCount(1)) continue;
            if (!TryParseInstPath(call.Arg(0), out _, out var path)) continue;
            // Single flat member (OPDR_Refresh style).
            if (path.IndexOfAny(['.', '[', '(']) >= 0) continue;
            if (!SimpleIdent.IsMatch(path)) continue;
            return Capture(call, ("mem", path), ("path", path));
        }

        return MacroCapture.Fail();
    }

    // ---------- preferred selection ----------

    public static MacroCapture MatchPreferredSetClear(string? text, string functionName)
    {
        var matches = MatchesSetClearStandard(text);
        if (matches.Count == 0) return MacroCapture.Fail();
        if (matches.Count == 1) return matches[0];

        var wantSet = functionName.Contains("Enable", StringComparison.OrdinalIgnoreCase)
                      && !functionName.Contains("Disable", StringComparison.OrdinalIgnoreCase);
        var wantClear = functionName.Contains("Disable", StringComparison.OrdinalIgnoreCase)
                        || functionName.Contains("Reset", StringComparison.OrdinalIgnoreCase);
        foreach (var m in matches)
        {
            var op = m.Groups["op"].Value;
            if (wantSet && op.Equals("SET_BIT", StringComparison.OrdinalIgnoreCase))
                return m;
            if (wantClear && op.Equals("CLEAR_BIT", StringComparison.OrdinalIgnoreCase))
                return m;
        }

        return matches[^1];
    }

    public static MacroCapture MatchPreferredWriteReg(string? text)
    {
        var matches = MatchesWriteReg(text);
        if (matches.Count == 0) return MacroCapture.Fail();
        if (matches.Count == 1) return matches[0];

        var last = matches[^1];
        var lastPath = last.Groups["path"].Value.Trim();
        var samePath = 0;
        foreach (var m in matches)
        {
            if (string.Equals(m.Groups["path"].Value.Trim(), lastPath, StringComparison.OrdinalIgnoreCase))
                samePath++;
        }

        return samePath >= 2 ? last : matches[0];
    }

    // ---------- helpers ----------

    public static bool TryParseInstPath(string arg, out string inst, out string path)
    {
        inst = "";
        path = "";
        var m = InstArrowPath.Match(arg.Trim());
        if (!m.Success) return false;
        inst = m.Groups["inst"].Value;
        path = m.Groups["path"].Value.Trim();
        return path.Length > 0;
    }

    private static MacroCapture Capture(LlDefMacroCall call, params (string Key, string? Value)[] groups)
    {
        var map = new Dictionary<string, MacroGroup>(StringComparer.Ordinal);
        foreach (var (key, value) in groups)
        {
            if (value is null) continue;
            map[key] = new MacroGroup(true, value);
        }

        return new MacroCapture(true, call.StartIndex, call.RawSpan, map);
    }
}
