# ScanResults

本地扫描证据目录（**不纳入 Git 版本管理**；已确认结构摘要见 `KnowledgeBase/`）。

第一阶段扫描文件名与相对路径为基线引用，**禁止重命名**。

| 文件 | 说明 |
|---|---|
| `01_DirectoryTree.txt` | 目录树 |
| `02_FileStatistics.json` | 文件统计 |
| `03_ChipDiscovery.json` | 芯片发现 |
| `04_PeripheralDiscovery.json` | 外设发现 |
| `05_LLFunctionDiscovery.json` | LL 函数发现 |
| `06_Unclassified.json` | 未分类项 |
| `07_ScanSummary.md` | 摘要 |
| `08_HumanConfirmation.json` | 人工确认记录 |

非权威测试夹具见 `artifacts/ScanResultsTest/`。
