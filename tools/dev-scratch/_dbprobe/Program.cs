using Microsoft.Data.Sqlite;
var path = @"D:\Code\12_TAE32_LL_Virtual_Test\Publish\data\tae32_ll_virtual_test.db";
using var c = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
c.Open();
using var cmd = c.CreateCommand();
cmd.CommandText = @"
SELECT f.FunctionName, a.AccessKind, substr(a.Expression,1,120), a.RegisterPath
FROM LlFunctions f
JOIN LlRegisterAccesses a ON a.LlFunctionId=f.Id
WHERE f.FunctionName LIKE 'LL_ADC_Get%' AND f.PeripheralName='ADC'
AND (a.Expression LIKE '%READ%' OR a.Expression LIKE '%CFGR0%' OR a.AccessKind='Read')
ORDER BY f.FunctionName LIMIT 30";
using var r = cmd.ExecuteReader();
while (r.Read()) Console.WriteLine($"{r[0]} | {r[1]} | {r[3]} | {r[2]}");
Console.WriteLine("--- sample gets ---");
cmd.CommandText = @"SELECT FunctionName FROM LlFunctions WHERE FunctionName LIKE 'LL_ADC_Get%Over%' OR FunctionName LIKE 'LL_ADC_Get%ROVS%' OR FunctionName LIKE 'LL_ADC_Is%Over%' LIMIT 20";
using var r2 = cmd.ExecuteReader();
while (r2.Read()) Console.WriteLine(r2[0]);
