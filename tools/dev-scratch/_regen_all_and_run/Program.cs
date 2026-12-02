using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TAE32.LLVirtualTest.Core.Enums;
using TAE32.LLVirtualTest.Core.Interfaces;
using TAE32.LLVirtualTest.Core.Models;
using TAE32.LLVirtualTest.Infrastructure;
using TAE32.LLVirtualTest.Infrastructure.Data;

static string FindWorkspaceRoot()
{
    var dir = AppContext.BaseDirectory;
    for (var i = 0; i < 12; i++)
    {
        if (File.Exists(Path.Combine(dir, "TAE32.LLVirtualTest.sln")))
            return dir;
        var parent = Path.GetDirectoryName(dir);
        if (string.IsNullOrEmpty(parent) || parent == dir) break;
        dir = parent;
    }

    return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
}

static string FlatReason(string? s)
{
    if (string.IsNullOrEmpty(s)) return "";
    return s.Replace('\r', ' ').Replace('\n', ' ');
}

static string Categorize(string status, string? fr)
{
    fr ??= "";
    if (status == nameof(LlTestRunStatus.Skipped))
    {
        if (fr.Contains("无返回值") || fr.Contains("不能判 Passed") || fr.Contains("仅超时"))
            return "SKIP_NO_ASSERTION";
        return "SKIP_OTHER";
    }

    if (status == nameof(LlTestRunStatus.StaticAnalysisFailed)) return "STATIC_ANALYSIS";
    if (fr.Contains("返回值不匹配") && fr.Contains("虚拟 MCU")) return "FAIL_RETURN_AND_REG_MISSING";
    if (fr.Contains("返回值不匹配")) return "FAIL_RETURN_MISMATCH";
    if (fr.Contains("虚拟 MCU")) return "FAIL_REG_MISSING";
    if (fr.Contains("W1C")) return "FAIL_W1C_CLEAR";
    if (fr.Contains("SET_BIT")) return "FAIL_SET_BIT";
    if (fr.Contains("CLEAR_BIT")) return "FAIL_CLEAR_BIT";
    if (fr.Contains("MODIFY_REG")) return "FAIL_MODIFY_REG";
    if (fr.Contains("WRITE_REG") || fr.Contains("RegisterWrite") || fr.Contains("未检测到目标寄存器写入"))
        return "FAIL_REGISTER_WRITE";
    if (string.IsNullOrWhiteSpace(fr)) return "FAIL_EMPTY";
    return "FAIL_OTHER";
}

var workspaceRoot = FindWorkspaceRoot();
var defaultDb = Path.Combine(
    workspaceRoot,
    "src", "TAE32.LLVirtualTest.App", "bin", "Debug", "net8.0-windows", "data",
    "tae32_ll_virtual_test.db");
var dbPath = defaultDb;
if (args.Contains("--db") && Array.IndexOf(args, "--db") + 1 < args.Length)
    dbPath = args[Array.IndexOf(args, "--db") + 1];
else
{
    // Positional DB only when it looks like a path (exists or ends with .db).
    var positional = args.FirstOrDefault(a => !a.StartsWith('-'));
    if (!string.IsNullOrWhiteSpace(positional)
        && (positional.EndsWith(".db", StringComparison.OrdinalIgnoreCase)
            || File.Exists(positional)))
        dbPath = positional;
}

var skipRun = args.Contains("--generate-only");
var skipGen = args.Contains("--run-only");
// Default ON: stop at first non-Passed. Use --no-fail-fast for full batch.
var failFast = !args.Contains("--no-fail-fast");
string? periFilter = null;
if (args.Contains("--peri") && Array.IndexOf(args, "--peri") + 1 < args.Length)
    periFilter = args[Array.IndexOf(args, "--peri") + 1];

if (!File.Exists(dbPath))
{
    Console.Error.WriteLine("数据库不存在: " + dbPath);
    return 1;
}

var sdkRoot = Path.Combine(workspaceRoot, "SDKContent", "Tai-Action.TAE32G58xx_DFP.2.0.0 ReleaseV2.0.0");
var reportPath = Path.Combine(workspaceRoot, "tmp_regen_run_report.md");
var failPath = Path.Combine(workspaceRoot, "tmp_fail_fast.md");
Console.OutputEncoding = Encoding.UTF8;
Console.WriteLine($"DB:  {dbPath}");
Console.WriteLine($"SDK: {sdkRoot}");
Console.WriteLine($"Report: {reportPath}");
Console.WriteLine($"FailFast: {failFast}" + (periFilter is null ? "" : $" Peri={periFilter}"));

