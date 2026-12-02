namespace TAE32.LLVirtualTest.Core.Parse;

/// <summary>Register macros defined in taexxx_ll_def.h.</summary>
public enum LlDefMacroKind
{
    SetBit,
    ClearBit,
    ModifyReg,
    WriteReg,
    ReadReg,
    ReadBit,
    ReadBitShift,
    ClearReg
}
