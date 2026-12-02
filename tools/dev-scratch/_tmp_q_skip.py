import sqlite3
from pathlib import Path

db = Path(r"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db")
con = sqlite3.connect(str(db))
con.row_factory = sqlite3.Row

print("projects:")
for r in con.execute("select Id,Name,SdkRootPath from SdkProjects"):
    print(dict(r))

print("\nregister counts:")
for r in con.execute(
    """select p.Name, count(rd.Id) regs
       from SdkProjects p
       left join RegisterDefinitions rd on rd.SdkProjectId=p.Id
       group by p.Id"""
):
    print(dict(r))

print("\nmacro counts:")
for r in con.execute(
    """select p.Name, count(m.Id) macros
       from SdkProjects p
       left join RegisterMacroReferences m on m.SdkProjectId=p.Id
       group by p.Id"""
):
    print(dict(r))

print("\nrecent draft runs:")
for r in con.execute(
    """select r.Status, r.FailureReason, c.Name, r.ElapsedMs
       from LlTestRuns r
       join LlTestCases c on c.Id=r.TestCaseId
       where c.Name like '%/draft'
       order by r.StartedAtUtc desc
       limit 10"""
):
    print(dict(r))

print("\nRCU draft cases:")
for r in con.execute(
    """select c.Name, c.Status, c.Notes, c.SdkProjectId,
              substr(c.AssertionsJson,1,180) a
       from LlTestCases c
       where c.Name like 'LL_RCU_%/draft'
       order by c.Name
       limit 12"""
):
    print(dict(r))