var services = new ServiceCollection();
services.AddLogging();
services.AddInfrastructure(dbPath, Path.Combine(Path.GetTempPath(), "tae32_ll_regen_run_logs"));
var sp = services.BuildServiceProvider();
var dbFactory = sp.GetRequiredService<IDbContextFactory<AppDbContext>>();
var engine = sp.GetRequiredService<ILLTestEngine>();
var store = sp.GetRequiredService<ILlTestCaseStore>();
var batches = sp.GetRequiredService<ITestBatchService>();

Guid sdkProjectId;
await using (var db = await dbFactory.CreateDbContextAsync())
{
    var project = await db.SdkProjects.AsNoTracking().FirstAsync();
    sdkProjectId = project.Id;
    if (!Directory.Exists(project.SdkRootPath) && Directory.Exists(sdkRoot))
    {
        var entity = await db.SdkProjects.FirstAsync(x => x.Id == project.Id);
        entity.SdkRootPath = sdkRoot;
        await db.SaveChangesAsync();
        Console.WriteLine("已修正 SdkRootPath → " + sdkRoot);
    }
    else if (!Directory.Exists(project.SdkRootPath))
    {
        Console.Error.WriteLine("SDK 根目录不存在: " + project.SdkRootPath);
        return 2;
    }
}

// ---- 1) Clear all prior results ----
Console.WriteLine("\n=== 1) 清除全部测试结果 ===");
await using (var db = await dbFactory.CreateDbContextAsync())
{
    var runs = await db.LlTestRuns.ExecuteDeleteAsync();
    var batchRuns = await db.TestBatchRuns.ExecuteDeleteAsync();
    var reports = 0;
    try { reports = await db.TestReportArtifacts.ExecuteDeleteAsync(); } catch { /* optional table */ }
    Console.WriteLine($"已删除 LlTestRuns={runs}, TestBatchRuns={batchRuns}, TestReportArtifacts={reports}");
}

List<string> peripherals;
await using (var db = await dbFactory.CreateDbContextAsync())
{
    peripherals = await db.LlFunctions.AsNoTracking()
        .Where(f => f.SdkProjectId == sdkProjectId
                    && f.PeripheralName != null
                    && f.PeripheralName != ""
                    && (f.Form == null || f.Form.Contains("inline")))
        .Select(f => f.PeripheralName!)
        .Distinct()
        .OrderBy(x => x)
        .ToListAsync();
}

if (!string.IsNullOrWhiteSpace(periFilter))
{
    peripherals = peripherals
        .Where(p => p.Equals(periFilter, StringComparison.OrdinalIgnoreCase))
        .ToList();
    if (peripherals.Count == 0)
    {
        Console.Error.WriteLine("未找到外设: " + periFilter);
        return 3;
    }
}

if (!skipGen)
{
    Console.WriteLine("\n=== 2) 重新生成用例 ===");
    Console.WriteLine($"外设数: {peripherals.Count} → {string.Join(", ", peripherals)}");
    var genSw = Stopwatch.StartNew();
    var totalFn = 0;
    var totalCases = 0;
    foreach (var peri in peripherals)
    {
        var periSw = Stopwatch.StartNew();
        var progress = new Progress<(int FunctionIndex, int FunctionTotal, int CasesSaved, string PeripheralName)>(p =>
        {
            if (p.FunctionIndex == p.FunctionTotal || p.FunctionIndex % 50 == 0)
                Console.WriteLine($"  [{p.PeripheralName}] {p.FunctionIndex}/{p.FunctionTotal} saved={p.CasesSaved}");
        });
        try
        {
            var (fn, saved) = await engine.GenerateAndSaveForPeripheralAsync(
                sdkProjectId, peri, progress);
            totalFn += fn;
            totalCases += saved;
            Console.WriteLine($"  ✓ {peri}: functions={fn} cases={saved} in {periSw.Elapsed.TotalSeconds:F1}s");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  ✗ {peri}: {ex.Message}");
            if (failFast)
            {
                await File.WriteAllTextAsync(failPath,
                    $"# Fail-fast (generate)\n- Peri: {peri}\n- Error: {ex}\n", Encoding.UTF8);
                return 10;
            }
        }
    }

    var marked = await store.MarkFilteredReadyAsync(sdkProjectId);
    Console.WriteLine($"Draft→Ready: {marked}");
    Console.WriteLine($"生成合计: functions={totalFn} casesWritten≈{totalCases} elapsed={genSw.Elapsed}");
}

