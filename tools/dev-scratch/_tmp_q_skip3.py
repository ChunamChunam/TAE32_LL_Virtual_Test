import sqlite3
con = sqlite3.connect(r"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db")
con.row_factory = sqlite3.Row
print("runs:")
q = (
    "select r.Status, r.FailureReason, c.Name, r.DurationMs "
    "from LlTestRuns r join LlTestCases c on c.Id=r.LlTestCaseId "
    "where c.Name like '%/draft' "
    "order by r.StartedAtUtc desc limit 8"
)
for r in con.execute(q):
    print(dict(r))
print("cases:")
q2 = (
    "select Name, Status, Notes, substr(AssertionsJson,1,200) a "
    "from LlTestCases "
    "where Name like 'LL_RCU_%/draft' "
    "order by Name limit 20"
)
for r in con.execute(q2):
    print(dict(r))
