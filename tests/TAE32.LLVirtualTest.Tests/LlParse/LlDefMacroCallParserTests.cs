using FluentAssertions;
using TAE32.LLVirtualTest.Core.Parse;

namespace TAE32.LLVirtualTest.Tests.LlParse;

public sealed class LlDefMacroCallParserTests
{
    [Fact]
    public void Split_ReadBitShift_SimpleCanGetter()
    {
        const string body = """
            return (uint32_t)(READ_BIT_SHIFT(CANx->ETOC, CAN0_ETOC_ETOC_Msk, CAN0_ETOC_ETOC_Pos));
            """;

        var call = LlDefMacroCallParser.EnumerateCalls(body).Should().ContainSingle().Subject;
        call.Kind.Should().Be(LlDefMacroKind.ReadBitShift);
        call.Args.Should().HaveCount(3);
        call.Arg(0).Should().Be("CANx->ETOC");
        call.Arg(1).Should().Be("CAN0_ETOC_ETOC_Msk");
        call.Arg(2).Should().Be("CAN0_ETOC_ETOC_Pos");

        var shape = LlDefMacroShapes.MatchReadBitShift(body);
        shape.Success.Should().BeTrue();
        shape.Groups["path"].Value.Should().Be("ETOC");
        shape.Groups["msk"].Value.Should().Be("CAN0_ETOC_ETOC_Msk");
        shape.Groups["pos"].Value.Should().Be("CAN0_ETOC_ETOC_Pos");
    }

    [Fact]
    public void Split_SetBit_RegOffsetMemberMask()
    {
        const string body =
            "SET_BIT(LL_ADC_DMA_REG_OFFSET(ADCx->TCR0, Ch%N).TCR, ADC0_TCR0_START_Msk);";

        var call = LlDefMacroCallParser.EnumerateCalls(body).Should().ContainSingle().Subject;
        call.Kind.Should().Be(LlDefMacroKind.SetBit);
        call.Args.Should().HaveCount(2);
        call.Arg(0).Should().Contain("REG_OFFSET");
        call.Arg(0).Should().Contain(".TCR");
        call.Arg(1).Should().Be("ADC0_TCR0_START_Msk");

        var shape = LlDefMacroShapes.MatchSetClearRegOffsetMemberMask(body);
        shape.Success.Should().BeTrue();
        shape.Groups["op"].Value.Should().Be("SET_BIT");
        shape.Groups["base"].Value.Should().Be("TCR0");
        shape.Groups["mem"].Value.Should().Be("TCR");
        shape.Groups["msk"].Value.Should().Be("ADC0_TCR0_START_Msk");
    }

    [Fact]
    public void Split_SetBit_ChannelBitNestedParens()
    {
        const string body = "SET_BIT(ADCx->HIER, BIT(((Ch)%LL_ADC_CH_NUMS)));";

        var shape = LlDefMacroShapes.MatchSetClearChannelBit(body);
        shape.Success.Should().BeTrue();
        shape.Groups["path"].Value.Should().Be("HIER");
        shape.Groups["bitexpr"].Value.Should().Contain("Ch");
    }

    [Fact]
    public void Split_ModifyReg_ThreeArgsWithParenRhs()
    {
        const string body =
            "MODIFY_REG(RCUx->PLLCR, 0xc000UL, (((vco)) & 0x3UL) << 14UL);";

        var call = LlDefMacroCallParser.EnumerateCalls(body).Should().ContainSingle().Subject;
        call.Kind.Should().Be(LlDefMacroKind.ModifyReg);
        call.Args.Should().HaveCount(3);
        call.Arg(0).Should().Be("RCUx->PLLCR");
        call.Arg(1).Should().Be("0xc000UL");
        call.Arg(2).Should().Contain("vco");

        var shape = LlDefMacroShapes.MatchModifyRegLiteralClearField(body);
        shape.Success.Should().BeTrue();
        shape.Groups["path"].Value.Should().Be("PLLCR");
        shape.Groups["param"].Value.Should().Be("vco");
    }

    [Fact]
    public void Enumerate_PrefersReadBitShiftOverReadBit()
    {
        const string body = "x = READ_BIT_SHIFT(r->SR, M_Msk, M_Pos); y = READ_BIT(r->SR, M_Msk);";
        var calls = LlDefMacroCallParser.EnumerateCalls(body).ToList();
        calls.Should().HaveCount(2);
        calls[0].Kind.Should().Be(LlDefMacroKind.ReadBitShift);
        calls[1].Kind.Should().Be(LlDefMacroKind.ReadBit);
    }

    [Fact]
    public void Enumerate_DualModifyReg_EeSetSrc_FindsBothCalls()
    {
        const string body = """
            MODIFY_REG(LL_HRPWM_REG_OFFSET(HRPWMx->Common.EECR0, (Evt_x) / 5 % ((LL_HRPWM_EXT_EVT_NUMS + 4) / 5)),
                0x3UL << (((Evt_x) % 5) * 6 + HRPWM_COM_EECR0_EE0SRC_Pos),
                (((Src) & 0x3UL) << (((Evt_x) % 5) * 6 + HRPWM_COM_EECR0_EE0SRC_Pos)));
            MODIFY_REG(HRPWMx->Common.EECER, 0x3UL << (((Evt_x) % 10) * 2), ((((Src) & 0xcUL) >> 0x2UL) << (((Evt_x) % 10) * 2)));
            """;

        var calls = LlDefMacroCallParser.EnumerateCalls(body, LlDefMacroKind.ModifyReg).ToList();
        calls.Should().HaveCount(2);
        calls[0].Arg(0).Should().Contain("REG_OFFSET");
        calls[0].Arg(0).Should().Contain("EECR0");
        calls[1].Arg(0).Should().Contain("EECER");

        var offset = LlDefMacroShapes.MatchesModifyRegOffsetFlat(body);
        offset.Should().ContainSingle();
        offset[0].Groups["path"].Value.Should().Contain("EECR0");

        var widthShift = LlDefMacroShapes.MatchesModifyRegLiteralWidthShift(body);
        widthShift.Should().ContainSingle();
        widthShift[0].Groups["path"].Value.Should().Contain("EECER");
    }

    [Fact]
    public void SplitCommaSeparatedArgs_RespectsNesting()
    {
        var args = LlDefMacroCallParser.SplitCommaSeparatedArgs(
            "LL_X_REG_OFFSET(A->B, (i)%3).M, (Mask & Val), rhs(a,b)");
        args.Should().HaveCount(3);
        args[0].Should().StartWith("LL_X_REG_OFFSET");
        args[1].Should().Be("(Mask & Val)");
        args[2].Should().Be("rhs(a,b)");
    }
}
