import sqlite3
db = r"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db"
con = sqlite3.connect(db)
cur = con.cursor()
print("=== reg count by instance (bottom) ===")
for r in cur.execute(
    "SELECT i.Name, COUNT(r.Id) c FROM PeripheralInstances i "
    "LEFT JOIN RegisterDefinitions r ON r.PeripheralInstanceId=i.Id "
    "GROUP BY i.Name HAVING c < 5 ORDER BY c, i.Name"
):
    print(r)
print("=== any MemberName like STR/CTR/SAR for DMA-ish ===")
for r in cur.execute(
    "SELECT i.Name, r.MemberName FROM RegisterDefinitions r "
    "JOIN PeripheralInstances i ON r.PeripheralInstanceId=i.Id "
    "WHERE r.MemberName IN ('STR','CTR','SAR','DAR','WPR','OPDR') LIMIT 40"
):
    print(r)
print("=== StructName containing FLASH/DMA ===")
for r in cur.execute(
    "SELECT DISTINCT StructName, COUNT(*) FROM RegisterDefinitions "
    "WHERE StructName LIKE '%FLASH%' OR StructName LIKE '%DMA%' GROUP BY StructName"
):
    print(r)
