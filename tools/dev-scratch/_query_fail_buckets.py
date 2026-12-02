# -*- coding: utf-8 -*-
import sqlite3
from collections import Counter

db = r"D:\Code\12_TAE32_LL_Virtual_Test\src\TAE32.LLVirtualTest.App\bin\Debug\net8.0-windows\data\tae32_ll_virtual_test.db"
c = sqlite3.connect(db)

rows = list(c.execute("SELECT FailureReason FROM LlTestRuns WHERE Status='Failed'"))

def bucket(s):
    if not s:
        return "empty"
    if "返回值不匹配" in s:
        return "return-mismatch"
    if "不存在于虚拟 MCU" in s:
        return "reg-missing"
    if "未捕获到寄存器写访问轨迹" in s:
        return "no-write-trace"
    if "轨迹非空但未检测到目标寄存器写入" in s:
        return "wrong-write-target"
    if "寄存器断言失败" in s:
        return "reg-assert-fail"
    if "检测到非目标寄存器写入" in s:
        return "extra-write"
    return "other"

print("=== Failed reason buckets ===")
for k, v in Counter(bucket(r[0]) for r in rows).most_common():
    print(f"{v}\t{k}")

print("\n=== Failed case kinds ===")
q = """
SELECT
  CASE
    WHEN c.Name LIKE '%/read-check%' THEN 'read-check'
    WHEN c.Name LIKE '%/write-check%' THEN 'write-check'
    WHEN c.Name LIKE '%/enable-check%' THEN 'enable-check'
    WHEN c.Name LIKE '%/disable-check%' THEN 'disable-check'
    WHEN c.Name LIKE '%/clear-check%' THEN 'clear-check'
    WHEN c.Name LIKE '%/set-check%' THEN 'set-check'
    WHEN c.Name LIKE '%/draft%' THEN 'draft'
    WHEN c.Name LIKE '%→%' THEN 'pair'
    ELSE 'other'
  END, COUNT(*)
FROM LlTestRuns r JOIN LlTestCases c ON c.Id=r.LlTestCaseId
WHERE r.Status='Failed'
GROUP BY 1 ORDER BY COUNT(*) DESC
"""
for row in c.execute(q):
    print(row)

print("\n=== Failed read tags ===")
q2 = """
SELECT
  CASE
    WHEN c.Name LIKE '%/min/%' THEN 'min'
    WHEN c.Name LIKE '%/one-clean/%' THEN 'one-clean'
    WHEN c.Name LIKE '%/one/%' THEN 'one'
    WHEN c.Name LIKE '%/mid/%' THEN 'mid'
    WHEN c.Name LIKE '%/max/%' THEN 'max'
    WHEN c.Name LIKE '%/nearmax/%' THEN 'nearmax'
    WHEN c.Name LIKE '%/zero/%' THEN 'zero'
    WHEN c.Name LIKE '%/pattern/%' THEN 'pattern'
    WHEN c.Name LIKE '%/ones/%' THEN 'ones'
    ELSE 'other'
  END, COUNT(*)
FROM LlTestRuns r JOIN LlTestCases c ON c.Id=r.LlTestCaseId
WHERE r.Status='Failed' AND c.Name LIKE '%/read-check%'
GROUP BY 1 ORDER BY COUNT(*) DESC
"""
for row in c.execute(q2):
    print(row)

print("\nStaticAnalysisFailed:")
for row in c.execute(
    "SELECT c.FunctionName, r.FailureReason FROM LlTestRuns r "
    "JOIN LlTestCases c ON c.Id=r.LlTestCaseId WHERE r.Status='StaticAnalysisFailed'"
):
    print(row)
