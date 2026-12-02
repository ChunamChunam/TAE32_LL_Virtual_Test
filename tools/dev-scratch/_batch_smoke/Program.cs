using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TAE32.LLVirtualTest.Core.Interfaces;
using TAE32.LLVirtualTest.Core.Models;
using TAE32.LLVirtualTest.Infrastructure;
using TAE32.LLVirtualTest.Infrastructure.Data;

var dbPath = args.Length > 0
    ? args[0]
    : @"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db";
var take = args.Length > 1 && int.TryParse(args[1], out var n) ? n : 3;

Console.WriteLine($"DB={dbPath}");
Console.WriteLine($"take={take}");

var services = new ServiceCollection();
services.AddLogging();
services.AddInfrastructure(dbPath, Path.Combine(Path.GetTempPath(), "tae32_batch_smoke_logs"));
var sp = services.BuildServiceProvider();

await using var db = await sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
var ids = await db.LlTestCases.AsNoTracking()
    .Where(x => x.PeripheralName == "ADC")
    .OrderBy(x => x.Name)
    .Select(x => x.Id)
    .Take(take)
    .ToListAsync();

Console.WriteLine($"cases={ids.Count}");
if (ids.Count == 0)
{
    Console.WriteLine("No ADC cases found.");
    return 2;
}

var engine = sp.GetRequiredService<ILLTestEngine>();
var swTotal = Stopwatch.StartNew();
var last = Stopwatch.StartNew();
var progress = new Progress<string>(m =>
{
    Console.WriteLine($"[+{last.Elapsed.TotalSeconds:F1}s / total {swTotal.Elapsed.TotalSeconds:F1}s] {m}");
    last.Restart();
});

using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(8));
try
{
    var results = await engine.RunManyAsync(ids, progress, cts.Token);
    Console.WriteLine("---");
    Console.WriteLine($"DONE in {swTotal.Elapsed.TotalSeconds:F1}s, count={results.Count}");
    foreach (var r in results)
        Console.WriteLine($"  {r.Status,-12} fail={r.FailureReason ?? "-"} duration? compile={r.CompileSucceeded} exec={r.ExecuteCompleted}");
    return 0;
}
catch (Exception ex)
{
    Console.WriteLine($"FAIL after {swTotal.Elapsed.TotalSeconds:F1}s: {ex.GetType().Name}: {ex.Message}");
    Console.WriteLine(ex);
    return 1;
}
