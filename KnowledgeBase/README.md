# KnowledgeBase

本目录存放经人工确认后的项目权威知识。

| 文件 | 说明 |
|---|---|
| `01_TAE32_LL_Structure_Baseline.md` | 第一阶段 LL 结构基线（人类可读） |
| `01_TAE32_LL_Structure_Baseline.json` | 同上（机器可读） |

**规则：** 后续阶段必须以已确认基线为准；若 SDK 变更，先重扫并更新基线，再继续开发。

源码按功能域组织（Sdk / Scan / LlParse / Register / VirtualMcu / TestEngine / TestManagement / AppShell / Baseline），不改变本基线内容或路径。