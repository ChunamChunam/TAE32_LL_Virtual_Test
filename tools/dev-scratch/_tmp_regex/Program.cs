using System.Text.Json; using Microsoft.Data.Sqlite;
var path=@"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db";
using var c=new SqliteConnection($"Data Source={path};Mode=ReadOnly"); c.Open();
using var cmd=c.CreateCommand();
cmd.CommandText="SELECT PeripheralName, FunctionName, StaticAnalysisJson FROM LlFunctions WHERE StaticAnalysisJson LIKE '%Error%' LIMIT 30";
using var r=cmd.ExecuteReader();
while(r.Read()){
  var diags=JsonSerializer.Deserialize<List<D>>(r.GetString(2), new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??new();
  foreach(var d in diags.Where(x=>x.Severity=="Error"))
    Console.WriteLine($"{r.GetString(0)}/{r.GetString(1)}: {d.RuleId}: {d.Description}");
}
sealed class D{public string RuleId{get;set;}=""; public string Severity{get;set;}=""; public string Description{get;set;}="";}
