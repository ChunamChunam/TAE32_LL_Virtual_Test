using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TAE32.LLVirtualTest.Core.Interfaces;
using TAE32.LLVirtualTest.Infrastructure;
using TAE32.LLVirtualTest.Infrastructure.Data;
var dbPath=@"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db";
var sc=new ServiceCollection(); sc.AddLogging(); sc.AddInfrastructure(dbPath);
var sp=sc.BuildServiceProvider();
await using var db=await sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
var pid=await db.SdkProjects.Select(x=>x.Id).FirstAsync();
var ids=await db.LlFunctions.AsNoTracking()
  .Where(x=>x.SdkProjectId==pid && (x.PeripheralName=="DMA"||x.PeripheralName=="HRPWM"||x.PeripheralName=="WWDG"
    || (x.StaticAnalysisJson!=null && x.StaticAnalysisJson.Contains("Error"))))
  .Select(x=>x.Id).ToListAsync();
await db.LlFunctions.Where(x=>ids.Contains(x.Id)).ExecuteUpdateAsync(s=>s
  .SetProperty(f=>f.StaticAnalysisStamp,(string?)null).SetProperty(f=>f.StaticAnalysisJson,(string?)null));
var r=await sp.GetRequiredService<ILlStaticAnalysisPersistService>().AnalyzeFunctionsAsync(pid, ids); Console.WriteLine(r.Message);

