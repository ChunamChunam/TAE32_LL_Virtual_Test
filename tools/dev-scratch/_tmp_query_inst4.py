import sqlite3
db = r"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db"
con = sqlite3.connect(db)
cur = con.cursor()
print("=== FLASH/EFLASH/DMA regs with instance link ===")
for r in cur.execute(
    "SELECT r.StructName, r.MemberName, r.PeripheralInstanceId, i.Name "
    "FROM RegisterDefinitions r "
    "LEFT JOIN PeripheralInstances i ON r.PeripheralInstanceId=i.Id "
    "WHERE r.StructName LIKE '%FLASH%' OR r.StructName LIKE 'DMA%' "
    "LIMIT 60"
):
    print(r)
print("=== NULL instance regs count by StructName ===")
for r in cur.execute(
    "SELECT StructName, COUNT(*) FROM RegisterDefinitions "
    "WHERE PeripheralInstanceId IS NULL "
    "GROUP BY StructName ORDER BY COUNT(*) DESC LIMIT 30"
):
    print(r)
print("=== HRPWM structs ===")
for r in cur.execute(
    "SELECT StructName, COUNT(*), MIN(PeripheralInstanceId) FROM RegisterDefinitions "
    "WHERE StructName LIKE '%HRPWM%' GROUP BY StructName"
):
    print(r)
