# -*- coding: utf-8 -*-
import sqlite3
from collections import Counter

db = r"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db"
c = sqlite3.connect(db)

print("cases", c.execute("SELECT COUNT(*) FROM LlTestCases").fetchone()[0])
print("distinct FunctionName in cases", c.execute("SELECT COUNT(DISTINCT FunctionName) FROM LlTestCases").fetchone()[0])
print("ll inline funcs", c.execute(
    "SELECT COUNT(*) FROM LlFunctions WHERE Form IS NULL OR Form LIKE '%inline%'"
).fetchone()[0])

rows = list(c.execute(
    "SELECT FunctionName, COUNT(*) n FROM LlTestCases GROUP BY FunctionName HAVING n>1 ORDER BY n DESC"
))
print("functions with >1 case:", len(rows))
print("extra cases (sum n-1):", sum(n - 1 for _, n in rows))
print("top multi:")
for name, n in rows[:25]:
    print(f"  {n}\t{name}")

print("\ncase name patterns for multi-case funcs:")
q = """
SELECT FunctionName, Name FROM LlTestCases
WHERE FunctionName IN (
  SELECT FunctionName FROM LlTestCases GROUP BY FunctionName HAVING COUNT(*)>1
)
ORDER BY FunctionName, Name
LIMIT 60
"""
for fn, name in c.execute(q):
    print(f"  {fn} | {name}")

print("\ncombo buckets among multi:")
# for each multi function, what kinds
kinds = Counter()
for fn, n in rows:
    names = [r[0] for r in c.execute("SELECT Name FROM LlTestCases WHERE FunctionName=?", (fn,))]
    tags = []
    for name in names:
        if "/draft" in name.lower():
            tags.append("draft")
        elif "clear-check" in name.lower():
            tags.append("clear")
        elif "write-check" in name.lower():
            tags.append("write")
        elif "read-check" in name.lower():
            tags.append("read")
        elif "enable-check" in name.lower():
            tags.append("enable")
        elif "disable-check" in name.lower():
            tags.append("disable")
        else:
            tags.append("other")
    kinds["+".join(sorted(set(tags)))] += 1
for k, v in kinds.most_common():
    print(f"  {v}\t{k}")