int caseCount;
await using (var db = await dbFactory.CreateDbContextAsync())
{
    caseCount = await db.LlTestCases.CountAsync(c => c.SdkProjectId == sdkProjectId
        && (periFilter == null || c.PeripheralName == periFilter));
    Console.WriteLine($"当前用例总数(范围): {caseCount}");
}

if (skipRun)
{
    Console.WriteLine("--generate-only: 跳过运行");
    return 0;
}

// ---- 3) Run peri-by-peri; fail-fast on first non-Passed ----
Console.WriteLine("\n=== 3) 按外设运行" + (failFast ? "（遇非 Passed 立即停）" : "") + " ===");
var runSw = Stopwatch.StartNew();
var sumPassed = 0;
var sumFailed = 0;
var sumSkipped = 0;
var sumTotal = 0;
var allBlockers = new List<(string Status, string? FailureReason, string? PeripheralName, string FunctionName, string Name, string? Notes)>();
var periSummaries = new List<string>();

foreach (var peri in peripherals)
{
    Console.WriteLine($"\n--- Run {peri} ---");
    var lastMsg = Stopwatch.StartNew();
    var progressBatch = new Progress<TestBatchProgress>(p =>
    {
        if (p.Completed == 0 || p.Completed == p.Total || p.Completed % 25 == 0 || lastMsg.Elapsed.TotalSeconds >= 15)
        {
            Console.WriteLine(
                $"  [{p.Completed}/{p.Total}] {p.Percent:F1}% {p.CurrentCaseName} | {p.Message}");
            lastMsg.Restart();
        }
    });

    var batch = await batches.RunAsync(new TestBatchRunRequest
    {
        SdkProjectId = sdkProjectId,
        ScopeKind = "Peripheral",
        ScopeValue = peri
    }, progressBatch);

    sumTotal += batch.TotalCount;
    sumPassed += batch.PassedCount;
    sumFailed += batch.FailedCount + batch.ErrorCount + batch.CompileFailCount + batch.TimeoutCount;
    sumSkipped += batch.SkippedCount;

    var periLine =
        $"  {peri}: Total={batch.TotalCount} Passed={batch.PassedCount} Failed={batch.FailedCount} " +
        $"Skipped={batch.SkippedCount} Error={batch.ErrorCount} CompileFail={batch.CompileFailCount}";
    Console.WriteLine(periLine);
    periSummaries.Add(periLine.TrimStart());

    var runIds = JsonSerializer.Deserialize<List<Guid>>(batch.CaseRunIdsJson) ?? new List<Guid>();
    List<(string Status, string? FailureReason, string? PeripheralName, string FunctionName, string Name, string? Notes)> nonPassed;
    await using (var db = await dbFactory.CreateDbContextAsync())
    {
        nonPassed = new();
        foreach (var chunk in runIds.Chunk(400))
        {
            var part = await (
                from r in db.LlTestRuns.AsNoTracking()
                join c in db.LlTestCases.AsNoTracking() on r.LlTestCaseId equals c.Id
                where chunk.Contains(r.Id) && r.Status != nameof(LlTestRunStatus.Passed)
                orderby c.FunctionName, c.Name
                select new ValueTuple<string, string?, string?, string, string, string?>(
                    r.Status, r.FailureReason, c.PeripheralName, c.FunctionName, c.Name, c.Notes)
            ).ToListAsync();
            nonPassed.AddRange(part);
        }
    }

    var blockers = nonPassed;

    if (blockers.Count == 0)
        continue;

    allBlockers.AddRange(blockers);
    if (!failFast)
    {
        Console.WriteLine($"  *** 非 Passed {blockers.Count} — 继续全量 ***");
        foreach (var x in blockers.Take(8))
        {
            var r = FlatReason(x.FailureReason);
            if (r.Length > 140) r = r[..140] + "...";
            Console.WriteLine($"    - [{Categorize(x.Status, x.FailureReason)}] {x.Name}: {r}");
        }

        if (blockers.Count > 8)
            Console.WriteLine($"    ... 另有 {blockers.Count - 8} 条见报告");
        continue;
    }

    var first = blockers[0];
    var cat = Categorize(first.Status, first.FailureReason);
    var fr = FlatReason(first.FailureReason);
    var sbFail = new StringBuilder();
    sbFail.AppendLine("# Fail-fast stop");
    sbFail.AppendLine($"- Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
    sbFail.AppendLine($"- Peripheral: {peri}");
    sbFail.AppendLine($"- Category: {cat}");
    sbFail.AppendLine($"- Case: {first.Name}");
    sbFail.AppendLine($"- Function: {first.FunctionName}");
    sbFail.AppendLine($"- Status: {first.Status}");
    sbFail.AppendLine($"- Reason: {fr}");
    sbFail.AppendLine($"- Notes: {first.Notes}");
    sbFail.AppendLine();
    sbFail.AppendLine($"## All non-Passed in {peri}: {blockers.Count}");
    foreach (var x in blockers.Take(30))
    {
        var r = FlatReason(x.FailureReason);
        if (r.Length > 180) r = r[..180] + "...";
        sbFail.AppendLine($"- [{Categorize(x.Status, x.FailureReason)}] **{x.Name}**: {r}");
    }

    await System.IO.File.WriteAllTextAsync(failPath, sbFail.ToString(), Encoding.UTF8);
    Console.WriteLine("\n*** FAIL-FAST ***");
    Console.WriteLine($"  [{cat}] {first.Name}");
    Console.WriteLine($"  {fr}");
    Console.WriteLine($"详情: {failPath}");
    Console.WriteLine(
        $"累计至停: Total={sumTotal} Passed={sumPassed} FailedLike={sumFailed} Skipped={sumSkipped} Blockers={allBlockers.Count} elapsed={runSw.Elapsed}");
    return 20;
}

Console.WriteLine(
    $"\n全部完成: Total={sumTotal} Passed={sumPassed} FailedLike={sumFailed} Skipped={sumSkipped} " +
    $"Blockers={allBlockers.Count} elapsed={runSw.Elapsed}");

var sb = new StringBuilder();
sb.AppendLine("# Regen + Full Run Report");
sb.AppendLine($"- Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
sb.AppendLine(
    $"- Summary: Total={sumTotal} Passed={sumPassed} FailedLike={sumFailed} Skipped={sumSkipped} Blockers={allBlockers.Count}");
sb.AppendLine($"- Duration: {runSw.Elapsed}");
sb.AppendLine($"- Result: {(allBlockers.Count == 0 ? "ALL_PASSED" : "HAS_BLOCKERS")}");
sb.AppendLine();
sb.AppendLine("## Per-peripheral");
foreach (var line in periSummaries)
    sb.AppendLine($"- {line}");
sb.AppendLine();
if (allBlockers.Count == 0)
{
    sb.AppendLine("## Blockers");
    sb.AppendLine("无。");
}
else
{
    sb.AppendLine($"## Blockers: {allBlockers.Count}");
    foreach (var g in allBlockers.GroupBy(x => x.PeripheralName ?? "?").OrderBy(g => g.Key))
    {
        sb.AppendLine();
        sb.AppendLine($"### {g.Key} ({g.Count()})");
        foreach (var x in g)
        {
            var r = FlatReason(x.FailureReason);
            if (r.Length > 220) r = r[..220] + "...";
            sb.AppendLine($"- [{Categorize(x.Status, x.FailureReason)}] **{x.Name}**: {r}");
        }
    }

    var byCat = allBlockers
        .GroupBy(x => Categorize(x.Status, x.FailureReason))
        .OrderByDescending(g => g.Count());
    sb.AppendLine();
    sb.AppendLine("## By category");
    foreach (var g in byCat)
        sb.AppendLine($"- {g.Key}: {g.Count()}");
}

await File.WriteAllTextAsync(reportPath, sb.ToString(), Encoding.UTF8);
Console.WriteLine($"报告已写: {reportPath}");
return allBlockers.Count == 0 ? 0 : 21;
