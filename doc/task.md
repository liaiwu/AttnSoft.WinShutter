# 任务总览

## 当前主题
把 WinShutter 做成能真上现场用的 .NET 桌面进程只读取证工具

## 主题目标
一条命令读出一个运行中桌面程序的线程与栈、句柄压力、两棵控件树，输出稳定 JSON；随后加上控件的值与多次采样对比。

## 任务队列
本表只到**主题级**；细粒度待办、验收标准与状态一律看 `doc/active/plan.md`（两处都列任务必然腐烂）。

| 状态 | 任务 | 一句话 |
|------|------|--------|
| 完成 | split-core-cli-mcp | 三层骨架：Core 引擎库 ＋ CLI ＋ MCP（2026-12-24 判 complete） |
| 完成 | read-control-values | 读编辑器值与网格数据；含通用数据源解析与表归属到窗体 |
| 完成 | find-referrers | 反查引用链：谁在攥着不放、经哪些字段（2026-12-24 判 complete，含链语义与取目标口径） |
| 完成（带 warning） | wire-list-controls | 四条缺口接完 ＋ 现网 4.8 三发回显，**2026-12-25 归档** `archive/2026-12-25-wire-list-controls/`；两条 warning：`entries` 从未命中、「≥N」分支未验 |
| **在跑** | values-gap-closeout | 值层现网缺口收口：`currencymanager` 降格、原生 `TreeView`、`typed-dataset-derive`、UIA 取消＋属性打包、归属按控件各带一份＋列名指纹**已提交**（`9cd5779`/`32248ed`/`8112116`/`9c27110`）。2026-12-26 又清掉四项本地件（`net48` 双目标、`MetaProbe`、自述收成 `Trace` 一处、双位数发布＋位数 launcher）＋窗体计数键与 `--name` 二层筛，**这批全部未提交**（11 产物 0 警告，靶/同构/发布都实测过）。剩：`net48-tree-toplevel`（等现网那一发的命中字段名与计数）、两件写了没跑的等慢 provider（超时部分输出、UIA 计时归因）｜ 细目见 `doc/active/plan.md` |
| 排队 | sample-and-diff | `--watch` 前台采样；MCP 会话内连续快照与 `diff`（原阻塞 `table-column-fingerprint` 已清：跨快照配表可用 `tables[].Fingerprint` ＋ `Owners[].Hwnd`） |
| 排队 | dual-bitness-release | x86/x64 自包含发布、位数 launcher、golden 回归 |
| 排队 | read-from-dump | 从崩溃转储读值（此时没有 UIA） |
| 排队 | ui-portrait | 一份 JSON 把身份+值+坐标+线程拼齐 |

## 已完成主题
| 主题 | 时间 | 归档 |
|------|------|------|
