
namespace TAE32.LLVirtualTest.Core.Register;

/// <summary>SDK register definition parsing (Phase 4).</summary>
public interface IRegisterParser
{
    Task<RegisterParseSummary> ParseAsync(Guid sdkProjectId, CancellationToken cancellationToken = default);
}
