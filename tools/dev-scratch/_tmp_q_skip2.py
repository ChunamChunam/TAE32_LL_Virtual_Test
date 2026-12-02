import sqlite3
from pathlib import Path

db = Path(r"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db")
con = sqlite3.connect(str(db))
con.row_factory = sqlite3.Row
cols = [r[1] for r in con.execute("pragma table_info(LlTestRuns)")]
print("LlTestRuns cols:", cols)

print("\nrecent draft runs:")
for r in con.execute(
    """select r.Status, r.FailureReason, c.Name, r.DurationMs
       from LlTestRuns r
       join LlTestCases c on c.Id=r.TestCaseId
       where c.Name like '%/draft'
       order by r.StartedAtUtc desc
       limit 10"""
):
    print(dict(r))

print("\nRCU draft cases:")
for r in con.execute(
    """select c.Name, c.Status, c.Notes, substr(c.AssertionsJson,1,220) a
       from LlTestCases c
       where c.Name like 'LL_RCU_%/draft'
       order by c.Name
       limit 20"""
):
    print(dict(r))

print("\nmacro sample IWRSTE:")
for r in con.execute(
    """select MacroName, Expansion, Resolved
       from RegisterMacroReferences
       where MacroName like '%IWRSTE%' or MacroName like '%WWRSTE%'
       limit 20"""
):
    print(dict(r))
