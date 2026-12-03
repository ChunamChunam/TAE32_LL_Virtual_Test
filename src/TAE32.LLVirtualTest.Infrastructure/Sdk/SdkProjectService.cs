using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TAE32.LLVirtualTest.Core.Entities;
using TAE32.LLVirtualTest.Infrastructure.Data;

namespace TAE32.LLVirtualTest.Infrastructure.Sdk;

public sealed class SdkProjectService : ISdkProjectService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILogger<SdkProjectService> _logger;

    public SdkProjectService(IDbContextFactory<AppDbContext> dbFactory, ILogger<SdkProjectService> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<IReadOnlyList<SdkProject>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.SdkProjects
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<SdkProject?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var actives = await db.SdkProjects.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderByDescending(x => x.UpdatedAtUtc ?? x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        if (actives.Count == 1)
            return actives[0];
        if (actives.Count > 1)
            return actives.OrderByDescending(x => x.UpdatedAtUtc ?? x.CreatedAtUtc).First();

        return await db.SdkProjects.AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task EnsureWorkspaceProjectAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await db.SdkProjects
            .OrderByDescending(x => x.UpdatedAtUtc ?? x.CreatedAtUtc)
            .ThenByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        if (all.Count == 0)
            return;
        if (all.Any(x => x.IsActive))
            return;

        foreach (var p in all)
            p.IsActive = false;
        all[0].IsActive = true;
        all[0].UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Workspace SDK auto-selected after restore: {Name}", all[0].Name);
    }

    public async Task SetCurrentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await db.SdkProjects.ToListAsync(cancellationToken);
        if (all.Count == 0)
            throw new InvalidOperationException("没有已导入的 SDK 工程。");
        if (all.All(x => x.Id != id))
            throw new InvalidOperationException("SDK 工程不存在。");

        foreach (var p in all)
            p.IsActive = p.Id == id;
        var current = all.First(p => p.Id == id);
        current.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Current SDK workspace project set to {Name} ({Id})", current.Name, current.Id);
    }

    public async Task<SdkProject?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.SdkProjects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<SdkProject> AddAsync(string name, string sdkRootPath, string scanResultsPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("项目名称不能为空。", nameof(name));
        if (string.IsNullOrWhiteSpace(sdkRootPath) || !Directory.Exists(sdkRootPath))
            throw new DirectoryNotFoundException($"SDK 路径不存在: {sdkRootPath}");
        if (string.IsNullOrWhiteSpace(scanResultsPath) || !Directory.Exists(scanResultsPath))
            throw new DirectoryNotFoundException($"扫描结果目录不存在: {scanResultsPath}");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = new SdkProject
        {
            Name = name.Trim(),
            SdkRootPath = Path.GetFullPath(sdkRootPath),
            ScanResultsPath = Path.GetFullPath(scanResultsPath),
            ScanStatus = ScanStatus.NotScanned,
            CreatedAtUtc = DateTime.UtcNow,
            IsActive = true
        };

        db.SdkProjects.Add(entity);
        foreach (var other in db.SdkProjects.Where(x => x.Id != entity.Id))
            other.IsActive = false;
        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Added SDK project {Name} ({Id}). Original SDK files are never deleted by this app.", entity.Name, entity.Id);
        return entity;
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Heavy cascade (thousands of LL/register rows). Use ExecuteDelete + ConfigureAwait(false)
        // so callers can offload without freezing the WPF UI thread.
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.SdkProjects.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("SDK 项目不存在。");

        _logger.LogWarning(
            "Removing SDK project metadata {Name} ({Id}). SdkRootPath kept on disk: {Path}",
            entity.Name, entity.Id, entity.SdkRootPath);

        // Deepest dependents first — ExecuteDelete does not apply EF client cascades.
        await db.LlFunctionParameters
            .Where(x => db.LlFunctions.Any(f => f.Id == x.LlFunctionId && f.SdkProjectId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.LlFunctionOperations
            .Where(x => db.LlFunctions.Any(f => f.Id == x.LlFunctionId && f.SdkProjectId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.LlFunctionCalls
            .Where(x => db.LlFunctions.Any(f => f.Id == x.LlFunctionId && f.SdkProjectId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.LlRegisterAccesses
            .Where(x => db.LlFunctions.Any(f => f.Id == x.LlFunctionId && f.SdkProjectId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.LlRegisterReferences
            .Where(x => db.LlFunctions.Any(f => f.Id == x.LlFunctionId && f.SdkProjectId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.LlParseDiagnostics.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.LlMacroInfos.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.LlFunctions.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        await db.RegisterFields
            .Where(x => db.RegisterDefinitions.Any(r => r.Id == x.RegisterDefinitionId && r.SdkProjectId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.RegisterEnumValues
            .Where(x => db.RegisterDefinitions.Any(r => r.Id == x.RegisterDefinitionId && r.SdkProjectId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.RegisterMacroReferences.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.RegisterParseDiagnostics.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.RegisterDefinitions.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        await db.TestSuiteCases
            .Where(x => db.TestSuites.Any(s => s.Id == x.TestSuiteId && s.SdkProjectId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.TestReportArtifacts.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.TestBatchRuns.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.TestSuites.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.TestPlans.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        await db.LlTestRuns.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.LlTestCases.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        await db.PeripheralInstances.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.Peripherals.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.SdkFiles.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.ScanRecords.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.Chips.Where(x => x.SdkProjectId == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        await db.SdkProjects.Where(x => x.Id == id)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("SDK project {Id} and related rows removed (SDK files on disk untouched).", id);
    }

    public async Task UpdatePathsAsync(Guid id, string sdkRootPath, string scanResultsPath, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.SdkProjects.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("SDK 项目不存在。");

        if (!Directory.Exists(sdkRootPath))
            throw new DirectoryNotFoundException($"SDK 路径不存在: {sdkRootPath}");
        if (!Directory.Exists(scanResultsPath))
            throw new DirectoryNotFoundException($"扫描结果目录不存在: {scanResultsPath}");

        entity.SdkRootPath = Path.GetFullPath(sdkRootPath);
        entity.ScanResultsPath = Path.GetFullPath(scanResultsPath);
        entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }
}
