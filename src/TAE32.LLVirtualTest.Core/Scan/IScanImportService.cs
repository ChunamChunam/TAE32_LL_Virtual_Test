
namespace TAE32.LLVirtualTest.Core.Scan;

public interface IScanImportService
{
    Task<ImportResult> ImportAsync(Guid sdkProjectId, CancellationToken cancellationToken = default);
}
