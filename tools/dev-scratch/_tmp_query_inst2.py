import sqlite3
db = r"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db"
con = sqlite3.connect(db)
cur = con.cursor()
print("=== all instances count ===")
print(cur.execute("SELECT COUNT(*) FROM PeripheralInstances").fetchone())
print("=== sample instances ===")
for r in cur.execute("SELECT Name, ModuleName FROM PeripheralInstances ORDER BY Name LIMIT 80"):
    print(r)
print("=== regs for EFLASH ===")
for r in cur.execute(
    "SELECT i.Name, r.MemberName, r.AbsoluteAddress FROM RegisterDefinitions r "
    "JOIN PeripheralInstances i ON r.PeripheralInstanceId=i.Id "
    "WHERE i.Name='EFLASH' OR i.ModuleName='EFLASH' LIMIT 30"
):
    print(r)
print("=== regs for DMA ===")
for r in cur.execute(
    "SELECT i.Name, r.MemberName FROM RegisterDefinitions r "
    "JOIN PeripheralInstances i ON r.PeripheralInstanceId=i.Id "
    "WHERE i.Name='DMA' OR i.ModuleName='DMA' LIMIT 40"
):
    print(r)
print("=== any SR under flash-like ===")
for r in cur.execute(
    "SELECT i.Name, r.MemberName FROM RegisterDefinitions r "
    "JOIN PeripheralInstances i ON r.PeripheralInstanceId=i.Id "
    "WHERE r.MemberName='SR' AND (i.Name LIKE '%FLASH%' OR i.Name LIKE '%flash%') LIMIT 20"
):
    print(r)
print("=== chip header bases ===")
# check AbsoluteAddress of some known
for r in cur.execute(
    "SELECT i.Name, r.MemberName, printf('0x%X', r.AbsoluteAddress) FROM RegisterDefinitions r "
    "JOIN PeripheralInstances i ON r.PeripheralInstanceId=i.Id "
    "WHERE r.MemberName IN ('SR','STR','CTR','CR') AND i.Name IN ('EFLASH','DMA','WWDG','ADC0','TMR9') LIMIT 40"
):
    print(r)
