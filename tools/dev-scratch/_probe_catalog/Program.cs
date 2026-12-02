using System.Runtime.Loader;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TAE32.LLVirtualTest.Infrastructure;
using TAE32.LLVirtualTest.Infrastructure.Data;
using TAE32.LLVirtualTest.Infrastructure.TestEngine;
// Force BaseDirectory-like by setting current directory
Directory.SetCurrentDirectory(@"D:\Code\12_TAE32_LL_Virtual_Test\tools\_regen_all_and_run\bin\Debug\net8.0");
Console.WriteLine("BaseDirectory=" + AppContext.BaseDirectory);
Console.WriteLine("CWD=" + Directory.GetCurrentDirectory());
var dbPath = @"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db";
var services = new ServiceCollection();
services.AddInfrastructure(dbPath);
await using var sp = services.BuildServiceProvider();
var db = sp.GetRequiredService<AppDbContext>();
var gen = sp.GetRequiredService<LlTestCaseGenerator>();
var fn = await db.LlFunctions.AsNoTracking().FirstAsync(f => f.FunctionName == "LL_DAC_RetrieveOutputData");
try {
  var cases = await gen.GenerateAsync(fn.Id);
  foreach (var c in cases) Console.WriteLine($"OK {c.Status} {c.Name}");
} catch (Exception ex) {
  Console.WriteLine("EX: " + ex);
}
